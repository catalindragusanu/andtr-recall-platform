using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Data;
using WebApplication1.Models.ViewModels;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Controllers;

/// <summary>
/// Landing page, privacy page and error pages. Signed-in users are sent to the dashboard for their role (US-01).
/// </summary>
public class HomeController(ICurrentActor actors, ApplicationDbContext db) : AppController(actors)
{
    /// <summary>Welcome page for visitors; employees go to Projects, customers to My projects, pending accounts to Pending.</summary>
    public async Task<IActionResult> Index()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            var a = await ActorAsync();
            if (a is { IsEmployee: true }) return RedirectToAction("Index", "Projects");
            if (a is not null) return RedirectToAction("Index", "Customer");
            return RedirectToAction("Pending", "Account");
        }
        // Only aggregate figures about the public FDA dataset are shown to visitors.
        var byClass = await db.Notices.AsNoTracking().GroupBy(n => n.RecallClass).Select(g => new { g.Key, Count = g.Count() }).ToListAsync();
        int C(string k) => byClass.FirstOrDefault(x => x.Key == k)?.Count ?? 0;
        var firms = await db.Notices.AsNoTracking().Where(n => n.FirmName != null).Select(n => n.FirmName).Distinct().CountAsync();
        var first = await db.Notices.AsNoTracking().MinAsync(n => n.CenterClassificationDate);
        var last = await db.Notices.AsNoTracking().MaxAsync(n => n.CenterClassificationDate);
        return View(new LandingViewModel(byClass.Sum(x => x.Count), C("1"), C("2"), C("3"), firms, first?.Year, last?.Year));
    }

    public IActionResult Privacy() => View();

    /// <summary>Unhandled exception page (production only).</summary>
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });

    /// <summary>
    /// Re-executed by UseStatusCodePagesWithReExecute for empty 4xx/5xx responses. Any verb is accepted (a failed POST is
    /// re-executed as a POST) and the antiforgery check is skipped because nothing is changed here.
    /// </summary>
    [AllowAnonymous, IgnoreAntiforgeryToken]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Status(int code)
    {
        Response.StatusCode = code is >= 400 and <= 599 ? code : 404;
        return View(Response.StatusCode);
    }
}
