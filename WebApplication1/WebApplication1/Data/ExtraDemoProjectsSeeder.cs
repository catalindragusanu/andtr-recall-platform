using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;

namespace WebApplication1.Data;

/// <summary>
/// Third batch of clearly labelled demo projects (Seed:RichDemo, Development only). Like <see cref="MoreDemoSeeder"/>
/// it has its own marker project, so it also lands in databases seeded before it existed. Ten projects across all
/// customers with a mix of risk levels (High, Elevated, Low and none), review states, shares and discussions.
/// </summary>
public static class ExtraDemoProjectsSeeder
{
    public const string MarkerProject = "CardioTherm CT-3";

    public static async Task SeedAsync(
        ApplicationDbContext db,
        Func<string, string, string, int?, Task<ApplicationUser>> ensureUser,
        Func<string, Task<Customer>> ensureCustomer,
        ILogger logger)
    {
        if (await db.Projects.AnyAsync(p => p.Name == MarkerProject)) return;
        if (!await db.Notices.AnyAsync()) { logger.LogWarning("Third demo batch skipped: the notice catalogue is empty."); return; }

        await using var tx = await db.Database.BeginTransactionAsync();
        var b = new Builder(db, DateTime.UtcNow);

        var emp1 = await ensureUser("employee1@andtr.test", "Erin Employee (demo)", Roles.Employee, null);
        var emp2 = await ensureUser("employee2@andtr.test", "Eli Employee (demo)", Roles.Employee, null);

        var acme = await ensureCustomer("Acme Cardio Ltd (demo)");
        var beta = await ensureCustomer("Beta Ortho Ltd (demo)");
        var gamma = await ensureCustomer("Gamma Respiratory Ltd (demo)");
        var delta = await ensureCustomer("Delta Anaesthesia Ltd (demo)");
        var epsilon = await ensureCustomer("Epsilon Pacing Ltd (demo)");
        var theta = await ensureCustomer("Theta Surgical Ltd (demo)");

        var alice = await ensureUser("alice@acme.test", "Alice Acme (demo)", Roles.Customer, acme.CustomerId);
        var bob = await ensureUser("bob@beta.test", "Bob Beta (demo)", Roles.Customer, beta.CustomerId);
        var carol = await ensureUser("carol@gamma.test", "Carol Gamma (demo)", Roles.Customer, gamma.CustomerId);
        var dan = await ensureUser("dan@delta.test", "Dan Delta (demo)", Roles.Customer, delta.CustomerId);
        var eve = await ensureUser("eve@epsilon.test", "Eve Epsilon (demo)", Roles.Customer, epsilon.CustomerId);

        // 1. Acme: Low (the only Class III heat-exchanger notice), Done.
        var ct = await b.Project(acme, MarkerProject, "Compact heater-cooler for paediatric bypass (demo project).", emp1, 64);
        await b.Review(ct, "Heater-cooler Class III check", emp1, 60, await b.Notices("HEAT-EXCHANGER", 3, recallClass: "3"),
            summary: "Only one Class III recall matches; it concerned labelling. Low risk.", done: true);

        // 2. Acme: High (Class I autotransfusion recalls), shared, discussion.
        var bs = await b.Project(acme, "BloodSave BS-9", "High-throughput autotransfusion system for trauma surgery (demo project).", emp1, 27);
        var bsNotices = (await b.Notices("AUTOTRANSFUSION", 2, recallClass: "1")).Concat(await b.Notices("AUTOTRANSFUSION", 4, recallClass: "2", skip: 10)).ToList();
        var bsReview = await b.Review(bs, "Trauma autotransfusion recall review", emp1, 25, bsNotices,
            summary: "Two Class I recalls on comparable systems, both related to air embolism risk.");
        b.Share(bsReview, acme, emp1, 18);
        b.Comment(bsReview, alice, "Does the BS-9 air detector address the Class I cases?", b.First(bsNotices), hoursAfterCreate: 120);
        b.Comment(bsReview, emp1, "Yes for one of them; the second was a software timing fault. Details to follow.", b.First(bsNotices), hoursAfterCreate: 126);

        // 3. Beta: Elevated, Done and shared.
        var h4 = await b.Project(beta, "HumeroFix H4", "Humeral intramedullary nail system (demo project).", emp1, 58);
        var h4Review = await b.Review(h4, "Humeral nail recall scan", emp1, 55, await b.Notices("NAIL, FIXATION", 5, skip: 4),
            summary: "Class II recalls only: breakage at the locking holes and packaging sterility.", done: true);
        b.Share(h4Review, beta, emp1, 48);
        b.Comment(h4Review, bob, "Thanks, our locking-hole design differs, we will note it in the risk file.", hoursAfterCreate: 180);

        // 4. Beta: Elevated, shared then access withdrawn.
        var f3 = await b.Project(beta, "ElbowFlex F3", "Semi-constrained elbow with modular stems (demo project).", emp1, 22);
        var f3Review = await b.Review(f3, "Modular elbow comparison", emp1, 20, await b.Notices("ELBOW, SEMI", 5, skip: 6),
            internalNotes: "INTERNAL: shared before the summary was written, access withdrawn.");
        b.Share(f3Review, beta, emp1, 16, revokedDaysAgo: 15);

        // 5. Gamma: Low (Class III tracheostomy recalls).
        var a6 = await b.Project(gamma, "AirTrach A6", "Fenestrated tracheostomy tube (demo project).", emp1, 14);
        await b.Review(a6, "Class III tracheostomy recalls", emp1, 13, await b.Notices("TRACHEOSTOMY", 3, recallClass: "3"),
            summary: "Only minor Class III issues (labelling) for comparable tubes.");

        // 6. Gamma: Elevated, customer discussion.
        var s8 = await b.Project(gamma, "SealCuff S8", "Low-pressure tracheal tube cuff (demo project).", emp1, 36);
        var s8Notices = await b.Notices("CUFF, TRACHEAL", 5, skip: 8);
        var s8Review = await b.Review(s8, "Cuff integrity review", emp1, 34, s8Notices,
            summary: "Cuff tears and inflation-line leaks are the common Class II recall reasons.");
        b.Share(s8Review, gamma, emp1, 26);
        b.Comment(s8Review, carol, "Our cuff wall is thicker than the recalled ones. Does that help?", b.First(s8Notices), hoursAfterCreate: 90);
        b.Comment(s8Review, emp1, "It helps against tears, not against inflation-line leaks.", b.First(s8Notices), hoursAfterCreate: 98);

        // 7. Delta: High (Class I alarm recalls), shared, two reviews.
        var b12 = await b.Project(delta, "AnaesthesiaStation B12", "Anaesthesia workstation with integrated monitoring (demo project).", emp1, 44);
        var b12Alarms = await b.Notices("GAS-MACHINE", 6, recallClass: "1", reasonLike: "alarm");
        if (b12Alarms.Count == 0) b12Alarms = await b.Notices("GAS-MACHINE", 6, recallClass: "1", skip: 10);
        var b12Review = await b.Review(b12, "Alarm-related Class I recalls", emp1, 42, b12Alarms,
            summary: "Class I recalls where alarms failed to sound or were delayed.", done: true);
        b.Share(b12Review, delta, emp1, 35);
        b.Comment(b12Review, dan, "Please include the alarm latency figures in the next version.", hoursAfterCreate: 200);
        await b.Review(b12, "Monitoring integration follow-up", emp1, 7, await b.Notices("GAS-MACHINE", 4, recallClass: "2", skip: 30));

        // 8. Delta: Elevated, owned by employee2 (not visible to employee1).
        var gp = await b.Project(delta, "GasPilot GP-1", "Anaesthesia gas delivery module (demo project, owned by employee2).", emp2, 19);
        var gpLeaks = await b.Notices("GAS-MACHINE", 5, recallClass: "2", reasonLike: "leak");
        await b.Review(gp, "Gas leak recall review", emp2, 18, gpLeaks.Count > 0 ? gpLeaks : await b.Notices("GAS-MACHINE", 5, recallClass: "2", skip: 40));

        // 9. Epsilon: Elevated (Class II only), Done and shared.
        var l1 = await b.Project(epsilon, "PaceLink L1", "Temporary external pacing lead set (demo project).", emp1, 31);
        var l1Review = await b.Review(l1, "Pacing lead Class II review", emp1, 29, await b.Notices("PACEMAKER", 5, recallClass: "2", skip: 3),
            summary: "Connector and lead-fracture recalls, all Class II.", done: true);
        b.Share(l1Review, epsilon, emp1, 22);
        b.Comment(l1Review, eve, "Clear summary, thank you.", hoursAfterCreate: 160);

        // 10. Theta: new project with no reviews yet (risk: none).
        await b.Project(theta, "WoundLock W2", "Absorbable wound closure strip (demo project, no reviews yet).", emp1, 2);

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        logger.LogInformation("Third demo batch created ({Marker}).", MarkerProject);
    }

