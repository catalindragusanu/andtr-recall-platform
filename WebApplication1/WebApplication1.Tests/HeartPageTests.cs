using System.Net;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Tests;

/// <summary>
/// The live watch heart-rate panel lives on one project (<see cref="LiveHeartMonitor.ProjectName"/>), shown only to
/// the project's creator. The old standalone /Heart page and its side-menu link are gone.
/// </summary>
public class HeartPageTests(AppFactory f) : IClassFixture<AppFactory>
{
    private Task<int> HeartProjectId() => f.WithDb(async db =>
    {
        var existing = await db.Projects.FirstOrDefaultAsync(p => p.Name == LiveHeartMonitor.ProjectName);
        if (existing != null) return existing.ProjectId;
        var acme = await db.Customers.FirstAsync(c => c.Name == LiveHeartMonitor.CustomerName);
        var emp1 = await db.Users.FirstAsync(u => u.Email == "employee1@andtr.test");
        var p = new Project { CustomerId = acme.CustomerId, Name = LiveHeartMonitor.ProjectName, DeviceDescription = LiveHeartMonitor.Description, CreatedByUserId = emp1.Id };
        db.Projects.Add(p);
        await db.SaveChangesAsync();
        return p.ProjectId;
    });

    [Fact]
    public async Task Standalone_heart_page_and_menu_link_are_gone()
    {
        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        Assert.Equal(HttpStatusCode.NotFound, (await emp.GetAsync("/Heart")).StatusCode);
        Assert.DoesNotContain("href=\"/Heart\"", await emp.GetStringAsync("/Projects"));
    }

    [Fact]
    public async Task Heart_project_shows_the_live_panel_and_animation_to_its_creator()
    {
        var id = await HeartProjectId();
        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        var html = await emp.GetStringAsync($"/Projects/Details/{id}");
        Assert.Contains("data-heart=\"connect\"", html);
        Assert.Contains("data-heart=\"ecg\"", html);
        Assert.Contains("data-heart=\"simulate\"", html);
        Assert.Contains("/js/heart-live.js", html);
        Assert.Contains("/js/heart-animation.js", html);
        Assert.DoesNotMatch(@"\sstyle\s*=", html);
        Assert.DoesNotMatch(@"\son[a-z]+\s*=", html);
        Assert.Equal(HttpStatusCode.OK, (await emp.GetAsync("/js/heart-live.js")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await emp.GetAsync("/js/heart-animation.js")).StatusCode);
        Assert.Contains("data-heart=\"heart3d\"", html);
        Assert.Contains("/js/heart-3d.js", html);
        Assert.Equal(HttpStatusCode.OK, (await emp.GetAsync("/js/heart-3d.js")).StatusCode);

        var dashboard = await emp.GetStringAsync("/Projects");
        Assert.Contains("Live heart monitor", dashboard);
    }

    [Fact]
    public async Task Other_projects_do_not_show_the_panel_and_other_employees_cannot_open_the_heart_project()
    {
        var id = await HeartProjectId();
        var other = await f.WithDb(db => db.Projects.Where(p => p.Name == "CardioPump X1").Select(p => p.ProjectId).FirstAsync());
        var emp = await Http.LoginAsync(f, "employee1@andtr.test");
        Assert.DoesNotContain("data-heart=\"connect\"", await emp.GetStringAsync($"/Projects/Details/{other}"));

        var emp2 = await Http.LoginAsync(f, "employee2@andtr.test");
        Assert.Equal(HttpStatusCode.NotFound, (await emp2.GetAsync($"/Projects/Details/{id}")).StatusCode);
    }
}
