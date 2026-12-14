using System.Net;

namespace WebApplication1.Tests;

/// <summary>Hostile and malformed input: nothing may return 500, leak data or redirect off-site.</summary>
public class EdgeCaseTests(AppFactory f) : IClassFixture<AppFactory>
{
    [Theory]
    [InlineData("/Notices?page=-5")]
    [InlineData("/Notices?page=999999")]
    [InlineData("/Notices?page=abc")]
    [InlineData("/Notices?from=notadate&to=2020-13-45")]
    [InlineData("/Notices?from=2026-01-01&to=2000-01-01")]
    [InlineData("/Notices?recallClass=x&sort=bogus")]
    [InlineData("/Notices?q=%27%3B+DROP+TABLE+Notices%3B--")]
    [InlineData("/Notices?q=%25_%5B")]
    [InlineData("/Notices?company=%25")]
    [InlineData("/Notices/Details/0")]
    [InlineData("/Notices/Details/99999999")]
    [InlineData("/Notices/Details/abc")]
    [InlineData("/Reviews/Details/99999999")]
    [InlineData("/Reviews/Share/99999999")]
    [InlineData("/Reviews/Pdf/99999999")]
    [InlineData("/Reviews/ConfirmRemove?reviewId=1&noticeId=99999999")]
    [InlineData("/Projects/Details/99999999")]
    public async Task Employee_get_with_odd_input_never_returns_5xx(string url)
    {
        var c = await Http.LoginAsync(f, "employee1@andtr.test");
        var r = await c.GetAsync(url);
        Assert.True((int)r.StatusCode < 500, $"{url} -> {(int)r.StatusCode}");
    }

    [Fact]
    public async Task Very_long_query_is_handled()
    {
        var c = await Http.LoginAsync(f, "employee1@andtr.test");
        var r = await c.GetAsync("/Notices?q=" + new string('a', 5000));
        Assert.True((int)r.StatusCode < 500);
    }

