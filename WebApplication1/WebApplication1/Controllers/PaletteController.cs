using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Services;

namespace WebApplication1.Controllers;

/// <summary>
/// Search behind the command palette (Ctrl+K). Returns only what the signed-in user can already open:
/// employees get their projects, reviews and the notice catalogue; customers get their projects and shared reviews.
/// </summary>
[Authorize]
public class PaletteController(ICurrentActor actors, WorkspaceService ws, ApplicationDbContext db) : AppController(actors)
{
    public const int PerGroup = 5;

    public record Item(string Title, string? Sub, string Url, string? Icon = null);
    public record Group(string Label, string Icon, List<Item> Items);

    [HttpGet]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Index(string? q)
    {
        var a = await ActorAsync();
        var term = (q ?? "").Trim();
        if (a is null || term.Length < 2) return Json(new { groups = Array.Empty<Group>() });
        if (term.Length > 100) term = term[..100];
        var groups = a.IsEmployee ? await EmployeeAsync(a, term) : await CustomerAsync(a, term);
        return Json(new { groups = groups.Where(g => g.Items.Count > 0) });
    }

    private async Task<List<Group>> EmployeeAsync(Actor a, string t)
    {
        var like = $"%{Escape(t)}%";
        var projects = await ws.EmployeeProjects(a).AsNoTracking()
            .Where(p => EF.Functions.Like(p.Name, like, "\\") || EF.Functions.Like(p.Customer!.Name, like, "\\"))
            .OrderBy(p => p.Name).Take(PerGroup)
            .Select(p => new Item(p.Name, p.Customer!.Name, "/Projects/Details/" + p.ProjectId, null)).ToListAsync();
        var reviews = await ws.EmployeeReviews(a).AsNoTracking()
            .Where(r => EF.Functions.Like(r.Name, like, "\\") || EF.Functions.Like(r.Project!.Name, like, "\\"))
            .OrderBy(r => r.Name).Take(PerGroup)
            .Select(r => new Item(r.Name, r.Project!.Customer!.Name + " › " + r.Project.Name + " · " + r.Status, "/Reviews/Details/" + r.ReviewId, null)).ToListAsync();
        var notices = await db.Notices.AsNoTracking()
            .Where(n => EF.Functions.Like(n.RecallNumber, like, "\\") || EF.Functions.Like(n.TradeName!, like, "\\") || EF.Functions.Like(n.FirmName!, like, "\\"))
            .OrderBy(n => n.RecallClass == null).ThenBy(n => n.RecallClass).ThenByDescending(n => n.CenterClassificationDate).Take(PerGroup)
            .Select(n => new { n.NoticeId, n.RecallNumber, n.TradeName, n.ProductCodeName, n.FirmName, n.RecallClass }).ToListAsync();
        return
        [
            new("Projects", "folder", projects),
            new("Reviews", "layers", reviews),
            new("Recall notices", "pulse", notices.Select(n => new Item(
                $"{n.RecallNumber} · {n.TradeName ?? n.ProductCodeName ?? "Notice"}",
                $"{n.FirmName} · {(n.RecallClass is { Length: > 0 } c ? "Class " + new string('I', int.TryParse(c, out var k) ? Math.Clamp(k, 1, 3) : 1) : "Unclassified")}",
                "/Notices/Details/" + n.NoticeId, null)).ToList()),
            new("Search", "search", [new Item($"Search all notices for “{t}”", "Full search with filters", "/Notices?q=" + Uri.EscapeDataString(t), null)]),
        ];
    }

    private async Task<List<Group>> CustomerAsync(Actor a, string t)
    {
        var projects = await ws.CustomerProjectsAsync(a);
        bool Hit(string? s) => s?.Contains(t, StringComparison.OrdinalIgnoreCase) == true;
        return
        [
            new("My projects", "folder", projects.Where(p => Hit(p.Name)).Take(PerGroup)
                .Select(p => new Item(p.Name, $"{p.Reviews.Count} shared report(s)", "/Customer/Project/" + p.ProjectId, null)).ToList()),
            new("Shared reports", "file", projects.SelectMany(p => p.Reviews.Select(r => (p, r))).Where(x => Hit(x.r.Name) || Hit(x.p.Name)).Take(PerGroup)
                .Select(x => new Item(x.r.Name, x.p.Name + " · " + x.r.Status, "/Customer/Review/" + x.r.ReviewId, null)).ToList()),
        ];
    }

    private static string Escape(string s) => s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");
}
