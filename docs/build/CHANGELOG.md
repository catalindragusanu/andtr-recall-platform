# Changelog

## 14 December 2026 — live projects and HeartSense

- Added the refreshed navigation shell, theme controls, search palette and animated login background.
- Added notice highlighting and direct Add to review, richer project cards, and an employee/customer live overview with access checks, ETags and activity.
- Expanded repeat-safe demo data and aligned the share preview, customer report and PDF around the findings and supporting notices.
- Added creator-only HeartSense HS-5 with Web Bluetooth, live BPM, a beating heart, an illustrative pulse trace and a simulated preview. Watch data stays in the current tab.
- Confirmed 135 automated tests pass. A Windows-native GT 5 reading was verified separately from the browser workflow.

## US-11 status filter fix (10 December 2026)

Done by Claude (Claude Code) after testing US-10 to US-19 on the running app.

* **Bug:** the projects page status filter also listed reviews with the other status.
* **Fix:** `ProjectsController.Index` narrows each project's reviews by status before the text search.
* **Test:** `Status_filter_lists_only_reviews_with_that_status` added. `dotnet test`: 94 passed, 0 failed.

## Round 4: review, fixes, demo data and design refresh (1 December 2026)

Done by Claude in a single review session. An independent Codex review is prepared but **not yet run**: see
`CODEX_REVIEW_PROMPT.md`. Its findings go to `CODEX_REVIEW_FINDINGS.md`.

### How this round was verified

