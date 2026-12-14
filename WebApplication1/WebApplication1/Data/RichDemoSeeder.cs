using Microsoft.EntityFrameworkCore;
using WebApplication1.Models;

namespace WebApplication1.Data;

/// <summary>
/// Extra, clearly labelled demo data for manual testing and demonstrations (Seed:RichDemo, Development only).
/// It adds customers, users, pending registrations, projects, reviews in every state, notices picked by real
/// keywords from the imported FDA dataset, internal/shared/customer comments, and active and revoked shares,
/// so that every page and every rule (sharing, revocation, Done lock, internal-only content) can be shown
/// without typing anything in first.
///
/// It runs once: the marker project "AnaesthesiaStation A9" is checked first. It is kept separate from the
/// base demo seed because the automated tests rely on the base seed only.
/// </summary>
public static class RichDemoSeeder
{
    public const string MarkerProject = "AnaesthesiaStation A9";

    // This batch also runs on databases that already have the original rich-demo marker.
    public static async Task SeedProjectExamplesAsync(
        ApplicationDbContext db, ApplicationUser owner, Customer acme, Customer beta, ILogger logger)
    {
        var examples = new[]
        {
            (Customer: acme, Name: "VasoClip VC-4", Description: "Vascular clip and applier set", Keyword: "CLIP, VASCULAR", Reviews: 2, Shared: true),
            (Customer: acme, Name: "CellRecover CR-8", Description: "Autotransfusion collection and processing kit", Keyword: "AUTOTRANSFUSION", Reviews: 3, Shared: true),
            (Customer: acme, Name: "ThermoFlow TF-6", Description: "Cardiopulmonary bypass heat exchanger", Keyword: "HEAT-EXCHANGER", Reviews: 1, Shared: false),
            (Customer: beta, Name: "Fixation Nail FN-12", Description: "Intramedullary bone fixation nail", Keyword: "NAIL, FIXATION", Reviews: 2, Shared: true),
            (Customer: beta, Name: "ElbowMotion EM-2", Description: "Cemented elbow prosthesis", Keyword: "PROSTHESIS, ELBOW", Reviews: 1, Shared: true),
            (Customer: beta, Name: "SutureSet SS-5", Description: "Absorbable suture set awaiting its first review", Keyword: "SUTURE", Reviews: 0, Shared: false),
            (Customer: acme, Name: "BypassTemp BT-21", Description: "Heat exchanger module for cardiac bypass circuits", Keyword: "HEAT-EXCHANGER", Reviews: 3, Shared: true),
            (Customer: acme, Name: "ReclaimFlow RF-30", Description: "Cell salvage processing bowl and collection tubing", Keyword: "AUTOTRANSFUSION", Reviews: 2, Shared: false),
            (Customer: acme, Name: "RapidPace RP-8", Description: "External cardiac pacing controller and electrode pads", Keyword: "PACEMAKER", Reviews: 2, Shared: true),
            (Customer: acme, Name: "ArterialClip AC-17", Description: "Vascular clip cartridge and reusable applier", Keyword: "CLIP, VASCULAR", Reviews: 1, Shared: true),
            (Customer: acme, Name: "AirwaySeal AS-24", Description: "Inflatable tracheal tube cuff and pilot balloon assembly", Keyword: "CUFF, TRACHEAL", Reviews: 2, Shared: true),
            (Customer: beta, Name: "OrthoLock OL-22", Description: "Locked intramedullary nail for bone fixation", Keyword: "NAIL, FIXATION", Reviews: 3, Shared: true),
            (Customer: beta, Name: "ElbowAxis EA-11", Description: "Cemented semi-constrained elbow replacement", Keyword: "PROSTHESIS, ELBOW", Reviews: 2, Shared: false),
            (Customer: beta, Name: "TissueThread TT-9", Description: "Absorbable natural suture and needle set", Keyword: "SUTURE", Reviews: 1, Shared: true),
            (Customer: beta, Name: "OrthoVent OV-3", Description: "Emergency transport ventilator for the surgical recovery unit", Keyword: "VENTILATOR, EMERGENCY", Reviews: 2, Shared: true),
            (Customer: beta, Name: "TheatreGas TG-16", Description: "Anaesthesia workstation pending its first recall review", Keyword: "GAS-MACHINE", Reviews: 0, Shared: false),
        };
        var names = examples.Select(example => example.Name).ToArray();
        var existing = await db.Projects.Where(p => (p.CustomerId == acme.CustomerId || p.CustomerId == beta.CustomerId)
            && names.Contains(p.Name)).Select(p => new { p.CustomerId, p.Name }).ToListAsync();
        var now = DateTime.UtcNow;
        var added = 0;

        foreach (var example in examples)
        {
            if (existing.Any(p => p.CustomerId == example.Customer.CustomerId
                && string.Equals(p.Name, example.Name, StringComparison.OrdinalIgnoreCase))) continue;

            var project = new Project
            {
                CustomerId = example.Customer.CustomerId,
                Name = example.Name,
                DeviceDescription = example.Description + " (demo project).",
                CreatedByUserId = owner.Id,
                CreatedAt = now.AddDays(-30)
            };
            db.Projects.Add(project);
            added++;
            if (example.Reviews == 0) continue;

            var notices = await db.Notices.Where(n => n.ProductCodeName!.Contains(example.Keyword))
                .OrderByDescending(n => n.CenterClassificationDate).ThenBy(n => n.NoticeId)
                .Select(n => n.NoticeId).Take(7).ToListAsync();
            for (var i = 0; i < example.Reviews; i++)
            {
                var created = project.CreatedAt.AddDays(2 + i * 7);
                var completed = i == 0 && example.Shared;
                var review = new Review
                {
                    Name = i switch { 0 => "Initial recall comparison", 1 => "Follow-up notice review", _ => "Additional evidence review" },
                    OwnerId = owner.Id,
                    CreatedAt = created,
                    Status = completed ? ReviewStatus.Done : ReviewStatus.InProgress,
                    CompletedAt = completed ? created.AddDays(2) : null,
                    Summary = "Demo review of related notices in the imported FDA catalogue."
                };
                project.Reviews.Add(review);
                foreach (var noticeId in notices.Skip(i * 2).Take(3))
                    review.ReviewNotices.Add(new ReviewNotice { NoticeId = noticeId, AddedByUserId = owner.Id, AddedAt = created.AddHours(1) });
                if (example.Shared && i < 2)
                    review.Shares.Add(new ReviewShare { CustomerId = project.CustomerId, GrantedByUserId = owner.Id, GrantedAt = created.AddDays(3) });
            }
        }

        if (added == 0) return;
        await db.SaveChangesAsync();
        logger.LogInformation("Created {Count} additional demo projects.", added);
    }