    private sealed class Builder(ApplicationDbContext db, DateTime now)
    {
        public int? First(List<int> ids) => ids.Count > 0 ? ids[0] : null;

        public async Task<List<int>> Notices(string product, int take, string? recallClass = null, string? reasonLike = null, int skip = 0)
        {
            var q = db.Notices.AsNoTracking().Where(n => n.ProductCodeName != null && EF.Functions.Like(n.ProductCodeName, $"%{product}%"));
            if (recallClass is not null) q = q.Where(n => n.RecallClass == recallClass);
            if (reasonLike is not null) q = q.Where(n => n.ManufacturerRecallReason != null && EF.Functions.Like(n.ManufacturerRecallReason, $"%{reasonLike}%"));
            return await q.OrderByDescending(n => n.CenterClassificationDate).ThenBy(n => n.NoticeId).Select(n => n.NoticeId).Skip(skip).Take(take).ToListAsync();
        }

        public async Task<Project> Project(Customer c, string name, string description, ApplicationUser by, int daysAgo)
        {
            var p = new Project { CustomerId = c.CustomerId, Name = name, DeviceDescription = description, CreatedByUserId = by.Id, CreatedAt = now.AddDays(-daysAgo) };
            db.Projects.Add(p);
            await db.SaveChangesAsync();
            return p;
        }

