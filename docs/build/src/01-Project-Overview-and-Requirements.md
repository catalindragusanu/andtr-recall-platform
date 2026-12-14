---
title: Project Overview and Requirements
subtitle: Case study, users, scope, requirements and open decisions
---

## Current release update (14 December 2026)

The current release adds role-scoped project cards and live project overviews, an optional animated sign-in background, and a creator-only watch panel on the HeartSense HS-5 demo project. These are release enhancements alongside the original coursework user stories. The watch panel displays received heart rate during the browser session.

# 1. Purpose of this document

This document describes what the ANDtr platform is for, who uses it, which requirements were agreed, and which decisions are still open. It is the starting point for the other documents in this set.

# 2. Case study

ANDtr is a company that carries out risk analysis and review work for medical devices. The live brief asks for a web platform where employees can:

- search a provided dataset of medical device safety and recall notices;
- identify notices that are relevant to a particular risk review;
- review and organise those notices, add comments, and store findings;
- share findings with customers, who can view them and add their own comments.

The brief lists two "nice to have" items: smarter search, and report generation from a risk review. In this project both are delivered as planned team stories (typo-tolerant search, PDF report) after the core workflow.

# 3. Users and roles

| Role | Description | What they can do |
|---|---|---|
| Employee | An authorised ANDtr staff member | Search notices, create projects and reviews, add and remove notices, comment, mark reviews Done, share and revoke, download the PDF, approve new employees, create customer accounts |
| Customer | A client whose device is being investigated | Sign in, see their own projects, read reviews explicitly shared with them, comment on a shared review or notice, download the shared report as a PDF |
| Pending employee | Someone who registered as an employee but is not yet approved | Can sign in but has no access to any feature until approved |

Customers are grouped into **customer organisations**. Several customer users can belong to one organisation. Sharing is done to the organisation that owns the project.

# 4. Terms

| Term | Meaning |
|---|---|
| Customer | The client whose devices are being investigated. A customer can have multiple projects |
| Project | Work relating to one device a customer is developing. Each project belongs to one customer |
| Notice | An original safety recall record from the dataset. Read-only |
| Review | An analysis within a project that groups relevant notices and comments |
| Findings | Relevant notices and the observations recorded about them |
| Report | A formatted presentation of a review's findings, downloadable as a PDF |
| Recall class | The classification recorded for a recall (Class I, II or III) |
| Recall dates | Dates recorded for a recall. These are source-specific (classification, posted, termination) and are not the dates a device failed |

# 5. Agreed user stories

The team agreed 25 user stories (Final Common List, week 3). Every story is traced to a wireframe, an implementation entry point and a test in the *User Story Traceability Matrix* document.

| ID | Role | Story (short form) | Wireframe |
|---|---|---|---|
| US-01 | Employee or customer | Log in and reach the dashboard for my role | WF-01 |
| US-02 | Employee or customer | Log out to end my session | WF-01 |
| US-03 | Employee | Register for an authorised employee account (authorisation required) | WF-02 |
| US-04 | Employee | Create an account for a new customer | WF-02 |
| US-05 | Employee | Search recall notices for similar devices, tolerating misspellings | WF-03 |
| US-06 | Employee | Filter results by recall class, date range and company | WF-03 |
| US-07 | Employee | Sort by date and class and browse in pages | WF-03 |
| US-08 | Employee | View the full details of a notice | WF-04 |
| US-09 | Employee | Add a relevant notice to a selected review | WF-04 |
| US-10 | Employee | Create a project for a customer's device | WF-05 |
| US-11 | Employee | Find and reopen saved reviews within projects | WF-05 |
| US-12 | Customer | View my projects and the reviews shared with me | WF-05 |
| US-13 | Employee | Create a named review within a project | WF-06 |
| US-14 | Employee | Remove notices from a review | WF-06 |
| US-15 | Employee | Mark a review as Done | WF-06 |
| US-16 | Employee | Add, edit and delete my own comments on notices | WF-07 |
| US-17 | Employee | Read customer comments on shared reviews | WF-07 |
| US-18 | Employee | Share a review with a customer (PDF and online discussion) | WF-08 |
| US-19 | Employee | Revoke a customer's access to a shared review | WF-08 |
| US-20 | Customer | Securely view notices and employee comments in a shared review | WF-09 |
| US-21 | Customer | Comment on a shared review or notice | WF-09 |
| US-22 | Customer | See the progress status of a shared review | WF-09 |
| US-23 | Customer | See all reports available in a project | WF-10 |
| US-24 | Customer | Read a clear, professional report | WF-10 |
| US-25 | Employee | Download a review's findings as a PDF | WF-10 |

Contributor attribution for each story is kept in the team's source PDF (*User Stories W2 Final Common List in W3 decided and Wireframes mapping*). It is not duplicated here.

# 6. Scope notes from the agreed list

- Employee registration requires authorisation. Registering or logging in must not automatically grant employee permissions.
- Customer access is limited to shared reviews. Customer commenting does not allow editing notices or employee comments, or using employee functions.
- Dataset import belongs to the technical task list rather than the end-user stories.
- Predicting how quickly a proposed product could be taken off the market is **out of scope** pending clarification.

# 7. Non-functional requirements

| Area | Requirement as implemented |
|---|---|
| Security | Role and data-scope checks on the server for every page, form post and PDF; antiforgery tokens on all posts; hashed passwords; lockout after repeated failures |
| Data integrity | Source notices are never edited by users; unique review-notice pairs; one active share per review and customer |
| Usability | Role-specific navigation, filters that survive paging, confirmations for destructive actions, clear empty states |
| Accessibility | Labelled form controls, one main heading per page, skip link, visible focus styles, responsive layout down to phone width |
| Reliability | Repeatable import, transactions around share/revoke/comment/remove changes, errors shown as messages rather than crashes |
| Portability | .NET 10, SQL Server (LocalDB for development), no external services |

# 8. Open decisions

These need a team decision. Until then the application uses the conservative default shown.

| Topic | Default in the application | Effect of changing |
|---|---|---|
| Sharing with several customers | A review is shared with the single customer that owns its project | Relax the check in the share service and add a customer selector |
| Visibility of other employees' reviews | Employees see only projects and reviews they created | Set `Policy:EmployeesSeeAllWork` to `true` |
| Internal employee notes | Review internal notes and comments marked internal are never shown to customers or in the PDF | None needed |
| Approval authority for new employees | Any approved employee can approve or reject a registration | Add a dedicated approver role |
| Meaning of Done | A label plus a lock on the notice list: Done reviews cannot gain or lose notices until reopened (removal lock added December 2026); notes, comments, sharing and PDF still work | Block sharing until Done |
| Report versioning | The PDF is regenerated on every request from the stored review | Add a stored report snapshot table |

# 9. Related documents

Software Design and Architecture; Database Design and Data Dictionary; Security and Access Control; User Guide; Installation, Setup and Demo Guide; Data Import Guide; Test Plan and Test Report; User Story Traceability Matrix; Maintenance and Operations Plan; Decisions, Assumptions and Source Audit; Coursework Evidence Guide.
