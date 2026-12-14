using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;

namespace WebApplication1.Tests;

/// <summary>The live project-overview pop-up: data endpoint, access rules, ETag polling, dashboard markup and the 3D login scene.</summary>
public class ProjectInsightsTests(AppFactory f) : IClassFixture<AppFactory>
{
    private Task<(int ProjectId, int ReviewId)> SeedIds() => f.WithDb(db => db.Reviews.Where(r => r.Name == "Initial recall review")
        .Select(r => new ValueTuple<int, int>(r.ProjectId, r.ReviewId)).FirstAsync());

    private static async Task<JsonElement> Json(HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    private static string Url(int projectId) => $"/ProjectOverview/Index/{projectId}";

    [Fact]
    public async Task Owner_gets_figures_that_match_the_database()
    {
        var (projectId, _) = await SeedIds();
        var expected = await f.WithDb(async db =>
        {
            var reviews = await db.Reviews.Where(r => r.ProjectId == projectId).Include(r => r.ReviewNotices).ThenInclude(rn => rn.Notice).Include(r => r.Comments).ToListAsync();
            var notices = reviews.SelectMany(r => r.ReviewNotices).Select(rn => rn.Notice!).DistinctBy(n => n.NoticeId).ToList();
            return (Reviews: reviews.Count, Notices: notices.Count, ClassI: notices.Count(n => n.RecallClass == "1"), Comments: reviews.Sum(r => r.Comments.Count),
                Dated: notices.Count(n => n.CenterClassificationDate != null));
        });
        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        var j = await Json(await emp.GetAsync(Url(projectId)));
        Assert.Equal(expected.Reviews, j.GetProperty("inProgress").GetInt32() + j.GetProperty("done").GetInt32());
        Assert.Equal(expected.Reviews, j.GetProperty("reviews").GetArrayLength());
        Assert.Equal(expected.Notices, j.GetProperty("notices").GetInt32());
        Assert.Equal(expected.Comments, j.GetProperty("comments").GetInt32());
        var classes = j.GetProperty("classes").EnumerateArray().ToList();
        Assert.Equal(expected.ClassI, classes.Single(c => c.GetProperty("label").GetString() == "Class I").GetProperty("count").GetInt32());
        Assert.Equal(expected.Notices, classes.Sum(c => c.GetProperty("count").GetInt32()));
        Assert.Equal(expected.Dated, j.GetProperty("years").EnumerateArray().Sum(y => y.GetProperty("count").GetInt32()));
        var risk = j.GetProperty("risk");
        Assert.Contains(risk.GetProperty("level").GetString(), new[] { "High", "Elevated", "Low", "None" });
        Assert.InRange(risk.GetProperty("percent").GetInt32(), 0, 100);
        Assert.True(j.GetProperty("firms").GetArrayLength() <= 5);
        Assert.True(j.GetProperty("activity").GetArrayLength() <= 8);
    }

    [Fact]
    public async Task Other_employees_other_customers_and_visitors_cannot_read_a_projects_overview()
    {
        var (projectId, _) = await SeedIds();
        var emp2 = await Http.LoginAsync(f, "employee2@andtr.test");
        Assert.Equal(HttpStatusCode.NotFound, (await emp2.GetAsync(Url(projectId))).StatusCode);
        var otherCustomer = await Http.LoginAsync(f, "bob@beta.test");
        Assert.Equal(HttpStatusCode.NotFound, (await otherCustomer.GetAsync(Url(projectId))).StatusCode);
        var anon = await f.NewClient().GetAsync(Url(projectId));
        Assert.Equal(HttpStatusCode.Redirect, anon.StatusCode);
        Assert.Contains("/Account/Login", anon.Headers.Location!.ToString());
        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        Assert.Equal(HttpStatusCode.NotFound, (await emp.GetAsync(Url(999999))).StatusCode);
    }

    [Fact]
    public async Task Unchanged_data_answers_304_and_a_change_produces_a_new_version()
    {
        var (projectId, reviewId) = await SeedIds();
        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        var first = await emp.GetAsync(Url(projectId));
        var etag = first.Headers.ETag!;
        Assert.NotNull(etag);
        var before = (await Json(first)).GetProperty("comments").GetInt32();

        var again = new HttpRequestMessage(HttpMethod.Get, Url(projectId));
        again.Headers.IfNoneMatch.Add(etag);
        Assert.Equal(HttpStatusCode.NotModified, (await emp.SendAsync(again)).StatusCode);

        // A new comment changes the data, so the old ETag no longer matches.
        var post = await Http.PostAsync(emp, $"/Reviews/Details/{reviewId}", "/Reviews/AddComment",
            new() { ["id"] = reviewId.ToString(), ["body"] = "Overview polling check" });
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        var after = new HttpRequestMessage(HttpMethod.Get, Url(projectId));
        after.Headers.IfNoneMatch.Add(etag);
        var changed = await emp.SendAsync(after);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.NotEqual(etag.Tag, changed.Headers.ETag!.Tag);
        var j = await Json(changed);
        Assert.Equal(before + 1, j.GetProperty("comments").GetInt32());
        Assert.Contains(j.GetProperty("activity").EnumerateArray(), e => e.GetProperty("label").GetString()!.Contains("omment"));
    }

    [Fact]
    public async Task Overview_never_contains_comment_text_internal_notes_or_internal_comments_for_customers()
    {
        var (projectId, reviewId) = await SeedIds();
        await f.WithDb(async db =>
        {
            var r = await db.Reviews.FirstAsync(x => x.ReviewId == reviewId);
            r.InternalNotes = "SECRET-INSIGHT-NOTE";
            db.Comments.Add(new Comment { ReviewId = reviewId, AuthorId = r.OwnerId, Body = "SECRET-INSIGHT-COMMENT", IsInternal = true });
            return await db.SaveChangesAsync();
        });
        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        var body = await (await emp.GetAsync(Url(projectId))).Content.ReadAsStringAsync();
        Assert.DoesNotContain("SECRET-INSIGHT", body);

        // The project's own customer only sees shared reviews, and never internal comments.
        var cust = await Http.LoginAsync(f, "alice@acme.test");
        var res = await cust.GetAsync(Url(projectId));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var text = await res.Content.ReadAsStringAsync();
        Assert.DoesNotContain("SECRET-INSIGHT", text);
        Assert.DoesNotContain("Internal comment", text);
        Assert.DoesNotContain("/Reviews/Details/", text);
    }

    [Fact]
    public async Task Dashboard_offers_an_insights_button_per_project_and_the_popup_shell()
    {
        var (projectId, _) = await SeedIds();
        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        var html = await emp.GetStringAsync("/Projects");
        Assert.Contains($"data-project-overview=\"/ProjectOverview/Index/{projectId}\"", html);
        Assert.Contains("id=\"project-overview\"", html);
        Assert.Contains("/js/project-overview.js", html);
        Assert.DoesNotMatch(@"\sstyle\s*=", html);
        Assert.DoesNotMatch(@"\son[a-z]+\s*=", html);
        Assert.Equal(HttpStatusCode.OK, (await emp.GetAsync("/js/project-overview.js")).StatusCode);
    }

    [Fact]
    public async Task Login_page_has_the_3d_background_and_keeps_the_login_form()
    {
        var html = await f.NewClient().GetStringAsync("/Account/Login");
        Assert.Contains("class=\"login-scene\"", html);
        Assert.Contains("aria-hidden=\"true\"", html);
        Assert.Contains("/js/login-scene.js", html);
        Assert.DoesNotMatch(@"\sstyle\s*=", html);
        Assert.Equal(HttpStatusCode.OK, (await f.NewClient().GetAsync("/js/login-scene.js")).StatusCode);
    }
}
