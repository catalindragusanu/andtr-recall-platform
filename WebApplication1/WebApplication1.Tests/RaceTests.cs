using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WebApplication1.Data;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Tests;

public class RaceTests(AppFactory f) : IClassFixture<AppFactory>
{
    private async Task<T> Svc<T>(Func<WorkspaceService, Task<T>> fn)
    {
        using var s = f.Services.CreateScope();
        return await fn(s.ServiceProvider.GetRequiredService<WorkspaceService>());
    }

    private async Task<Actor> Act(string email) => await f.WithDb(async db =>
    {
        var u = await db.Users.FirstAsync(x => x.Email == email);
        var emp = await db.UserRoles.AnyAsync(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.Employee));
        return new Actor(u.Id, emp, u.CustomerId);
    });

    private async Task<int> NewSharedReview(Actor emp, string name, int noticeCount = 1)
    {
        var pid = await f.WithDb(db => db.Projects.Where(p => p.Name == "CardioPump X1").Select(p => p.ProjectId).FirstAsync());
        var (_, r) = await Svc(s => s.CreateReviewAsync(emp, pid, name + Guid.NewGuid().ToString("N")[..5]));
        var ids = await f.WithDb(db => db.Notices.OrderBy(n => n.NoticeId).Select(n => n.NoticeId).Take(noticeCount).ToListAsync());
        foreach (var n in ids) await Svc(s => s.AddNoticeAsync(emp, r!.ReviewId, n));
        await Svc(s => s.ShareAsync(emp, r!.ReviewId));
        return r!.ReviewId;
    }

    [Fact]
    public async Task Customer_comments_racing_a_revoke_never_commit_after_the_revoke_finished()
    {
        var emp = await Act("employee1@andtr.test");
        var alice = await Act("alice@acme.test");
        for (var round = 0; round < 5; round++)
        {
            var id = await NewSharedReview(emp, "RaceRevoke");
            var comments = Enumerable.Range(0, 8).Select(i => Svc(s => s.AddCustomerCommentAsync(alice, id, null, "c" + i))).ToList();
            var revoke = Svc(s => s.RevokeAsync(emp, id));
            await Task.WhenAll(comments.Cast<Task>().Append(revoke));
            var revokedAt = await f.WithDb(db => db.ReviewShares.Where(s => s.ReviewId == id).Select(s => s.RevokedAt).FirstAsync());
            Assert.NotNull(revokedAt);
            // anything committed must predate the revoke; a late attempt must now fail
            var late = await Svc(s => s.AddCustomerCommentAsync(alice, id, null, "late"));
            Assert.Equal(Outcome.NotFound, late.Outcome);
            var after = await f.WithDb(db => db.Comments.CountAsync(c => c.ReviewId == id && c.CreatedAt > revokedAt!.Value.AddMilliseconds(50)));
            Assert.Equal(0, after);
        }
    }

    [Fact]
    public async Task Comments_racing_a_notice_removal_leave_no_orphans()
    {
        var emp = await Act("employee1@andtr.test");
        var alice = await Act("alice@acme.test");
        for (var round = 0; round < 5; round++)
        {
            var id = await NewSharedReview(emp, "RaceRemove");
            var nid = await f.WithDb(db => db.ReviewNotices.Where(x => x.ReviewId == id).Select(x => x.NoticeId).FirstAsync());
            var tasks = Enumerable.Range(0, 6).Select(i => (Task)Svc(s => i % 2 == 0
                ? s.AddCustomerCommentAsync(alice, id, nid, "c" + i) : s.AddEmployeeCommentAsync(emp, id, nid, "e" + i, true))).ToList();
            tasks.Add(Svc(s => s.RemoveNoticeAsync(emp, id, nid)));
            await Task.WhenAll(tasks);
            var orphans = await f.WithDb(db => db.Comments.CountAsync(c => c.ReviewId == id && c.NoticeId == nid));
            Assert.Equal(0, orphans);
        }
    }

    [Fact]
    public async Task Two_importers_starting_together_do_not_crash_or_duplicate()
    {
        var file = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "WebApplication1", "Data", "SeedData", "fda-notices.json");
        var dbName = "AndtrImp_" + Guid.NewGuid().ToString("N");
        var cs = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Trusted_Connection=True;TrustServerCertificate=True";
        var opts = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(cs).Options;
        try
        {
            await using (var m = new ApplicationDbContext(opts)) await m.Database.MigrateAsync();
            async Task Run()
            {
                await using var db = new ApplicationDbContext(opts);
                try { await new CatalogImporter(db).ImportFileAsync(file, "t"); }
                catch (DbUpdateException)
                {
                    db.ChangeTracker.Clear();   // same recovery as DbSeeder
                    await new CatalogImporter(db).ImportFileAsync(file, "t");
                }
            }
            await Task.WhenAll(Run(), Run());
            await using var check = new ApplicationDbContext(opts);
            Assert.Equal(616, await check.Notices.CountAsync());
        }
        finally { await using var d = new ApplicationDbContext(opts); await d.Database.EnsureDeletedAsync(); }
    }

    [Fact]
    public async Task Project_pages_hide_reviews_the_policy_hides()
    {
        // default policy (flag off): employee2 owns a review inside employee1's project -> employee1 must not see it listed
        var e1 = await Http.LoginAsync(f, "employee1@andtr.test");
        var e2 = await Act("employee2@andtr.test");
        var pid = await f.WithDb(db => db.Projects.Where(p => p.Name == "CardioPump X1").Select(p => p.ProjectId).FirstAsync());
        await f.WithDb(async db => { db.Reviews.Add(new Review { ProjectId = pid, Name = "Hidden-from-owner", OwnerId = e2.UserId }); await db.SaveChangesAsync(); return 0; });
        Assert.DoesNotContain("Hidden-from-owner", await e1.GetStringAsync($"/Projects/Details/{pid}"));
        Assert.DoesNotContain("Hidden-from-owner", await e1.GetStringAsync("/Projects"));
    }
}
