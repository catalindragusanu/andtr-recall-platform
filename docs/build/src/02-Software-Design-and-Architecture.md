---
title: Software Design and Architecture
subtitle: Structure, MVC classes, routes, wireframe mapping and design decisions
---

## Current release update (14 December 2026)

ProjectsController and CustomerController render the role-specific project lists. GET /ProjectOverview/Index/{id} returns authorised review counts, distinct linked notices, recall class and year charts, manufacturer counts and recent activity. project-overview.js checks every 10 seconds while open and sends the last ETag. The controller rechecks access before returning 304 for an unchanged payload. PaletteController supports global navigation and search. The login background runs in the browser with pause and reduced-motion controls.

HeartSense HS-5 is an employee project. LiveHeartMonitor allows the watch panel for the project's creator. _LiveHeartRate loads heart-live.js, heart-animation.js and heart-3d.js. Web Bluetooth reads the Heart Rate Measurement characteristic, then the browser updates BPM and drives the heart and illustrative pulse trace. No watch samples pass through an MVC action or SQL Server.

# 1. Architecture overview

The application is an ASP.NET Core MVC web application on .NET 10. A request flows from the browser through routing and authentication to a controller. The controller resolves the acting user, calls a service that applies the business and access rules, and returns a Razor view.

```
Browser
  -> Routing, cookie authentication, antiforgery
  -> Controller  (role check, input binding, redirects and messages)
  -> Service     (data-scope rules, validation, transactions, EF Core queries)
  -> SQL Server  (migrations, constraints, indexes)
  <- Razor View  (encoded output) or PDF (QuestPDF)
```

Design principles:

- **Thin controllers.** Controllers bind input and choose the response. All rules about who may see or change data live in services.
- **One place for access rules.** Every entry point (pages, form posts, PDF) calls the same service methods, so a rule cannot be skipped by using a different URL.
- **Not-found instead of forbidden.** A record the user may not see returns 404, so the existence of other customers' data is not revealed.
- **Source data is read-only.** Notices are only changed by the importer.

# 2. Technology choices

| Concern | Choice | Reason |
|---|---|---|
| Framework | ASP.NET Core MVC, C#, .NET 10 | Course requirement: C# and MVC with a GUI |
| Database | SQL Server (LocalDB for development) with EF Core 10 | Matches earlier team work; relational constraints; reproducible migrations |
| Accounts | ASP.NET Core Identity (cookie auth) | Framework-supported password hashing, lockout and roles |
| PDF | QuestPDF (Community licence) | Code-first PDF generation with pagination |
| UI | Razor views, Bootstrap 5, small custom CSS | Responsive layout with little custom code |
| Tests | xUnit with WebApplicationFactory against LocalDB | Tests exercise the real pipeline and database |

# 3. Solution layout

| Path | Contents |
|---|---|
| `WebApplication1/WebApplication1/Controllers/` | One file per controller: `HomeController`, `AccountController`, `StaffController`, `NoticesController`, `ProjectsController`, `ReviewsController`, `CustomerController`, plus the shared base class `AppController` |
| `.../Services/WorkspaceService.cs` | Projects, reviews, comments, sharing, customer scope, access rules |
| `.../Services/NoticeSearchService.cs` | Exact and typo-tolerant search, filters, sorting, paging |
| `.../Services/ReportService.cs` | PDF generation |
| `.../Services/CurrentActor.cs` | Resolves who is acting (role from cookie, customer from database) |
| `.../Data/ApplicationDbContext.cs` | EF Core model, constraints, indexes |
| `.../Data/CatalogImporter.cs`, `DbSeeder.cs` | Repeatable catalogue import and demo data |
| `.../Data/Migrations/` | EF Core migrations |
| `.../Models/Domain.cs`, `Models/ViewModels/` | Entities and view models |
| `.../Views/` | Razor views per controller plus shared layout |
| `WebApplication1/WebApplication1.Tests/` | Automated tests |

# 4. MVC class structure

## 4.1 Models