        public async Task<Review> Review(Project p, string name, ApplicationUser owner, int daysAgo, List<int> noticeIds,
            string? summary = null, string? internalNotes = null, bool done = false)
        {
            var r = new Review
            {
                ProjectId = p.ProjectId, Name = name, OwnerId = owner.Id, CreatedAt = now.AddDays(-daysAgo),
                Summary = summary, InternalNotes = internalNotes,
                Status = done ? ReviewStatus.Done : ReviewStatus.InProgress,
                CompletedAt = done ? now.AddDays(-Math.Max(0, daysAgo - 4)) : null,
            };
            db.Reviews.Add(r);
            await db.SaveChangesAsync();
            var i = 0;
            foreach (var id in noticeIds.Distinct())
                db.ReviewNotices.Add(new ReviewNotice { ReviewId = r.ReviewId, NoticeId = id, AddedByUserId = owner.Id, AddedAt = r.CreatedAt.AddHours(3 * ++i) });
            await db.SaveChangesAsync();
            return r;
        }

        public void Comment(Review r, ApplicationUser author, string body, int? noticeId = null, bool isInternal = false, int hoursAfterCreate = 24) =>
            db.Comments.Add(new Comment
            {
                ReviewId = r.ReviewId, NoticeId = noticeId, AuthorId = author.Id, Body = body,
                IsInternal = isInternal, CreatedAt = r.CreatedAt.AddHours(hoursAfterCreate),
            });

        public void Share(Review r, Customer c, ApplicationUser by, int daysAgo, int? revokedDaysAgo = null) =>
            db.ReviewShares.Add(new ReviewShare
            {
                ReviewId = r.ReviewId, CustomerId = c.CustomerId, GrantedByUserId = by.Id, GrantedAt = now.AddDays(-daysAgo),
                RevokedAt = revokedDaysAgo is { } d ? now.AddDays(-d) : null, RevokedByUserId = revokedDaysAgo is null ? null : by.Id,
            });
    }
}
