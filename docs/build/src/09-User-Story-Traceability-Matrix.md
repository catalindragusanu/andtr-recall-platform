---
title: User Story Traceability Matrix
subtitle: All 25 stories traced to wireframes, implementation, tests and verification status
---

## Current release update (14 December 2026)

Post-baseline enhancements extend WF-02 with inline Add to review, WF-05 with project-card previews and a role-scoped live overview, and WF-08 with the findings and PDF preview. The opt-in HeartSense panel and animated login are release additions outside the original US-01 to US-25 acceptance list.

# 1. How to read this matrix

Each of the 25 agreed stories is traced to its wireframe, the place in the application that implements it, the acceptance criteria, the tests that cover it, and an honest verification status.

| Status | Meaning |
|---|---|
| Verified (automated) | An automated test of the behaviour passed on 12 November 2026 (77 of 77 passing) |
| Verified (automated and browser) | Also seen working in the browser |
| Partly verified | Built and rendered, but one important step has no dedicated test or hand check yet |

The stories, wireframe mapping and contributor attribution come from the team's PDF *User Stories W2 Final Common List in W3 decided and Wireframes mapping*. Original IDs are kept unchanged.

# 2. Matrix

| ID | Wireframe | Priority | Acceptance criteria | Implementation entry point | Tests | Status |
|---|---|---|---|---|---|---|
| US-01 | WF-01 | Must | Valid sign-in reaches the role dashboard; bad sign-in shows an error; lockout after 5 failures | `AccountController.Login`, `HomeController.Index` | `Employee_and_customer_land_on_their_own_dashboards…`, `Login_failure_shows_error…`, `Account_lockout_after_repeated_failures` | Verified (automated and browser) |
| US-02 | WF-01 | Must | Logout ends the session and returns to the sign-in page | `AccountController.Logout` | `Employee_and_customer_land_on_their_own_dashboards_and_logout_ends_session` | Verified (automated) |
| US-03 | WF-02 | Must | Registration creates a role-less account; employee features only after approval | `AccountController.Register`, `StaffController.Approvals`, `Approve` | `Registered_employee_has_no_access_until_approved`, `Registration_validation_errors_are_shown…` | Verified (automated) |
| US-04 | WF-02 | Must | Employee creates a customer account that can sign in | `StaffController.CreateCustomer` | `Employee_can_create_a_customer_account_who_can_log_in` | Verified (automated) |
| US-05 | WF-03 | Must (typo tolerance planned) | Multi-word search; bounded typo tolerance only when nothing matches exactly | `NoticesController.Index`, `NoticeSearchService` | `Exact_search_finds_matches_and_typo_falls_back_to_fuzzy`, `Fuzzy_search_covers_reason_and_recall_number_fields`, `Wildcard_characters_are_treated_literally` | Verified (automated and browser) |
| US-06 | WF-03 | Must | Filter by class, company and date range (inclusive) | `NoticeSearchService` | `Class_filter_and_inclusive_date_boundaries`, `Search_page_applies_query_string_filters…` | Verified (automated) |
| US-07 | WF-03 | Must | Sort by date and class; stable paging that keeps filters | `NoticeSearchService`, `Views/Notices/Index` | `Paging_is_stable…`, `Sort_by_date_and_class_orders_correctly`, `Huge_page_number…` | Verified (automated and browser) |
| US-08 | WF-04 | Must | Full notice details with accurately labelled dates and source reference | `NoticesController.Details`, `_NoticeFacts` | `Public_employee_and_customer_pages_all_render` | Partly verified (renders; viewed in browser; no content-level test) |
| US-09 | WF-04 | Must | Add a notice to a chosen review; duplicates rejected; Done reviews refuse; source untouched | `ReviewsController.AddNotice`, `WorkspaceService.AddNoticeAsync` | `Review_workflow…`, `Database_rejects_duplicate_review_notice_pairs…`, `Notices_cannot_be_added_to_a_Done_review…` | Verified (automated) |
| US-10 | WF-05 | Must | Employee creates a project for a customer; unique name per customer | `ProjectsController.Create`, `WorkspaceService.CreateProjectAsync` | `Posts_with_bad_data_fail_cleanly…` (rejection paths) | Partly verified (success path not asserted by a dedicated test) |
| US-11 | WF-05 | Must | Find and reopen saved reviews by text and status | `ProjectsController.Index` | `Status_filter_lists_only_reviews_with_that_status`, `Project_pages_hide_reviews_the_policy_hides` (listing) | Verified (automated); search by customer name not asserted |
| US-12 | WF-05 | Must | Customer sees only own projects and actively shared reviews | `CustomerController.Index`, `Project` | `Customer_project_dashboard_lists_only_own_projects_and_shared_reviews` | Verified (automated) |
| US-13 | WF-06 | Must | Named review within a project; unique per project | `ReviewsController.Create` | `Review_workflow…` | Verified (automated) |
| US-14 | WF-06 | Must | Remove notice after confirmation; its comments deleted; source kept | `ReviewsController.ConfirmRemove`, `RemoveNotice` | `Review_workflow…`, `Comments_racing_a_notice_removal…`, `Heavy_concurrent…` | Verified (automated) |
| US-15 | WF-06 | Must | Mark Done and reopen; status persists and is shown | `ReviewsController.Status` | `Review_workflow…` | Verified (automated) |
| US-16 | WF-07 | Must | Add, edit, delete own comments only; notice or review level | `ReviewsController.AddComment`, `EditComment`, `DeleteComment` | `Review_workflow…`, `Employee_can_still_only_edit_own_comments_with_flag_on` | Verified (automated) |
| US-17 | WF-07 | Must | Employee reads customer comments, labelled | `Views/Reviews/Details` | `Sharing_grants_only_the_owning_customer…` | Verified (automated) |
| US-18 | WF-08 | Must (PDF planned) | Share with preview and confirmation; one active grant | `ReviewsController.Share`, `WorkspaceService.ShareAsync` | `Sharing_grants_only_the_owning_customer…`, `Concurrent_double_share…` | Verified (automated and browser) |
| US-19 | WF-08 | Must | Revoke blocks page, comment and PDF at once; history kept; re-share works | `ReviewsController.Revoke` | `Sharing_grants_only_the_owning_customer…`, `Customer_comments_racing_a_revoke…` | Verified (automated) |
| US-20 | WF-09 | Must | Customer reads notices and shared employee comments; no internal content | `CustomerController.Review` | `Sharing_grants_only_the_owning_customer…` | Verified (automated and browser) |
| US-21 | WF-09 | Must | Customer comments on a review or notice; blocked after revoke | `CustomerController.Comment` | `Sharing_grants_only_the_owning_customer…`, `Customer_comments_racing_a_revoke…` | Verified (automated) |
| US-22 | WF-09 | Must | Customer sees review status | `Views/Customer/*` | `Public_employee_and_customer_pages_all_render` | Partly verified (seen in browser; no assertion on the badge) |
| US-23 | WF-10 | Must | Customer lists reports available in a project | `CustomerController.Project` | `Public_employee_and_customer_pages_all_render` | Partly verified (list view renders; no content test) |
| US-24 | WF-10 | Must | Clear, professional PDF from stored data | `CustomerController.Pdf`, `ReportService` | `Sharing_grants_only_the_owning_customer…`, `Long_multiline_comments_do_not_break_pdf_download` | Verified (automated); text read manually; no versions |
| US-25 | WF-10 | Must | Employee downloads the same findings PDF | `ReviewsController.Pdf` | `Employee_pdf_downloads_for_own_review` | Verified (automated) |

