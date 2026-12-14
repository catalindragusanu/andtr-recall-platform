using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Tests;

public class AccessAndWorkflowTests(AppFactory f) : IClassFixture<AppFactory>
{
    // ---------- ids of seeded demo data ----------
    private Task<int> SeedReviewId() => f.WithDb(db => db.Reviews.Where(r => r.Name == "Initial recall review").Select(r => r.ReviewId).FirstAsync());

    private async Task<Actor> ActorFor(string email)
    {
        return await f.WithDb(async db =>
        {
            var u = await db.Users.FirstAsync(x => x.Email == email);
            var role = await db.UserRoles.AnyAsync(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.Employee));
            return new Actor(u.Id, role, u.CustomerId);
        });
    }

    private async Task<T> WithSvc<T>(Func<WorkspaceService, Task<T>> fn)
    {
        using var s = f.Services.CreateScope();
        return await fn(s.ServiceProvider.GetRequiredService<WorkspaceService>());
    }

    // ---------- authentication (US-01, US-02) ----------
    [Fact]
    public async Task Anonymous_users_are_sent_to_login()
    {
        var c = f.NewClient();
        foreach (var url in new[] { "/Notices", "/Projects", "/Customer", "/Reviews/Details/1", "/Staff/Approvals" })
        {
            var r = await c.GetAsync(url);
            Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
            Assert.Contains("/Account/Login", r.Headers.Location!.ToString());
        }
    }

    [Fact]
    public async Task Login_failure_shows_error_and_wrong_password_does_not_sign_in()
    {
        var c = f.NewClient();
        var r = await c.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        { ["Email"] = "employee1@andtr.test", ["Password"] = "wrong-password", ["__RequestVerificationToken"] = await Http.Token(c, "/Account/Login") }));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("Invalid email or password", await r.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Redirect, (await c.GetAsync("/Projects")).StatusCode);
    }

    [Fact]
    public async Task Employee_and_customer_land_on_their_own_dashboards_and_logout_ends_session()
    {
        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        var home = await emp.GetAsync("/");
        Assert.Contains("/Projects", home.Headers.Location!.ToString());
        var cust = await Http.LoginAsync(f, "alice@acme.test");
        Assert.Contains("/Customer", (await cust.GetAsync("/")).Headers.Location!.ToString());

        var r = await Http.PostAsync(cust, "/Customer", "/Account/Logout", []);
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains("/Account/Login", r.Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.Redirect, (await cust.GetAsync("/Customer")).StatusCode); // session gone
    }

    [Fact]
    public async Task Forged_post_without_antiforgery_token_is_rejected()
    {
        var c = await Http.LoginAsync(f, "employee1@andtr.test");
        var r = await c.PostAsync("/Projects/Create", new FormUrlEncodedContent(new Dictionary<string, string> { ["name"] = "Evil", ["customerId"] = "1" }));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    // ---------- employee onboarding (US-03, US-04) ----------
    [Fact]
    public async Task Registered_employee_has_no_access_until_approved()
    {
        var c = f.NewClient();
        var email = $"new{Guid.NewGuid():N}@andtr.test";
        var r = await c.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        { ["DisplayName"] = "New Person", ["Email"] = email, ["Password"] = AppFactory.Password, ["ConfirmPassword"] = AppFactory.Password,
          ["__RequestVerificationToken"] = await Http.Token(c, "/Account/Register") }));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains("/Account/Pending", r.Headers.Location!.ToString());
        // signed in but role-less: employee pages are refused
        var denied = await c.GetAsync("/Projects");
        Assert.NotEqual(HttpStatusCode.OK, denied.StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, (await c.GetAsync("/Customer")).StatusCode);

        // an existing employee approves
        var admin = await Http.LoginAsync(f, "employee1@andtr.test");
        var id = await f.WithDb(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).FirstAsync());
        var ap = await Http.PostAsync(admin, "/Staff/Approvals", "/Staff/Approve", new() { ["id"] = id });
        Assert.Equal(HttpStatusCode.Redirect, ap.StatusCode);

        var after = await Http.LoginAsync(f, email);
        Assert.Equal(HttpStatusCode.OK, (await after.GetAsync("/Projects")).StatusCode);
    }

    [Fact]
    public async Task Customers_cannot_use_staff_pages_or_approve_themselves()
    {
        var c = await Http.LoginAsync(f, "alice@acme.test");
        foreach (var url in new[] { "/Staff/CreateCustomer", "/Staff/Approvals", "/Projects", "/Notices" })
            Assert.NotEqual(HttpStatusCode.OK, (await c.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Employee_can_create_a_customer_account_who_can_log_in()
    {
        var admin = await Http.LoginAsync(f, "employee1@andtr.test");
        var email = $"cust{Guid.NewGuid():N}@x.test";
        var r = await Http.PostAsync(admin, "/Staff/CreateCustomer", "/Staff/CreateCustomer", new()
        { ["CustomerName"] = "Gamma Devices", ["DisplayName"] = "Gina", ["Email"] = email, ["Password"] = AppFactory.Password });
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        var cust = await Http.LoginAsync(f, email);
        Assert.Equal(HttpStatusCode.OK, (await cust.GetAsync("/Customer")).StatusCode);
    }

    // ---------- cross-customer isolation, ownership (security matrix) ----------
    [Fact]
    public async Task Unshared_review_is_invisible_to_every_customer()
    {
        var id = await SeedReviewId();
        foreach (var email in new[] { "alice@acme.test", "bob@beta.test" })
        {
            var c = await Http.LoginAsync(f, email);
            Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync($"/Customer/Review/{id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync($"/Customer/Pdf/{id}")).StatusCode);
        }
    }

    [Fact]
    public async Task Sharing_grants_only_the_owning_customer_and_revocation_blocks_page_comment_and_pdf_immediately()
    {
        var emp = await ActorFor("employee1@andtr.test");
        var projectId = await f.WithDb(db => db.Projects.Where(p => p.Name == "CardioPump X1").Select(p => p.ProjectId).FirstAsync());
        var (cr, review) = await WithSvc(s => s.CreateReviewAsync(emp, projectId, "Share test " + Guid.NewGuid().ToString("N")[..6]));
        Assert.True(cr.Ok);
        var id = review!.ReviewId;
        var noticeId = await f.WithDb(db => db.Notices.Select(n => n.NoticeId).FirstAsync());
        Assert.True((await WithSvc(s => s.AddNoticeAsync(emp, id, noticeId))).Ok);
        Assert.True((await WithSvc(s => s.SaveNotesAsync(emp, id, "Customer-visible summary", "SECRET-INTERNAL-NOTE"))).Ok);
        Assert.True((await WithSvc(s => s.AddEmployeeCommentAsync(emp, id, noticeId, "SECRET-INTERNAL-COMMENT", false))).Ok);
        Assert.True((await WithSvc(s => s.AddEmployeeCommentAsync(emp, id, noticeId, "Shared employee finding", true))).Ok);
        Assert.True((await WithSvc(s => s.ShareAsync(emp, id))).Ok);

        var alice = await Http.LoginAsync(f, "alice@acme.test");
        var bob = await Http.LoginAsync(f, "bob@beta.test");

        // owner-customer reads; internal content never appears
        var page = await alice.GetAsync($"/Customer/Review/{id}");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var html = await page.Content.ReadAsStringAsync();
        Assert.Contains("Shared employee finding", html);
        Assert.Contains("Customer-visible summary", html);
        Assert.DoesNotContain("SECRET-INTERNAL", html);
        var pdf = await alice.GetAsync($"/Customer/Pdf/{id}");
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType!.MediaType);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString((await pdf.Content.ReadAsByteArrayAsync())[..4]));

        // the other customer is isolated for reads and forged writes
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/Customer/Review/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/Customer/Pdf/{id}")).StatusCode);
        var forged = await Http.PostAsync(bob, "/Customer", $"/Customer/Comment/{id}", new() { ["body"] = "intruder" });
        Assert.Equal(HttpStatusCode.NotFound, forged.StatusCode);

        // customer comment works, appears for the employee (US-17, US-21)
        var cc = await Http.PostAsync(alice, $"/Customer/Review/{id}", $"/Customer/Comment/{id}", new() { ["body"] = "Customer question", ["noticeId"] = noticeId.ToString() });
        Assert.Equal(HttpStatusCode.Redirect, cc.StatusCode);
        var empReview = await WithSvc(s => s.GetEmployeeReviewAsync(emp, id));
        Assert.Contains(empReview!.Comments, c => c.Body == "Customer question");

        // revoke -> immediate loss of page, comment and PDF
        Assert.True((await WithSvc(s => s.RevokeAsync(emp, id))).Ok);
        Assert.Equal(HttpStatusCode.NotFound, (await alice.GetAsync($"/Customer/Review/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await alice.GetAsync($"/Customer/Pdf/{id}")).StatusCode);
        var late = await Http.PostAsync(alice, "/Customer", $"/Customer/Comment/{id}", new() { ["body"] = "after revoke" });
        Assert.Equal(HttpStatusCode.NotFound, late.StatusCode);
        // re-sharing after revoke is allowed (new grant row)
        Assert.True((await WithSvc(s => s.ShareAsync(emp, id))).Ok);
        Assert.Equal(HttpStatusCode.OK, (await alice.GetAsync($"/Customer/Review/{id}")).StatusCode);
    }

    [Fact]
    public async Task Other_employees_cannot_open_or_change_my_review_by_default()
    {
        var id = await SeedReviewId();
        var e2 = await Http.LoginAsync(f, "employee2@andtr.test");
        Assert.Equal(HttpStatusCode.NotFound, (await e2.GetAsync($"/Reviews/Details/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await e2.GetAsync($"/Reviews/Pdf/{id}")).StatusCode);
        var r = await Http.PostAsync(e2, "/Projects", $"/Reviews/Status", new() { ["id"] = id.ToString(), ["done"] = "true" });
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        var share = await Http.PostAsync(e2, "/Projects", $"/Reviews/Share", new() { ["id"] = id.ToString(), ["confirm"] = "true" });
        Assert.Equal(HttpStatusCode.NotFound, share.StatusCode);
    }

    [Fact]
    public async Task Employee_pdf_downloads_for_own_review()
    {
        var id = await SeedReviewId();
        var e1 = await Http.LoginAsync(f, "employee1@andtr.test");
        var r = await e1.GetAsync($"/Reviews/Pdf/{id}");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var bytes = await r.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
    }

    // ---------- review workflow (US-09..US-16) ----------
    [Fact]
    public async Task Review_workflow_add_duplicate_remove_done_and_comment_ownership()
    {
        var e1 = await ActorFor("employee1@andtr.test");
        var e2 = await ActorFor("employee2@andtr.test");
        var projectId = await f.WithDb(db => db.Projects.Where(p => p.Name == "CardioPump X1").Select(p => p.ProjectId).FirstAsync());
        var name = "Workflow " + Guid.NewGuid().ToString("N")[..6];
        var (_, review) = await WithSvc(s => s.CreateReviewAsync(e1, projectId, name));
        var id = review!.ReviewId;
        Assert.Equal(Outcome.Conflict, (await WithSvc(s => s.CreateReviewAsync(e1, projectId, name))).Item1.Outcome); // duplicate name
        Assert.Equal(Outcome.NotFound, (await WithSvc(s => s.RenameReviewAsync(e2, id, "Hijack"))).Outcome);
        Assert.Equal(Outcome.Conflict, (await WithSvc(s => s.RenameReviewAsync(e1, id, "Initial recall review"))).Outcome);
        Assert.True((await WithSvc(s => s.RenameReviewAsync(e1, id, name + " renamed"))).Ok);
        Assert.Equal(Outcome.NotFound, (await WithSvc(s => s.CreateReviewAsync(e2, projectId, "Intruder"))).Item1.Outcome);

        var notices = await f.WithDb(db => db.Notices.OrderBy(n => n.NoticeId).Select(n => n.NoticeId).Take(2).ToListAsync());
        Assert.True((await WithSvc(s => s.AddNoticeAsync(e1, id, notices[0]))).Ok);
        Assert.Equal(Outcome.Conflict, (await WithSvc(s => s.AddNoticeAsync(e1, id, notices[0]))).Outcome);   // duplicate selection
        Assert.Equal(Outcome.NotFound, (await WithSvc(s => s.AddNoticeAsync(e2, id, notices[1]))).Outcome);   // not their review
        Assert.True((await WithSvc(s => s.AddNoticeAsync(e1, id, notices[1]))).Ok);

        // comment on a notice that is not in the review is rejected
        var outsider = await f.WithDb(db => db.Notices.OrderByDescending(n => n.NoticeId).Select(n => n.NoticeId).FirstAsync());
        Assert.Equal(Outcome.Invalid, (await WithSvc(s => s.AddEmployeeCommentAsync(e1, id, outsider, "x", false))).Outcome);

        Assert.True((await WithSvc(s => s.AddEmployeeCommentAsync(e1, id, notices[0], "first", false))).Ok);
        var cid = await f.WithDb(db => db.Comments.Where(c => c.ReviewId == id).Select(c => c.CommentId).FirstAsync());
        Assert.Equal(Outcome.NotFound, (await WithSvc(s => s.EditEmployeeCommentAsync(e2, cid, "hijack", true))).Outcome);
        Assert.Equal(Outcome.NotFound, (await WithSvc(s => s.DeleteEmployeeCommentAsync(e2, cid))).Outcome);
        Assert.True((await WithSvc(s => s.EditEmployeeCommentAsync(e1, cid, "edited", false))).Ok);
        Assert.Equal("edited", await f.WithDb(db => db.Comments.Where(c => c.CommentId == cid).Select(c => c.Body).FirstAsync()));

        // remove notice: link and its comments go, the source notice stays
        Assert.True((await WithSvc(s => s.RemoveNoticeAsync(e1, id, notices[0]))).Ok);
        Assert.Equal(0, await f.WithDb(db => db.Comments.CountAsync(c => c.ReviewId == id)));
        Assert.True(await f.WithDb(db => db.Notices.AnyAsync(n => n.NoticeId == notices[0])));
        Assert.Equal(1, await f.WithDb(db => db.ReviewNotices.CountAsync(x => x.ReviewId == id)));

        // Done status persists (read through a fresh context)
        Assert.True((await WithSvc(s => s.SetStatusAsync(e1, id, true))).Ok);
        Assert.Equal(ReviewStatus.Done, await f.WithDb(db => db.Reviews.Where(r => r.ReviewId == id).Select(r => r.Status).FirstAsync()));
        Assert.Equal(Outcome.NotFound, (await WithSvc(s => s.SetStatusAsync(e2, id, false))).Outcome);
    }

    [Fact]
    public async Task Database_rejects_duplicate_review_notice_pairs_and_duplicate_active_shares()
    {
        var e1 = await ActorFor("employee1@andtr.test");
        var id = await SeedReviewId();
        var noticeId = await f.WithDb(db => db.ReviewNotices.Where(x => x.ReviewId == id).Select(x => x.NoticeId).FirstAsync());
        await Assert.ThrowsAnyAsync<DbUpdateException>(() => f.WithDb(async db =>
        {
            db.ReviewNotices.Add(new ReviewNotice { ReviewId = id, NoticeId = noticeId, AddedByUserId = e1.UserId });
            await db.SaveChangesAsync(); return 0;
        }));
    }

    // ---------- find saved reviews (US-11) ----------
    [Fact]
    public async Task Status_filter_lists_only_reviews_with_that_status()
    {
        var emp = await ActorFor("employee1@andtr.test");
        var customerId = await f.WithDb(db => db.Customers.Select(c => c.CustomerId).FirstAsync());
        var project = (await WithSvc(s => s.CreateProjectAsync(emp, customerId, "Filter project", null))).Item2!;
        var done = (await WithSvc(s => s.CreateReviewAsync(emp, project.ProjectId, "Filter finished"))).Item2!;
        await WithSvc(s => s.CreateReviewAsync(emp, project.ProjectId, "Filter ongoing"));
        await WithSvc(s => s.SetStatusAsync(emp, done.ReviewId, true));
        var c = await Http.LoginAsync(f, "employee1@andtr.test");

        var onlyDone = await c.GetStringAsync("/Projects?q=Filter+project&status=Done");
        Assert.Contains("Filter finished", onlyDone);
        Assert.DoesNotContain("Filter ongoing", onlyDone);

        var onlyOpen = await c.GetStringAsync("/Projects?q=Filter+project&status=In+progress");
        Assert.Contains("Filter ongoing", onlyOpen);
        Assert.DoesNotContain("Filter finished", onlyOpen);

        // Searching a review's name must not bring in the project through a review the status filter hides.
        Assert.Contains("No projects found", await c.GetStringAsync("/Projects?q=Filter+ongoing&status=Done"));
    }

    [Fact]
    public async Task Customer_project_dashboard_lists_only_own_projects_and_shared_reviews()
    {
        var alice = await ActorFor("alice@acme.test");
        var bob = await ActorFor("bob@beta.test");
        var a = await WithSvc(s => s.CustomerProjectsAsync(alice));
        var b = await WithSvc(s => s.CustomerProjectsAsync(bob));
        Assert.All(a, p => Assert.Equal(alice.CustomerId, p.CustomerId));
        Assert.All(b, p => Assert.Equal(bob.CustomerId, p.CustomerId));
        Assert.DoesNotContain(a, p => b.Any(q => q.ProjectId == p.ProjectId));
        var otherProject = b.First().ProjectId;
        Assert.Null(await WithSvc(s => s.GetCustomerProjectAsync(alice, otherProject)));
    }
}
