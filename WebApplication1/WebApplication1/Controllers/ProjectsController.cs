using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Models;
using WebApplication1.Models.ViewModels;
using WebApplication1.Services;

namespace WebApplication1.Controllers;

/// <summary>
/// Employee projects dashboard: list, search and create device projects, and open a project's reviews (US-10, US-11).
/// </summary>
[Authorize(Roles = Roles.Employee)]
public class ProjectsController(ICurrentActor actors, WorkspaceService ws, ApplicationDbContext db, SimilarityService similar) : AppController(actors)
{
    /// <summary>Dashboard with summary figures, a text search and a review-status filter.</summary>
    public async Task<IActionResult> Index(string? q, string? status)
    {
        var a = await ActorRequiredAsync();
        var projects = ws.EmployeeProjects(a).Include(p => p.Customer)
            .Include(p => p.Reviews).ThenInclude(r => r.Shares)
            .Include(p => p.Reviews).ThenInclude(r => r.ReviewNotices).ThenInclude(rn => rn.Notice)
            .AsSplitQuery().AsNoTracking();
        var list = await projects.OrderBy(p => p.Customer!.Name).ThenBy(p => p.Name).ToListAsync();
        var visible = (await ws.EmployeeReviews(a).Select(r => r.ReviewId).ToListAsync()).ToHashSet();
        foreach (var p in list) p.Reviews = p.Reviews.Where(r => visible.Contains(r.ReviewId)).ToList();
        // Dashboard figures are for all of the user's work, before the search filters below.
        var allReviews = list.SelectMany(p => p.Reviews).ToList();
        var reviewCounts = list.ToDictionary(p => p.ProjectId, p => new ProjectReviewCounts(
            p.Reviews.Count,
            p.Reviews.Count(r => r.Status == ReviewStatus.InProgress),
            p.Reviews.Count(r => r.Status == ReviewStatus.Done),
            p.Reviews.Count(r => r.Shares.Any(s => s.RevokedAt == null))));
        // Risk per project from every visible review's notices (each notice counted once), before any filter.
        var risk = list.ToDictionary(p => p.ProjectId, p => RiskProfile.From(
            p.Reviews.SelectMany(r => r.ReviewNotices).Select(rn => rn.Notice).Where(n => n != null).DistinctBy(n => n!.NoticeId)));
        // Recall notices per classification year across the whole dataset, for the trend line.
        var trend = (await db.Notices.AsNoTracking().Where(n => n.CenterClassificationDate != null)
            .GroupBy(n => n.CenterClassificationDate!.Value.Year).Select(g => new { Year = g.Key, Count = g.Count() }).ToListAsync())
            .OrderBy(x => x.Year).Select(x => new YearCount(x.Year, x.Count)).ToList();
        var stats = new ProjectStats(list.Count,
            allReviews.Count(r => r.Status == ReviewStatus.InProgress),
            allReviews.Count(r => r.Status == ReviewStatus.Done),
            allReviews.Count(r => r.Shares.Any(s => s.RevokedAt == null)));
        // Status first, so each project lists only matching reviews and the text search looks at those alone.
        if (status is ReviewStatus.Done or ReviewStatus.InProgress)
        {
            foreach (var p in list) p.Reviews = p.Reviews.Where(r => r.Status == status).ToList();
            list = list.Where(p => p.Reviews.Count > 0).ToList();
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var t = q.Trim();
            list = list.FindAll(p =>
            {
                if (p.Name.Contains(t, StringComparison.OrdinalIgnoreCase) || p.Customer!.Name.Contains(t, StringComparison.OrdinalIgnoreCase))
                    return true;

                p.Reviews = p.Reviews.Where(r => r.Name.Contains(t, StringComparison.OrdinalIgnoreCase)).ToList();
                return p.Reviews.Count > 0;
            });
        }
        return View(new ProjectsViewModel
        {
            Projects = list, Q = q, Status = status, Stats = stats, ReviewCounts = reviewCounts, Risk = risk, Trend = trend,
            Customers = await db.Customers.OrderBy(c => c.Name).ToListAsync(),
        });
    }

    [HttpPost]
    public async Task<IActionResult> Create(int customerId, string? name, string? deviceDescription)
    {
        if (Malformed) return BadRequest();
        var a = await ActorRequiredAsync();
        var (r, p) = await ws.CreateProjectAsync(a, customerId, name, deviceDescription);
        TempData[r.Ok ? "Success" : "Error"] = r.Ok ? $"Project “{p!.Name}” created." : r.Message;
        return RedirectToAction(nameof(Index));
    }

    /// <summary>One project with the reviews the employee may see.</summary>
    public async Task<IActionResult> Details(int id)
    {
        var a = await ActorRequiredAsync();
        var p = await ws.EmployeeProjects(a).Include(x => x.Customer)
            .Include(x => x.Reviews).ThenInclude(r => r.ReviewNotices)
            .Include(x => x.Reviews).ThenInclude(r => r.Shares).AsSplitQuery().AsNoTracking().FirstOrDefaultAsync(x => x.ProjectId == id);
        if (p is null) return NotFound();
        var visible = await ws.EmployeeReviews(a).Select(r => r.ReviewId).ToListAsync();
        p.Reviews = p.Reviews.Where(r => visible.Contains(r.ReviewId)).ToList();
        ViewData[ProjectSuggestionsViewModel.Key] = await SuggestionsAsync(p);
        ViewData["ShowLiveHeartRate"] = LiveHeartMonitor.ShowsFor(p, a);
        return View(p);
    }

    /// <summary>Notices matching the project's name and device description, with the project's open reviews to add them to.</summary>
    private async Task<ProjectSuggestionsViewModel> SuggestionsAsync(Project p)
    {
        var inReviews = p.Reviews.SelectMany(r => r.ReviewNotices.Select(rn => (rn.NoticeId, r.ReviewId, r.Name)))
            .GroupBy(x => x.NoticeId).ToDictionary(g => g.Key, g => g.ToList());
        return new ProjectSuggestionsViewModel
        {
            ProjectId = p.ProjectId,
            Keywords = SimilarityService.ProjectKeywords(p),
            Items = await similar.SuggestForProjectAsync(p),
            OpenReviews = p.Reviews.Where(r => r.Status != ReviewStatus.Done).OrderBy(r => r.Name).ToList(),
            InReviews = inReviews.ToDictionary(kv => kv.Key, kv => kv.Value.Select(x => x.ReviewId).ToHashSet()),
            InReviewNames = inReviews.ToDictionary(kv => kv.Key, kv => kv.Value.Select(x => x.Name).OrderBy(x => x).ToList()),
        };
    }
}
