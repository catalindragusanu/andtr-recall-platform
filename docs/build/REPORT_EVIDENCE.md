# Evidence skeleton for the MOD003263 individual report

> **Current release:** Latest automated evidence is 135 passing tests. The Windows Bluetooth probe received a GT 5 reading, while the end-to-end browser hardware run remains to be recorded. The historical evidence table retains its run dates. [Current release guide](CURRENT_RELEASE.md)

Sources: `docs/uni-docs/ReportTemplate2026.docx` and `Assignment.pdf` (read 2026-11-12). The report is **individual**: analysis, contribution and reflection must be written by the student. This file only collects evidence and a test log. It contains no student claims. Style reference: `assigment/Example_Assignment_1.pdf` (different module; numbered figures/tables with captions, tools and versions listed, decisions justified).

Rules from the template: 15 pages max, no source code in the report (screenshots, diagrams, GitHub references instead), external material referenced, GitHub evidence must be explained, not just a commit-history screenshot. Assessment: report + app 70% of coursework (week 12), progress reviews weeks 4 and 8 (5 marks each), demo week 12, in-class test week 10 (C#, MVC, Agile, Git). 30 is the qualifying mark per element. Every team member must contribute to every sprint; use AI as an assistant and be able to explain, test and modify what you submit.

## Section map

| Section | Marks / pages | Evidence available now | Student must supply |
|---------|---------------|------------------------|---------------------|
| 1 Case study and requirements | 10 / 1 | 25-story table (`STORY_MATRIX.md`), terms, scope notes | Choose about 12 stories (no more than 15; aim for 3 to 4 of your own), say how prioritised, own contribution |
| 2 Design | 20 / 3 | Wireframes in `docs/Wireframes/week 4` (max 6 + 1 ERD + 1 MVC); ERD in `DESIGN_AND_SOURCES.md` §4 (export as image); MVC: controllers in `Controllers/` (one file each), `WorkspaceService`, `Models/Domain.cs`, `Views/*` | Mark the screens/entities/classes you personally did and why |
| 3 Implementation | 20 / 3 | Per story: entry points in `STORY_MATRIX.md`; problems solved (see below) | Your own stories, commits/branches/PRs and what they show |
| 4 Testing | 15 / 2 | Log below; `dotnet test` output (94 passed) | Run and record at least 20 manual tests yourself, including failures |
| 5 Maintenance (2 years) | 5 / 0.5 | Candidates below | At least one tied to your own functionality |
| 6 Contribution table | 10 / 1 | Nothing yet | Fill in from your own Git history |
| 7 Reflection | 10 / 1 | Real incidents below | Your own reflection |

## Real problems found while building (usable as raw material)

1. Search page ignored its query string: action parameter `q` clashed with `NoticeSearchQuery.Q` (compiler warning MVC1004). Automated service tests passed because they bypassed the controller; found by browsing; fixed with `[Bind(Prefix = "")]`; regression test `SearchPageTests`.
2. One recall number can appear with several product codes (33 of 583), so recall number cannot be unique; the source key is `RecallNumber|ProductCode`.
3. Windows Smart App Control blocked the unsigned local build until it was turned off by the machine owner.
4. Transitive `System.Security.Cryptography.Pkcs` security advisory; pinned a patched version.

## Maintenance candidates (two-year view)

- Refresh and re-import the FDA data. The importer can be run again safely.
- Keyword search will slow down past tens of thousands of rows. Replace the in-memory typo search with database full-text or trigram search.
- Decide how report versions are stored.
- Add customer password reset and email notifications. Neither exists yet.
- Decide who may approve new employees, possibly with a separate role.
- Upgrade EF Core, .NET and QuestPDF, and check the QuestPDF licence.
- Add an audit log for sharing and revoking.
- Plan backups and how long comments are kept.

## Manual test log (template: Test No, Description, Expected, Actual, Pass/Fail)

"Automated" = covered by `dotnet test` on 2026-11-12, when 26 of 26 tests passed (the suite has since grown to 94, all passing on 2026-12-10). "Browser" = seen in the in-app browser. Rows marked **TO RUN** have not been performed; the student fills Actual and Pass/Fail from their own run.

| # | Test | Expected | Actual | Result |
|---|------|----------|--------|--------|
| 1 | Login employee1 with correct password | Redirect to Projects dashboard | Reached search/projects pages (browser); redirect asserted | Pass (browser + automated) |
| 2 | Login with wrong password | "Invalid email or password", not signed in | Asserted by test | Pass (automated) |
| 3 | Five wrong passwords | Account locked 5 minutes | Run 2026-11-19 against the running app: attempts 1-4 invalid message, 5-6 lockout, correct password refused | Pass |
| 4 | Logout from nav | Session ends, Login page, protected pages redirect | Asserted by test | Pass (automated) |
| 5 | Register new employee | "Awaiting approval", no employee menus or pages | Asserted by test | Pass (automated) |
| 6 | Approve pending employee | Account can use Projects after re-login | Asserted by test | Pass (automated) |
| 7 | Customer opens `/Staff/CreateCustomer`, `/Projects`, `/Notices` | Not allowed | Asserted by test | Pass (automated) |
| 8 | Employee creates customer account | Customer can log in and sees My projects | Asserted by test | Pass (automated) |
| 9 | Search `cardioplegia` | Exact results | Asserted (service) | Pass (automated) |
| 10 | Search `cardioplegai` (typo) | "No exact match, showing similar spellings", 26 results | 26 results, message shown | Pass (browser) |
| 11 | Search `qqqqzzzzxxxx` | 0 results, helpful empty state | 0 asserted; empty-state wording not viewed | **TO RUN** (UI) |
| 12 | Filter Class I | 175 results, pager keeps filter | Asserted by test | Pass (automated) |
| 13 | Date range from = to = one day | Only that day, inclusive | Asserted (service) | Pass (automated) |
| 14 | Sort by date asc/desc, class asc/desc, page through all | 616 unique rows, no repeats or gaps | Asserted for all four sorts | Pass (automated) |
| 15 | Open notice then Back | Returns to same search and filters | Back link is /Notices?q=cardioplegia (run 2026-11-19) | Pass |
| 16 | Add notice to review twice | Second attempt rejected with message | Asserted (service, DB constraint) | Pass (automated) |
| 17 | Create review with duplicate name in project | Rejected | Asserted | Pass (automated) |
| 18 | Remove notice from review | Confirmation, link and its comments gone, source notice kept | Asserted (service); confirmation page not viewed | Pass (automated) / **TO RUN** (UI) |
| 19 | Mark review Done, reopen | Status changes and persists | Asserted via fresh DB context | Pass (automated) |
| 20 | Restart app, check data persists | Reviews, shares, comments still present | Project and review present after restart (run 2026-11-19) | Pass |
| 21 | Employee2 opens/changes employee1's review | 404 | Asserted | Pass (automated) |
| 22 | Edit/delete another employee's comment | Refused | Asserted | Pass (automated) |
| 23 | Share review, preview, confirm | Customer sees review | Asserted (service/HTTP); preview page not viewed | Pass (automated) / **TO RUN** (UI) |
| 24 | Customer reads review; internal note/comment absent | Not in HTML | Asserted | Pass (automated) |
| 25 | Other customer opens review/PDF by URL, posts forged comment | 404 | Asserted | Pass (automated) |
| 26 | Customer comments on a notice | Employee sees it as "Customer feedback" | Posted as alice in the browser; employee review page shows "Customer feedback" label | Pass (browser) |
| 27 | Revoke share | Page, comment POST, PDF all 404 immediately | Asserted | Pass (automated) |
| 28 | Re-share after revoke | Works again | Asserted | Pass (automated) |
| 29 | POST without antiforgery token | 400 | Asserted | Pass (automated) |
| 30 | Download PDF as employee and as customer | PDF with summary, notices, shared comments, source URLs, no internal text | Text extracted from both PDFs (2 pages): summary, class counts, notices, source URLs and shared comment present; internal note and internal comment absent | Pass (scripted check) |
| 31 | Narrow (375 px) layout | No horizontal page scroll | Search page overflowed to 407 px (hidden text in the table); fixed with `.table-responsive{position:relative}`; customer review, projects, review, share pages measured OK | Fail then Pass (browser) |
| 32 | Keyboard Tab to nav links | Visible focus indicator | Bootstrap ring was only 25% opacity; added a 3px amber outline for links, buttons and fields | Pass after fix (browser, partial: nav links only) |
| 33 | Revoke on running app | Alice 404 on page, PDF and comment; Bob always 404 | Confirmed with scripted requests | Pass |
| 34 | Rename review (duplicate name / other employee) | Rejected / 404; own rename works | Asserted | Pass (automated) |

Add your own failed-then-fixed tests here (test 10's earlier failure: the first browser run showed 616 results with an empty search box because the query string was ignored; fixed and retested).

## Git evidence to collect (student)

Work is currently uncommitted on branch `w7`. Commit in meaningful slices under your own name, then pick: a branch or PR for each story you own, the commit that fixed the search binding bug, and one commit showing tests. Explain what each shows; do not paste a history screenshot.

## Course mapping worth citing

ERD and keys (weeks 2 to 4, and 6), normalisation to 3NF (week 5), referential actions and constraints in `ApplicationDbContext` (week 6), query predicates, ranges, sorting, joins as used by the search and project queries (weeks 7 to 10).