| Check | Result |
|---|---|
| `dotnet build` of the web app (.NET SDK 10.0.115, real EF Core / Identity / QuestPDF assemblies from the project's own build output) | **0 errors, 0 warnings** (one CS8602 warning fixed) |
| EF model vs. migration (`Database.HasPendingModelChanges()`) | **No pending changes.** The schema is unchanged in this round, so no new migration is needed |
| Test project compile (stand-in xUnit / Mvc.Testing types, because NuGet was unreachable from the review workspace) | Compiles, including the 16 new test cases in `Round4Tests.cs` (8 facts + one 8-case theory) |
| `dotnet test` and a live browser run | **Not run in the review workspace** (no SQL Server LocalDB there). Run `dotnet test` on Windows before submission |

### Bugs and warnings fixed

| # | Area | Problem | Fix |
|---|---|---|---|
| R4-01 | Views/Reviews/Details | Compiler warning CS8602 (possible null dereference of `Model.Project`) | Project read once into a non-null local |
| R4-02 | Design / CSS | Notices with no recall class got the CSS class `badge-class-` with no background, so the white "Unclassified" label was invisible | Class falls back to `badge-class-none` (grey) in all three views |
| R4-03 | Security (defence in depth) | `Notice.WebAddress` from the import was rendered straight into `href`, so a crafted import row such as `javascript:…` would become a clickable script link | New `Services/SafeLinks.IsHttpUrl`; only absolute http/https links are clickable, anything else is shown as text |
| R4-04 | UX / errors | `NotFound()` / `BadRequest()` produced a blank browser page | `UseStatusCodePagesWithReExecute` + `HomeController.Status` + `Views/Home/Status.cshtml`. The status code is kept (tests still see 404/400) |
| R4-05 | Logging | `UseHttpsRedirection` ran under the Development `http` profile, which has no HTTPS port, so every request logged "Failed to determine the https port" | HTTPS redirection now runs only outside Development (HSTS already did) |
| R4-06 | Business rule consistency | Adding notices to a **Done** review was blocked, but removing them was not | `RemoveNoticeAsync` checks the status inside the same serializable transaction and returns *Conflict*; the Remove buttons are hidden on Done reviews and a note explains the lock |
| R4-07 | Data integrity | Staff → New customer: if the new organisation was created but the user account then failed (e.g. duplicate email), an empty organisation stayed in the database and in every customer drop-down | The organisation is removed again when it was created by that request and nothing uses it |
| R4-08 | Search UX | From-date after To-date silently returned 0 results | The range is swapped and the page says so (`NoticeSearchResult.DatesSwapped`) |
| R4-09 | Accounts | A signed-in user opening `/Account/Register` could create a second account and be switched to it | Signed-in users are redirected to their start page |
| R4-10 | Code quality | Two stray `{ … }` blocks in `WorkspaceService` comment methods | Removed (no behaviour change) |

### More test data (`Seed:RichDemo`, Development only)

New `Data/RichDemoSeeder.cs`, called from `DbSeeder` when `Seed:Demo` **and** `Seed:RichDemo` are true
(both are on in `appsettings.Development.json` and off in `appsettings.json` and in the tests). It runs once
(marker project *AnaesthesiaStation A9*) inside one transaction.

| Adds | Detail |
|---|---|
| Employees | `employee3@andtr.test` (Esme) in addition to employee1/2 |
| Pending registrations | `priya.pending@andtr.test`, `tom.pending@andtr.test` (shown on **Approvals**) |
| Customer organisations | Gamma Respiratory, Delta Anaesthesia, Epsilon Pacing, Zeta Diagnostics (no projects: empty state) |
| Customer users | `amy@acme.test`, `carol@gamma.test`, `dan@delta.test`, `dina@delta.test`, `eve@epsilon.test` |
| Projects | 7 new projects across 5 customers, owned by 3 different employees |
| Reviews | 10 new: In progress and Done, shared, never shared, shared then **revoked**, one empty review |
| Notices | Picked from the real FDA dataset by product code name, class and reason keyword (heat exchanger, autotransfusion, fixation nail, elbow prosthesis, tracheal cuff, tracheostomy, emergency ventilator, anaesthesia gas machine Class I and "software", external pacemaker) |
| Comments | Internal, shared employee and customer comments, at review and notice level |

All demo passwords are `Seed:DemoPassword` (Development: `Demo-Passw0rd!`).

### Design changes

| Change | Where |
|---|---|
| Employee dashboard: four summary cards (projects, reviews in progress, done, shared) | Projects & reviews |
| Review rows show status, notice count and sharing badge; "+ New project" button at the top | Projects & reviews |
| Breadcrumbs (Projects › project › review; My projects › project › review; Search results › notice) | All detail pages |
| Active navigation item highlighted (underline + `aria-current="page"`); role shown as a pill | Layout |
| Dismissible success/error alerts | Layout |
| Notice page title is the product name; "Not yet terminated" badge; source link text "View the original FDA notice" | Notice pages |
| Per-notice comment count in the review editor; Done-lock note; delete-comment confirmation | Review editor |
| Customer review header: "Prepared by ANDtr for …, N source notices, completed date" | Customer review |
| Friendly 400/403/404/500 page and clearer Access denied page | Status pages |
| Light page background, card shadows, print stylesheet (hides navigation, forms and buttons) | `site.css` |
| Home page: three feature cards | Home |

### Design recommendations not implemented (for the team to decide)

1. **Projects table view** as in wireframe IMG_0381 (sortable columns, "last updated"), which needs a `Review.UpdatedAt` column and a migration.
2. **Tabs** "All projects / My projects / Shared with customers" when `Policy:EmployeesSeeAllWork` is on.
3. **Inline "Add to review"** from the search results (wireframe WF-02) instead of opening the notice first.
4. **Pending-approval count badge** on the Approvals menu item.
5. **Saved report versions** (wireframe WF-10): a `ReportSnapshot` table so customers see the exact version shared.
6. **Email notification** to the customer when a review is shared or a comment is answered.
7. **Content-Security-Policy** header; this means moving the two inline `onclick="return confirm(…)"` handlers into `site.js` first.
8. **Audit log** table for share, revoke, approve and delete actions (today only shares keep history).

### Files changed

`Program.cs`, `Controllers/AppControllers.cs`, `Services/WorkspaceService.cs`, `Services/NoticeSearchService.cs`,
`Services/SafeLinks.cs` (new), `Data/DbSeeder.cs`, `Data/RichDemoSeeder.cs` (new), `Models/ViewModels/ViewModels.cs`,
`appsettings.json`, `appsettings.Development.json`, `wwwroot/css/site.css`, views: `_Layout`, `_NoticeFacts`,
`Home/Index`, `Home/Status` (new), `Account/AccessDenied`, `Notices/Index`, `Notices/Details`, `Projects/Index`,
`Projects/Details`, `Reviews/Details`, `Customer/Index`, `Customer/Project`, `Customer/Review`;
tests: `Round4Tests.cs` (new); docs: this file, `AGENTS.md`, `CODEX_REVIEW_PROMPT.md`, `SETUP_AND_DEMO.md`,
`src/02`, `src/04`, `src/05`, `src/06`, `src/08`, `src/11`, `Project-Technical-Documentation.docx` (new).