| Class | Role |
|---|---|
| `ApplicationUser` | Identity user with display name, optional customer organisation, and employee-requested flag |
| `Customer` | Customer organisation |
| `Project` | A device project owned by one customer, created by one employee |
| `Review` | A named analysis in a project, with status, customer-visible summary and internal notes |
| `Notice` | Imported recall record (read-only) |
| `ReviewNotice` | Link between a review and a notice (composite key) |
| `Comment` | Comment on a review or a notice in that review, authored by an employee or customer, optionally internal |
| `ReviewShare` | A grant of a review to a customer organisation, with revocation history |

## 4.2 Controllers

| Controller | Access | Responsibility |
|---|---|---|
| `HomeController` | Anyone | Landing page; sends signed-in users to their dashboard |
| `AccountController` | Anyone / signed-in | Login, logout, employee registration, pending and access-denied pages |
| `StaffController` | Employee | Approve or reject registrations; create customer accounts |
| `NoticesController` | Employee | Search results and notice details |
| `ProjectsController` | Employee | Projects dashboard, create project, project details |
| `ReviewsController` | Employee | Review editor, add and remove notices, rename, status, notes, comments, sharing, revoke, PDF |
| `CustomerController` | Customer | My projects, project reports list, shared review, comment, PDF |

## 4.3 Services

| Service | Main operations |
|---|---|
| `WorkspaceService` | Create project and review; add, remove notices; set status; save notes; add, edit, delete comments; share, revoke; customer project and review queries |
| `NoticeSearchService` | Search with filters, sort and paging |
| `ReportService` | Build the PDF from an already-filtered review |
| `CatalogImporter` | Validate, de-duplicate and upsert recall rows |
| `CurrentActor` | Provide the acting user and customer organisation |

## 4.4 Views

| Area | Views |
|---|---|
| Account | Login, Register, Pending, AccessDenied |
| Staff | Approvals, CreateCustomer |
| Notices | Index (search and results), Details |
| Projects | Index (dashboard), Details |
| Reviews | Details (editor with comments), ConfirmRemove, Share |
| Customer | Index, Project (reports), Review |
| Shared | Layout with role-specific navigation, notice facts partial |

# 5. Route reference

All POST routes require an antiforgery token.

| Route | Method | Access | Purpose |
|---|---|---|---|
| `/` | GET | Anyone | Landing or redirect to dashboard |
| `/Home/Status?code={n}` | any | Anyone | Friendly page for empty 400/403/404/5xx responses (re-executed by the status-code middleware; the status code is kept) |
| `/Account/Login` | GET, POST | Anyone | Sign in |
| `/Account/Logout` | POST | Signed in | Sign out |
| `/Account/Register` | GET, POST | Anyone | Request an employee account |
| `/Account/Pending` | GET | Signed in | Awaiting approval message |
| `/Staff/Approvals` | GET | Employee | List pending registrations |
| `/Staff/Approve`, `/Staff/Reject` | POST | Employee | Decide a registration |
| `/Staff/CreateCustomer` | GET, POST | Employee | Create a customer account |
| `/Notices` | GET | Employee | Search and results |
| `/Notices/Details/{id}` | GET | Employee | Notice details and add-to-review panel |
| `/Projects` | GET | Employee | Projects dashboard and review finder |
| `/Projects/Create` | POST | Employee | Create a project |
| `/Projects/Details/{id}` | GET | Employee | Project with its reviews |
| `/Reviews/Create` | POST | Employee | Create a review in a project |
| `/Reviews/Details/{id}` | GET | Employee | Review editor, notices and comments |
| `/Reviews/AddNotice`, `/Reviews/RemoveNotice` | POST | Employee | Add or remove a notice |
| `/Reviews/ConfirmRemove` | GET | Employee | Remove confirmation |
| `/Reviews/Rename`, `/Reviews/Status`, `/Reviews/Notes` | POST | Employee | Rename, Done or reopen, summary and notes |
| `/Reviews/AddComment`, `EditComment`, `DeleteComment` | POST | Employee | Own comments |
| `/Reviews/Share/{id}` | GET, POST | Employee | Sharing panel and share |
| `/Reviews/Revoke` | POST | Employee | Revoke access |
| `/Reviews/Pdf/{id}` | GET | Employee | Download the report |
| `/Customer` | GET | Customer | My projects |
| `/Customer/Project/{id}` | GET | Customer | Reports available in a project |
| `/Customer/Review/{id}` | GET | Customer | Shared review |
| `/Customer/Comment/{id}` | POST | Customer | Comment on a shared review or notice |
| `/Customer/Pdf/{id}` | GET | Customer | Download the shared report |

