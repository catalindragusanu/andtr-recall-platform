using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1.Data;

/// <summary>
/// Creates roles always; creates labelled DEMO identities and sample projects only when Seed:Demo is true
/// (Development by default). With Seed:RichDemo also true, <see cref="RichDemoSeeder"/> adds a larger, realistic data set
/// for manual testing. The demo password comes from configuration, never from code.
/// </summary>
public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider sp, IConfiguration config, string contentRoot, ILogger logger)
    {
        var db = sp.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync();

        var roles = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var r in new[] { Roles.Employee, Roles.Customer })
            if (!await roles.RoleExistsAsync(r)) await roles.CreateAsync(new IdentityRole(r));

        if (config.GetValue("Import:OnStartup", true))
        {
            var file = Path.Combine(contentRoot, "Data", "SeedData", "fda-notices.json");
            if (File.Exists(file))
            {
                const string label = "fda-notices.json (historical converted JSON; original FDAdataset.xlsx not verified)";
                try
                {
                    logger.LogInformation("Catalogue import: {Result}", await new CatalogImporter(db).ImportFileAsync(file, label));
                }
                catch (DbUpdateException)
                {
                    // Another instance imported at the same moment (unique SourceKey). Reload and retry once.
                    db.ChangeTracker.Clear();
                    logger.LogInformation("Catalogue import (retry): {Result}", await new CatalogImporter(db).ImportFileAsync(file, label));
                }
            }
        }

        if (!config.GetValue("Seed:Demo", false)) return;
        var password = config["Seed:DemoPassword"];
        if (string.IsNullOrEmpty(password)) { logger.LogWarning("Seed:Demo is on but Seed:DemoPassword is empty; skipping demo users."); return; }

        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        async Task<ApplicationUser> EnsureUser(string email, string name, string role, int? customerId = null)
        {
            var u = await users.FindByEmailAsync(email);
            if (u is null)
            {
                u = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = name, CustomerId = customerId, EmployeeRequested = role == Roles.Employee };
                var created = await users.CreateAsync(u, password);
                if (!created.Succeeded) throw new InvalidOperationException(string.Join("; ", created.Errors.Select(e => e.Description)));
                if (role != "") await users.AddToRoleAsync(u, role);
            }
            return u;
        }

        async Task<Customer> EnsureCustomer(string name)
        {
            var c = await db.Customers.FirstOrDefaultAsync(x => x.Name == name);
            if (c is null) { c = new Customer { Name = name }; db.Customers.Add(c); await db.SaveChangesAsync(); }
            return c;
        }

        var emp1 = await EnsureUser("employee1@andtr.test", "Erin Employee (demo)", Roles.Employee);
        await EnsureUser("employee2@andtr.test", "Eli Employee (demo)", Roles.Employee);
        var acme = await EnsureCustomer("Acme Cardio Ltd (demo)");
        var beta = await EnsureCustomer("Beta Ortho Ltd (demo)");
        await EnsureUser("alice@acme.test", "Alice Acme (demo)", Roles.Customer, acme.CustomerId);
        await EnsureUser("bob@beta.test", "Bob Beta (demo)", Roles.Customer, beta.CustomerId);

        if (!await db.Projects.AnyAsync())
        {
            var p1 = new Project { CustomerId = acme.CustomerId, Name = "CardioPump X1", DeviceDescription = "Cardiopulmonary bypass delivery set (demo project)", CreatedByUserId = emp1.Id };
            var p2 = new Project { CustomerId = beta.CustomerId, Name = "OrthoScrew S2", DeviceDescription = "Orthopaedic bone screw system (demo project)", CreatedByUserId = emp1.Id };
            db.Projects.AddRange(p1, p2);
            await db.SaveChangesAsync();
            var review = new Review { ProjectId = p1.ProjectId, Name = "Initial recall review", OwnerId = emp1.Id, Summary = "Several relevant recalls involve bypass delivery sets; see notices below." , InternalNotes = "INTERNAL: pricing sensitivity - do not disclose."};
            db.Reviews.Add(review);
            await db.SaveChangesAsync();
            foreach (var n in await db.Notices.OrderBy(n => n.NoticeId).Take(3).ToListAsync())
                db.ReviewNotices.Add(new ReviewNotice { ReviewId = review.ReviewId, NoticeId = n.NoticeId, AddedByUserId = emp1.Id });
            await db.SaveChangesAsync();
        }

        if (!config.GetValue("Seed:RichDemo", false)) return;

        // Self-registered employee accounts waiting for approval: no role, EmployeeRequested = true.
        async Task EnsurePending(string email, string name)
        {
            if (await users.FindByEmailAsync(email) is not null) return;
            var u = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = name, EmployeeRequested = true };
            var created = await users.CreateAsync(u, password);
            if (!created.Succeeded) throw new InvalidOperationException(string.Join("; ", created.Errors.Select(e => e.Description)));
        }

        await RichDemoSeeder.SeedAsync(db,
            (email, name, role, customerId) => EnsureUser(email, name, role, customerId),
            EnsureCustomer, EnsurePending, logger);
        await MoreDemoSeeder.SeedAsync(db,
            (email, name, role, customerId) => EnsureUser(email, name, role, customerId),
            EnsureCustomer, logger);
        await RichDemoSeeder.SeedProjectExamplesAsync(db, emp1, acme, beta, logger);
        await ExtraDemoProjectsSeeder.SeedAsync(db,
            (email, name, role, customerId) => EnsureUser(email, name, role, customerId),
            EnsureCustomer, logger);

        // The project that carries the live watch heart-rate panel (see LiveHeartMonitor). Created once, owned by employee1.
        var heartCustomer = await EnsureCustomer(LiveHeartMonitor.CustomerName);
        if (!await db.Projects.AnyAsync(p => p.Name == LiveHeartMonitor.ProjectName && p.CustomerId == heartCustomer.CustomerId))
        {
            db.Projects.Add(new Project
            {
                CustomerId = heartCustomer.CustomerId, Name = LiveHeartMonitor.ProjectName,
                DeviceDescription = LiveHeartMonitor.Description, CreatedByUserId = emp1.Id,
            });
            await db.SaveChangesAsync();
        }
    }
}
