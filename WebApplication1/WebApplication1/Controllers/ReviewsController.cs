using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApplication1.Data;
using WebApplication1.Models;
using WebApplication1.Models.ViewModels;
using WebApplication1.Services;

namespace WebApplication1.Controllers;

/// <summary>
/// The employee review editor: notices, status, notes, comments, sharing and the PDF report
/// (US-09, US-13 to US-19, US-25). Every rule is enforced in WorkspaceService.
/// </summary>
[Authorize(Roles = Roles.Employee)]
public class ReviewsController(ICurrentActor actors, WorkspaceService ws, ReportService reports, ApplicationDbContext db) : AppController(actors)
{
    // ---------- review lifecycle ----------

    [HttpPost]
    public async Task<IActionResult> Create(int projectId, string? name)
    {
        if (Malformed) return BadRequest();
        var a = await ActorRequiredAsync();
        var (r, review) = await ws.CreateReviewAsync(a, projectId, name);
        if (r.Outcome == Outcome.NotFound) return NotFound();
        if (!r.Ok) { TempData["Error"] = r.Message; return RedirectToAction("Details", "Projects", new { id = projectId }); }
        TempData["Success"] = "Review created.";
        return RedirectToAction(nameof(Details), new { id = review!.ReviewId });
    }

    public async Task<IActionResult> Details(int id)
    {
        var a = await ActorRequiredAsync();
        var review = await ws.GetEmployeeReviewAsync(a, id);
        return review is null ? NotFound() : View(review);
    }

