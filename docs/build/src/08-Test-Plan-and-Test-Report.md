---
title: Test Plan and Test Report
subtitle: Strategy, automated test inventory, manual test log, bugs found and results
---

## Current release update (14 December 2026)

The current full suite passed 135 tests using the real application and throw-away LocalDB databases. Added coverage exercises role-scoped live project data, duplicate notice counting, revoked shares, the redesigned shell and creator-only HeartSense access. A native Windows Bluetooth probe received a real GT 5 measurement. The browser-to-watch workflow still needs a recorded hardware run on the HeartSense page. The dated manual evidence below remains attributable to its original run.

# 1. Summary of results

| Measure | Result (10 December 2026) |
|---|---|
| Automated tests | **135 passed, 0 failed** (xUnit, real application, LocalDB) |
| Build | 0 errors, 0 warnings |
| Test rounds | Five rounds, a follow-up verification round, and further AI code reviews (see 1.1) |
| Bugs found and fixed | 32 (listed in section 6) |
| AI tools used | Claude wrote the fixes and the automated tests; Codex reviewed the code four times without changing it (see 1.1) |
| Not done | A live keyboard-only run, a real screen-reader run, a penetration test |

## 1.1 How AI tools were used

Two AI tools were used in this work, as the module's Category Two AI policy allows.

| Tool | What it is | What it did | What it did not do |
|---|---|---|---|
| Claude (Anthropic), used through Claude Code | An AI coding assistant, directed by a team member | Wrote the code of the final application and its automated tests, fixed the bugs in section 6, ran the test suite and carried out the browser checks in section 5 | It did not set the requirements. The user stories and wireframes were written and agreed by the team |
| Codex CLI (OpenAI) | An AI code reviewer, run in read-only mode | Read the source code and reported possible bugs: three reviews in November and one in December 2026 | It could not change files or run tests. Each finding was confirmed, by reproducing it or by reading the code, before anything was fixed |

In the "Found by" column of section 6, "Codex review" means one of these AI reviews. "Test", "Browser" and "Stress test" mean checks run during development with Claude.

The findings of the December review are in `CODEX_REVIEW_FINDINGS.md`. They were not fixed before submission and are recorded there as known issues.

# 2. Test strategy

| Level | Approach |
|---|---|
| Automated, whole application | `WebApplicationFactory` starts the real application against a new LocalDB database per test class. Tests sign in with real forms and antiforgery tokens and check status codes, redirects and page content |
| Automated, services | Importer, search and workspace services are called directly for boundary and concurrency cases |
| Manual | Browser walkthroughs of the employee and customer journeys, a phone-width layout check, an accessibility audit of the page structure, and reading the generated PDF |
| Review | Three independent read-only source reviews. Each confirmed finding was fixed and given a test so it cannot come back |

Entry criteria: the solution builds and LocalDB is available. Exit criteria: all automated tests pass and no known high or medium bug is open.

# 3. Test environment

| Item | Value |
|---|---|
| Machine | Windows 11, .NET SDK 10.0.403 |
| Database | SQL Server LocalDB (`MSSQLLocalDB`), temporary databases named `AndtrTest_<id>` |
| Browser | Built-in application browser pane |
| Data | Imported catalogue of 616 notices; demo users employee1, employee2, alice, bob |

# 4. Automated test inventory

