# Verification report — ANDtr Recall Platform

> **Current release:** This report records the 4 December 2026 verification. Current release results are in TEST_REPORT.md and CURRENT_RELEASE.md. [Current release guide](CURRENT_RELEASE.md)

**Date:** 2026-12-04
**Scope:** Working tree of `Aplication/Team-1` (ASP.NET Core MVC, .NET 10, EF Core 10 + LocalDB, Identity, QuestPDF)
**Method:** clean build, full automated test suite, live HTTP probing of the running app in the Development profile (rich demo data), source audit of controllers/services/data/views, analysis of the 616-row catalogue, and cross-check of the documented claims.

**Limitations:** no visual browser rendering, mobile viewport, keyboard-only or screen-reader pass was performed; concurrency was not re-run (the suite's race tests were executed); only a few write flows were exercised by hand (comment add/delete and Done-lock refusals) — the rest of the write coverage comes from the 93-test suite.

---

## 1. Headline result

The application itself is in good shape:

- `dotnet build` — **0 errors, 0 warnings**
- `dotnet test` — **93 passed, 0 failed, 0 skipped** (17 s)
- Startup — migrations up to date, import `read=616 inserted=0 updated=0 unchanged=616 rejected=0`, rich demo seeded
- Core security invariants (roles, owner isolation, share/revoke, internal-content exclusion) hold under live probing

The main risks are **delivery and documentation**, not runtime behaviour:

1. **The entire Round-4 implementation, test project and `docs/build` are untracked in git.** A clone would not contain the app as it exists today.
2. **Several documents are stale** (test counts, story status, changelog, decision log) and contradict the current tree.
3. A handful of **medium-risk latent defects** remain in error handling, concurrent revocation and customer provisioning (all previously logged in `CODEX_REVIEW_FINDINGS.md`, none fixed yet).

---

## 2. Verified working

| Area | Evidence |
|---|---|
| Build | `dotnet build`: 0 warnings, 0 errors |
| Tests | `dotnet test`: 93/93 pass, 0 skip |
| Catalogue import | 616 rows, 0 rejected, re-run is idempotent (`unchanged=616`); 0 duplicate `SourceKey`s; classes 175 / 429 / 12 |
| Anonymous access | `/`, `/Account/Login`, `/Account/Register`, `/Home/Privacy` = 200; `/Projects`, `/Notices`, `/Reviews/Details/1` = 302 → login with local `ReturnUrl` |
| Login | Employee → `/` → `/Projects`; customer → `/` → `/Customer`; pending user → `/Account/Pending` |
| Role boundaries | Employee → `/Customer` = 302 AccessDenied; customer → `/Projects` and `/Notices` = 302 AccessDenied |
| Owner isolation | employee2 receives **404** on employee1's projects (and vice versa); only own projects listed |
| Search | `q=pacemaker` = 22 results; 616 total / 42 pages of 15; `page=999` clamps to page 42; reversed dates are swapped with an on-page notice |
| Notice details | 200; read-only facts; safe http(s) source link |
| Sharing | Active share shown on customer side; revoked review returns **404** to the customer; sharing history kept |
| Done lock | Add/remove notice on a Done review is refused server-side (302 + error), remove buttons hidden in UI |
| Internal content | `INTERNAL:` notes and internal comments absent from the customer page; `pdftotext` of the customer PDF contains summary + customer-visible comment and **no** internal text |
| PDF | 200 `application/pdf` (84,360 B), starts `%PDF-`; employee and customer routes both work |
| Antiforgery | POST without token = **400** (login and review actions); all unsafe MVC verbs protected globally |
| Status pages | `/Reviews/Details/999999` = 404 with friendly page; `/Home/Status?code=500` keeps 500 |
| Headers | `X-Content-Type-Options`, `Referrer-Policy`, `X-Frame-Options` on all responses; `Cache-Control: no-cache,no-store` on authenticated pages and PDFs (so finding CR-02 in the old review is resolved) |
| Customer report list | Project 3 shows “Reports available to you” + “Read online” + “Download PDF”; project 4 (revoked) shows “No reports” |
| Pending accounts | Appear on `/Staff/Approvals`; workspace access denied until approved |

---

## 3. Bugs and defects

### High — delivery blocking

**V-01 Working tree is not committed (git)**
`git status` shows **159 deletions, 11 modifications and 16 untracked paths**, including the whole of:
`WebApplication1.Tests/`, `Controllers/AppControllers.cs`, `Services/`, `Data/` (seeder, importer, 616-row JSON and `source/FDAdataset.xlsx`), `Models/Domain.cs`, `Models/ViewModels/`, most of `Views/`, `AGENTS.md` and `docs/build/`.
`Controllers/HomeController.cs` is deleted in the tree but still tracked at HEAD, while its replacement `AppControllers.cs` is untracked. A fresh clone would contain the template-era app, no tests and no coursework docs.
**Fix:** review and commit the Round-4 tree (the `template/` deletions look intentional).

### Medium — latent correctness / data integrity

**V-02 Concurrent revoke can overwrite audit attribution** — [WorkspaceService.cs:239](file:///C:/Users/dragu/Documents/laptop/claude/w7/Aplication/Team-1/WebApplication1/WebApplication1/Services/WorkspaceService.cs#L239)
`RevokeAsync` reads active shares, then writes each row. Two concurrent revokes both see the active grant, both report success, and the second overwrites `RevokedAt`/`RevokedByUserId`. Not covered by a test. Fix: single `ExecuteUpdate` restricted to `RevokedAt IS NULL` and use the affected-row count.

**V-03 Broad `DbUpdateException` is reported as “already in this review”** — [WorkspaceService.cs:117](file:///C:/Users/dragu/Documents/laptop/claude/w7/Aplication/Team-1/WebApplication1/WebApplication1/Services/WorkspaceService.cs#L117)
`AddNoticeCore` (and the duplicate handling in project/review create, rename and share) catch every `DbUpdateException` as a duplicate. A deadlock wrapped by EF or an unrelated persistence error never reaches `WithRetry` and is shown to the user as a duplicate notice. Fix: match SQL error 2601/2627 only; rethrow 1205 so the retry runs.

**V-04 Customer provisioning is not atomic** — [AppControllers.cs:154](file:///C:/Users/dragu/Documents/laptop/claude/w7/Aplication/Team-1/WebApplication1/WebApplication1/Controllers/AppControllers.cs#L154)
Organisation, user and role are committed in separate steps. Normal failures are compensated ([AppControllers.cs:201](file:///C:/Users/dragu/Documents/laptop/claude/w7/Aplication/Team-1/WebApplication1/WebApplication1/Controllers/AppControllers.cs#L201)), but a crash or overlapping request can leave an empty organisation or a role-less account. Fix: one transaction across organisation + user + role.

**V-05 Malformed source dates silently become NULL** — [CatalogImporter.cs:102](file:///C:/Users/dragu/Documents/laptop/claude/w7/Aplication/Team-1/WebApplication1/WebApplication1/Data/CatalogImporter.cs#L102)
`Date()` returns null for an unparseable value, and an update can therefore erase a previously valid classification date. The current 616 rows all parse, so this is latent. Fix: distinguish missing from malformed and reject malformed rows with a field-level error.

### Low — verified UI / behaviour inconsistencies

**V-06 Re-marking a Done review rewrites its completion timestamp** — [WorkspaceService.cs:149](file:///C:/Users/dragu/Documents/laptop/claude/w7/Aplication/Team-1/WebApplication1/WebApplication1/Services/WorkspaceService.cs#L149)
`SetStatusAsync(done:true)` always sets `CompletedAt = UtcNow`, even if the review is already Done. Reproduced during probing (a no-op POST changed the value; restored afterwards). Fix: only set it on an actual In-progress → Done transition.

**V-07 Misleading typo-fallback message** — [NoticeSearchService.cs:61](file:///C:/Users/dragu/Documents/laptop/claude/w7/Aplication/Team-1/WebApplication1/WebApplication1/Services/NoticeSearchService.cs#L61) + [Notices/Index.cshtml:29](file:///C:/Users/dragu/Documents/laptop/claude/w7/Aplication/Team-1/WebApplication1/WebApplication1/Views/Notices/Index.cshtml#L29)
`UsedFuzzy` is set even when fuzzy matching finds nothing. `?q=pacemkr` renders “0 result(s) – no exact match, showing similar spellings”. Fix: only claim fallback when results exist, and explain the edit-distance rule. (Note: the 7-char “pacemkr” is a 2-edit typo, and the documented rule allows only 1 edit below 8 characters — the miss is by design, the wording is not.)

**V-08 Removal confirmation still offers the button on a Done review** — [ConfirmRemove.cshtml:6](file:///C:/Users/dragu/Documents/laptop/claude/w7/Aplication/Team-1/WebApplication1/WebApplication1/Views/Reviews/ConfirmRemove.cshtml#L6)
Direct GET returns 200 with an enabled “Remove notice” form; the POST then refuses. Fix: apply the same Done rule on the GET (block or explain).

**V-09 Accessibility / paging details**
- Disabled Previous/Next are still links ([Notices/Index.cshtml:44](file:///C:/Users/dragu/Documents/laptop/claude/w7/Aplication/Team-1/WebApplication1/WebApplication1/Views/Notices/Index.cshtml#L44)); use non-interactive spans at the boundaries.
- “Add notice” form stays enabled when every review in the dropdown is already added ([Notices/Details.cshtml:19](file:///C:/Users/dragu/Documents/laptop/claude/w7/Aplication/Team-1/WebApplication1/WebApplication1/Views/Notices/Details.cshtml#L19)).
- The later `#ffbf47 !important` focus rule ([site.css:48](file:///C:/Users/dragu/Documents/laptop/claude/w7/Aplication/Team-1/WebApplication1/WebApplication1/wwwroot/css/site.css#L48)) overrides the better `#258cfb` ring ([site.css:35](file:///C:/Users/dragu/Documents/laptop/claude/w7/Aplication/Team-1/WebApplication1/WebApplication1/wwwroot/css/site.css#L35)); on white it is ≈1.65:1, below the 3:1 non-text minimum.

**V-10 Pending accounts can open public pages** — [AppControllers.cs:36](file:///C:/Users/dragu/Documents/laptop/claude/w7/Aplication/Team-1/WebApplication1/WebApplication1/Controllers/AppControllers.cs#L36)
`/Home/Privacy` (and Error/Status) return 200 for a pending user. No data leak, but it contradicts “pending means Pending only”. Define the public routes explicitly.

**V-11 Unknown IDs sometimes return validation instead of 404** — [AppControllers.cs:275](file:///C:/Users/dragu/Documents/laptop/claude/w7/Aplication/Team-1/WebApplication1/WebApplication1/Controllers/AppControllers.cs#L275), [WorkspaceService.cs:171](file:///C:/Users/dragu/Documents/laptop/claude/w7/Aplication/Team-1/WebApplication1/WebApplication1/Services/WorkspaceService.cs#L171)
Unknown `customerId` on project creation and an unlinked `noticeId` on a comment produce a validation redirect rather than the documented 404 rule for unknown/foreign IDs.

**V-12 Malformed date input is silently dropped** — [NoticeSearchService.cs:49](file:///C:/Users/dragu/Documents/laptop/claude/w7/Aplication/Team-1/WebApplication1/WebApplication1/Services/NoticeSearchService.cs#L49)
`from=garbage` binds to null and the filter disappears with no message. Show a field error; the reversed-range case is already handled.

**V-13 Notice details omit two available source fields** — [_NoticeFacts.cshtml:3](file:///C:/Users/dragu/Documents/laptop/claude/w7/Aplication/Team-1/WebApplication1/WebApplication1/Views/Shared/_NoticeFacts.cshtml#L3)
Regulation number and FEI number are in the model and imported but never displayed, although US-08/STORY_MATRIX claims “all source fields”. (Product code/name appear only in the footer line.)

**V-14 Empty paragraph on customer project page** — [Customer/Project.cshtml:8](file:///C:/Users/dragu/Documents/laptop/claude/w7/Aplication/Team-1/WebApplication1/WebApplication1/Views/Customer/Project.cshtml#L8)
`<p>@Model.DeviceDescription</p>` is rendered even when the description is null (the customer index conditions this).

---

## 4. Incomplete work and stale data

### 4.1 Documentation contradicts the current tree

| Document | Claim | Reality |
|---|---|---|
| `TEST_REPORT.md:3` | “77 passed” (2026-11-12) | 93 pass today |
| `STORY_MATRIX.md:5` | “27 passed … includes a smoke test” | 93 pass; the matrix is weeks stale |
| `STORY_MATRIX.md` rows US-08/10/11/22/23 | “Built, not tested” | covered now by `PageRenderTests` (all customer/employee pages render) and workflow tests |
| `STORY_MATRIX.md` US-08 | “All source fields” | regulation number / FEI omitted (V-13) |
| `CHANGELOG.md:5` | “independent Codex review … not yet run” | `CODEX_REVIEW_FINDINGS.md` exists and reports the 93-test run |
| `DESIGN_AND_SOURCES.md` / decision log | “Done is label-only” | Done now locks notice add/remove |
| `DbSeeder.cs:28` provenance label | “original FDAdataset.xlsx not verified” | `OriginalWorkbookTests` verifies 8 of the 13 columns against the workbook (only the URL column remains unverified) |
| Setup/CHANGELOG | demo seeding is “Development only” | code seeds whenever `Seed:Demo` + password are configured, regardless of environment |
| `Home/Privacy.cshtml:3` | “only owner and shared customer can see findings” | `Policy:EmployeesSeeAllWork=true` lets other employees see findings |

### 4.2 Acknowledged features that are not implemented
(from `CHANGELOG.md` “Design recommendations not implemented” and `TEST_REPORT.md`)

- **Saved report versions/snapshots** — PDF is regenerated on every request, so a customer's PDF changes after later edits (biggest functional difference vs WF-10).
- In-page revoke confirmation (browser `confirm()` dialog instead), cascading customer›project›review selectors, projects table view, “All/My/Shared” tabs, pending-approval badge, inline “add to review” from search.
- Email notification on share/reply; audit log (only shares keep history); Content-Security-Policy (blocked by two inline `onclick` handlers).
- No report thumbnails (text previews only).

### 4.3 Data completeness (source catalogue)
616 rows, 0 duplicate keys, all dates parse, all 616 web addresses are `https`.

| Field | Missing | Share |
|---|---|---|
| `tradeName` | 31 | 5.0 % |
| `postedInternetDate` | 127 | 20.6 % |
| `terminationDate` | 116 | 18.8 % (semantically “not terminated”) |
| `feiNumber` | 9 | 1.5 % |
| everything else | 0 | 0 % |

The UI degrades correctly (“not recorded”, “Not yet terminated”), but posted-date coverage is a genuine source-data gap worth stating in the report/evidence.

### 4.4 Test gaps
- PDF **text** is not asserted by any test (I checked it manually with `pdftotext`).
- No test for concurrent revoke attribution (V-02).
- No browser, mobile, keyboard-only or screen-reader run (the project docs admit this).
- No CI pipeline; delivery depends on a manual build/test/commit.

---

## 5. State changes made during verification (all reverted)

- Created a test comment (ID 13) — deleted through the app.
- Accidentally deleted rich-demo comment ID 6 (“Waiting for the AT-200 alarm specification…”) while testing delete — restored with the original body/author/flag/timestamp (`2026-10-29 04:34:27.1951577`).
- A no-op “mark Done” POST refreshed review 2's `CompletedAt` — restored to `2026-10-15 22:34:27.1951577`.
- The Development database `AndtrRecall` was created/migrated/seeded by the first run (expected behaviour).
- No other data was modified; the dev server was stopped after probing.

---

## 6. Recommended order of work

1. **Commit the tree** (V-01); verify a fresh clone builds and `dotnet test` passes.
2. Fix V-02, V-03, V-04, V-05 (correctness/concurrency), then V-06.
3. Refresh the stale docs (test counts, story matrix, changelog, decision log, provenance, privacy wording).
4. Fix the low UI/accessibility items (V-07…V-13).
5. Decide on report versioning (WF-10) and the other deferred features before submission.
