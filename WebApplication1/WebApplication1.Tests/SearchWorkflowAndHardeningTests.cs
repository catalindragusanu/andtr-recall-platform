using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Tests;

/// <summary>
/// One-click "add to review" from search results (WF-02), search-term highlighting, the pending-approvals
/// badge, and the Content-Security-Policy (no inline handlers).
/// </summary>
public class SearchWorkflowAndHardeningTests(AppFactory f) : IClassFixture<AppFactory>
{
    private Task<int> SeedReviewId() => f.WithDb(db => db.Reviews.Where(r => r.Name == "Initial recall review").Select(r => r.ReviewId).FirstAsync());

    // ---------- highlighting (pure) ----------

    [Fact]
    public void Highlight_marks_terms_case_insensitively_and_encodes_everything_else()
    {
        var html = Highlighter.Highlight("<b>Infusion</b> PUMP & pump set", ["pump"]).ToString()!;
        Assert.Equal("&lt;b&gt;Infusion&lt;/b&gt; <mark>PUMP</mark> &amp; <mark>pump</mark> set", html);
    }

    [Fact]
    public void Highlight_merges_overlapping_terms_and_ignores_one_letter_terms()
    {
        Assert.Equal("<mark>catheter</mark>s", Highlighter.Highlight("catheters", ["cath", "catheter", "s"]).ToString());
    }

    [Fact]
    public void Snippet_centres_on_the_first_match_and_marks_cuts()
    {
        var text = string.Join(' ', Enumerable.Repeat("filler", 60)) + " the valve leaked " + string.Join(' ', Enumerable.Repeat("tail", 60));
        var html = Highlighter.Snippet(text, ["valve"], 80).ToString()!;
        Assert.StartsWith("…", html);
        Assert.EndsWith("…", html);
        Assert.Contains("<mark>valve</mark>", html);
    }

    [Fact]
    public async Task Search_results_highlight_the_keywords()
    {
        var word = await f.WithDb(async db => (await db.Notices.Where(n => n.TradeName != null).Select(n => n.TradeName!).ToListAsync())
            .SelectMany(t => Regex.Matches(t, "[A-Za-z]{5,}").Select(m => m.Value)).First());
        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        var html = await emp.GetStringAsync("/Notices?q=" + Uri.EscapeDataString(word));
        var marked = Regex.Matches(html, "<mark>(.*?)</mark>").Select(m => m.Groups[1].Value).ToList();
        Assert.NotEmpty(marked);
        Assert.Contains(marked, m => string.Equals(m, word, StringComparison.OrdinalIgnoreCase));
    }

    // ---------- active review / one-click add ----------

    [Fact]
    public async Task Active_review_shows_add_buttons_and_added_notices_become_in_review()
    {
        var reviewId = await SeedReviewId();
        var notice = await f.WithDb(db => db.Notices.Where(n => !db.ReviewNotices.Any(rn => rn.ReviewId == reviewId && rn.NoticeId == n.NoticeId))
            .OrderBy(n => n.NoticeId).Select(n => new { n.NoticeId, n.RecallNumber }).FirstAsync());
        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        var url = $"/Notices?q={Uri.EscapeDataString(notice.RecallNumber)}&reviewId={reviewId}";

        var before = await emp.GetStringAsync(url);
        Assert.Contains("Adding results to", before);
        Assert.Contains($"name=\"noticeId\" value=\"{notice.NoticeId}\"", before);

        var r = await Http.PostAsync(emp, url, "/Reviews/AddNotice", new()
        {
            ["reviewId"] = reviewId.ToString(), ["noticeId"] = notice.NoticeId.ToString(), ["returnUrl"] = url + "#n-" + notice.NoticeId,
        });
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal(url + "#n-" + notice.NoticeId, r.Headers.Location!.OriginalString);
        Assert.True(await f.WithDb(db => db.ReviewNotices.AnyAsync(rn => rn.ReviewId == reviewId && rn.NoticeId == notice.NoticeId)));

        var after = await emp.GetStringAsync(url);
        Assert.Contains("✓ In review", after);
        Assert.DoesNotContain($"name=\"noticeId\" value=\"{notice.NoticeId}\"", after);
    }