| Group | Tests | What they prove |
|---|---|---|
| Authentication and onboarding | `Anonymous_users_are_sent_to_login`, `Login_failure_shows_error…`, `Employee_and_customer_land_on_their_own_dashboards_and_logout_ends_session`, `Registered_employee_has_no_access_until_approved`, `Employee_can_create_a_customer_account…` | US-01 to US-04 |
| Access control | `Customers_cannot_use_staff_pages…`, `Unshared_review_is_invisible_to_every_customer`, `Sharing_grants_only_the_owning_customer_and_revocation_blocks…`, `Other_employees_cannot_open_or_change_my_review_by_default`, `Customer_project_dashboard_lists_only_own…`, `Forged_post_without_antiforgery_token_is_rejected` | Isolation between customers and employees, revocation |
| Finding saved reviews | `Status_filter_lists_only_reviews_with_that_status` | US-11 status filter |
| Review workflow | `Review_workflow_add_duplicate_remove_done_and_comment_ownership`, `Database_rejects_duplicate_review_notice_pairs…`, `Notices_cannot_be_added_to_a_Done_review_until_reopened`, `Employee_pdf_downloads_for_own_review` | US-09, 13 to 16, 25 |
| Import | `Imported_catalogue_matches_the_original_workbook_row_for_row`, `Import_loads_all_rows…`, `Repeat_import_is_idempotent`, `Import_reports_duplicates_invalid_class…`, `Import_is_case_insensitive_on_keys…`, `Two_importers_starting_together…` | Repeatable, safe import |
| Search | `Exact_search_finds_matches_and_typo_falls_back_to_fuzzy`, `Wildcard_characters_are_treated_literally`, `Class_filter_and_inclusive_date_boundaries`, `Paging_is_stable…` (four sort orders), `Sort_by_date_and_class_orders_correctly`, `Fuzzy_search_covers_reason_and_recall_number_fields`, `Search_page_applies_query_string_filters…` | US-05 to US-07 |
| Hostile input | `Employee_get_with_odd_input_never_returns_5xx` (17 URLs), `Very_long_query_is_handled`, `Customer_get_missing_ids_is_404`, `Login_return_url_must_be_local`, `Posts_with_bad_data_fail_cleanly_without_500`, `Add_notice_return_url_open_redirect_is_blocked`, `Comment_text_is_html_encoded_on_both_sides`, `Registration_validation_errors_are_shown…`, `Account_lockout_after_repeated_failures`, `Huge_page_number…`, `Approve_and_reject_without_id…`, `Long_multiline_comments_do_not_break_pdf_download` | No server errors, no leaks, no open redirect |
| Policy | `With_flag_on_other_employees_can_open_reviews…`, `Employee_can_still_only_edit_own_comments_with_flag_on`, `Project_pages_hide_reviews_the_policy_hides` | Visibility setting behaves consistently |
| Concurrency | `Concurrent_double_share_creates_exactly_one_active_grant`, `Customer_comments_racing_a_revoke…`, `Comments_racing_a_notice_removal_leave_no_orphans`, `Heavy_concurrent_comment_share_revoke_remove_load_throws_nothing` | Races and load |
| Rendering | `Public_employee_and_customer_pages_all_render` | Views render without errors |
| Review rules and error pages (December 2026) | `Not_found_pages_keep_the_404_status_and_explain_it`, `Notices_cannot_be_removed_from_a_Done_review_until_it_is_reopened`, `A_reversed_date_range_is_swapped_instead_of_returning_nothing`, `Only_absolute_http_links_from_imported_data_are_clickable` (8 cases), `Failed_customer_account_creation_does_not_leave_an_empty_organisation`, `Status_page_and_access_denied_render_for_anonymous_users`, `Logged_in_users_are_sent_away_from_the_registration_page`, `Rich_demo_data_covers_every_state_and_is_created_once`, `Customers_see_only_their_shared_reviews_and_no_internal_text_in_the_rich_data` | The December fixes and the rich demo data. All pass (files `ReviewRulesAndErrorPageTests.cs` and `RichDemoSeedTests.cs`) |

# 5. Manual test log

Format: number, description, expected result, actual result, pass or fail. "Auto" means covered by the automated suite. "Browser" means checked in the browser.

