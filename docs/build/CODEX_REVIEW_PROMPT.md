# Prompt for an independent Codex review

> **Current release:** This prompt records the original independent review scope. Use CURRENT_RELEASE.md and TEST_REPORT.md as the baseline for a new review. [Current release guide](CURRENT_RELEASE.md)

Paste everything below the line into Codex (CLI: run `codex` from the repository root, or use the Codex app with this folder open).
Codex will read `AGENTS.md` automatically.

---

You are doing an independent code review of this repository (read AGENTS.md first). Another agent has already
reviewed and fixed the code; your job is to catch what it missed. **Do not change any files.** Produce a report only.

1. Build: `cd WebApplication1 && dotnet build -warnaserror` and `dotnet test`. Report every error, warning and failing
   test with file:line.
2. Security and access control: read `Services/WorkspaceService.cs`, `Services/CurrentActor.cs`,
   `Controllers/AppControllers.cs` and every view under `Views/`. Look for any path where:
   - a customer can see a review that is not actively shared with their organisation,
   - internal notes or internal comments reach a customer page or the PDF,
   - an employee can read/modify another employee's project/review/comment (when `Policy:EmployeesSeeAllWork` is false),
   - a pending (unapproved) account can do anything beyond the Pending page,
   - an open redirect, missing antiforgery check, XSS (`Html.Raw`, unencoded attributes) or over-posting exists.
3. Correctness: race conditions, transactions, null handling, off-by-one in paging, date-range filtering, fuzzy search,
   importer idempotency, seeding being re-runnable.
4. Database: compare `Data/ApplicationDbContext.cs` with the migration in `Data/Migrations/` and with
   `docs/build/src/03-Database-Design-and-Data-Dictionary.md`; list any drift (missing index, wrong delete behaviour,
   wrong length).
5. UI/UX and accessibility: labels, focus order, colour contrast, empty states, error pages, mobile layout.
6. Documentation: anything in `docs/build/` or `docs/build/CHANGELOG.md` that no longer matches the code.

Output a Markdown table with columns: **ID | Severity (Critical/High/Medium/Low) | File:line | Problem | Suggested fix**,
followed by a short list of things you checked and found correct. Save it as `docs/build/CODEX_REVIEW_FINDINGS.md`
(this is the only file you may create).