    [Fact]
    public async Task Another_employees_review_cannot_be_made_active()
    {
        var reviewId = await SeedReviewId();
        var reviewName = await f.WithDb(db => db.Reviews.Where(r => r.ReviewId == reviewId).Select(r => r.Name).FirstAsync());
        var emp2 = await Http.LoginAsync(f, "employee2@andtr.test");
        var html = await emp2.GetStringAsync($"/Notices?reviewId={reviewId}");
        Assert.Equal(HttpStatusCode.OK, (await emp2.GetAsync($"/Notices?reviewId={reviewId}")).StatusCode);
        Assert.DoesNotContain("Adding results to", html);
        Assert.DoesNotContain(reviewName, html);
        Assert.DoesNotContain("/Reviews/AddNotice", html);
    }

    [Fact]
    public async Task Review_page_links_to_search_with_itself_as_the_active_review()
    {
        var reviewId = await SeedReviewId();
        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        await f.WithDb(async db => { await db.Reviews.Where(r => r.ReviewId == reviewId).ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, ReviewStatus.InProgress)); return 0; });
        var html = await emp.GetStringAsync($"/Reviews/Details/{reviewId}");
        Assert.Contains($"/Notices?reviewId={reviewId}", html);
    }

    // ---------- pending approvals badge ----------

    [Fact]
    public async Task Approvals_link_shows_the_number_of_pending_registrations_to_employees_only()
    {
        using (var scope = f.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var email = $"pending-{Guid.NewGuid():N}@andtr.test";
            var created = await users.CreateAsync(new ApplicationUser { UserName = email, Email = email, DisplayName = "Pending Person", EmployeeRequested = true }, AppFactory.Password);
            Assert.True(created.Succeeded);
        }
        var expected = await f.WithDb(async db =>
        {
            var roleId = await db.Roles.Where(r => r.Name == Roles.Employee).Select(r => r.Id).FirstAsync();
            return await db.Users.CountAsync(u => u.EmployeeRequested && u.CustomerId == null && !db.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == roleId));
        });
        Assert.True(expected >= 1);

        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        Assert.Contains($">{expected}<span class=\"visually-hidden\"> waiting</span>", await emp.GetStringAsync("/Projects"));

        var cust = await Http.LoginAsync(f, "alice@acme.test");
        Assert.DoesNotContain(" waiting</span>", await cust.GetStringAsync("/Customer"));
    }

    // ---------- Content-Security-Policy ----------

    [Fact]
    public async Task Every_page_sends_a_strict_content_security_policy()
    {
        var r = await f.NewClient().GetAsync("/");
        var csp = r.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("script-src 'self'", csp);
        Assert.Contains("frame-ancestors 'none'", csp);
        Assert.DoesNotContain("unsafe-inline", csp);
    }

    [Fact]
    public async Task Pages_contain_no_inline_script_handlers_or_styles()
    {
        var reviewId = await SeedReviewId();
        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        foreach (var url in new[] { "/Projects", "/Notices?q=pump", $"/Reviews/Details/{reviewId}", $"/Reviews/Share/{reviewId}", "/Home/Status?code=404" })
        {
            var html = await (await emp.GetAsync(url)).Content.ReadAsStringAsync(); // the status page answers 404 by design
            Assert.DoesNotMatch(@"\son[a-z]+\s*=", html);
            Assert.DoesNotMatch(@"<script(?![^>]*\ssrc=)[^>]*>", html);
            Assert.DoesNotMatch(@"\sstyle\s*=", html);
        }
    }

    [Fact]
    public async Task Destructive_buttons_still_ask_for_confirmation_through_site_js()
    {
        var reviewId = await SeedReviewId();
        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        var share = await Http.PostAsync(emp, $"/Reviews/Share/{reviewId}", $"/Reviews/Share/{reviewId}", new() { ["confirm"] = "true" });
        Assert.Equal(HttpStatusCode.Redirect, share.StatusCode);
        var page = await emp.GetStringAsync($"/Reviews/Share/{reviewId}");
        Assert.Contains("data-confirm=\"Revoke access?", page);
        Assert.DoesNotContain("onclick", page);
        var js = await emp.GetStringAsync("/js/site.js");
        Assert.Contains("data-confirm", js);
        Assert.Contains("window.confirm", js);
    }
}
