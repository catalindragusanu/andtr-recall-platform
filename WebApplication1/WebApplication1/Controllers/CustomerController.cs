using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Controllers;

/// <summary>
/// Customer pages: their projects, reviews shared with them, comments and the PDF report
/// (US-12, US-20 to US-24). Only reviews with an active share for the customer's organisation are returned.
/// </summary>
[Authorize(Roles = Roles.Customer)]
public class CustomerController(ICurrentActor actors, WorkspaceService ws, ReportService reports) : AppController(actors)
{
    /// <summary>The customer's projects, each with its shared reviews.</summary>
    public async Task<IActionResult> Index()
    {
        var a = await ActorAsync();
        if (a is null) return Forbid();
        return View(await ws.CustomerProjectsAsync(a));
    }

    public async Task<IActionResult> Project(int id)
    {
        var a = await ActorAsync();
        var p = a is null ? null : await ws.GetCustomerProjectAsync(a, id);
        return p is null ? NotFound() : View(p);
    }

    /// <summary>A shared review with notices and non-internal comments; unknown or unshared ids return 404.</summary>
    public async Task<IActionResult> Review(int id)
    {
        var a = await ActorAsync();
        var r = a is null ? null : await ws.GetSharedReviewAsync(a, id);
        return r is null ? NotFound() : View(r);
    }

    [HttpPost]
    public async Task<IActionResult> Comment(int id, int? noticeId, string? body)
    {
        if (Malformed) return BadRequest();
        var a = await ActorAsync();
        if (a is null) return Forbid();
        var r = await ws.AddCustomerCommentAsync(a, id, noticeId, body);
        if (r.Outcome == Outcome.NotFound) return NotFound();
        TempData[r.Ok ? "Success" : "Error"] = r.Message;
        return Redirect(Url.Action(nameof(Review), new { id }) + "#comments");
    }

    /// <summary>PDF of a shared review; internal notes and comments are already removed by WorkspaceService.</summary>
    public async Task<IActionResult> Pdf(int id)
    {
        var a = await ActorAsync();
        var r = a is null ? null : await ws.GetSharedReviewAsync(a, id);
        if (r is null) return NotFound();
        return File(reports.BuildPdf(r), "application/pdf", $"review-{id}.pdf");
    }
}
