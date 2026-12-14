# Test and bug-fix report (2026-11-12)

## Current verification — 14 December 2026

The full xUnit suite passed **135 tests, 0 failures** against disposable SQL Server LocalDB databases. This includes live overview access and notice deduplication, revoked review visibility, the design shell, and creator-only HeartSense markup.

A Windows-native Bluetooth probe received one live Huawei Watch GT 5 reading. A JavaScript probe confirmed that a stalled browser connection times out and restores Connect. The Chrome or Edge hardware flow, 3D rendering and full accessibility walkthrough are separate manual checks and were not recorded as passing in this run. The Windows test run emitted a cleanup warning for an executable held open by another app instance.


Update (2026-12-10): `dotnet test` = **94 passed, 0 failed**. A story test of US-10 to US-19 found that the projects page status filter also listed reviews with the other status; fixed, with `Status_filter_lists_only_reviews_with_that_status`.

State on 2026-12-07: `dotnet test` = **93 passed, 0 failed** (LocalDB, real app via WebApplicationFactory). Build 0 errors, 0 warnings. The 77-test figure below is the count at the time of the Codex fixes.

Who did what: two AI tools were used. **Claude** (Anthropic's AI coding assistant, used through Claude Code) wrote the fixes and the tests and ran the app and the browser checks. **Codex CLI 0.166.0** (OpenAI), running in read-only mode, carried out the two code reviews in this log; it could not run tests or change files. Each finding was reproduced or checked by reading the code before it was fixed. For one (the PDF crash) a test was written that failed before the fix and passes after it.

## Rounds

| # | Round | Method | Result |
|---|-------|--------|--------|
| 1 | Hostile/odd input | 27 new HTTP tests: bad page/date/class/sort values, SQL and wildcard text, 5000-char query, missing ids, open-redirect return URLs, XSS in comments, bad registration data, lockout | 1 bug: 500-character project name caused HTTP 500 |
| 2 | Codex review #1 + browser | Codex source review; in-app browser: share, customer review at 375 px, customer PDF downloaded and its text read | 4 Codex bugs. Browser: no horizontal overflow, no internal note in page or PDF |
| 3 | Codex review #2 | Different areas: views, Identity config, importer, state transitions, fuzzy search | 6 bugs; plus a search weakness found by the new test |
| 4 | Fresh setup and restart | Dropped the dev database, ran the app from scratch, added a comment, restarted | 616 rows imported; restart re-import = 616 unchanged; comment still present after restart. Found and removed an EF "savepoints disabled (MARS)" warning |
| 5 | Final full run | Whole suite after all fixes | 62/62 pass |

## Bugs found and fixed

| # | Severity | Found by | Bug | Fix | Regression test |
|---|----------|----------|-----|-----|-----------------|
| 1 | Medium | Claude test | Project/review name over 200 chars (or description over 2000) → HTTP 500 | Length checks in `WorkspaceService` | `Posts_with_bad_data_fail_cleanly_without_500` |
| 2 | Medium | Codex #1 | Customer comment could commit after a concurrent revoke | Grant re-check and insert in one serializable transaction | covered by sequential revoke tests; concurrent timing not reproduced |
| 3 | Medium | Codex #1 | Valid long/multiline comments crashed both PDF downloads (`ShowEntire`) | Removed `ShowEntire` so blocks paginate | `Long_multiline_comments_do_not_break_pdf_download` (failed before, passes after) |
| 4 | Medium | Codex #1 | `?page=143165578` overflowed the SQL offset → 500 | Page clamped to 1…100000 | `Huge_page_number_does_not_overflow_the_offset` |
| 5 | Low | Codex #1 | Approve/Reject without `id` → 500 | Null/empty id → 404 | `Approve_and_reject_without_id_are_404_not_500` |
| 6 | Medium | Codex #2 | Comment could be inserted for a notice being removed at the same moment | Membership check and insert in one serializable transaction (employee and customer) | not reproduced concurrently |
| 7 | Medium | Codex #2 | With `EmployeesSeeAllWork` switched off, project pages still listed other employees' reviews | Project index/details filtered through the ownership policy | not separately tested |
| 8 | Medium | Codex #2 | Two instances importing at once could crash start-up on the unique key | Catch, clear tracker, retry once | not reproduced with two processes |
| 9 | Medium | Codex #2 | Import keys were case-sensitive in code but not in SQL Server → repeat import aborted | Case-insensitive lookup | `Import_is_case_insensitive_on_keys…` |
| 10 | Medium | Codex #2 | One over-long field aborted the whole import | Per-row field-length rejection with row errors | same test |
| 11 | Medium | Codex #2 | Fuzzy fallback ignored recall reason and recall number | Included both fields | `Fuzzy_search_covers_reason_and_recall_number_fields` |
| 12 | Medium | New test | A swapped-letter typo (`sael` for `seal`) counted as two edits and found nothing | Switched to a distance where an adjacent swap costs one | same test |
| 13 | Low | Test round 4 | Noisy EF savepoint/MARS warning at start-up | Removed `MultipleActiveResultSets` from the connection string | full suite re-run |
| 14 | High (earlier) | Browser, before these rounds | Search ignored query-string filters | `[Bind(Prefix = "")]` | `SearchPageTests` |

## Follow-up round (verification of the earlier gaps)

| Item | What was done | Result |
|------|---------------|--------|
| Race: comment vs revoke, comment vs notice removal | `RaceTests`: 8 parallel comments racing a revoke / removal, 5 rounds each | Removal race **failed about 1 run in 3 with the first fix**: removal deleted comments before deleting the link, so a comment committed in between was orphaned. Fixed by deleting the link first, then the comments, in one serializable transaction. After the fix: 14 consecutive runs, 0 failures. The revoke race did not fail without the fix in 2 tries (serializable weakened to read-committed made it fail 1 of 2 runs for the combined pair), so that test is probabilistic |
| Concurrent start-up import | Two importers on one empty database in parallel, with the same retry used at start-up | 616 rows, no crash, no duplicates |
| Visibility flag off, foreign review in my project | `Project_pages_hide_reviews_the_policy_hides` | Pass |
| Accessibility (automated DOM audit of 10 employee pages) | Every form control has a label, one h1 per page, no heading-level jumps, no duplicate ids, no positive tabindex, skip link targets a focusable `#main`, `lang="en"` | No defects |
| Keyboard | Real Tab key presses could not be sent (browser pane was not drawing). Verified in CSS instead: two `:focus-visible` outline rules plus Bootstrap's button focus shadow exist | **Live keyboard pass not done** |
| Screen reader | Not done | Not done |

## Verification round (the previously unverified items)

| Item | Method | Result |
|------|--------|--------|
| Deadlocks / heavy load | `Heavy_concurrent_comment_share_revoke_remove_load_throws_nothing`: 6 reviews x 40 random concurrent comment/remove/share/revoke calls, repeated 4 runs | **Found a bug**: concurrent double "Remove notice" threw `DbUpdateConcurrencyException` (an error page on a double click). Fixed (treated as already removed). No deadlock (error 1205) occurred; a handler now returns a "busy, try again" message if one ever does. After the fix 4 runs, 0 errors |
| Wireframe comparison | Viewed WF-03 (search), WF-04 (notice details), WF-06/WF-08 (review editor and sharing), WF-09 (customer portal), WF-10 (project reports) against the built screens | See gaps below; three fixed |
| Keyboard | Real key presses are impossible while the browser pane is hidden. Checked instead: tab order is DOM order, no positive tabindex, every control is a native link/button/input, skip link targets a focusable main, focus-visible CSS present | Not a live keystroke test |
| Screen reader | Browser accessibility tree read for the share and notice pages: every link, button, checkbox and select has an accessible name | Proxy only; no actual screen reader run |

Fixed from the wireframe comparison: completed (Done) reviews now refuse new notices (WF-04: "Completed reviews must be reopened first"; test added) and the notice page says so; comments on the customer review page now carry an (Employee)/(Customer) label (WF-09).

Remaining differences from the wireframes (documented, not changed):
* WF-03: wireframe has a pop-over filter with checkboxes, numbered page links and a "Latest recalls" start view; built version has an always-visible filter panel and Previous/Next paging.
* WF-04: wireframe has three cascading dropdowns (customer, project, review); built version has one grouped dropdown. Dates are labelled classification/posted/termination because the dataset has no "initiation date".
* WF-06: wireframe has breadcrumbs, a per-notice comment count with a link to the comments panel, and a "New review in this project" button on the review page; built version has a back link and a combined comments section.
* WF-08: wireframe shows a "Shared with" table and an in-page "Yes, revoke / Cancel" confirmation; built version shows a text state and a browser confirm dialog.
* WF-10: wireframe shows a report list with an inline preview and **saved report versions** (snapshots unaffected by later edits). The built version regenerates the PDF on request, so a customer's PDF changes when the review changes. This is the open "report versioning" decision, and the biggest functional difference.

## Not fixed / not verified

* Race fixes use serializable transactions; a deadlock victim now gets a "busy, try again" message. None occurred in tests.
* The revoke-race test is probabilistic: it can pass on unfixed code.
* Live keyboard-only walkthrough and a real screen reader run: not done (see verification table).
* Codex only read the source code. In some areas it reported no issue: access to other users' records by changing an id, antiforgery, leaks of internal content, open redirects, escaping in search and the Identity settings. That agrees with the passing access-control tests but does not prove there are no problems.
* A team member edited two files directly during this work: review renaming, a PDF preview link on the share page, a `Projects` view-model change and an extra focus rule in the CSS. All tests pass with those changes, but this report does not review them.

## Codex review 3 (final) and follow-up

Codex reported 20 findings in its third review. Claude fixed all of them; see the bug list in the Word document 08-Test-Plan-and-Test-Report (items 17 to 30). A stress test afterwards found one more problem (item 31): when SQL Server stopped one of two clashing requests to break a deadlock, the user saw a raw database error. All operations that use serializable transactions now retry instead. After the fixes: 77 of 77 tests pass and 12 repeated stress loops had 0 failures. The SQL validation script was rewritten (always rolls back, checks error numbers): 10 of 10 pass.
