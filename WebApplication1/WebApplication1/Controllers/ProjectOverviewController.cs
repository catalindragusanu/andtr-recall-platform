using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Controllers;

/// <summary>
/// Live data for the project-overview pop-up (employee dashboard and customer projects page).
/// Employees see the reviews they can open; customers see only reviews shared with them and never internal comments.
/// The response carries a content-hash ETag, so the pop-up's polling gets 304 (no body) until something changes.
/// Activity items say what happened and where, never comment text or internal notes.
/// </summary>
[Authorize(Roles = Roles.Employee + "," + Roles.Customer)]
public sealed class ProjectOverviewController(ICurrentActor actors, WorkspaceService workspace) : AppController(actors)
{
    public const int ActivityLimit = 8;
    public const int FirmLimit = 5;

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(int id, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync();
        if (actor is null) return Forbid();
        var project = await workspace.GetProjectOverviewAsync(actor, id, cancellationToken);
        if (project is null) return NotFound();

        var reviews = project.Reviews.OrderByDescending(r => r.CreatedAt).ThenBy(r => r.ReviewId).ToList();
        var notices = reviews.SelectMany(r => r.ReviewNotices).DistinctBy(n => n.NoticeId).ToList();
        var classes = notices.ToLookup(n => n.Notice!.RecallClass switch
        {
            "1" => "Class I",
            "2" => "Class II",
            "3" => "Class III",
            _ => "Unclassified"
        });
        string[] labels = ["Class I", "Class II", "Class III", "Unclassified"];
        var risk = RiskProfile.From(notices.Select(n => n.Notice));

        var payload = new
        {
            project.Name,
            Description = project.DeviceDescription,
            InProgress = reviews.Count(r => r.Status == ReviewStatus.InProgress),
            Done = reviews.Count(r => r.Status == ReviewStatus.Done),
            Shared = reviews.Count(r => r.Shares.Count > 0),
            Notices = notices.Count,
            Comments = reviews.Sum(r => r.Comments.Count),
            Risk = new { risk.Level, risk.Explanation, Percent = risk.GaugePercent },
            Classes = labels.Select(label => new { Label = label, Count = classes[label].Count() }),
            Years = notices.Where(n => n.Notice!.CenterClassificationDate != null)
                .GroupBy(n => n.Notice!.CenterClassificationDate!.Value.Year).OrderBy(g => g.Key)
                .Select(g => new { Year = g.Key, Count = g.Count() }),
            Firms = notices.Where(n => !string.IsNullOrWhiteSpace(n.Notice!.FirmName))
                .GroupBy(n => n.Notice!.FirmName!.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(g => new { Name = g.First().Notice!.FirmName!.Trim(), Count = g.Count() })
                .OrderByDescending(f => f.Count).ThenBy(f => f.Name, StringComparer.Ordinal).Take(FirmLimit),
            Activity = reviews.SelectMany(ActivityFor)
                .OrderByDescending(a => a.At).ThenBy(a => a.Review, StringComparer.Ordinal).Take(ActivityLimit),
            Reviews = reviews.Select(r => new
            {
                r.Name, r.Status,
                Notices = r.ReviewNotices.Count,
                Url = actor.IsEmployee
                    ? Url.Action("Details", "Reviews", new { id = r.ReviewId })
                    : Url.Action("Review", "Customer", new { id = r.ReviewId })
            })
        };

        var json = JsonSerializer.Serialize(payload, JsonSerializerOptions.Web);
        var etag = "\"" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)), 0, 12).ToLowerInvariant() + "\"";
        Response.Headers.ETag = etag;
        if (Request.Headers.IfNoneMatch.Any(v => v == etag)) return StatusCode(StatusCodes.Status304NotModified);
        return Content(json, "application/json; charset=utf-8");
    }

    private sealed record Activity(string Label, string Review, DateTime At, string Kind);

    private static IEnumerable<Activity> ActivityFor(Review review)
    {
        yield return new("Review created", review.Name, review.CreatedAt, "created");
        if (review.CompletedAt is { } completed)
            yield return new("Review completed", review.Name, completed, "done");
        foreach (var share in review.Shares)
            yield return new("Review shared", review.Name, share.GrantedAt, "share");
        foreach (var link in review.ReviewNotices)
            yield return new($"Notice {link.Notice!.RecallNumber} added", review.Name, link.AddedAt, "notice");
        foreach (var comment in review.Comments)
        {
            var on = comment.Notice?.RecallNumber is { } number ? $" on {number}" : "";
            var label = comment.Author?.CustomerId != null ? "Customer comment" : comment.IsInternal ? "Internal comment" : "Comment";
            yield return new(label + on, review.Name, comment.CreatedAt, comment.Author?.CustomerId != null ? "customer" : "comment");
        }
    }
}
