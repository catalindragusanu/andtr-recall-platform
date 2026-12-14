# Design, decisions and source audit

> **Current release:** See the current release guide for the dark/light shell, one-click notice workflow, authorised project overview, and browser-only HeartSense integration. Earlier wireframe comparisons below describe their original implementation snapshot. [Current release guide](CURRENT_RELEASE.md)

## 1. Source audit (what was actually read)

| Source | Section | Extracted | Gap |
|--------|---------|-----------|-----|
| `docs/uni-docs/LiveBrief.pdf` pp.1–2 (text extracted) | Overview, aim, users | Employees search provided dataset, select notices, comment, store, share; customers view/comment; smarter search and report generation are "nice to have" | No dataset named |
| `docs/User Stories … Wireframes mapping.pdf` pp.1–2 (text extracted) | Terms, 25 stories, WF mapping, scope notes | Full table in `STORY_MATRIX.md`; open decisions: multi-customer sharing, others' reviews, internal notes, approval authority, Done semantics, versioning | Approval authority undefined |
| `docs/uni-docs/Assignment.pdf`, `ReportTemplate2026.docx` | – | Read: see `REPORT_EVIDENCE.md` | – |
| `docs/Wireframes/week 4/*` (WF-02-dimitar, WF-10-george, review editor, sharing panel viewed; others not) | – | Compared, see §6 | Figma not accessed; remaining images not viewed |
| Starter `WebApplication1` | csproj, Program.cs, views | net10.0 starter MVC, Bootstrap/jQuery under `wwwroot/lib` (licences not yet inventoried) | – |
| Historical `template/template` at `HEAD` (read-only; deletions preserved) | `docs/architecture.md`, `docs/data-integration.md`, search strategies, importer, `fda-notices.json` | SQL Server + EF Core, exact then fuzzy search, non-unique recall number; reused ideas only, code rewritten | No project entity there |
| `fda-notices.json` profile | 616 rows, 583 distinct recall numbers, 33 recall numbers with several product codes, 0 duplicate (recall, product code) pairs, classes I=175 II=429 III=12, classification dates 2003-01-29…2026-09-16 | – | **Verified 2026-11-12** against the original workbook (now `Data/SeedData/source/FDAdataset.xlsx`): all 616 rows and 13 shared columns match; only `webAddress` (not in the workbook) is unverifiable |
| `week1`–`week11`, `assigment` | – | **Not read** this session | Course techniques not yet mapped |

## 2. Agent review status (from the handoff)

The prompt asks for five Claude agents and five ChatGPT/Codex reviewers. **None was run as separate agents**: the work was done in a single Claude session and no Codex/ChatGPT session was available.

| Pair | Claude role | ChatGPT/Codex reviewer |
|------|-------------|-----------------------|
| 1 Requirements | done inline by the main session | pending – unavailable |
| 2 Data | done inline | pending – unavailable |
| 3 Security | done inline | pending – unavailable (permission-matrix tests written but not executed) |
| 4 Workflow | done inline | pending – unavailable |
| 5 UI/report | done inline | pending – unavailable (no browser check yet) |

## 3. Decisions and assumptions (reversible, to confirm with the team)

