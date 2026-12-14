using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using WebApplication1.Data;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Tests;

/// <summary>Review rules and error handling: friendly status pages, Done lock on removal, reversed date range,
/// safe source links, no orphan organisations and registration routing.</summary>
public class ReviewRulesAndErrorPageTests(AppFactory f) : IClassFixture<AppFactory>
{
    private async Task<Actor> Act(string email) => await f.WithDb(async db =>
    {
        var u = await db.Users.FirstAsync(x => x.Email == email);
        var emp = await db.UserRoles.AnyAsync(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.Employee));
        return new Actor(u.Id, emp, u.CustomerId);
    });

    private async Task<T> Svc<T>(Func<WorkspaceService, Task<T>> fn)
    {
        using var s = f.Services.CreateScope();
        return await fn(s.ServiceProvider.GetRequiredService<WorkspaceService>());
    }

    [Fact]
    public async Task Not_found_pages_keep_the_404_status_and_explain_it()
    {
        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        var r = await emp.GetAsync("/Reviews/Details/987654");
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        Assert.Contains("Page not found", await r.Content.ReadAsStringAsync());

        var alice = await Http.LoginAsync(f, "alice@acme.test");
        var hidden = await alice.GetAsync("/Customer/Review/987654");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.Contains("not available to your account", await hidden.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Notices_cannot_be_removed_from_a_Done_review_until_it_is_reopened()
    {
        var emp = await Act("employee1@andtr.test");
        var pid = await f.WithDb(db => db.Projects.Where(p => p.Name == "CardioPump X1").Select(p => p.ProjectId).FirstAsync());
        var (_, review) = await Svc(s => s.CreateReviewAsync(emp, pid, "DoneLock " + Guid.NewGuid().ToString("N")[..6]));
        var id = review!.ReviewId;
        var nid = await f.WithDb(db => db.Notices.OrderBy(n => n.NoticeId).Select(n => n.NoticeId).Skip(40).FirstAsync());
        Assert.True((await Svc(s => s.AddNoticeAsync(emp, id, nid))).Ok);
        Assert.True((await Svc(s => s.SetStatusAsync(emp, id, true))).Ok);

        Assert.Equal(Outcome.Conflict, (await Svc(s => s.RemoveNoticeAsync(emp, id, nid))).Outcome);
        Assert.Equal(1, await f.WithDb(db => db.ReviewNotices.CountAsync(x => x.ReviewId == id)));

        Assert.True((await Svc(s => s.SetStatusAsync(emp, id, false))).Ok);
        Assert.True((await Svc(s => s.RemoveNoticeAsync(emp, id, nid))).Ok);
        Assert.Equal(0, await f.WithDb(db => db.ReviewNotices.CountAsync(x => x.ReviewId == id)));
    }

    [Fact]
    public async Task A_reversed_date_range_is_swapped_instead_of_returning_nothing()
    {
        using var scope = f.Services.CreateScope();
        var search = scope.ServiceProvider.GetRequiredService<NoticeSearchService>();
        var normal = await search.SearchAsync(new NoticeSearchQuery { From = new DateTime(2015, 1, 1), To = new DateTime(2018, 12, 31) });
        var reversed = await search.SearchAsync(new NoticeSearchQuery { From = new DateTime(2018, 12, 31), To = new DateTime(2015, 1, 1) });
        Assert.True(normal.Total > 0);
        Assert.Equal(normal.Total, reversed.Total);
        Assert.True(reversed.DatesSwapped);
        Assert.False(normal.DatesSwapped);

        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        var html = await emp.GetStringAsync("/Notices?from=2018-12-31&to=2015-01-01");
        Assert.Contains("were swapped", html);
    }

    [Theory]
    [InlineData("https://www.accessdata.fda.gov/scripts/cdrh/cfdocs/cfres/res.cfm?id=1", true)]
    [InlineData("http://example.org/x", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("JaVaScRiPt:alert(1)", false)]
    [InlineData("data:text/html,<script>alert(1)</script>", false)]
    [InlineData("/relative/path", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_absolute_http_links_from_imported_data_are_clickable(string? url, bool expected) =>
        Assert.Equal(expected, SafeLinks.IsHttpUrl(url));

    [Fact]
    public async Task Failed_customer_account_creation_does_not_leave_an_empty_organisation()
    {
        var c = await Http.LoginAsync(f, "employee1@andtr.test");
        var org = "Orphan Check " + Guid.NewGuid().ToString("N")[..6];
        // alice@acme.test already exists, so Identity rejects the account after the organisation was created
        var r = await Http.PostAsync(c, "/Staff/CreateCustomer", "/Staff/CreateCustomer", new()
        { ["CustomerName"] = org, ["DisplayName"] = "Dup", ["Email"] = "alice@acme.test", ["Password"] = AppFactory.Password });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);   // form shown again with the error
        Assert.False(await f.WithDb(db => db.Customers.AnyAsync(x => x.Name == org)));
    }

    [Fact]
    public async Task Status_page_and_access_denied_render_for_anonymous_users()
    {
        var anon = f.NewClient();
        var r = await anon.GetAsync("/Home/Status?code=404");
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync("/Account/AccessDenied")).StatusCode);
    }

    [Fact]
    public async Task Logged_in_users_are_sent_away_from_the_registration_page()
    {
        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        var r = await emp.GetAsync("/Account/Register");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
    }
}
