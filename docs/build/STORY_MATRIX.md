# Story matrix (all 25 stories)

> **Current release:** The current release adds one-click notice linking for WF-02, live project overviews alongside WF-05, and a findings and PDF preview for WF-08. The HeartSense watch panel is a demonstration outside the original user-story baseline. [Current release guide](CURRENT_RELEASE.md)

Source for every row: `docs/User Stories W2 Final Common List in W3 decided and Wireframes mapping.pdf` pp. 1–2 (original IDs and contributor attribution kept as in the PDF; contributors are the people who proposed the story, not who implemented it here).

**Status key.** *Built* = compiles. *Test passed* = an automated test covering it passed. Run on 2026-11-12 after Smart App Control was turned off: `dotnet test` = **27 passed, 0 failed (includes a smoke test that renders every page)** (LocalDB, real app via WebApplicationFactory). Also checked by hand in the in-app browser: employee login, search with typo fallback and class sort, review page. Rows marked "not tested" still need a manual walkthrough. A search-binding bug (query string ignored by the controller) was found in the browser, fixed, and now has regression test `SearchPageTests`.

| ID | Wireframe | Priority | Acceptance (short) | Entry point | Test (file › method) | Status |
|----|-----------|----------|--------------------|-------------|----------------------|--------|
| US-01 Login to role dashboard | WF-01 | Must | Valid login → employee goes to Projects, customer to My projects; bad login shows error; lockout after 5 failures | `AccountController.Login`, `HomeController.Index` | AccessAndWorkflowTests › Employee_and_customer_land…, Login_failure… | Built, test passed |
| US-02 Logout | WF-01 | Must | POST logout ends session, returns to Login | `AccountController.Logout` (nav button) | …Employee_and_customer_land… | Built, test passed |
| US-03 Employee registration needs authorisation | WF-02 | Must | Register creates role-less account → "Awaiting approval"; employee pages refused until an approved employee approves | `AccountController.Register/Pending`, `StaffController.Approvals/Approve` | …Registered_employee_has_no_access_until_approved | Built, test passed |
| US-04 Employee creates customer account | WF-02 | Must | Employee enters organisation + contact + temporary password; customer can log in | `StaffController.CreateCustomer` | …Employee_can_create_a_customer_account… | Built, test passed |
| US-05 Similar-device search with typo tolerance | WF-03 | Must (typo: planned) | Multi-word AND search over product, company, description, reason; if no exact hit, bounded edit distance (≥4 chars: 1 edit, ≥8: 2) | `NoticesController.Index`, `NoticeSearchService` | ImportAndSearchTests › Exact_search…typo…, Wildcard… | Built, test passed |
| US-06 Filter class / date range / company | WF-03 | Must | Combine filters; date range inclusive on both ends on centre classification date | same | …Class_filter_and_inclusive_date_boundaries | Built, test passed |
| US-07 Sort + stable pages | WF-03 | Must | Sort date/class asc/desc, NoticeId tie-break, 15/page, filters kept in pager links | same, `Views/Notices/Index` | …Paging_is_stable…, …Sort_by_date_and_class… | Built, test passed |
| US-08 Notice details | WF-04 | Must | All source fields, dates labelled by meaning, source link; back keeps search context | `NoticesController.Details`, `_NoticeFacts` | (view only; manual walkthrough pending) | Built, not tested |
| US-09 Add notice to review (customer › project › review) | WF-04 | Must | Grouped selector; duplicate rejected; source notice never modified | `ReviewsController.AddNotice`, `WorkspaceService.AddNoticeAsync` | …Review_workflow…, …Database_rejects_duplicate… | Built, test passed |
| US-10 Create device project for customer | WF-05 | Must | Employee picks customer + name; unique per customer | `ProjectsController.Create` | (manual pending) | Built, not tested |
| US-11 Find / reopen saved reviews | WF-05 | Must | Text + status filter on projects page; links to review | `ProjectsController.Index` | AccessAndWorkflowTests › Status_filter_lists_only_reviews_with_that_status | Built, test passed |
| US-12 Customer views projects + shared reviews | WF-05 | Must | Only own projects; only actively shared reviews | `CustomerController.Index/Project` | …Customer_project_dashboard_lists_only_own… | Built, test passed |
| US-13 Create named review | WF-06 | Must | Unique per project; owner = creator | `ReviewsController.Create` | …Review_workflow… | Built, test passed |
| US-14 Remove notice from review | WF-06 | Must | Confirmation page; deletes link + that notice's comments in this review; source notice kept | `ReviewsController.ConfirmRemove/RemoveNotice` | …Review_workflow… | Built, test passed |
| US-15 Mark review Done | WF-06 | Must | Toggle Done/In progress; persisted; shown to customer (US-22) | `ReviewsController.Status` | …Review_workflow… | Built, test passed |
| US-16 Employee comments add/edit/delete own | WF-07 | Must | Own comments only; notice or review level; default internal, tick to share | `ReviewsController.AddComment/EditComment/DeleteComment` | …Review_workflow… | Built, test passed |
| US-17 Employee reads customer comments | WF-07 | Must | Customer comments labelled "Customer feedback" in review comment panel | `Views/Reviews/Details` | …Sharing_grants_only_the_owning_customer… | Built, test passed |
| US-18 Share review with customer (online + PDF) | WF-08 | Must (PDF: planned) | Preview, confirmation checkbox, state; shares to the project's customer | `ReviewsController.Share`, `WorkspaceService.ShareAsync` | …Sharing_grants_only… | Built, test passed |
| US-19 Revoke access | WF-08 | Must | Confirm; page, comment POST and PDF return 404 at once; history kept; re-share allowed | `ReviewsController.Revoke` | …Sharing_grants_only… | Built, test passed |
| US-20 Customer reads notices + employee comments | WF-09 | Must | Facts per notice + comments marked shared; internal notes/comments absent | `CustomerController.Review` | …Sharing_grants_only… | Built, test passed |
| US-21 Customer comments (review or notice) | WF-09 | Must | Validated target; cannot edit/delete anything; blocked after revoke | `CustomerController.Comment` | …Sharing_grants_only… | Built, test passed |
| US-22 Customer sees status | WF-09 | Must | Status badge on project list and review page | `Views/Customer/*` | (manual pending) | Built, not tested |
| US-23 Customer lists reports in a project | WF-10 | Must | "Reports available to you" table with Read online / Download PDF | `CustomerController.Project` | (manual pending) | Built, not tested |
| US-24 Customer reads professional report | WF-10 | Must | PDF from stored data: summary, class counts, notices, shared comments, source URLs | `CustomerController.Pdf`, `ReportService` | …Sharing_grants_only… (status/content-type only) | Built; test checks status/type only, PDF text not inspected |
| US-25 Employee downloads findings PDF | WF-10 | Must | Same document as the customer gets (customer-visible projection) | `ReviewsController.Pdf` | …Employee_pdf_downloads_for_own_review | Built, test passed |

## Not covered / open

* WF previews inside the sharing and report screens are text previews, not PDF thumbnails.
* No report versioning (PDF is regenerated on every request) – decision pending.
* Real data acceptance is pending (see `DESIGN_AND_SOURCES.md`).
* Browser walkthrough done only for employee search and review page; customer journey, keyboard and narrow-layout checks not done.
