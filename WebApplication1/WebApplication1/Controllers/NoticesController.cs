using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Models;
using WebApplication1.Models.ViewModels;
using WebApplication1.Services;

namespace WebApplication1.Controllers;

/// <summary>
/// Employee search of the FDA notice dataset (US-05, US-06, US-07) and the notice details page (US-08, US-09).
/// </summary>
[Authorize(Roles = Roles.Employee)]
public class NoticesController(ICurrentActor actors, NoticeSearchService search, ApplicationDbContext db, WorkspaceService ws, SimilarityService similar) : AppController(actors)
{
    /// <summary>Search with typo tolerance, filters, sorting and paging; all handled by NoticeSearchService.</summary>
    /// <param name="reviewId">Optional "active review": results get a one-click Add button for it (WF-02).</param>
    public async Task<IActionResult> Index([Bind(Prefix = "")] NoticeSearchQuery query, int? reviewId)
    {
        var a = await ActorRequiredAsync();
        var result = await search.SearchAsync(query);
        var open = await OpenReviews(a)
            .OrderBy(r => r.Project!.Customer!.Name).ThenBy(r => r.Project!.Name).ThenBy(r => r.Name).ToListAsync();
        // An id that is not one of the employee's open reviews is ignored rather than trusted.
        var active = reviewId is { } rid ? open.FirstOrDefault(r => r.ReviewId == rid) : null;
        var pageIds = result.Items.Select(n => n.NoticeId).ToList();
        var inActive = active is null ? [] : (await db.ReviewNotices
            .Where(rn => rn.ReviewId == active.ReviewId && pageIds.Contains(rn.NoticeId)).Select(rn => rn.NoticeId).ToListAsync()).ToHashSet();
        return View(new NoticeSearchViewModel
        {
            Query = query, Result = result, Terms = NoticeSearchService.Tokens(query.Q),
            OpenReviews = open, ActiveReview = active, InActiveReview = inActive,
        });
    }

    /// <summary>Full notice details plus the employee's open reviews it can be added to.</summary>
    public async Task<IActionResult> Details(int id, string? back)
    {
        var a = await ActorRequiredAsync();
        var n = await db.Notices.AsNoTracking().FirstOrDefaultAsync(x => x.NoticeId == id);
        if (n is null) return NotFound();
        var reviews = await OpenReviews(a)
            .OrderBy(r => r.Project!.Name).ThenBy(r => r.Name).ToListAsync();
        var inReviews = await db.ReviewNotices.Where(rn => rn.NoticeId == id).Select(rn => rn.ReviewId).ToListAsync();
        var model = new NoticeDetailsViewModel
        {
            Notice = n, Reviews = reviews, InReviewIds = inReviews,
            Back = !string.IsNullOrEmpty(back) && Url.IsLocalUrl(back) ? back : Url.Action("Index", "Notices"),
        };
        ViewData[SimilarNoticesViewModel.Key] = new SimilarNoticesViewModel { Items = await similar.SimilarAsync(n), Back = model.Back };
        return View(model);
    }

    private IQueryable<Review> OpenReviews(Actor actor) => ws.EmployeeReviews(actor).AsNoTracking()
        .Where(r => r.Status != ReviewStatus.Done).Include(r => r.Project!).ThenInclude(p => p.Customer);
}
