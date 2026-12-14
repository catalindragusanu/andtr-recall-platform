using System.Net;
using Microsoft.EntityFrameworkCore;

namespace WebApplication1.Tests;

public class PolicyFlagTests : IDisposable
{
    private readonly AppFactory f = new() { Extra = { ["Policy:EmployeesSeeAllWork"] = "true" } };
    public void Dispose() => f.Dispose();

    [Fact]
    public async Task With_flag_on_other_employees_can_open_reviews_but_customers_still_cannot_without_a_share()
    {
        var id = await f.WithDb(db => db.Reviews.Select(r => r.ReviewId).FirstAsync());
        var e2 = await Http.LoginAsync(f, "employee2@andtr.test");
        Assert.Equal(HttpStatusCode.OK, (await e2.GetAsync($"/Reviews/Details/{id}")).StatusCode);
        var bob = await Http.LoginAsync(f, "bob@beta.test");
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/Customer/Review/{id}")).StatusCode);
    }

    [Fact]
    public async Task Employee_can_still_only_edit_own_comments_with_flag_on()
    {
        var e1 = await Http.LoginAsync(f, "employee1@andtr.test");
        var id = await f.WithDb(db => db.Reviews.Select(r => r.ReviewId).FirstAsync());
        await Http.PostAsync(e1, "/Projects", "/Reviews/AddComment", new() { ["id"] = id.ToString(), ["body"] = "mine" });
        var cid = await f.WithDb(db => db.Comments.Where(c => c.Body == "mine").Select(c => c.CommentId).FirstAsync());
        var e2 = await Http.LoginAsync(f, "employee2@andtr.test");
        var r = await Http.PostAsync(e2, "/Projects", "/Reviews/DeleteComment", new() { ["id"] = id.ToString(), ["commentId"] = cid.ToString() });
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        Assert.True(await f.WithDb(db => db.Comments.AnyAsync(c => c.CommentId == cid)));
    }
}

public class ConcurrencyTests(AppFactory f) : IClassFixture<AppFactory>
{
    [Fact]
    public async Task Concurrent_double_share_creates_exactly_one_active_grant()
    {
        var e1 = await Http.LoginAsync(f, "employee1@andtr.test");
        var pid = await f.WithDb(db => db.Projects.Where(p => p.Name == "OrthoScrew S2").Select(p => p.ProjectId).FirstAsync());
        await Http.PostAsync(e1, "/Projects", "/Reviews/Create", new() { ["projectId"] = pid.ToString(), ["name"] = "Race review" });
        var rid = await f.WithDb(db => db.Reviews.Where(r => r.Name == "Race review").Select(r => r.ReviewId).FirstAsync());
        var tokens = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Http.Token(e1, "/Projects")));
        var results = await Task.WhenAll(tokens.Select(t => e1.PostAsync("/Reviews/Share",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["id"] = rid.ToString(), ["confirm"] = "true", ["__RequestVerificationToken"] = t }))));
        Assert.All(results, r => Assert.True((int)r.StatusCode < 500));
        Assert.Equal(1, await f.WithDb(db => db.ReviewShares.CountAsync(s => s.ReviewId == rid && s.RevokedAt == null)));
    }
}
