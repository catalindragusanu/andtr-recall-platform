using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Models;

namespace WebApplication1.Services;

/// <summary>Who is acting. Role comes from the signed-in cookie; CustomerId from the database.</summary>
public record Actor(string UserId, bool IsEmployee, int? CustomerId);

public enum Outcome { Ok, NotFound, Invalid, Conflict }

public record Result(Outcome Outcome, string? Message = null)
{
    public bool Ok => Outcome == Outcome.Ok;
    public static Result Success(string? message = null) => new(Outcome.Ok, message);
    public static Result NotFound() => new(Outcome.NotFound, "Not found.");
    public static Result Invalid(string m) => new(Outcome.Invalid, m);
    public static Result Conflict(string m) => new(Outcome.Conflict, m);
}

/// <summary>
/// All project/review/comment/share rules live here so that every controller entry point
/// (pages, form posts, PDF) goes through the same server-side checks.
/// Defaults (reversible, see docs/decisions.md): an employee sees only projects and reviews they created;
/// a customer sees only reviews with an ACTIVE share to their customer organisation.
/// </summary>
public class WorkspaceService(ApplicationDbContext db, IConfiguration config)
{
    private bool EmployeesSeeAll => config.GetValue("Policy:EmployeesSeeAllWork", false);

    // ---------- employee scope ----------
    public IQueryable<Project> EmployeeProjects(Actor a)
    {
        var q = db.Projects.AsQueryable();
        return !a.IsEmployee ? q.Where(_ => false) : EmployeesSeeAll ? q : q.Where(p => p.CreatedByUserId == a.UserId);
    }

    public IQueryable<Review> EmployeeReviews(Actor a)
    {
        var q = db.Reviews.AsQueryable();
        return !a.IsEmployee ? q.Where(_ => false) : EmployeesSeeAll ? q : q.Where(r => r.OwnerId == a.UserId);
    }

    public Task<Review?> GetEmployeeReviewAsync(Actor a, int reviewId) =>
        EmployeeReviews(a)
            .Include(r => r.Project!).ThenInclude(p => p.Customer)
            .Include(r => r.ReviewNotices).ThenInclude(rn => rn.Notice)
            .Include(r => r.Comments).ThenInclude(c => c.Author)
            .Include(r => r.Shares)
            .AsSplitQuery()
            .FirstOrDefaultAsync(r => r.ReviewId == reviewId);

