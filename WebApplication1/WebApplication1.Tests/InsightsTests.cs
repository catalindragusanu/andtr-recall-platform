using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Tests;

/// <summary>Risk profile rules (pure unit tests, no database).</summary>
public class RiskProfileTests
{
    private static Notice N(string? cls, string? firm = "Firm A", int? day = null) =>
        new() { RecallNumber = "Z-" + Guid.NewGuid().ToString("N")[..6], RecallClass = cls, FirmName = firm,
                CenterClassificationDate = day is { } d ? new DateTime(2024, 1, 1).AddDays(d) : null };

    [Fact]
    public void Empty_review_has_level_None()
    {
        var r = RiskProfile.From([]);
        Assert.Equal(RiskProfile.None, r.Level);
        Assert.Equal(0, r.Total);
        Assert.Null(r.EarliestClassified);
        Assert.Equal(0, r.Percent(0));
        Assert.False(string.IsNullOrWhiteSpace(r.Explanation));
    }

    [Fact]
    public void Any_class_I_is_High_even_among_many_class_III()
    {
        var r = RiskProfile.From([N("3"), N("3"), N("3"), N("1"), N("3")]);
        Assert.Equal(RiskProfile.High, r.Level);
        Assert.Equal(1, r.ClassI);
        Assert.Contains("Class I", r.Explanation);
    }

    [Fact]
    public void Three_class_II_is_Elevated_even_when_a_minority()
    {
        var list = new List<Notice> { N("2"), N("2"), N("2") };
        list.AddRange(Enumerable.Range(0, 7).Select(_ => N("3")));
        Assert.Equal(RiskProfile.Elevated, RiskProfile.From(list).Level);
    }

    [Fact]
    public void Class_II_over_half_is_Elevated_but_exactly_half_is_Low()
    {
        Assert.Equal(RiskProfile.Elevated, RiskProfile.From([N("2"), N("2"), N("3")]).Level);
        Assert.Equal(RiskProfile.Elevated, RiskProfile.From([N("2")]).Level);
        Assert.Equal(RiskProfile.Low, RiskProfile.From([N("2"), N("2"), N("3"), N(null)]).Level);
    }

    [Fact]
    public void Only_class_III_or_unclassified_is_Low()
    {
        var r = RiskProfile.From([N("3"), N(null), N("")]);
        Assert.Equal(RiskProfile.Low, r.Level);
        Assert.Equal(1, r.ClassIII);
        Assert.Equal(2, r.Unclassified);
    }

    [Fact]
    public void Counts_dates_firms_and_percentages_are_computed()
    {
        var r = RiskProfile.From([N("1", "Acme", 10), N("2", "ACME ", 3), N("3", "Beta", null), N("2", null, 40), null]);
        Assert.Equal((1, 2, 1, 0), (r.ClassI, r.ClassII, r.ClassIII, r.Unclassified));
        Assert.Equal(4, r.Total);
        Assert.Equal(new DateTime(2024, 1, 4), r.EarliestClassified);
        Assert.Equal(new DateTime(2024, 2, 10), r.LatestClassified);
        Assert.Equal(2, r.DistinctFirms);   // "Acme" and "ACME " are the same firm; null firm is not counted
        Assert.Equal(50, r.Percent(r.ClassII));
        Assert.Equal(25, r.Percent(r.ClassI));
    }
}