    public static async Task SeedAsync(
        ApplicationDbContext db,
        Func<string, string, string, int?, Task<ApplicationUser>> ensureUser,
        Func<string, Task<Customer>> ensureCustomer,
        Func<string, string, Task> ensurePendingRegistration,
        ILogger logger)
    {
        if (await db.Projects.AnyAsync(p => p.Name == MarkerProject)) return;
        if (!await db.Notices.AnyAsync()) { logger.LogWarning("Rich demo data skipped: the notice catalogue is empty."); return; }

        var now = DateTime.UtcNow;
        // All or nothing: a half-finished run would otherwise collide with the unique project/review names next time.
        // UserManager shares this scoped DbContext, so the users created below are inside the same transaction.
        await using var tx = await db.Database.BeginTransactionAsync();

        // ---------- people ----------
        var emp1 = await ensureUser("employee1@andtr.test", "Erin Employee (demo)", Roles.Employee, null);
        var emp2 = await ensureUser("employee2@andtr.test", "Eli Employee (demo)", Roles.Employee, null);
        var emp3 = await ensureUser("employee3@andtr.test", "Esme Employee (demo)", Roles.Employee, null);

        var acme = await ensureCustomer("Acme Cardio Ltd (demo)");
        var beta = await ensureCustomer("Beta Ortho Ltd (demo)");
        var gamma = await ensureCustomer("Gamma Respiratory Ltd (demo)");
        var delta = await ensureCustomer("Delta Anaesthesia Ltd (demo)");
        var epsilon = await ensureCustomer("Epsilon Pacing Ltd (demo)");
        await ensureCustomer("Zeta Diagnostics Ltd (demo, no projects yet)");

        var alice = await ensureUser("alice@acme.test", "Alice Acme (demo)", Roles.Customer, acme.CustomerId);
        var amy = await ensureUser("amy@acme.test", "Amy Acme (demo)", Roles.Customer, acme.CustomerId);
        var bob = await ensureUser("bob@beta.test", "Bob Beta (demo)", Roles.Customer, beta.CustomerId);
        var carol = await ensureUser("carol@gamma.test", "Carol Gamma (demo)", Roles.Customer, gamma.CustomerId);
        var dan = await ensureUser("dan@delta.test", "Dan Delta (demo)", Roles.Customer, delta.CustomerId);
        await ensureUser("dina@delta.test", "Dina Delta (demo)", Roles.Customer, delta.CustomerId);
        var eve = await ensureUser("eve@epsilon.test", "Eve Epsilon (demo)", Roles.Customer, epsilon.CustomerId);

        await ensurePendingRegistration("priya.pending@andtr.test", "Priya Pending (demo)");
        await ensurePendingRegistration("tom.pending@andtr.test", "Tom Pending (demo)");

        // ---------- helpers ----------
        async Task<List<int>> Notices(string productCodeNameLike, int take, string? recallClass = null, string? reasonLike = null)
        {
            var q = db.Notices.AsNoTracking().Where(n => n.ProductCodeName != null && EF.Functions.Like(n.ProductCodeName, $"%{productCodeNameLike}%"));
            if (recallClass is not null) q = q.Where(n => n.RecallClass == recallClass);
            if (reasonLike is not null) q = q.Where(n => n.ManufacturerRecallReason != null && EF.Functions.Like(n.ManufacturerRecallReason, $"%{reasonLike}%"));
            return await q.OrderByDescending(n => n.CenterClassificationDate).ThenBy(n => n.NoticeId).Select(n => n.NoticeId).Take(take).ToListAsync();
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
                CompletedAt = done ? now.AddDays(-Math.Max(0, daysAgo - 5)) : null,
            };
            db.Reviews.Add(r);
            await db.SaveChangesAsync();
            var i = 0;
            foreach (var id in noticeIds.Distinct())
                db.ReviewNotices.Add(new ReviewNotice { ReviewId = r.ReviewId, NoticeId = id, AddedByUserId = owner.Id, AddedAt = r.CreatedAt.AddMinutes(10 * ++i) });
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

        // ---------- Acme Cardio: Done + shared review with a full discussion ----------
        var hx = await NewProject(acme, "Bypass Heat Exchanger HX-3", "Heat exchanger used in cardiopulmonary bypass circuits (demo project).", emp1, 60);
        var hxNotices = await Notices("HEAT-EXCHANGER", 5);
        var hxReview = await NewReview(hx, "Heat exchanger recall scan", emp1, 55, hxNotices,
            summary: "Five comparable heat-exchanger recalls were reviewed. The recurring failure modes are water-path leaks and seal failures. "
                   + "We recommend a pressure-decay test on every production lot and a labelled replacement interval.",
            internalNotes: "INTERNAL: customer is negotiating a follow-up contract; keep the tone factual.", done: true);
        if (hxNotices.Count > 0)
        {
            Comment(hxReview, emp1, "Leak at the water port is the closest match to the HX-3 design.", hxNotices[0], isInternal: false, hoursAfterCreate: 4);
            Comment(hxReview, emp1, "Check whether the competitor's fix was a material change or a process change.", hxNotices[0], isInternal: true, hoursAfterCreate: 5);
            Comment(hxReview, alice, "Our supplier already pressure-tests every lot. Is a second test still needed?", hxNotices[0], hoursAfterCreate: 72);
            Comment(hxReview, emp1, "Yes, a test after sterilisation is recommended; two of the recalls failed after sterilisation.", hxNotices[0], hoursAfterCreate: 80);
        }
        Comment(hxReview, amy, "Thank you, the report has been passed to our quality team.", hoursAfterCreate: 96);
        Share(hxReview, acme, emp1, 50);

        // ---------- Acme Cardio: shared once, then access revoked (audit history) ----------
        var at = await NewProject(acme, "AutoTransfuse AT-200", "Autotransfusion (cell salvage) apparatus (demo project).", emp1, 40);
        var atReview = await NewReview(at, "Autotransfusion risk review", emp1, 38, await Notices("AUTOTRANSFUSION", 4),
            summary: "Draft: alarm and bowl-related recalls under review.", internalNotes: "INTERNAL: shared too early by mistake, access revoked.");
        Share(atReview, acme, emp1, 30, revokedDaysAgo: 29);
        Comment(atReview, emp1, "Waiting for the AT-200 alarm specification from the customer.", isInternal: true, hoursAfterCreate: 30);

        // ---------- Beta Ortho: in-progress shared review + Done unshared review ----------
        var orthoScrew = await db.Projects.FirstOrDefaultAsync(p => p.CustomerId == beta.CustomerId && p.Name == "OrthoScrew S2")
                         ?? await NewProject(beta, "OrthoScrew S2", "Orthopaedic bone screw system (demo project)", emp1, 70);
        var nailNotices = await Notices("NAIL, FIXATION", 4);
        var nailReview = await NewReview(orthoScrew, "Bone fixation nail comparison", emp1, 20, nailNotices,
            summary: "Work in progress: fixation-nail recalls mostly concern breakage and packaging sterility.");
        if (nailNotices.Count > 0)
        {
            Comment(nailReview, emp1, "Breakage under load: please send us the S2 fatigue test report.", nailNotices[0], hoursAfterCreate: 6);
            Comment(nailReview, bob, "Fatigue report attached to our last email; happy to discuss on a call.", nailNotices[0], hoursAfterCreate: 48);
        }
        Share(nailReview, beta, emp1, 18);

        var elbow = await NewProject(beta, "Elbow Prosthesis E7", "Semi-constrained cemented elbow prosthesis (demo project).", emp1, 90);
        await NewReview(elbow, "Elbow prosthesis Class II scan", emp1, 85, await Notices("PROSTHESIS, ELBOW", 6, recallClass: "2"),
            summary: "No Class I recalls found for comparable elbow prostheses.", done: true);

        // ---------- Gamma Respiratory: work owned by other employees ----------
        var trach = await NewProject(gamma, "TrachCuff T5", "Tracheal tube cuff and tracheostomy tube set (demo project, owned by employee2).", emp2, 35);
        var trachNotices = (await Notices("CUFF, TRACHEAL", 3)).Concat(await Notices("TRACHEOSTOMY", 3)).ToList();
        var trachReview = await NewReview(trach, "Cuff leak review", emp2, 33, trachNotices,
            summary: "Cuff leaks and pilot-balloon failures are the main recall reasons for comparable products.");
        Share(trachReview, gamma, emp2, 25);
        Comment(trachReview, carol, "Can you also look at recalls caused by the inflation valve?", hoursAfterCreate: 200);

        var vent = await NewProject(gamma, "RescuVent R1", "Emergency powered resuscitator / ventilator (demo project, owned by employee3).", emp3, 12);
        await NewReview(vent, "Ventilator first look", emp3, 10, await Notices("VENTILATOR, EMERGENCY", 5),
            internalNotes: "INTERNAL: not ready to share; awaiting device specification.");

        // ---------- Delta Anaesthesia: two reviews built with filters (class, reason keyword) ----------
        var gas = await NewProject(delta, MarkerProject, "Anaesthesia gas machine / workstation (demo project).", emp1, 25);
        var gasClass1 = await NewReview(gas, "Class I anaesthesia machine recalls", emp1, 24, await Notices("GAS-MACHINE", 8, recallClass: "1"),
            summary: "Eight Class I recalls on comparable anaesthesia workstations. Most relate to ventilation failures and loss of fresh gas flow.");
        Share(gasClass1, delta, emp1, 15);
        Comment(gasClass1, dan, "Which of these were software-related?", hoursAfterCreate: 120);
        Comment(gasClass1, emp1, "See the separate software review in this project; we will share it once finished.", hoursAfterCreate: 130);
        await NewReview(gas, "Software-related recalls", emp1, 8, await Notices("GAS-MACHINE", 6, reasonLike: "software"),
            internalNotes: "INTERNAL: check the firmware versions before sharing.");
        await NewReview(gas, "Empty review (demo of an empty state)", emp1, 1, []);

        // ---------- Epsilon Pacing: Done + shared, owned by employee2 ----------
        var pace = await NewProject(epsilon, "PaceExt P2", "External transcutaneous (non-invasive) pacemaker (demo project, owned by employee2).", emp2, 45);
        var paceNotices = await Notices("PACEMAKER", 4);
        var paceReview = await NewReview(pace, "External pacemaker recall review", emp2, 44, paceNotices,
            summary: "Comparable external pacemakers were recalled for electrode and connector faults. No action needed for the P2 design.", done: true);
        Share(paceReview, epsilon, emp2, 40);
        if (paceNotices.Count > 0) Comment(paceReview, eve, "Noted, thanks. We will reference this in our technical file.", paceNotices[0], hoursAfterCreate: 30);

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        logger.LogInformation("Rich demo data created (projects, reviews, comments, shares and pending registrations).");
    }
}