    public async Task<(Result, Project?)> CreateProjectAsync(Actor a, int customerId, string? name, string? description)
    {
        if (!a.IsEmployee) return (Result.NotFound(), null);
        name = name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 200) return (Result.Invalid("Project name is required (max 200 characters)."), null);
        if ((description?.Length ?? 0) > 2000) return (Result.Invalid("Description is too long (max 2000 characters)."), null);
        if (!await db.Customers.AnyAsync(c => c.CustomerId == customerId)) return (Result.Invalid("Choose a valid customer."), null);
        if (await db.Projects.AnyAsync(p => p.CustomerId == customerId && p.Name == name))
            return (Result.Conflict("This customer already has a project with that name."), null);
        var p = new Project { CustomerId = customerId, Name = name, DeviceDescription = description?.Trim(), CreatedByUserId = a.UserId };
        db.Projects.Add(p);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return (Result.Conflict("This customer already has a project with that name."), null); }   // lost a race on the unique index
        return (Result.Success(), p);
    }

    public async Task<(Result, Review?)> CreateReviewAsync(Actor a, int projectId, string? name)
    {
        var project = await EmployeeProjects(a).FirstOrDefaultAsync(p => p.ProjectId == projectId);
        if (project is null) return (Result.NotFound(), null);
        name = name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 200) return (Result.Invalid("Review name is required (max 200 characters)."), null);
        if (await db.Reviews.AnyAsync(r => r.ProjectId == projectId && r.Name == name))
            return (Result.Conflict("This project already has a review with that name."), null);
        var r = new Review { ProjectId = projectId, Name = name, OwnerId = a.UserId };
        db.Reviews.Add(r);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return (Result.Conflict("This project already has a review with that name."), null); }
        return (Result.Success(), r);
    }

    public async Task<Result> RenameReviewAsync(Actor a, int reviewId, string? name)
    {
        var review = await EmployeeReviews(a).FirstOrDefaultAsync(r => r.ReviewId == reviewId);
        if (review is null) return Result.NotFound();
        name = name?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 200) return Result.Invalid("Review name is required (max 200 characters).");
        if (await db.Reviews.AnyAsync(r => r.ProjectId == review.ProjectId && r.Name == name && r.ReviewId != reviewId))
            return Result.Conflict("This project already has a review with that name.");
        review.Name = name;
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Result.Conflict("This project already has a review with that name."); }
        return Result.Success("Review renamed.");
    }

    public Task<Result> AddNoticeAsync(Actor a, int reviewId, int noticeId) => WithRetry(() => AddNoticeCore(a, reviewId, noticeId));

    private async Task<Result> AddNoticeCore(Actor a, int reviewId, int noticeId)
    {
        if (!await EmployeeReviews(a).AnyAsync(r => r.ReviewId == reviewId)) return Result.NotFound();
        if (!await db.Notices.AnyAsync(n => n.NoticeId == noticeId)) return Result.NotFound();
        try
        {
            // The Done check and the insert are one serializable transaction, so a concurrent "mark Done" cannot slip between them.
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            var status = await db.Reviews.Where(r => r.ReviewId == reviewId).Select(r => r.Status).FirstOrDefaultAsync();
            if (status == ReviewStatus.Done) return Result.Conflict("This review is marked Done. Reopen it before adding notices.");
            if (await db.ReviewNotices.AnyAsync(x => x.ReviewId == reviewId && x.NoticeId == noticeId))
                return Result.Conflict("That notice is already in this review.");
            db.ReviewNotices.Add(new ReviewNotice { ReviewId = reviewId, NoticeId = noticeId, AddedByUserId = a.UserId });
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Result.Success("Notice added to the review.");
        }
        catch (DbUpdateException) { return Result.Conflict("That notice is already in this review."); }
    }

    /// <summary>
    /// Removes the notice from the review only (the source notice is untouched). Notice-level comments
    /// on that notice within this review are deleted with it, because they no longer have a valid target.
    /// </summary>
    public Task<Result> RemoveNoticeAsync(Actor a, int reviewId, int noticeId) => WithRetry(() => RemoveNoticeCore(a, reviewId, noticeId));

    private async Task<Result> RemoveNoticeCore(Actor a, int reviewId, int noticeId)
    {
        var review = await EmployeeReviews(a).FirstOrDefaultAsync(r => r.ReviewId == reviewId);
        if (review is null) return Result.NotFound();
        var link = await db.ReviewNotices.FirstOrDefaultAsync(x => x.ReviewId == reviewId && x.NoticeId == noticeId);
        if (link is null) return Result.NotFound();
        // Delete the link FIRST (it takes the lock that in-flight comment inserts also need), then sweep the comments,
        // all serializable, so a concurrent comment either commits before the sweep or fails its membership check.
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            // Same rule as adding: a Done review's notice list is frozen until the review is reopened.
            var status = await db.Reviews.Where(r => r.ReviewId == reviewId).Select(r => r.Status).FirstOrDefaultAsync();
            if (status == ReviewStatus.Done) return Result.Conflict("This review is marked Done. Reopen it before removing notices.");
            db.ReviewNotices.Remove(link);
            await db.SaveChangesAsync();
            await db.Comments.Where(c => c.ReviewId == reviewId && c.NoticeId == noticeId).ExecuteDeleteAsync();
            await tx.CommitAsync();
            return Result.Success("Notice removed from the review.");
        }
        catch (DbUpdateConcurrencyException) { return Result.NotFound(); }            // someone removed it a moment earlier (double click)
    }

    public async Task<Result> SetStatusAsync(Actor a, int reviewId, bool done)
    {
        if (!await EmployeeReviews(a).AnyAsync(r => r.ReviewId == reviewId)) return Result.NotFound();
        var status = done ? ReviewStatus.Done : ReviewStatus.InProgress;
        var completed = done ? (DateTime?)DateTime.UtcNow : null;
        // One UPDATE statement sets status and completion time together, so concurrent toggles cannot leave them inconsistent.
        await db.Reviews.Where(r => r.ReviewId == reviewId).ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, status).SetProperty(r => r.CompletedAt, completed));
        return Result.Success(done ? "Review marked Done." : "Review reopened.");
    }

    public async Task<Result> SaveNotesAsync(Actor a, int reviewId, string? summary, string? internalNotes)
    {
        var review = await EmployeeReviews(a).FirstOrDefaultAsync(r => r.ReviewId == reviewId);
        if (review is null) return Result.NotFound();
        if ((summary?.Length ?? 0) > 4000 || (internalNotes?.Length ?? 0) > 4000) return Result.Invalid("Text is too long (max 4000 characters).");
        review.Summary = string.IsNullOrWhiteSpace(summary) ? null : summary.Trim();
        review.InternalNotes = string.IsNullOrWhiteSpace(internalNotes) ? null : internalNotes.Trim();
        await db.SaveChangesAsync();
        return Result.Success("Notes saved.");
    }

    // ---------- comments ----------
    private async Task<Result> ValidateTargetAsync(int reviewId, int? noticeId) =>
        noticeId is null || await db.ReviewNotices.AnyAsync(x => x.ReviewId == reviewId && x.NoticeId == noticeId)
            ? Result.Success() : Result.Invalid("That notice is not part of this review.");

    private static Result ValidateBody(string? body) =>
        string.IsNullOrWhiteSpace(body) ? Result.Invalid("Comment text is required.")
        : body.Trim().Length > 2000 ? Result.Invalid("Comment is too long (max 2000 characters).") : Result.Success();

    public Task<Result> AddEmployeeCommentAsync(Actor a, int reviewId, int? noticeId, string? body, bool shareWithCustomer) => WithRetry(() => AddEmployeeCommentCore(a, reviewId, noticeId, body, shareWithCustomer));

    private async Task<Result> AddEmployeeCommentCore(Actor a, int reviewId, int? noticeId, string? body, bool shareWithCustomer)
    {
        if (await EmployeeReviews(a).AnyAsync(r => r.ReviewId == reviewId) is false) return Result.NotFound();
        var v = ValidateBody(body); if (!v.Ok) return v;
        // Membership check and insert share one serializable transaction so a concurrent notice removal cannot orphan the comment.
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var t = await ValidateTargetAsync(reviewId, noticeId); if (!t.Ok) return t;
        db.Comments.Add(new Comment { ReviewId = reviewId, NoticeId = noticeId, AuthorId = a.UserId, Body = body!.Trim(), IsInternal = !shareWithCustomer });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Result.Success("Comment added.");
    }

    /// <summary>Employees may edit/delete only comments they wrote, in reviews they can access.</summary>
    public async Task<Result> EditEmployeeCommentAsync(Actor a, int commentId, string? body, bool shareWithCustomer)
    {
        var v = ValidateBody(body); if (!v.Ok) return v;
        var c = await OwnEmployeeCommentAsync(a, commentId);
        if (c is null) return Result.NotFound();
        c.Body = body!.Trim(); c.IsInternal = !shareWithCustomer; c.EditedAt = DateTime.UtcNow;
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Result.NotFound(); }   // deleted by a concurrent request
        return Result.Success("Comment updated.");
    }

    public async Task<Result> DeleteEmployeeCommentAsync(Actor a, int commentId)
    {
        var c = await OwnEmployeeCommentAsync(a, commentId);
        if (c is null) return Result.NotFound();
        db.Comments.Remove(c);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Result.NotFound(); }   // already gone
        return Result.Success("Comment deleted.");
    }

    private async Task<Comment?> OwnEmployeeCommentAsync(Actor a, int commentId)
    {
        if (!a.IsEmployee) return null;
        var c = await db.Comments.FirstOrDefaultAsync(x => x.CommentId == commentId && x.AuthorId == a.UserId);
        if (c is null) return null;
        return await EmployeeReviews(a).AnyAsync(r => r.ReviewId == c.ReviewId) ? c : null;
    }

    // ---------- sharing ----------
    /// <summary>Shares the review with the customer that owns its project (project-customer boundary).</summary>
    public async Task<Result> ShareAsync(Actor a, int reviewId)
    {
        var review = await EmployeeReviews(a).Include(r => r.Project).FirstOrDefaultAsync(r => r.ReviewId == reviewId);
        if (review is null) return Result.NotFound();
        var customerId = review.Project!.CustomerId;
        if (await db.ReviewShares.AnyAsync(s => s.ReviewId == reviewId && s.CustomerId == customerId && s.RevokedAt == null))
            return Result.Conflict("This review is already shared with that customer.");
        db.ReviewShares.Add(new ReviewShare { ReviewId = reviewId, CustomerId = customerId, GrantedByUserId = a.UserId });
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Result.Conflict("This review is already shared with that customer."); }
        return Result.Success("Review shared.");
    }

    public Task<Result> RevokeAsync(Actor a, int reviewId) => WithRetry(() => RevokeCore(a, reviewId));

    private async Task<Result> RevokeCore(Actor a, int reviewId)
    {
        if (await EmployeeReviews(a).AnyAsync(r => r.ReviewId == reviewId) is false) return Result.NotFound();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        await LockReviewForShareChangeAsync(reviewId);
        var active = await db.ReviewShares.Where(s => s.ReviewId == reviewId && s.RevokedAt == null).ToListAsync();
        if (active.Count == 0) return Result.Conflict("There is no active share to revoke.");
        var revokedAt = DateTime.UtcNow;
        foreach (var s in active) { s.RevokedAt = revokedAt; s.RevokedByUserId = a.UserId; }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Result.Success("Access revoked. The customer can no longer open the review or download new PDFs.");
    }

    // ---------- customer scope ----------
    public async Task<List<Project>> CustomerProjectsAsync(Actor a)
    {
        if (a.CustomerId is not { } cid) return [];
        var projects = await db.Projects.AsNoTracking().Where(p => p.CustomerId == cid).OrderBy(p => p.Name).ToListAsync();
        var shared = await SharedReviewsQuery(cid).Include(r => r.ReviewNotices)
            .AsNoTracking().OrderBy(r => r.Name).ToListAsync();
        var reviewsByProject = shared.ToLookup(r => r.ProjectId);
        foreach (var p in projects) p.Reviews = reviewsByProject[p.ProjectId].ToList();
        return projects;
    }

    private IQueryable<Review> SharedReviewsQuery(int customerId) =>
        db.Reviews.Where(r => r.Project!.CustomerId == customerId &&
                              r.Shares.Any(s => s.CustomerId == customerId && s.RevokedAt == null));

    public async Task<Project?> GetProjectOverviewAsync(Actor actor, int id, CancellationToken cancellationToken)
    {
        if (!actor.IsEmployee && actor.CustomerId is null) return null;
        var projects = actor.IsEmployee ? EmployeeProjects(actor) : db.Projects.Where(p => p.CustomerId == actor.CustomerId);
        var project = await projects.AsNoTracking().FirstOrDefaultAsync(p => p.ProjectId == id, cancellationToken);
        if (project is null) return null;

        var reviews = actor.IsEmployee ? EmployeeReviews(actor) : SharedReviewsQuery(project.CustomerId);
        project.Reviews = await reviews.Where(r => r.ProjectId == id).AsNoTracking()
            .Include(r => r.ReviewNotices).ThenInclude(link => link.Notice)
            .Include(r => r.Shares.Where(s => s.CustomerId == project.CustomerId && s.RevokedAt == null))
            .Include(r => r.Comments.Where(c => actor.IsEmployee || !c.IsInternal)).ThenInclude(c => c.Author)
            .Include(r => r.Comments.Where(c => actor.IsEmployee || !c.IsInternal)).ThenInclude(c => c.Notice)
            .AsSplitQuery().ToListAsync(cancellationToken);
        return project;
    }

    public async Task<Project?> GetCustomerProjectAsync(Actor a, int projectId)
    {
        if (a.CustomerId is not { } cid) return null;
        var p = await db.Projects.AsNoTracking().FirstOrDefaultAsync(x => x.ProjectId == projectId && x.CustomerId == cid);
        if (p is null) return null;
        p.Reviews = await SharedReviewsQuery(cid).Where(r => r.ProjectId == projectId).AsNoTracking().OrderBy(r => r.Name).ToListAsync();
        return p;
    }

    /// <summary>
    /// Customer view of a review. Returns null unless an active share exists for the actor's customer.
    /// Internal comments and internal notes are filtered out here, so no customer page or PDF can leak them.
    /// </summary>
    public async Task<Review?> GetSharedReviewAsync(Actor a, int reviewId)
    {
        if (a.CustomerId is not { } cid) return null;
        var review = await SharedReviewsQuery(cid).AsNoTracking()
            .Include(r => r.Project!).ThenInclude(p => p.Customer)
            .Include(r => r.ReviewNotices).ThenInclude(rn => rn.Notice)
            .FirstOrDefaultAsync(r => r.ReviewId == reviewId);
        if (review is null) return null;
        review.InternalNotes = null;
        review.Comments = await db.Comments.AsNoTracking().Include(c => c.Author)
            .Where(c => c.ReviewId == reviewId && !c.IsInternal).OrderBy(c => c.CreatedAt).ThenBy(c => c.CommentId).ToListAsync();
        return review;
    }

    public Task<Result> AddCustomerCommentAsync(Actor a, int reviewId, int? noticeId, string? body) => WithRetry(() => AddCustomerCommentCore(a, reviewId, noticeId, body));

    private async Task<Result> AddCustomerCommentCore(Actor a, int reviewId, int? noticeId, string? body)
    {
        if (a.CustomerId is not { } customerId ||
            !await SharedReviewsQuery(customerId).AnyAsync(r => r.ReviewId == reviewId)) return Result.NotFound();
        var v = ValidateBody(body); if (!v.Ok) return v;
        // Serialize with revocation before checking the grant or assigning the comment timestamp.
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        await LockReviewForShareChangeAsync(reviewId);
        var stillShared = await db.ReviewShares.AnyAsync(s => s.ReviewId == reviewId && s.CustomerId == customerId && s.RevokedAt == null);
        if (!stillShared) return Result.NotFound();
        var t = await ValidateTargetAsync(reviewId, noticeId); if (!t.Ok) return t;
        db.Comments.Add(new Comment { ReviewId = reviewId, NoticeId = noticeId, AuthorId = a.UserId, Body = body!.Trim(), IsInternal = false });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Result.Success("Comment posted.");
    }

    private async Task LockReviewForShareChangeAsync(int reviewId)
    {
        await db.Database.SqlQuery<int>(
            $"SELECT [ReviewId] FROM [dbo].[Reviews] WITH (UPDLOCK, HOLDLOCK) WHERE [ReviewId] = {reviewId}").ToListAsync();
    }

    /// <summary>Runs a serializable operation, retrying a few times if SQL Server picks it as a deadlock victim.</summary>
    private async Task<Result> WithRetry(Func<Task<Result>> operation)
    {
        for (var attempt = 1; ; attempt++)
        {
            try { return await operation(); }
            catch (Exception ex) when (IsDeadlock(ex))
            {
                db.ChangeTracker.Clear();   // drop half-finished tracked state before trying again
                if (attempt >= 4) return Result.Conflict(Busy);
                await Task.Delay(25 * attempt);
            }
        }
    }

    private const string Busy = "The system was busy with another change to this review. Please try again.";

    /// <summary>SQL Server error 1205: this request was chosen as a deadlock victim.</summary>
    private static bool IsDeadlock(Exception ex)
    {
        for (var e = ex; e is not null; e = e.InnerException)
            if (e is Microsoft.Data.SqlClient.SqlException { Number: 1205 }) return true;
        return false;
    }
}