/// <summary>Similar notices, project suggestions and the risk profile on real pages and the PDF.</summary>
public class InsightsTests(AppFactory f) : IClassFixture<AppFactory>
{
    private async Task<Actor> ActorFor(string email) => await f.WithDb(async db =>
    {
        var u = await db.Users.FirstAsync(x => x.Email == email);
        var emp = await db.UserRoles.AnyAsync(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == Roles.Employee));
        return new Actor(u.Id, emp, u.CustomerId);
    });

    private async Task<T> With<TSvc, T>(Func<TSvc, Task<T>> fn) where TSvc : notnull
    {
        using var s = f.Services.CreateScope();
        return await fn(s.ServiceProvider.GetRequiredService<TSvc>());
    }

    private static string Section(string html, string id)
    {
        var start = html.IndexOf($"id=\"{id}\"", StringComparison.Ordinal);
        Assert.True(start >= 0, $"section {id} not found");
        var end = html.IndexOf("</section>", start, StringComparison.Ordinal);
        return html[start..end];
    }

    /// <summary>A notice whose product code is shared with at least one other notice.</summary>
    private Task<(int Id, int OtherId)> NoticeWithSiblingAsync() => f.WithDb(async db =>
    {
        var code = await db.Notices.Where(n => n.ProductCode != null).GroupBy(n => n.ProductCode)
            .Where(g => g.Count() >= 2).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstAsync();
        var ids = await db.Notices.Where(n => n.ProductCode == code).OrderBy(n => n.NoticeId).Select(n => n.NoticeId).Take(2).ToListAsync();
        return (ids[0], ids[1]);
    });

    // ---------- similar notices ----------

    [Fact]
    public async Task Similar_notices_service_excludes_the_notice_and_ranks_same_product_code_first()
    {
        var (id, _) = await NoticeWithSiblingAsync();
        var notice = await f.WithDb(db => db.Notices.AsNoTracking().FirstAsync(n => n.NoticeId == id));
        var similar = await With<SimilarityService, List<SimilarNotice>>(s => s.SimilarAsync(notice));
        Assert.NotEmpty(similar);
        Assert.True(similar.Count <= 8);
        Assert.DoesNotContain(similar, s => s.Notice.NoticeId == id);
        Assert.Equal(similar.Count, similar.Select(s => s.Notice.NoticeId).Distinct().Count());
        Assert.Contains("Same product code", similar[0].Reasons);
        Assert.Equal(similar.OrderByDescending(s => s.Score).Select(s => s.Score), similar.Select(s => s.Score));
        Assert.All(similar, s => Assert.NotEmpty(s.Reasons));
    }

    [Fact]
    public async Task Notice_details_page_shows_similar_notices_with_reasons_and_back_link_but_not_itself()
    {
        var (id, _) = await NoticeWithSiblingAsync();
        var c = await Http.LoginAsync(f, "employee1@andtr.test");
        var r = await c.GetAsync($"/Notices/Details/{id}?back=%2FNotices%3Fq%3Dpump");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var html = await r.Content.ReadAsStringAsync();
        var section = Section(html, "similar-heading");
        Assert.Contains("Similar notices", section);
        Assert.Contains("Same product code", section);
        Assert.Contains("badge badge-class-", section);
        Assert.Matches(@"/Notices/Details/\d+\?back=%2FNotices%3Fq%3Dpump", section);
        Assert.DoesNotMatch($@"/Notices/Details/{id}(\?|"")", section);
        Assert.DoesNotContain("style=", section);
    }

    [Fact]
    public void Keywords_ignore_stop_words_short_tokens_and_numbers()
    {
        var k = SimilarityService.Keywords("The Infusion Pumps systems, model X1 with 2024 kit for IV-sets and catheters, pump");
        Assert.Equal(["infusion", "pumps", "catheters"], k);   // spelling kept; "pump" is the same word as "pumps"
        Assert.Equal("pump", SimilarityService.Stem("pumps"));
        Assert.Equal("bypass", SimilarityService.Stem("bypass"));
    }

    // ---------- project suggestions ----------

    private async Task<(int ProjectId, int NoticeId, string RecallNumber)> ProjectFromNoticeAsync(string owner)
    {
        var emp = await ActorFor(owner);
        var notice = await f.WithDb(db => db.Notices.AsNoTracking()
            .Where(n => n.TradeName != null && n.TradeName.Length > 12 && n.RecallClass == "1").OrderBy(n => n.NoticeId).FirstAsync());
        var customerId = await f.WithDb(db => db.Customers.OrderBy(x => x.CustomerId).Select(x => x.CustomerId).FirstAsync());
        var (cr, p) = await With<WorkspaceService, (Result, Project?)>(s =>
            s.CreateProjectAsync(emp, customerId, "Suggest " + Guid.NewGuid().ToString("N")[..6], notice.TradeName));
        Assert.True(cr.Ok, cr.Message);
        return (p!.ProjectId, notice.NoticeId, notice.RecallNumber);
    }

    [Fact]
    public async Task Suggestions_service_finds_notices_matching_the_device_description()
    {
        var (projectId, noticeId, _) = await ProjectFromNoticeAsync("employee1@andtr.test");
        var project = await f.WithDb(db => db.Projects.AsNoTracking().FirstAsync(p => p.ProjectId == projectId));
        var all = await With<SimilarityService, List<NoticeSuggestion>>(s => s.SuggestForProjectAsync(project, take: 1000));
        var mine = Assert.Single(all, s => s.Notice.NoticeId == noticeId);
        Assert.NotEmpty(mine.MatchedKeywords);
        var top = await With<SimilarityService, List<NoticeSuggestion>>(s => s.SuggestForProjectAsync(project));
        Assert.InRange(top.Count, 1, 10);
        Assert.Equal(top.OrderByDescending(s => s.Score).Select(s => s.Score), top.Select(s => s.Score));
    }

    [Fact]
    public async Task Owner_sees_suggestions_with_hint_then_add_form_and_can_add_a_suggested_notice()
    {
        var (projectId, _, _) = await ProjectFromNoticeAsync("employee1@andtr.test");
        var c = await Http.LoginAsync(f, "employee1@andtr.test");
        var url = $"/Projects/Details/{projectId}";

        // no review yet: suggestions render with the "create one" hint and no add forms
        var html = await c.GetStringAsync(url);
        var section = Section(html, "suggestions");
        Assert.Contains("Suggested notices", section);
        Assert.Contains("no open review", section);
        Assert.Contains("insight-chip", section);
        Assert.DoesNotContain("/Reviews/AddNotice", section);

        var emp = await ActorFor("employee1@andtr.test");
        var (_, review) = await With<WorkspaceService, (Result, Review?)>(s => s.CreateReviewAsync(emp, projectId, "Suggestions review"));
        section = Section(await c.GetStringAsync(url), "suggestions");
        Assert.Contains("action=\"/Reviews/AddNotice\"", section);
        Assert.Contains($"name=\"returnUrl\" value=\"{url}\"", section);
        Assert.Contains($"<option value=\"{review!.ReviewId}\">Suggestions review</option>", section);
        Assert.DoesNotContain("onclick=", section);
        Assert.DoesNotContain("style=", section);

        // post the first suggestion's form: back to the project page, notice is now marked as already added
        var first = int.Parse(Regex.Match(section, "name=\"noticeId\" value=\"(\\d+)\"").Groups[1].Value);
        var post = await Http.PostAsync(c, url, "/Reviews/AddNotice",
            new() { ["reviewId"] = review.ReviewId.ToString(), ["noticeId"] = first.ToString(), ["returnUrl"] = url });
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        Assert.Equal(url, post.Headers.Location!.OriginalString);
        Assert.True(await f.WithDb(db => db.ReviewNotices.AnyAsync(x => x.ReviewId == review.ReviewId && x.NoticeId == first)));
        section = Section(await c.GetStringAsync(url), "suggestions");
        Assert.Contains("Already in: Suggestions review", section);

        // a Done review is not offered as a target
        await With<WorkspaceService, Result>(s => s.SetStatusAsync(emp, review.ReviewId, true));
        section = Section(await c.GetStringAsync(url), "suggestions");
        Assert.DoesNotContain("/Reviews/AddNotice", section);
        Assert.Contains("no open review", section);
    }

    [Fact]
    public async Task Project_suggestions_are_not_reachable_by_another_employee_or_a_customer()
    {
        var (projectId, _, _) = await ProjectFromNoticeAsync("employee1@andtr.test");
        var e2 = await Http.LoginAsync(f, "employee2@andtr.test");
        Assert.Equal(HttpStatusCode.NotFound, (await e2.GetAsync($"/Projects/Details/{projectId}")).StatusCode);
        var alice = await Http.LoginAsync(f, "alice@acme.test");
        var r = await alice.GetAsync($"/Projects/Details/{projectId}");
        Assert.NotEqual(HttpStatusCode.OK, r.StatusCode);
        Assert.DoesNotContain("Suggested notices", await r.Content.ReadAsStringAsync());
    }

    // ---------- risk profile on review pages and PDF ----------

    [Fact]
    public async Task Risk_profile_shows_on_employee_and_customer_pages_and_pdf_without_leaking_internal_content()
    {
        var emp = await ActorFor("employee1@andtr.test");
        var projectId = await f.WithDb(db => db.Projects.Where(p => p.Name == "CardioPump X1").Select(p => p.ProjectId).FirstAsync());
        var (_, review) = await With<WorkspaceService, (Result, Review?)>(s => s.CreateReviewAsync(emp, projectId, "Risk " + Guid.NewGuid().ToString("N")[..6]));
        var id = review!.ReviewId;
        var e1 = await Http.LoginAsync(f, "employee1@andtr.test");

        // empty review: level None, and the PDF still builds
        var empty = Section(await e1.GetStringAsync($"/Reviews/Details/{id}"), "risk-heading");
        Assert.Contains(">None<", empty);
        Assert.Equal(HttpStatusCode.OK, (await e1.GetAsync($"/Reviews/Pdf/{id}")).StatusCode);

        var classI = await f.WithDb(db => db.Notices.Where(n => n.RecallClass == "1").Select(n => n.NoticeId).FirstAsync());
        var classII = await f.WithDb(db => db.Notices.Where(n => n.RecallClass == "2").Select(n => n.NoticeId).FirstAsync());
        foreach (var n in new[] { classI, classII }) Assert.True((await With<WorkspaceService, Result>(s => s.AddNoticeAsync(emp, id, n))).Ok);
        Assert.True((await With<WorkspaceService, Result>(s => s.SaveNotesAsync(emp, id, "Visible summary", "SECRET-INTERNAL-NOTE"))).Ok);
        Assert.True((await With<WorkspaceService, Result>(s => s.AddEmployeeCommentAsync(emp, id, classI, "SECRET-INTERNAL-COMMENT", false))).Ok);

        var page = await e1.GetStringAsync($"/Reviews/Details/{id}");
        var risk = Section(page, "risk-heading");
        Assert.Contains(">High<", risk);
        Assert.Contains("<svg class=\"risk-bar\"", risk);
        Assert.Contains("Class I: 1", risk);
        Assert.DoesNotContain("style=", risk);
        // the card sits between the header and the notes form
        Assert.True(page.IndexOf("risk-heading", StringComparison.Ordinal) < page.IndexOf("Rename review", StringComparison.Ordinal));

        Assert.True((await With<WorkspaceService, Result>(s => s.ShareAsync(emp, id))).Ok);
        var alice = await Http.LoginAsync(f, "alice@acme.test");
        var cust = await alice.GetAsync($"/Customer/Review/{id}");
        Assert.Equal(HttpStatusCode.OK, cust.StatusCode);
        var custHtml = await cust.Content.ReadAsStringAsync();
        Assert.Contains(">High<", Section(custHtml, "risk-heading"));
        Assert.Contains("Visible summary", custHtml);
        Assert.DoesNotContain("SECRET-INTERNAL", custHtml);

        // the customer PDF is built from the filtered projection (no internal notes or comments)
        var aliceActor = await ActorFor("alice@acme.test");
        var shared = await With<WorkspaceService, Review?>(s => s.GetSharedReviewAsync(aliceActor, id));
        Assert.Null(shared!.InternalNotes);
        Assert.DoesNotContain(shared.Comments, c => c.IsInternal);
        Assert.Equal(RiskProfile.High, RiskProfile.From(shared.ReviewNotices.Select(rn => rn.Notice)).Level);
        var pdf = await alice.GetAsync($"/Customer/Pdf/{id}");
        Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
        var bytes = await pdf.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.DoesNotContain("SECRET-INTERNAL", System.Text.Encoding.Latin1.GetString(bytes));
        var empPdf = await e1.GetAsync($"/Reviews/Pdf/{id}");
        Assert.Equal(HttpStatusCode.OK, empPdf.StatusCode);
        Assert.DoesNotContain("SECRET-INTERNAL", System.Text.Encoding.Latin1.GetString(await empPdf.Content.ReadAsByteArrayAsync()));
    }
}
