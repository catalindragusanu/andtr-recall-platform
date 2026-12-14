using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Tests;

/// <summary>Smoke test: every page renders (200) for the right role, so no Razor view is left unexecuted.</summary>
public class PageRenderTests(AppFactory f) : IClassFixture<AppFactory>
{
    [Fact]
    public async Task Public_employee_and_customer_pages_all_render()
    {
        var anon = f.NewClient();
        foreach (var u in new[] { "/", "/Account/Login", "/Account/Register", "/Home/Privacy" })
            Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync(u)).StatusCode);

        var (reviewId, projectId, noticeId) = await f.WithDb(async db =>
        {
            var r = await db.Reviews.Include(x => x.ReviewNotices).FirstAsync(x => x.Name == "Initial recall review");
            return (r.ReviewId, r.ProjectId, r.ReviewNotices.First().NoticeId);
        });

        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        foreach (var u in new[] { "/Notices", $"/Notices/Details/{noticeId}", "/Projects", $"/Projects/Details/{projectId}",
                                  $"/Reviews/Details/{reviewId}", $"/Reviews/Share/{reviewId}",
                                  $"/Reviews/ConfirmRemove?reviewId={reviewId}&noticeId={noticeId}", "/Staff/Approvals", "/Staff/CreateCustomer" })
            Assert.Equal(HttpStatusCode.OK, (await emp.GetAsync(u)).StatusCode);

        using (var s = f.Services.CreateScope())
        {
            var ws = s.ServiceProvider.GetRequiredService<WorkspaceService>();
            var actor = await f.WithDb(async db => { var u = await db.Users.FirstAsync(x => x.Email == "employee1@andtr.test"); return new Actor(u.Id, true, null); });
            await ws.ShareAsync(actor, reviewId);
        }

        var alice = await Http.LoginAsync(f, "alice@acme.test");
        foreach (var u in new[] { "/Customer", $"/Customer/Project/{projectId}", $"/Customer/Review/{reviewId}" })
            Assert.Equal(HttpStatusCode.OK, (await alice.GetAsync(u)).StatusCode);
    }
}
