# ANDtr Recall Platform

An ASP.NET Core MVC web application for ANDtr, a company that advises medical-device makers. ANDtr employees search FDA recall notices for devices similar to a customer's product, collect the relevant ones into reviews, and share those reviews with the customer as an online page and a PDF report.

Built as a Software Engineering team project (Team 1, MOD003263).

![Projects & reviews dashboard](docs/build/screenshots/10-projects-dashboard.png)

## Highlights

* **Recall search** over 616 FDA notices, with keyword, class, company and date filters, sorting and tolerance for misspelled words.
* **Reviews** that collect notices for a customer's device, with a risk profile, findings summary, internal notes and a comment thread.
* **Sharing** a review with the customer, with a preview of exactly what they will see, and revoking access at any time.
* **Branded PDF reports** that never include internal notes or internal comments.
* **Live project overview**: charts and activity that refresh every ten seconds.
* **Role-based access**: employees and customers each see only what they are allowed to; records outside a user's scope return 404 so their existence is not revealed.
* **HeartSense HS-5 demo**: live heart rate from a HUAWEI WATCH GT 5 over Web Bluetooth, with a WebGL anatomical heart that beats at the measured rate.
* Dark and light themes, a mobile layout, a Ctrl K command palette and an animated 3D login page.

| Review editor | Live project overview |
| --- | --- |
| ![Review editor](docs/build/screenshots/30-review-editor.png) | ![Live project overview](docs/build/screenshots/13-project-live-overview.png) |
| **Live heart-rate monitor** | **Customer's view of a shared review** |
| ![HeartSense heart-rate monitor](docs/build/screenshots/51-heart-monitor-live.png) | ![Shared review as the customer sees it](docs/build/screenshots/72-customer-review.png) |

Every screen is shown and explained in the [Illustrated Feature Guide](docs/build/src/14-Illustrated-Feature-Guide.md).

## Features

**Employees**

* Search 616 FDA recall notices by keyword, recall class, company and classification date, with sorting, paging and a fallback for misspelled words.
* Create a project for a customer's device, preview its reviews, and open its live overview for charts and activity.
* Add search results directly to an open review.
* Write a summary, internal notes and comments, and mark a review as done. A done review is locked against adding or removing notices.
* Share a review with the customer, or revoke access later.
* Download a review as a PDF report.
* Approve new employee registrations and create customer accounts.

**Customers**

* See their own projects, open live overviews, and read reviews currently shared with them.
* Comment on a shared review or on a notice in it.
* Download the report as a PDF. Internal notes and internal comments are never included.

## Technology

* C# and ASP.NET Core MVC on .NET 10
* Entity Framework Core with SQL Server (LocalDB)
* ASP.NET Core Identity for accounts and roles
* QuestPDF for PDF reports
* Bootstrap, plain JavaScript and WebGL for the interface, under a strict Content Security Policy
* xUnit integration tests (135 tests)

## Getting started

### Requirements

* Windows
* [.NET 10 SDK](https://dotnet.microsoft.com/download)
* SQL Server LocalDB (installed with Visual Studio)

### Run the application

```bash
cd WebApplication1/WebApplication1
dotnet run
```

Then open <http://localhost:5131>.

On first start the application creates the `AndtrRecall` database, imports the recall notices and, in the Development environment, adds demo users and data, including HeartSense HS-5.

### Demo accounts (Development only)

All demo accounts use the password `Demo-Passw0rd!`. They are created only in the Development environment.

| Email | Role |
| --- | --- |
| employee1@andtr.test | Employee |
| employee2@andtr.test | Employee (does not see employee1's work) |
| alice@acme.test | Customer (Acme Cardio Ltd) |
| bob@beta.test | Customer (Beta Ortho Ltd) |

More accounts and a five-minute demo script are in [docs/build/SETUP_AND_DEMO.md](docs/build/SETUP_AND_DEMO.md).

### Run the tests

```bash
cd WebApplication1
dotnet test
```

The suite creates and removes its own LocalDB databases.

### Configuration

Settings are in `appsettings.json` and `appsettings.Development.json`.

| Key | Purpose |
| --- | --- |
| `ConnectionStrings:DefaultConnection` | Database to use |
| `Import:OnStartup` | Import the recall notices when the application starts |
| `Seed:Demo`, `Seed:RichDemo` | Add demo users and demo data |
| `Policy:EmployeesSeeAllWork` | Let every employee see every project and review (off by default) |

## Known limitations

* Reports are generated when requested, so a shared PDF changes if the review is edited. Saved report versions are not implemented.
* No email notifications.
* No keyboard-only or screen reader test has been carried out.

## Repository layout

```text
WebApplication1/
  WebApplication1/        web application
  WebApplication1.Tests/  automated tests
docs/
  build/                  design, database, security, test and setup documents, screenshots
  Wireframes/             wireframes
  uni-docs/               assignment, live brief and report template
```

## Documentation

* [Illustrated Feature Guide](docs/build/src/14-Illustrated-Feature-Guide.md): every screen with a screenshot
* [Project technical documentation](docs/build/Project-Technical-Documentation.docx): design, implementation, database, security and testing
* [Individual documents](docs/build/src/): requirements, design, database, user guide, setup and test plan
* [Changelog](docs/build/CHANGELOG.md): what changed in each review round
* [AI code review prompt](docs/build/CODEX_REVIEW_PROMPT.md): the prompt used for the code review
* [Coursework material](docs/readme.md): user stories, wireframes and the assignment brief

## Team

Built by Team 1: Gopika, Adi, Catalin, George Cliff and Dimitar.

## Licence

[MIT](LICENSE). The FDA recall data is public-domain U.S. government data. Bundled libraries (Bootstrap, jQuery and jQuery Validation) keep their own licences in `WebApplication1/WebApplication1/wwwroot/lib`.
