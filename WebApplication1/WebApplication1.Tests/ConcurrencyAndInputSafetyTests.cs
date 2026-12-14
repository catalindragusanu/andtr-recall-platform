using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Tests;

/// <summary>Concurrency and input safety: duplicate and racing changes, malformed values, HTML encoding of comments and approval labels.</summary>
public class ConcurrencyAndInputSafetyTests(AppFactory f) : IClassFixture<AppFactory>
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

    [Fact]
    public async Task Concurrent_duplicate_project_review_and_rename_never_throw_and_leave_one_row()
    {
        var emp = await Act("employee1@andtr.test");
        var cid = await f.WithDb(db => db.Customers.Select(c => c.CustomerId).FirstAsync());
        var pname = "Dup" + Guid.NewGuid().ToString("N")[..6];
        var projects = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Svc(s => s.CreateProjectAsync(emp, cid, pname, null))));
        Assert.Equal(1, projects.Count(x => x.Item1.Ok));
        Assert.All(projects.Where(x => !x.Item1.Ok), x => Assert.Equal(Outcome.Conflict, x.Item1.Outcome));

        var pid = projects.First(x => x.Item1.Ok).Item2!.ProjectId;
        var rname = "Rev" + Guid.NewGuid().ToString("N")[..6];
        var reviews = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Svc(s => s.CreateReviewAsync(emp, pid, rname))));
        Assert.Equal(1, reviews.Count(x => x.Item1.Ok));

        var (_, other) = await Svc(s => s.CreateReviewAsync(emp, pid, "Other" + Guid.NewGuid().ToString("N")[..5]));
        var rid = other!.ReviewId;
        var renames = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Svc(s => s.RenameReviewAsync(emp, rid, rname))));
        Assert.All(renames, r => Assert.NotEqual(Outcome.Ok, r.Outcome));   // name already taken, no exception
    }

    [Fact]
    public async Task Status_toggle_storm_keeps_status_and_completion_time_consistent()
    {
        var emp = await Act("employee1@andtr.test");
        var pid = await f.WithDb(db => db.Projects.Select(p => p.ProjectId).FirstAsync());
        var (_, r) = await Svc(s => s.CreateReviewAsync(emp, pid, "Toggle" + Guid.NewGuid().ToString("N")[..5]));
        await Task.WhenAll(Enumerable.Range(0, 40).Select(i => Svc(s => s.SetStatusAsync(emp, r!.ReviewId, i % 3 != 0))));
        var row = await f.WithDb(db => db.Reviews.AsNoTracking().FirstAsync(x => x.ReviewId == r!.ReviewId));
        Assert.Equal(row.Status == ReviewStatus.Done, row.CompletedAt != null);
    }

    [Fact]
    public async Task Adding_notices_while_marking_Done_throws_nothing_and_Done_then_blocks_adds()
    {
        var emp = await Act("employee1@andtr.test");
        var pid = await f.WithDb(db => db.Projects.Select(p => p.ProjectId).FirstAsync());
        var nids = await f.WithDb(db => db.Notices.OrderBy(n => n.NoticeId).Select(n => n.NoticeId).Skip(10).Take(12).ToListAsync());
        for (var round = 0; round < 3; round++)
        {
            var (_, r) = await Svc(s => s.CreateReviewAsync(emp, pid, "DoneRace" + Guid.NewGuid().ToString("N")[..5]));
            var tasks = nids.Select(n => (Task)Svc(s => s.AddNoticeAsync(emp, r!.ReviewId, n))).ToList();
            tasks.Add(Svc(s => s.SetStatusAsync(emp, r!.ReviewId, true)));
            await Task.WhenAll(tasks);                                              // nothing may throw
            var before = await f.WithDb(db => db.ReviewNotices.CountAsync(x => x.ReviewId == r!.ReviewId));
            var late = await Svc(s => s.AddNoticeAsync(emp, r!.ReviewId, nids.Last() + 1));   // any notice id: review is Done now
            Assert.NotEqual(Outcome.Ok, late.Outcome);
            Assert.Equal(before, await f.WithDb(db => db.ReviewNotices.CountAsync(x => x.ReviewId == r!.ReviewId)));
        }
    }

    [Fact]
    public async Task Malformed_values_change_nothing()
    {
        var c = await Http.LoginAsync(f, "employee1@andtr.test");
        var id = await f.WithDb(db => db.Reviews.Select(r => r.ReviewId).FirstAsync());
        await Http.PostAsync(c, "/Projects", "/Reviews/Status", new() { ["id"] = id.ToString(), ["done"] = "true" });
        Assert.Equal(ReviewStatus.Done, await f.WithDb(db => db.Reviews.Where(r => r.ReviewId == id).Select(r => r.Status).FirstAsync()));
        var bad = await Http.PostAsync(c, "/Projects", "/Reviews/Status", new() { ["id"] = id.ToString(), ["done"] = "garbage" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal(ReviewStatus.Done, await f.WithDb(db => db.Reviews.Where(r => r.ReviewId == id).Select(r => r.Status).FirstAsync()));   // still Done
        await Http.PostAsync(c, "/Projects", "/Reviews/Status", new() { ["id"] = id.ToString(), ["done"] = "false" });

        var before = await f.WithDb(db => db.Comments.CountAsync());
        var badComment = await Http.PostAsync(c, "/Projects", "/Reviews/AddComment", new() { ["id"] = id.ToString(), ["noticeId"] = "garbage", ["body"] = "should not exist" });
        Assert.Equal(HttpStatusCode.BadRequest, badComment.StatusCode);
        Assert.Equal(before, await f.WithDb(db => db.Comments.CountAsync()));
    }

    [Fact]
    public async Task Customer_page_also_encodes_script_in_employee_and_customer_comments()
    {
        var emp = await Act("employee1@andtr.test");
        var pid = await f.WithDb(db => db.Projects.Where(p => p.Name == "CardioPump X1").Select(p => p.ProjectId).FirstAsync());
        var (_, r) = await Svc(s => s.CreateReviewAsync(emp, pid, "Enc" + Guid.NewGuid().ToString("N")[..5]));
        var alice = await Act("alice@acme.test");
        await Svc(s => s.AddEmployeeCommentAsync(emp, r!.ReviewId, null, "<img src=x onerror=alert(1)>", true));
        await Svc(s => s.ShareAsync(emp, r!.ReviewId));
        await Svc(s => s.AddCustomerCommentAsync(alice, r!.ReviewId, null, "<script>alert(2)</script>"));
        var c = await Http.LoginAsync(f, "alice@acme.test");
        var html = await c.GetStringAsync($"/Customer/Review/{r!.ReviewId}");
        Assert.DoesNotContain("<img src=x", html);
        Assert.DoesNotContain("<script>alert(2)", html);
        Assert.Contains("&lt;img", html);
        Assert.Contains("&lt;script&gt;", html);
    }

    [Fact]
    public async Task Approve_and_reject_buttons_name_the_applicant()
    {
        var c = await Http.LoginAsync(f, "employee1@andtr.test");
        var reg = f.NewClient();
        var email = $"aria{Guid.NewGuid():N}@x.test";
        await reg.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        { ["DisplayName"] = "Aria Applicant", ["Email"] = email, ["Password"] = AppFactory.Password, ["ConfirmPassword"] = AppFactory.Password,
          ["__RequestVerificationToken"] = await Http.Token(reg, "/Account/Register") }));
        var html = await c.GetStringAsync("/Staff/Approvals");
        Assert.Contains("aria-label=\"Approve Aria Applicant\"", html);
        Assert.Contains("aria-label=\"Reject Aria Applicant\"", html);
    }
}
