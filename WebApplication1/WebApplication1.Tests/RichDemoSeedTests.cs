using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using WebApplication1.Data;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Tests;
/// <summary>Boots the app with Seed:RichDemo on, in its own database.</summary>
public class RichDemoFactory : AppFactory
{
    public RichDemoFactory() => Extra["Seed:RichDemo"] = "true";
}

public class RichDemoSeedTests(RichDemoFactory f) : IClassFixture<RichDemoFactory>
{
    [Fact]
    public async Task Rich_demo_data_covers_every_state_and_is_created_once()
    {
        var counts = await f.WithDb(async db => new
        {
            Projects = await db.Projects.CountAsync(),
            Reviews = await db.Reviews.CountAsync(),
            Done = await db.Reviews.CountAsync(r => r.Status == ReviewStatus.Done),
            Active = await db.ReviewShares.CountAsync(s => s.RevokedAt == null),
            Revoked = await db.ReviewShares.CountAsync(s => s.RevokedAt != null),
            Internal = await db.Comments.CountAsync(c => c.IsInternal),
            CustomerComments = await db.Comments.CountAsync(c => c.Author!.CustomerId != null),
            Pending = await db.Users.CountAsync(u => u.EmployeeRequested && !db.UserRoles.Any(ur => ur.UserId == u.Id)),
            Customers = await db.Customers.CountAsync(),
        });
        Assert.True(counts.Projects >= 9);
        Assert.True(counts.Reviews >= 11);
        Assert.True(counts.Done >= 3);
        Assert.True(counts.Active >= 5);
        Assert.True(counts.Revoked >= 1);
        Assert.True(counts.Internal >= 2);
        Assert.True(counts.CustomerComments >= 5);
        Assert.True(counts.Pending >= 2);
        Assert.True(counts.Customers >= 6);

        // Every comment that targets a notice targets a notice that is in that review
        Assert.Equal(0, await f.WithDb(db => db.Comments.CountAsync(c => c.NoticeId != null
            && !db.ReviewNotices.Any(rn => rn.ReviewId == c.ReviewId && rn.NoticeId == c.NoticeId))));

        // Running the seeder again changes nothing
        using (var scope = f.Services.CreateScope())
        {
            var cfg = scope.ServiceProvider.GetRequiredService<IConfiguration>();
            await DbSeeder.SeedAsync(scope.ServiceProvider, cfg, Path.GetTempPath(), NullLogger.Instance);
        }
        Assert.Equal(counts.Projects, await f.WithDb(db => db.Projects.CountAsync()));
        Assert.Equal(counts.Reviews, await f.WithDb(db => db.Reviews.CountAsync()));
    }

    [Fact]
    public async Task Customers_see_only_their_shared_reviews_and_no_internal_text_in_the_rich_data()
    {
        var carol = await Http.LoginAsync(f, "carol@gamma.test");
        var list = await carol.GetStringAsync("/Customer");
        Assert.Contains("TrachCuff T5", list);
        Assert.Contains("Cuff leak review", list);
        Assert.DoesNotContain("Ventilator first look", list);   // not shared
        Assert.DoesNotContain("Acme", list);

        var alice = await Http.LoginAsync(f, "alice@acme.test");
        var hxId = await f.WithDb(db => db.Reviews.Where(r => r.Name == "Heat exchanger recall scan").Select(r => r.ReviewId).FirstAsync());
        var html = await alice.GetStringAsync($"/Customer/Review/{hxId}");
        Assert.DoesNotContain("INTERNAL", html);
        Assert.DoesNotContain("material change or a process change", html);   // internal employee comment

        var revokedId = await f.WithDb(db => db.Reviews.Where(r => r.Name == "Autotransfusion risk review").Select(r => r.ReviewId).FirstAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await alice.GetAsync($"/Customer/Review/{revokedId}")).StatusCode);
    }
}
