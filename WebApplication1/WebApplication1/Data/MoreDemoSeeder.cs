using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;

namespace WebApplication1.Data;

/// <summary>
/// A second batch of clearly labelled demo projects (Seed:RichDemo, Development only), added on top of
/// <see cref="RichDemoSeeder"/>. It has its own marker project, so it also lands in databases that were seeded
/// before this batch existed. Projects cover every risk level (Class I → High, Class II → Elevated, Class III → Low),
/// every review state, shared/revoked access and customer discussions, so the dashboard and live overview have variety.
/// </summary>
public static class MoreDemoSeeder
{
    public const string MarkerProject = "PerfusionGuard PG-5";

    public static async Task SeedAsync(
        ApplicationDbContext db,
        Func<string, string, string, int?, Task<ApplicationUser>> ensureUser,
        Func<string, Task<Customer>> ensureCustomer,
        ILogger logger)
    {
        if (await db.Projects.AnyAsync(p => p.Name == MarkerProject)) return;
        if (!await db.Notices.AnyAsync()) { logger.LogWarning("Extra demo projects skipped: the notice catalogue is empty."); return; }

        var now = DateTime.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync();

        var emp1 = await ensureUser("employee1@andtr.test", "Erin Employee (demo)", Roles.Employee, null);
        var emp2 = await ensureUser("employee2@andtr.test", "Eli Employee (demo)", Roles.Employee, null);
        var emp3 = await ensureUser("employee3@andtr.test", "Esme Employee (demo)", Roles.Employee, null);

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
        var tara = await ensureUser("tara@theta.test", "Tara Theta (demo)", Roles.Customer, theta.CustomerId);

        async Task<List<int>> Notices(string product, int take, string? recallClass = null, string? reasonLike = null, int skip = 0)
        {
            var q = db.Notices.AsNoTracking().Where(n => n.ProductCodeName != null && EF.Functions.Like(n.ProductCodeName, $"%{product}%"));
            if (recallClass is not null) q = q.Where(n => n.RecallClass == recallClass);
            if (reasonLike is not null) q = q.Where(n => n.ManufacturerRecallReason != null && EF.Functions.Like(n.ManufacturerRecallReason, $"%{reasonLike}%"));
            return await q.OrderByDescending(n => n.CenterClassificationDate).ThenBy(n => n.NoticeId).Select(n => n.NoticeId).Skip(skip).Take(take).ToListAsync();
        }

        async Task<Project> NewProject(Customer c, string name, string description, ApplicationUser by, int daysAgo)
        {
            var p = new Project { CustomerId = c.CustomerId, Name = name, DeviceDescription = description, CreatedByUserId = by.Id, CreatedAt = now.AddDays(-daysAgo) };
            db.Projects.Add(p);
            await db.SaveChangesAsync();
            return p;
        }

        async Task<Review> NewReview(Project p, string name, ApplicationUser owner, int daysAgo, List<int> noticeIds,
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

        void Comment(Review r, ApplicationUser author, string body, int? noticeId = null, bool isInternal = false, int hoursAfterCreate = 24) =>
            db.Comments.Add(new Comment
            {
                ReviewId = r.ReviewId, NoticeId = noticeId, AuthorId = author.Id, Body = body,
                IsInternal = isInternal, CreatedAt = r.CreatedAt.AddHours(hoursAfterCreate),
            });

        void Share(Review r, Customer c, ApplicationUser by, int daysAgo, int? revokedDaysAgo = null) =>
            db.ReviewShares.Add(new ReviewShare
            {
                ReviewId = r.ReviewId, CustomerId = c.CustomerId, GrantedByUserId = by.Id, GrantedAt = now.AddDays(-daysAgo),
                RevokedAt = revokedDaysAgo is { } d ? now.AddDays(-d) : null, RevokedByUserId = revokedDaysAgo is null ? null : by.Id,
            });

        int? First(List<int> ids) => ids.Count > 0 ? ids[0] : null;

        // ---------- Acme Cardio: Elevated, shared, active discussion ----------
        var pg = await NewProject(acme, MarkerProject, "Heat exchanger with integrated arterial filter for bypass circuits (demo project).", emp1, 21);
        var pgLeaks = await Notices("HEAT-EXCHANGER", 6, reasonLike: "leak");
        if (pgLeaks.Count == 0) pgLeaks = await Notices("HEAT-EXCHANGER", 6, skip: 5);
        var pgReview = await NewReview(pg, "Water-path leak analysis", emp1, 19, pgLeaks,
            summary: "Leaks between the water and blood paths drive most comparable recalls. Design review of the PG-5 seals is under way.");
        Comment(pgReview, emp1, "Two of these leaks only appeared after repeated thermal cycling.", First(pgLeaks), hoursAfterCreate: 5);
        Comment(pgReview, alice, "Our PG-5 prototype passed 500 thermal cycles. Is that enough?", First(pgLeaks), hoursAfterCreate: 60);
        Comment(pgReview, emp1, "INTERNAL: ask the lab for the cycle count used in the competitor recall.", isInternal: true, hoursAfterCreate: 62);
        Comment(pgReview, emp1, "It matches the recalled device's test plan; we suggest 1,000 cycles to be safe.", First(pgLeaks), hoursAfterCreate: 70);
        Share(pgReview, acme, emp1, 12);

        // ---------- Acme Cardio: Low (Class III only), Done and shared ----------
        var cs = await NewProject(acme, "CellSaver Lite CS-1", "Compact cell-salvage unit for small surgical theatres (demo project).", emp1, 75);
        var csReview = await NewReview(cs, "Class III labelling check", emp1, 70, await Notices("AUTOTRANSFUSION", 5, recallClass: "3"),
            summary: "Only Class III recalls (labelling and instructions-for-use issues) were found for comparable units. Low risk.", done: true);
        Share(csReview, acme, emp1, 64);
        Comment(csReview, alice, "Good news, thank you. We will update our IFU wording anyway.", hoursAfterCreate: 150);

        // ---------- Beta Ortho: Elevated, two reviews (one Done) ----------
        var c9 = await NewProject(beta, "Elbow Prosthesis C9", "Fully constrained cemented elbow prosthesis (demo project).", emp1, 50);
        await NewReview(c9, "Constrained elbow baseline", emp1, 48, await Notices("ELBOW, CONSTRAINED", 6),
            summary: "Baseline of Class II recalls for constrained elbows: mostly packaging and sterility.", done: true);
        var c9Sterile = await Notices("ELBOW, CONSTRAINED", 4, reasonLike: "steril");
        var c9Review = await NewReview(c9, "Sterile barrier follow-up", emp1, 9, c9Sterile.Count > 0 ? c9Sterile : await Notices("ELBOW, CONSTRAINED", 3, skip: 6),
            internalNotes: "INTERNAL: waiting for Beta's packaging validation report.");
        Share(c9Review, beta, emp1, 6);
        Comment(c9Review, bob, "Packaging validation report will follow next week.", hoursAfterCreate: 40);

        // ---------- Gamma Respiratory: High, owned by employee1, not shared yet ----------
        var t9 = await NewProject(gamma, "TrachSafe T9", "Cuffed tracheostomy tube with subglottic suction (demo project).", emp1, 16);
        var t9Notices = await Notices("TRACHEOSTOMY", 7, recallClass: "1");
        var t9Review = await NewReview(t9, "Class I tracheostomy recalls", emp1, 15, t9Notices,
            summary: "Draft: several Class I recalls involve cuff deflation and airway obstruction.",
            internalNotes: "INTERNAL: high-risk findings, get a second reviewer before sharing.");
        Comment(t9Review, emp1, "Cuff deflation is the most relevant failure mode for the T9 design.", First(t9Notices), isInternal: true, hoursAfterCreate: 8);
        await NewReview(t9, "Sterility and packaging", emp1, 4, await Notices("TRACHEOSTOMY", 4, recallClass: "2", reasonLike: "steril"));

        // ---------- Delta Anaesthesia: High, shared and then partly revoked ----------
        var v3 = await NewProject(delta, "VentaFlow V3", "Transport ventilator for emergency and ambulance use (demo project).", emp1, 33);
        var v3Notices = await Notices("VENTILATOR, EMERGENCY", 6, recallClass: "1");
        var v3Review = await NewReview(v3, "Emergency ventilator Class I scan", emp1, 31, v3Notices,
            summary: "Class I recalls of comparable resuscitators: loss of ventilation, alarm failures and battery faults.", done: true);
        Share(v3Review, delta, emp1, 25);
        Comment(v3Review, dan, "Are battery faults relevant if V3 uses a different cell supplier?", First(v3Notices), hoursAfterCreate: 90);
        Comment(v3Review, emp1, "Partly: two recalls were caused by the charging circuit, not the cells.", First(v3Notices), hoursAfterCreate: 96);
        var v3Draft = await NewReview(v3, "Alarm failure deep dive", emp1, 14, await Notices("VENTILATOR, EMERGENCY", 4, reasonLike: "alarm"));
        Share(v3Draft, delta, emp1, 10, revokedDaysAgo: 9);

        // ---------- Epsilon Pacing: High, in progress ----------
        var p5 = await NewProject(epsilon, "PaceBridge P5", "External pacing module with transcutaneous pads (demo project).", emp1, 11);
        var p5Notices = (await Notices("PACEMAKER", 4, recallClass: "1")).Concat(await Notices("PACEMAKER", 3, recallClass: "2")).ToList();
        var p5Review = await NewReview(p5, "Pacing module recall review", emp1, 10, p5Notices,
            summary: "Four Class I recalls of external pacemakers; pad connector and output failures are the main causes.");
        Share(p5Review, epsilon, emp1, 3);
        Comment(p5Review, eve, "Could you add the connector recalls to the summary table?", hoursAfterCreate: 170);

        // ---------- Theta Surgical (new customer): Elevated, two small projects ----------
        var n3 = await NewProject(theta, "SutureLine N3", "Absorbable natural (catgut) surgical suture (demo project).", emp1, 28);
        var n3Review = await NewReview(n3, "Absorbable suture recalls", emp1, 27, await Notices("SUTURE, ABSORBABLE", 5),
            summary: "All comparable recalls are Class II, caused by sterility and tensile-strength problems.", done: true);
        Share(n3Review, theta, emp1, 20);
        Comment(n3Review, tara, "Thanks, we will add tensile testing to incoming inspection.", hoursAfterCreate: 200);

        var v4 = await NewProject(theta, "LigaClip L4", "Titanium vascular ligation clip (demo project).", emp1, 6);
        await NewReview(v4, "Vascular clip first look", emp1, 5, await Notices("CLIP, VASCULAR", 4));

        // ---------- Delta Anaesthesia: owned by employee3 (not visible to employee1) ----------
        var g2 = await NewProject(delta, "PortaGas G2", "Portable anaesthesia workstation with battery backup (demo project, owned by employee3).", emp3, 18);
        var g2Power = await Notices("GAS-MACHINE", 5, reasonLike: "power");
        await NewReview(g2, "Power and battery recalls", emp3, 17, g2Power.Count > 0 ? g2Power : await Notices("GAS-MACHINE", 5, skip: 20));

        // ---------- Gamma Respiratory: owned by employee2, shared ----------
        var c2 = await NewProject(gamma, "CuffGuard C2", "Inflatable tracheal tube cuff pressure regulator (demo project, owned by employee2).", emp2, 26);
        var c2Review = await NewReview(c2, "Cuff pressure recalls", emp2, 24, await Notices("CUFF, TRACHEAL", 5, skip: 3),
            summary: "Comparable cuffs were recalled for leaks and pilot-valve failures.");
        Share(c2Review, gamma, emp2, 15);
        Comment(c2Review, carol, "Is the pilot-valve issue linked to a single supplier?", hoursAfterCreate: 100);

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        logger.LogInformation("Extra demo projects created ({Marker} batch).", MarkerProject);
    }
}
