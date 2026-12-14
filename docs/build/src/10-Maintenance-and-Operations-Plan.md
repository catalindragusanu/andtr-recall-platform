---
title: Maintenance and Operations Plan
subtitle: Two-year maintenance view, operations, backup, upgrades and support
---

## Current release update (14 December 2026)

For development startup, check port 5131 and whether an existing app instance holds the build output open. Live overview requests pause when the dialog closes and use ETags to avoid returning unchanged payloads. For HeartSense support, verify the browser, localhost or HTTPS, watch broadcast mode and device name. The browser connection times out after 15 seconds and clears stale readings after 12 seconds.

# 1. Scope

This plan describes the maintenance the application would need if it continued to be developed and operated for the next two years. It covers corrective, adaptive, perfective and preventive work, and day-to-day operation.

# 2. Maintenance categories and planned work

| Category | Item | Why it is needed | When |
|---|---|---|---|
| Corrective | Triage and fix defects reported by users; keep regression tests for each fix | Every bug found so far received a test | Continuous |
| Adaptive | Upgrade .NET, EF Core, Identity, Bootstrap, jQuery and QuestPDF | .NET 10 and its packages move through support windows; security advisories already affected one transitive package | Quarterly review, upgrade at least yearly |
| Adaptive | QuestPDF licence check | The Community licence has eligibility conditions | Before any commercial use |
| Adaptive | Refresh the recall catalogue | The data source is updated over time; the importer is repeatable | Monthly or on request |
| Perfective | Report versioning (saved snapshots) | The wireframe for reports shows versions; today the PDF changes when a review changes | Year 1 |
| Perfective | Password reset and email notification | Customers cannot reset passwords or be told a review was shared | Year 1 |
| Perfective | Multi-customer sharing and approval roles | Open team decisions | Year 1 |
| Perfective | Full-text search | The typo search scans candidate rows in memory, fine for hundreds of notices but not for hundreds of thousands | Year 1 to 2 as data grows |
| Perfective | Audit log of share, revoke, approval and comment edits | Accountability for a safety-related workflow | Year 1 |
| Preventive | Accessibility audit with real assistive technology | Only structural checks were done | Year 1 |
| Preventive | Penetration test and dependency scanning in the build | Only code review and automated access tests were done | Year 1 |
| Preventive | Review serializable-transaction contention under real load | Used to prevent races; a deadlock now returns a retry message | After launch |

# 3. Maintenance issue linked to individual work

Every team member needs at least one maintenance issue tied to their own functionality for the individual report. Examples taken from the code that can be reused or adapted by the student who built that part:

| Functionality | Maintenance issue |
|---|---|
| Typo-tolerant search | The search loads candidate rows into memory when no exact match exists; replace with database full-text or trigram search as the catalogue grows |
| PDF report | Layout is generated in code; changes to branding or content need code changes, and report versions are not stored |
| Sharing and revocation | The design shares to the project's customer only; supporting several customers needs a rule change and a share-management screen |
| Catalogue import | Notices that vanish from a newer file are never deactivated; define a retirement rule |
| Account onboarding | Any approved employee can approve others; a dedicated approver role and an audit trail would be safer |
| Review editor | Comments are in one section; a per-notice comment panel (as in the wireframe) would improve large reviews |

# 4. Operations

| Area | Plan |
|---|---|
| Hosting | Windows or Linux host running the published application with a SQL Server database. Use HTTPS; set `ASPNETCORE_ENVIRONMENT=Production` |
| Configuration | Connection string and settings by environment variables or secret store. Do not enable demo seeding. Set strong passwords for real accounts |
| Database changes | Use `dotnet ef migrations add <Name>` and apply with `dotnet ef database update` or by running the application. Test migrations on a copy first |
| Backup | Daily full database backup with a tested restore; keep at least 30 days. The notice catalogue can be re-imported, but reviews, comments and shares exist only in the database |
| Logging and monitoring | Application logs at Information level; alert on repeated server errors and on start-up import failures |
| Data retention | Define how long customer comments and revoked share history are kept; agree this with ANDtr |
| Incident handling | If a review was shared in error: revoke immediately (effective on the next request), then tell the customer that a PDF already downloaded cannot be recalled |
| Support | A named maintainer reviews errors weekly and answers user questions from the User Guide |

# 5. Upgrade procedure

1. Create a branch and update package versions.
2. Run `dotnet build` and `dotnet test` (all tests must pass).
3. Apply migrations to a copy of the production database.
4. Run the demo script from the Installation, Setup and Demo Guide.
5. Deploy during a quiet period with a database backup taken immediately before.

# 6. Risks

| Risk | Impact | Mitigation |
|---|---|---|
| Original dataset differs from the imported JSON | Wrong or missing notices | Verify against the approved source before go-live |
| A customer keeps a downloaded PDF after revocation | Continued access to old findings | State this clearly; consider watermarking and report versions |
| Packages with security advisories | Vulnerabilities | Scheduled dependency scan and upgrades |
| Single approval path for employees | An error gives wrong access | Dedicated approver role and audit trail |
| Concurrency under heavy use | Rare retry messages | Monitor; tune transactions if needed |