| Topic | Default used | Switch |
|-------|--------------|--------|
| Database | SQL Server (LocalDB) + EF Core 10; matches the historical work | connection string |
| Employee authorisation | Self-registration creates a role-less account; any approved employee approves or rejects | add a dedicated approver role in `StaffController` |
| Sharing | A review is shared with the customer organisation that owns its project (project-customer boundary). One active grant per review+customer; revoked rows kept as history | multi-customer = relax check in `WorkspaceService.ShareAsync` |
| Employee visibility | Employees see only projects/reviews they created | `Policy:EmployeesSeeAllWork=true` |
| Internal notes | `Review.InternalNotes` and comments with `IsInternal` (employee comments default internal) never reach customer pages or the PDF; filtered in `WorkspaceService.GetSharedReviewAsync` and the employee PDF action | – |
| Done | Label only; sharing and PDF work in any status; status shown to customer; can be reopened | block sharing until Done |
| Notice removal | Deletes the review link and notice-level comments for that notice in that review (confirmation shows the count); the source notice is untouched | move comments to review level instead |
| Report versioning | None; PDF regenerated per request from stored data | add `Report` table |
| Dates | "Classification date" = FDA `centerClassificationDate` (filters/sort); posted and termination dates shown separately | – |
| Out of scope | Time-to-market-withdrawal prediction | – |
| Auth hardening | Identity password hasher, lockout (5/5 min), antiforgery on all POSTs, security stamp re-validated every request, local-only return URLs, parameterised EF queries, LIKE wildcards escaped, role checks plus data-scope checks in `WorkspaceService`, 404 (not 403) for out-of-scope records | – |
| PDF library | QuestPDF Community licence (free for eligible users; check licence terms before commercial use) | – |
| Packages | `System.Security.Cryptography.Pkcs` pinned to 11.0.0 to clear NU1902/NU1903 advisories pulled in transitively | revisit when EF updates |

## 4. Data model (3NF)

```mermaid
erDiagram
  Customer ||--o{ Project : owns
  Customer ||--o{ AspNetUsers : "has customer users"
  AspNetUsers ||--o{ Project : creates
  Project ||--o{ Review : contains
  AspNetUsers ||--o{ Review : owns
  Review ||--o{ ReviewNotice : selects
  Notice ||--o{ ReviewNotice : "is selected in"
  Review ||--o{ Comment : has
  Notice |o--o{ Comment : "target (optional)"
  AspNetUsers ||--o{ Comment : writes
  Review ||--o{ ReviewShare : "granted via"
  Customer ||--o{ ReviewShare : "receives"
```

Key constraints: `Notice.SourceKey` unique (`RecallNumber|ProductCode`), `Notice.RecallNumber` indexed non-unique; `ReviewNotice` PK (ReviewId, NoticeId); `Review` unique (ProjectId, Name) and CHECK status in ('In progress','Done'); `Project` unique (CustomerId, Name); `ReviewShare` filtered unique index (ReviewId, CustomerId) WHERE RevokedAt IS NULL; deletes: Restrict for users, notices and customers, Cascade from Project→Review→{ReviewNotice, Comment, ReviewShare}. Comment target validity (notice must be in the review) is enforced in `WorkspaceService`, not by a composite FK.

Data dictionary summary: see `Models/Domain.cs` (each property carries its type and length).

## 5. Not done yet

Wireframe comparison, Figma access, Bootstrap/jQuery licence inventory, week 1–11 technique mapping, ERD image export, data-dictionary table, browser/accessibility pass, the 20+ manual test cases for the report (log in `REPORT_EVIDENCE.md`).

## 6. Wireframe comparison (images viewed 2026-11-12)

| Wireframe | Matches | Differences / gaps |
|-----------|---------|--------------------|
| WF-03 search (`WF-02-dimitar.png`) | search box, class/date/company filters, paged results with Previous/Next | Filters are an always-visible form, not a pop-over; results are a table, not cards with inline comment panel and "+" add; no "latest recalls" default heading |
| WF-06 review editor | status badge, Mark as Done/Reopen, Share, Remove with confirmation, Add notice via search, summary of notice | Rename and Report button added after comparison (Report = Download PDF); "New review in this project" lives on the project page; no per-notice comment count or inline comments panel link |
| WF-08 sharing panel | project customer only, PDF + online comments, preview, confirm, shared-with state, comments kept after revoke | Preview PDF now a link (not an inline preview); revoke uses a browser confirm dialog, not a two-step panel; no customer drop-down (always the project's customer) |
| WF-10 report page | customer project/report list, read-only report, summary, notices, employee comments, source references, PDF | **No saved report versions or snapshot** (PDF regenerated each time); no side-by-side list-and-preview layout; "View review and discussion" is the Read online link |
| Others | not viewed | – |