# 6. Wireframe mapping and differences

The ten agreed wireframes map to the screens below. Where the built screen differs from the wireframe, the difference is listed.

| Wireframe | Built screen | Differences from the wireframe |
|---|---|---|
| WF-01 Login | `/Account/Login`, logout button in navigation | None of substance |
| WF-02 Account creation | `/Account/Register` (employee), `/Staff/CreateCustomer` (customer) | Approval is on a separate Approvals page. The wireframe also asks for employee id, department, job role, phone, an accuracy confirmation box, and (for customers) phone and account type; these fields are not built and the registration stores only name, email and password |
| WF-03 Search and results | `/Notices` | Always-visible filter panel instead of a pop-over; Previous/Next paging instead of numbered pages; no "Latest recalls" start view |
| WF-04 Notice details | `/Notices/Details/{id}` | One grouped customer, project, review selector instead of three cascading dropdowns; dates labelled classification, posted and termination because the dataset has no initiation date |
| WF-05 Projects dashboard | `/Projects`, `/Customer` | Role-specific variants implemented as separate screens. The wireframe has a sidebar (Projects, Saved Reviews, Customers, Settings), a table with Type, Status and Last Updated columns, All, My and Shared tabs, a project-type field and a create-project dialog; the build uses top navigation, cards, a text and status filter and an inline create form, with no project type |
| WF-06 Review editor | `/Reviews/Details/{id}` | Back link instead of breadcrumbs; comments in one combined section rather than a per-notice count and link |
| WF-07 Comments panel | Comments section of the review editor | Integrated into the review rather than a separate panel |
| WF-08 Sharing panel | `/Reviews/Share/{id}` | Text sharing state instead of a "Shared with" table; browser confirmation dialog for revoke |
| WF-09 Customer review | `/Customer/Review/{id}` | Matches the structure: status, findings, notices, comments with role labels |
| WF-10 Project reports | `/Customer/Project/{id}`, PDF | List with links instead of an inline preview; **no saved report versions** (PDF regenerated on request) |

# 7. Main design decisions

| Decision | Reason |
|---|---|
| Role from the cookie, customer organisation from the database on each request | Role changes and customer assignment take effect immediately; the security stamp is re-validated on every request |
| Data-scope filtering inside services | A page, a form post and a PDF cannot disagree about who may see what |
| Customer view built from a filtered copy of the review | Internal notes and internal comments are removed before any view or PDF sees the data |
| Serializable transactions (with a bounded retry if SQL Server picks one as a deadlock victim) around adding a notice, removing a notice, and employee and customer comments; a filtered unique index guards sharing; status changes are one UPDATE statement | Prevents a comment from being saved after a revoke or attached to a removed notice, a notice being added to a Done review, and two active shares |
| Source key `RecallNumber\|ProductCode` | One recall can cover several product codes, so the recall number alone is not unique |
| Fuzzy search only after exact search finds nothing | Keeps normal searches precise; typo tolerance is bounded by word length |

# 8. Changes made in December 2026

| Element | Design |
|---|---|
| `Services/SafeLinks` | Static helper: only absolute `http`/`https` URLs from imported data become links |
| `Data/RichDemoSeeder` | Optional, idempotent, transactional demo data set (`Seed:RichDemo`) kept apart from the base seed used by tests |
| `ProjectStats` view model | Summary figures for the Projects dashboard, computed from the same access-filtered list as the page |
| Status pages | `UseStatusCodePagesWithReExecute("/Home/Status", "?code={0}")` + `HomeController.Status` (`[AllowAnonymous, IgnoreAntiforgeryToken]`, any verb) |
| Done lock | `WorkspaceService.RemoveNoticeAsync` now applies the same Done check as `AddNoticeAsync`, inside the serializable transaction |
| Layout | Active navigation state with `aria-current`, breadcrumbs on detail pages, dismissible alerts, print stylesheet |

See `docs/build/CHANGELOG.md` for the full list.