# 3. Wireframe coverage

| Wireframe | Stories | Built screen |
|---|---|---|
| WF-01 Login | US-01, US-02 | Sign-in page; logout in navigation |
| WF-02 Account creation | US-03, US-04 | Employee registration; customer creation; approvals |
| WF-03 Search and results | US-05, US-06, US-07 | `/Notices` |
| WF-04 Notice details | US-08, US-09 | `/Notices/Details/{id}` |
| WF-05 Projects dashboard | US-10, US-11, US-12 | `/Projects` (employee), `/Customer` (customer) |
| WF-06 Review editor | US-13, US-14, US-15 | `/Reviews/Details/{id}` |
| WF-07 Review comments panel | US-16, US-17 | Comments section of the review editor |
| WF-08 Sharing panel | US-18, US-19 | `/Reviews/Share/{id}` |
| WF-09 Customer review page | US-20, US-21, US-22 | `/Customer/Review/{id}` |
| WF-10 Project reports page | US-23, US-24, US-25 | `/Customer/Project/{id}`, PDF |

# 4. Outstanding gaps

- Dedicated tests for US-08, US-10, US-22 and US-23 content are still to be written or run by hand.
- Report versioning (WF-10 "saved versions") is not implemented; the report is regenerated per request.
- Real-data acceptance is pending until the approved dataset is imported.
- Team decisions are open for multi-customer sharing, others' reviews, internal notes policy, approval authority, meaning of Done, and report versioning.