| No | Test | Expected | Actual | Result |
|---|---|---|---|---|
| 1 | Log in as employee1 with the correct password | Employee dashboard | Reached the projects and search pages | Pass (Browser, Auto) |
| 2 | Log in with a wrong password | Error message, not signed in | As expected | Pass (Auto) |
| 3 | Six wrong passwords, then the right one | Account locked, "Too many failed attempts" | As expected | Pass (Auto) |
| 4 | Log out | Session ends, sign-in page, protected pages redirect | As expected | Pass (Auto) |
| 5 | Register a new employee | "Awaiting approval", no employee pages | As expected | Pass (Auto) |
| 6 | Approve the pending employee | Can use Projects after signing in again | As expected | Pass (Auto) |
| 7 | Customer opens staff pages | Refused | As expected | Pass (Auto) |
| 8 | Employee creates a customer account | Customer can sign in | As expected | Pass (Auto) |
| 9 | Search `cardioplegia` | Exact matches | Results returned | Pass (Auto) |
| 10 | Search the typo `cardioplegai` | "No exact match, showing similar spellings" | 26 results and message shown | Pass (Browser, Auto) |
| 11 | Search with a swapped-letter typo (`sael`) | Match "seal" | Initially no match; fixed to count a swap as one edit | Fail then Pass |
| 12 | Filter Class I | 175 results, pager keeps the filter | As expected | Pass (Auto) |
| 13 | Date range with from equal to one day | Only that day | As expected | Pass (Auto) |
| 14 | Page through all four sort orders | 616 unique rows, no gaps or repeats | As expected | Pass (Auto) |
| 15 | Open `/Notices?q=cardioplegai&sort=class_desc` directly | Filters applied | First run showed 616 results with an empty box; fixed; now works | Fail then Pass (Browser) |
| 16 | Add the same notice twice | Second attempt rejected | As expected | Pass (Auto) |
| 17 | Create a review with a duplicate name | Rejected | As expected | Pass (Auto) |
| 18 | Remove a notice | Link and its comments gone, source notice kept | As expected | Pass (Auto) |
| 19 | Mark Done, reopen | Status changes and persists | As expected | Pass (Auto) |
| 20 | Add a notice to a Done review | Refused until reopened | As expected | Pass (Auto) |
| 21 | Stop and restart the application | Data and comments still present; import reports 616 unchanged | As expected | Pass (Browser) |
| 22 | Drop the database and start from scratch | Migrations run, 616 notices imported | As expected | Pass (Browser) |
| 23 | Employee2 opens employee1's review | Not found | As expected | Pass (Auto) |
| 24 | Edit another employee's comment | Refused | As expected | Pass (Auto) |
| 25 | Share the demo review and open it as alice | Review visible, no internal text | As expected | Pass (Browser, Auto) |
| 26 | Bob opens alice's review or PDF, or posts a comment | Not found | As expected | Pass (Auto) |
| 27 | Alice comments on a notice | Employee sees "Customer feedback" | Comment stored and shown to the employee | Pass (Auto) |
| 28 | Revoke the share | Page, comment and PDF not found at once | As expected | Pass (Auto) |
| 29 | Share again after revoke | Works again | As expected | Pass (Auto) |
| 30 | Post without an antiforgery token | Rejected (400) | As expected | Pass (Auto) |
| 31 | Download the customer PDF and read its text | Summary, notices, shared comments, source URLs, no internal text | Matched; no internal text found | Pass (Browser) |
| 32 | Long multi-line comments, then download the PDF | PDF still downloads | Crashed (500) before the fix; fixed | Fail then Pass (Auto) |
| 33 | Customer review page at 375 px width | Readable, no sideways scrolling | No overflow | Pass (Browser) |
| 34 | Accessibility audit of 10 employee pages | Labels, one h1, no duplicate ids, skip link | No defects | Pass (Browser) |
| 35 | Keyboard-only walkthrough with real key presses | Usable, visible focus | **Not performed** (browser pane hidden); structure checked instead | Not run |
| 36 | Screen reader | Meaningful names for all controls | **Not performed**; accessibility tree checked instead | Not run |

# 6. Bugs found and fixed

