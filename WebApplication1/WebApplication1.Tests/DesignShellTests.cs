using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace WebApplication1.Tests;

/// <summary>
/// The redesigned shell: command-palette search stays inside each user's access, the landing page shows only
/// dataset aggregates, themes default by role, and the new pages keep the strict CSP (no inline script or style).
/// </summary>
public class DesignShellTests(AppFactory f) : IClassFixture<AppFactory>
{
    private static async Task<List<(string Label, List<string> Urls, List<string> Titles)>> Palette(HttpClient c, string q)
    {
        var r = await c.GetAsync("/Palette?q=" + Uri.EscapeDataString(q));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("groups").EnumerateArray().Select(g => (
            g.GetProperty("label").GetString()!,
            g.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("url").GetString()!).ToList(),
            g.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("title").GetString()!).ToList())).ToList();
    }

    [Fact]
    public async Task Palette_requires_sign_in()
    {
        var r = await f.NewClient().GetAsync("/Palette?q=pump");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains("/Account/Login", r.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Palette_finds_the_employees_own_project_review_and_notices()
    {
        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        var project = await f.WithDb(db => db.Projects.Include(p => p.Reviews).FirstAsync(p => p.Reviews.Any(r => r.Name == "Initial recall review")));
        var groups = await Palette(emp, project.Name);
        Assert.Contains(groups, g => g.Label == "Projects" && g.Urls.Contains("/Projects/Details/" + project.ProjectId));
        Assert.Contains(groups, g => g.Label == "Reviews" && g.Urls.Any(u => u.StartsWith("/Reviews/Details/")));

        var recall = await f.WithDb(db => db.Notices.Select(n => n.RecallNumber).FirstAsync());
        Assert.Contains(await Palette(emp, recall), g => g.Label == "Recall notices" && g.Titles.Any(t => t.StartsWith(recall)));
    }

    [Fact]
    public async Task Palette_never_returns_another_employees_projects_or_reviews()
    {
        var project = await f.WithDb(db => db.Projects.Include(p => p.Reviews).FirstAsync(p => p.Reviews.Any(r => r.Name == "Initial recall review")));
        var emp2 = await Http.LoginAsync(f, "employee2@andtr.test");
        var groups = await Palette(emp2, project.Name);
        Assert.DoesNotContain(groups, g => g.Urls.Contains("/Projects/Details/" + project.ProjectId));
        Assert.DoesNotContain(groups, g => g.Label is "Projects" or "Reviews" && g.Titles.Contains("Initial recall review"));
    }

    [Fact]
    public async Task Palette_for_customers_lists_only_their_projects_and_shared_reports()
    {
        var cust = await Http.LoginAsync(f, "alice@acme.test");
        var groups = await Palette(cust, "a");   // too short: nothing
        Assert.Empty(groups);
        var acme = await f.WithDb(db => db.Projects.Where(p => p.Customer!.Name.StartsWith("Acme")).Select(p => p.Name).FirstAsync());
        var other = await f.WithDb(db => db.Projects.Where(p => !p.Customer!.Name.StartsWith("Acme")).Select(p => p.Name).FirstOrDefaultAsync());
        var mine = await Palette(cust, acme);
        Assert.All(mine.SelectMany(g => g.Urls), u => Assert.True(u.StartsWith("/Customer/Project/") || u.StartsWith("/Customer/Review/"), u));
        Assert.Contains(mine, g => g.Titles.Contains(acme));
        if (other is not null) Assert.DoesNotContain(await Palette(cust, other), g => g.Titles.Contains(other));
    }

    [Fact]
    public async Task Landing_page_shows_live_dataset_figures_and_no_inline_code()
    {
        var total = await f.WithDb(db => db.Notices.CountAsync());
        var html = await f.NewClient().GetStringAsync("/");
        Assert.Contains($"data-count=\"{total}\"", html);
        Assert.Contains("Log in", html);
        Assert.DoesNotMatch(@"\sstyle\s*=", html);
        Assert.DoesNotMatch(@"\son[a-z]+\s*=", html);
    }

    [Fact]
    public async Task Theme_defaults_to_dark_for_employees_and_light_for_customers()
    {
        Assert.Contains("data-bs-theme=\"dark\"", await f.NewClient().GetStringAsync("/"));
        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        var empHtml = await emp.GetStringAsync("/Notices");
        Assert.Contains("data-bs-theme=\"dark\"", empHtml);
        Assert.Contains("id=\"palette\"", empHtml);
        var cust = await Http.LoginAsync(f, "alice@acme.test");
        Assert.Contains("data-bs-theme=\"light\"", await cust.GetStringAsync("/Customer"));
    }

    [Fact]
    public async Task Design_assets_are_served()
    {
        var c = f.NewClient();
        foreach (var url in new[] { "/img/icons.svg", "/js/theme-init.js", "/fonts/inter-400.woff2", "/fonts/space-grotesk-700.woff2", "/fonts/jetbrains-mono-400.woff2" })
            Assert.Equal(HttpStatusCode.OK, (await c.GetAsync(url)).StatusCode);
    }
}