    [Theory]
    [InlineData("/Customer/Review/99999999")]
    [InlineData("/Customer/Project/99999999")]
    [InlineData("/Customer/Pdf/99999999")]
    public async Task Customer_get_missing_ids_is_404(string url)
    {
        var c = await Http.LoginAsync(f, "alice@acme.test");
        Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Login_return_url_must_be_local()
    {
        var c = f.NewClient();
        var r = await c.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        { ["Email"] = "employee1@andtr.test", ["Password"] = AppFactory.Password, ["ReturnUrl"] = "https://evil.example/",
          ["__RequestVerificationToken"] = await Http.Token(c, "/Account/Login") }));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.DoesNotContain("evil.example", r.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Posts_with_bad_data_fail_cleanly_without_500()
    {
        var c = await Http.LoginAsync(f, "employee1@andtr.test");
        const string page = "/Projects"; var failures = new List<string>();
        async Task<int> P(string url, Dictionary<string, string> form) { var code = (int)(await Http.PostAsync(c, page, url, new(form))).StatusCode; if (code >= 500) failures.Add(url + " " + string.Join(",", form.Select(kv => kv.Key + "=" + (kv.Value.Length > 20 ? kv.Value[..20] : kv.Value))) + " -> " + code); return code; }

        await P("/Projects/Create", new() { ["customerId"] = "999999", ["name"] = "x" });
        await P("/Projects/Create", new() { ["customerId"] = "1", ["name"] = new string('n', 500) });
        await P("/Projects/Create", new() { ["customerId"] = "abc", ["name"] = "x" });
        await P("/Reviews/Create", new() { ["projectId"] = "999999", ["name"] = "x" });
        await P("/Reviews/AddNotice", new() { ["reviewId"] = "1", ["noticeId"] = "99999999" });
        await P("/Reviews/AddNotice", new() { ["reviewId"] = "1", ["noticeId"] = "1", ["returnUrl"] = "https://evil.example" });
        await P("/Reviews/AddComment", new() { ["id"] = "1", ["body"] = new string('c', 5000) });
        await P("/Reviews/AddComment", new() { ["id"] = "1", ["body"] = "   " });
        await P("/Reviews/Notes", new() { ["id"] = "1", ["summary"] = new string('s', 9000) });
        await P("/Reviews/EditComment", new() { ["id"] = "1", ["commentId"] = "99999", ["body"] = "x" });
        await P("/Staff/Approve", new() { ["id"] = "nonexistent" });
        await P("/Staff/Reject", new() { ["id"] = "nonexistent" });
        await P("/Reviews/Revoke", new() { ["id"] = "1" }); // revoke when nothing active
        Assert.Empty(failures);
    }

    [Fact]
    public async Task Add_notice_return_url_open_redirect_is_blocked()
    {
        var c = await Http.LoginAsync(f, "employee1@andtr.test");
        var r = await Http.PostAsync(c, "/Projects", "/Reviews/AddNotice", new() { ["reviewId"] = "1", ["noticeId"] = "5", ["returnUrl"] = "https://evil.example/x" });
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.DoesNotContain("evil.example", r.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Comment_text_is_html_encoded_on_both_sides()
    {
        var c = await Http.LoginAsync(f, "employee1@andtr.test");
        await Http.PostAsync(c, "/Projects", "/Reviews/AddComment", new() { ["id"] = "1", ["body"] = "<script>alert(1)</script>", ["shareWithCustomer"] = "true" });
        var html = await c.GetStringAsync("/Reviews/Details/1");
        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.Contains("&lt;script&gt;", html);
    }

    [Fact]
    public async Task Registration_validation_errors_are_shown_not_thrown()
    {
        var c = f.NewClient();
        var r = await c.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        { ["DisplayName"] = "", ["Email"] = "not-an-email", ["Password"] = "short", ["ConfirmPassword"] = "different",
          ["__RequestVerificationToken"] = await Http.Token(c, "/Account/Register") }));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        // duplicate email
        var r2 = await c.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        { ["DisplayName"] = "Dup", ["Email"] = "employee1@andtr.test", ["Password"] = AppFactory.Password, ["ConfirmPassword"] = AppFactory.Password,
          ["__RequestVerificationToken"] = await Http.Token(c, "/Account/Register") }));
        Assert.Equal(HttpStatusCode.OK, r2.StatusCode);
    }

    [Fact]
    public async Task Account_lockout_after_repeated_failures()
    {
        var c = f.NewClient();
        for (var i = 0; i < 6; i++)
            await c.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
            { ["Email"] = "bob@beta.test", ["Password"] = "wrong-" + i, ["__RequestVerificationToken"] = await Http.Token(c, "/Account/Login") }));
        var r = await c.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        { ["Email"] = "bob@beta.test", ["Password"] = AppFactory.Password, ["__RequestVerificationToken"] = await Http.Token(c, "/Account/Login") }));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode); // still on the login page: correct password refused while locked
        Assert.Contains("Too many failed attempts", await r.Content.ReadAsStringAsync());
    }

    // ---- regressions for issues found by the Codex review (round 1) ----
    [Fact]
    public async Task Huge_page_number_does_not_overflow_the_offset()
    {
        var c = await Http.LoginAsync(f, "employee1@andtr.test");
        foreach (var p in new[] { "143165578", "2147483647", "-2147483648" })
            Assert.True((int)(await c.GetAsync("/Notices?page=" + p)).StatusCode < 500, p);
    }

    [Fact]
    public async Task Approve_and_reject_without_id_are_404_not_500()
    {
        var c = await Http.LoginAsync(f, "employee1@andtr.test");
        Assert.Equal(HttpStatusCode.NotFound, (await Http.PostAsync(c, "/Staff/Approvals", "/Staff/Approve", new())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Http.PostAsync(c, "/Staff/Approvals", "/Staff/Reject", new())).StatusCode);
    }

    [Fact]
    public async Task Long_multiline_comments_do_not_break_pdf_download()
    {
        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        var big = string.Join("\n", Enumerable.Repeat("x", 1000))[..1990];
        var noticeId = await f.WithDb(db => Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.FirstAsync(db.ReviewNotices.Where(x => x.ReviewId == 1).Select(x => x.NoticeId)));
        for (var i = 0; i < 6; i++)
            await Http.PostAsync(emp, "/Projects", "/Reviews/AddComment", new() { ["id"] = "1", ["body"] = big, ["shareWithCustomer"] = "true", ["noticeId"] = noticeId.ToString() });
        var r = await emp.GetAsync("/Reviews/Pdf/1");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.True((await r.Content.ReadAsByteArrayAsync()).Length > 1000);
    }
}