| No | Severity | Found by | Bug | Fix |
|---|---|---|---|---|
| 1 | High | Browser | Search ignored the query string | Bind the query model without a prefix |
| 2 | Medium | Test | Names longer than 200 characters caused an error page | Length checks in the service |
| 3 | Medium | Codex review | A customer comment could be saved after a concurrent revoke | Check and insert in one serializable transaction |
| 4 | Medium | Codex review | Long multi-line comments crashed the PDF | Allow content to paginate |
| 5 | Medium | Codex review | A huge page number overflowed the SQL offset | Clamp the page number |
| 6 | Low | Codex review | Approve or reject without an id caused an error page | Return not found |
| 7 | Medium | Codex review | A comment could attach to a notice being removed | Membership check inside the transaction |
| 8 | Medium | Codex review | Project pages listed reviews the visibility policy hides | Filter reviews through the policy |
| 9 | Medium | Codex review | Two instances importing at once could stop start-up | Retry once after a unique-key conflict |
| 10 | Medium | Codex review | Product-code letter case broke repeat imports | Case-insensitive key lookup |
| 11 | Medium | Codex review | One over-long field aborted the whole import | Reject that row, import the rest |
| 12 | Medium | Codex review | Typo search ignored reason and recall number | Include both fields |
| 13 | Medium | Test | A swapped-letter typo needed two edits | Distance counts an adjacent swap as one |
| 14 | Low | Browser | Start-up warning about savepoints with MARS | Removed the MARS setting |
| 15 | Medium | Test | Notice removal could leave an orphaned comment (about 1 run in 3) | Delete the link first, then the comments, in one serializable transaction |
| 16 | Medium | Stress test | Double click on Remove caused an error page | Treat as already removed; deadlock victims get a retry message |
| 17 | Medium | Codex review 3 | Concurrent creation of the same project or review name, or renaming to a taken name, could surface a database error | Catch the unique-index conflict and return a friendly conflict message |
| 18 | Medium | Codex review 3 | Two requests creating the same new customer organisation could fail on the unique name | Reload the organisation created by the other request |
| 19 | Medium | Codex review 3 | Concurrent Done and reopen requests could leave status and completion time inconsistent | Status and completion time are now one UPDATE statement |
| 20 | Medium | Codex review 3 | A notice could be added to a review marked Done a moment earlier | Done check and insert run in one serializable transaction |
| 21 | Medium | Codex review 3 | Editing or deleting a comment that a concurrent request had removed caused an error | Return not found |
| 22 | Medium | Codex review 3 | Malformed values such as done=garbage or noticeId=garbage were silently turned into defaults and changed data | Posts with unbindable values now answer 400 and change nothing |
| 23 | Medium | Codex review 3 | A null row in an import file aborted the whole import | Reject the row and continue |
| 24 | Low | Codex review 3 | A source label over 100 characters aborted an import | Label is truncated to the column length |
| 25 | Low | Codex review 3 | Approve, reject and customer creation ignored Identity failures and reported success | Results are checked and errors shown; a customer without a role is removed |
| 26 | Low | Codex review 3 | A failed notice removal was announced as a success | Error message shown |
| 27 | Low | Codex review 3 | Approve and Reject buttons had identical accessible names | Names include the applicant |
| 28 | Medium | Codex review 3, SQL | Validation script could commit bad data and counted any error as a pass | Always roll back, check the expected error number, check prerequisites |
| 29 | Low | Codex review 3, SQL | Cascade test could not detect orphaned links | Review ids captured before the delete |
| 30 | Low | Codex review 3, docs | Three column types and the transaction coverage were described wrongly | Documents corrected |
| 31 | Medium | Stress test after review 3 | Under heavy load a deadlock victim surfaced as a raw database error from a pre-check read | All serializable operations run under a bounded retry; 12 stress loops, 0 failures (about 1 failure in 8 before) |
| 32 | Low | Story test, 10 December | The projects page status filter also listed reviews with the other status | Narrow each project's reviews by status before the text search |

Two behaviour gaps from the wireframes were also fixed: Done reviews now refuse new notices, and comments on the customer page carry an (Employee) or (Customer) label.

# 7. Limitations of the evidence

- The race fixes are tested with parallel requests; one revoke-race test is probabilistic and can pass on unfixed code.
- The Codex reviews only read the source code. Where Codex reported no issue, that agrees with the passing tests but does not prove there is none.
- The keyboard and screen-reader checks are structural proxies, not live assistive-technology runs.
- Six listed differences from the wireframes remain (see the Software Design document), including the absence of saved report versions.
- The third Codex review pointed out that the revoke-race test compares timestamps set by the application, so it cannot prove which database change committed first. This is a known gap. Two other checks cover it: a comment posted after a revoke is always rejected, and the repeated stress runs pass.
- While Claude was working, a team member edited two files directly (review renaming, a PDF preview link, a view model change and an extra focus style). All tests pass with those changes in place.

# 8. How to re-run

```
cd WebApplication1
dotnet test
```

Stop any running copy of the application first, because the build needs to replace its files.
