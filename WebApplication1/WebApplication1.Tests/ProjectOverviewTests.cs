using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Tests;

public class ProjectOverviewTests(AppFactory factory) : IClassFixture<AppFactory>
{
    [Fact]
    public async Task Overview_scopes_reviews_and_notices_to_current_project_access()
    {
        var seed = await factory.WithDb(async db =>
        {
            var owner = await db.Users.FirstAsync(u => u.Email == "employee1@andtr.test");
            var project = await db.Projects.FirstAsync(p => p.Name == "CardioPump X1");
            var noticeId = await db.Notices.Select(n => n.NoticeId).FirstAsync();
            return (Actor: new Actor(owner.Id, true, null), project.ProjectId, NoticeId: noticeId);
        });

        using var scope = factory.Services.CreateScope();
        var workspace = scope.ServiceProvider.GetRequiredService<WorkspaceService>();
        var (_, first) = await workspace.CreateReviewAsync(seed.Actor, seed.ProjectId, "Overview shared A");
        var (_, second) = await workspace.CreateReviewAsync(seed.Actor, seed.ProjectId, "Overview shared B");
        var (_, privateReview) = await workspace.CreateReviewAsync(seed.Actor, seed.ProjectId, "Overview private");
        Assert.True((await workspace.AddNoticeAsync(seed.Actor, first!.ReviewId, seed.NoticeId)).Ok);
        Assert.True((await workspace.AddNoticeAsync(seed.Actor, second!.ReviewId, seed.NoticeId)).Ok);
        Assert.True((await workspace.ShareAsync(seed.Actor, first.ReviewId)).Ok);
        Assert.True((await workspace.ShareAsync(seed.Actor, second.ReviewId)).Ok);

        var url = $"/ProjectOverview/Index/{seed.ProjectId}";
        using var ownerClient = await Http.LoginAsync(factory, "employee1@andtr.test");
        using var customer = await Http.LoginAsync(factory, "alice@acme.test");
        using var other = await Http.LoginAsync(factory, "bob@beta.test");
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(url)).StatusCode);
        Assert.Contains(privateReview!.Name, await ownerClient.GetStringAsync(url));

        using var response = await customer.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var data = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var reviews = data.RootElement.GetProperty("reviews").EnumerateArray().Select(r => r.GetProperty("name").GetString()).ToList();
        Assert.Contains(first.Name, reviews);
        Assert.Contains(second.Name, reviews);
        Assert.DoesNotContain(privateReview.Name, reviews);
        var expected = await factory.WithDb(db => db.ReviewNotices.Where(n => reviews.Contains(n.Review!.Name)).Select(n => n.NoticeId).Distinct().CountAsync());
        Assert.Equal(expected, data.RootElement.GetProperty("classes").EnumerateArray().Sum(c => c.GetProperty("count").GetInt32()));

        Assert.True((await workspace.RevokeAsync(seed.Actor, first.ReviewId)).Ok);
        var refreshed = await customer.GetStringAsync(url);
        Assert.DoesNotContain(first.Name, refreshed);
        Assert.Contains(second.Name, refreshed);
    }
}