    [HttpPost]
    public async Task<IActionResult> Rename(int id, string? name)
    {
        if (Malformed) return BadRequest();
        var r = await ws.RenameReviewAsync(await ActorRequiredAsync(), id, name);
        if (r.Outcome == Outcome.NotFound) return NotFound();
        TempData[r.Ok ? "Success" : "Error"] = r.Message;
        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>Marks the review Done or reopens it (US-15).</summary>
    [HttpPost]
    public async Task<IActionResult> Status(int id, bool done)
    {
        if (Malformed) return BadRequest();
        var r = await ws.SetStatusAsync(await ActorRequiredAsync(), id, done);
        if (r.Outcome == Outcome.NotFound) return NotFound();
        TempData[r.Ok ? "Success" : "Error"] = r.Message;
        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>Saves the customer-visible summary and the internal (employee-only) notes.</summary>
    [HttpPost]
    public async Task<IActionResult> Notes(int id, string? summary, string? internalNotes)
    {
        if (Malformed) return BadRequest();
        var r = await ws.SaveNotesAsync(await ActorRequiredAsync(), id, summary, internalNotes);
        if (r.Outcome == Outcome.NotFound) return NotFound();
        TempData[r.Ok ? "Success" : "Error"] = r.Message;
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------- notices in a review ----------

    [HttpPost]
    public async Task<IActionResult> AddNotice(int reviewId, int noticeId, string? returnUrl)
    {
        if (Malformed) return BadRequest();
        var a = await ActorRequiredAsync();
        var r = await ws.AddNoticeAsync(a, reviewId, noticeId);
        if (r.Outcome == Outcome.NotFound) return NotFound();
        TempData[r.Ok ? "Success" : "Error"] = r.Message;
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return RedirectToAction("Details", "Notices", new { id = noticeId });
    }

    /// <summary>Confirmation page before removing a notice, showing how many comments will go with it (US-14).</summary>
    [HttpGet]
    public async Task<IActionResult> ConfirmRemove(int reviewId, int noticeId)
    {
        var a = await ActorRequiredAsync();
        var review = await ws.GetEmployeeReviewAsync(a, reviewId);
        var link = review?.ReviewNotices.FirstOrDefault(x => x.NoticeId == noticeId);
        if (link is null) return NotFound();
        return View(new ConfirmRemoveViewModel { Link = link, CommentCount = review!.Comments.Count(c => c.NoticeId == noticeId) });
    }

    [HttpPost]
    public async Task<IActionResult> RemoveNotice(int reviewId, int noticeId)
    {
        if (Malformed) return BadRequest();
        var r = await ws.RemoveNoticeAsync(await ActorRequiredAsync(), reviewId, noticeId);
        if (r.Outcome == Outcome.NotFound) return NotFound();
        TempData[r.Ok ? "Success" : "Error"] = r.Message;
        return RedirectToAction(nameof(Details), new { id = reviewId });
    }

    // ---------- employee comments (US-16) ----------

    [HttpPost]
    public async Task<IActionResult> AddComment(int id, int? noticeId, string? body, bool shareWithCustomer)
    {
        if (Malformed) return BadRequest();
        var r = await ws.AddEmployeeCommentAsync(await ActorRequiredAsync(), id, noticeId, body, shareWithCustomer);
        if (r.Outcome == Outcome.NotFound) return NotFound();
        TempData[r.Ok ? "Success" : "Error"] = r.Message;
        return RedirectToComments(id);
    }

    [HttpPost]
    public async Task<IActionResult> EditComment(int id, int commentId, string? body, bool shareWithCustomer)
    {
        if (Malformed) return BadRequest();
        var r = await ws.EditEmployeeCommentAsync(await ActorRequiredAsync(), commentId, body, shareWithCustomer);
        if (r.Outcome == Outcome.NotFound) return NotFound();
        TempData[r.Ok ? "Success" : "Error"] = r.Message;
        return RedirectToComments(id);
    }

    [HttpPost]
    public async Task<IActionResult> DeleteComment(int id, int commentId)
    {
        if (Malformed) return BadRequest();
        var r = await ws.DeleteEmployeeCommentAsync(await ActorRequiredAsync(), commentId);
        if (r.Outcome == Outcome.NotFound) return NotFound();
        TempData[r.Ok ? "Success" : "Error"] = r.Message;
        return RedirectToComments(id);
    }

    private IActionResult RedirectToComments(int id) => Redirect(Url.Action(nameof(Details), new { id }) + "#comments");

    // ---------- sharing (US-18, US-19) ----------

    [HttpGet]
    public async Task<IActionResult> Share(int id)
    {
        var review = await ws.GetEmployeeReviewAsync(await ActorRequiredAsync(), id);
        return review is null ? NotFound() : View(review);
    }

    /// <summary>Shares the review with the project's customer once the employee ticks the confirmation box.</summary>
    [HttpPost]
    public async Task<IActionResult> Share(int id, bool confirm)
    {
        if (Malformed) return BadRequest();
        if (!confirm) { TempData["Error"] = "Tick the confirmation box to share."; return RedirectToAction(nameof(Share), new { id }); }
        var r = await ws.ShareAsync(await ActorRequiredAsync(), id);
        if (r.Outcome == Outcome.NotFound) return NotFound();
        TempData[r.Ok ? "Success" : "Error"] = r.Message;
        return RedirectToAction(nameof(Share), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Revoke(int id)
    {
        if (Malformed) return BadRequest();
        var r = await ws.RevokeAsync(await ActorRequiredAsync(), id);
        if (r.Outcome == Outcome.NotFound) return NotFound();
        TempData[r.Ok ? "Success" : "Error"] = r.Message;
        return RedirectToAction(nameof(Share), new { id });
    }

    // ---------- PDF report ----------

    /// <summary>Employee PDF download (US-25). Built from the customer-visible projection so the preview matches what customers get.</summary>
    public async Task<IActionResult> Pdf(int id)
    {
        var a = await ActorRequiredAsync();
        var review = await ws.GetEmployeeReviewAsync(a, id);
        if (review is null) return NotFound();
        db.ChangeTracker.Clear(); // projection below must never be persisted
        review.InternalNotes = null;
        review.Comments = review.Comments.Where(c => !c.IsInternal).ToList();
        return File(reports.BuildPdf(review), "application/pdf", $"review-{id}.pdf");
    }
}
