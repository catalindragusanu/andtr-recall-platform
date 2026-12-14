# Setup and demo

## Requirements

* .NET 10 SDK (built with 10.0.403).
* SQL Server LocalDB (installed with Visual Studio; `sqllocaldb i` should list `MSSQLLocalDB`).
* Windows. If **Smart App Control** is on, it may block the locally built DLL (see below).

## Run

```bash
cd WebApplication1/WebApplication1
dotnet run
```

On start-up the app applies EF migrations (`Data/Migrations`), creates the roles, imports the catalogue (`Data/SeedData/fda-notices.json`, repeat-safe) and, in Development only, creates labelled demo users, several repeat-safe project batches and the HeartSense HS-5 demo project. The URL is in `Properties/launchSettings.json` (http://localhost:5131).

```bash
cd WebApplication1
dotnet test
```

The tests create and drop their own LocalDB databases.

### Config

| Key | Default | Meaning |
|-----|---------|---------|
| `ConnectionStrings:DefaultConnection` | LocalDB `AndtrRecall` | change for another SQL Server |
| `Seed:Demo` / `Seed:DemoPassword` | on in Development only | demo users; password lives only in `appsettings.Development.json` |
| `Import:OnStartup` | true | run the repeatable import at start-up |
| `Seed:RichDemo` | on in Development only | larger demo data set (more customers, projects, reviews, comments, a revoked share, pending registrations); see `src/06` section 4.1 |
| `Policy:EmployeesSeeAllWork` | false | true lets every employee see every project/review (pending team decision) |

### Demo identities (Development, password `Demo-Passw0rd!`)

| Email | Role |
|-------|------|
| employee1@andtr.test | Employee (owns demo data) |
| employee2@andtr.test | Employee (sees nothing of employee1's work by default) |
| alice@acme.test | Customer (Acme Cardio Ltd) |
| bob@beta.test | Customer (Beta Ortho Ltd) |
| employee3@andtr.test | Employee (rich demo) |
| amy@acme.test, carol@gamma.test, dan@delta.test, dina@delta.test, eve@epsilon.test | Customers (rich demo) |
| priya.pending@andtr.test, tom.pending@andtr.test | Pending employee registrations (rich demo) |

## Demo script (about 5 minutes)

1. `/Account/Register` → create an employee → "Awaiting approval", no menus. Log in as employee1 → **Approvals** → approve.
2. As employee1: **New customer** → create a customer account (organisation, contact, temporary password).
3. **Search notices**: search `cardioplegia`, then the typo `cardioplegai` ("showing similar spellings"), filter Class I, set dates, sort, page. Open a notice.
4. **Projects & reviews** → create project for a customer → open it → create a review.
5. Select **Add results to** on the search page for one-click linking. On a notice page choose *customer › project › review* → Add. Open the review: edit summary, add internal and shared comments, try Remove (confirmation), mark Done.
6. **Sharing** → read the preview → tick confirmation → Share.
7. Log in as alice (other browser/private window): see project, open shared review, comment on a notice, download the PDF. Log in as bob: the same URLs give 404.
8. As the employee read alice's comment, then **Revoke**. Alice refreshes → 404; her old PDF URL → 404. Explain: a PDF already downloaded cannot be recalled.

## Live demo and troubleshooting

1. Open **Live overview** on an employee project. Show its recall-class chart, review status and recent activity. Repeat as a customer to demonstrate the shared-review scope.
2. Open **HeartSense HS-5** as employee1. In Chrome or Edge using localhost or HTTPS, enable **HR Data Broadcasts** on the watch and choose **Connect watch**. Select **HUAWEI WATCH HR**. Use the labelled simulated preview when presenting without the watch.
3. When port 5131 is occupied, stop the existing instance or pass `-- --urls http://localhost:5200` to `dotnet run`. Stop an instance using the current build output before rebuilding if the executable or DLL is locked.

[Current release guide](CURRENT_RELEASE.md)

## Environment note

Windows Smart App Control blocked the locally built DLL (`0x800711C7`) until it was turned off by the machine owner. If you see that error elsewhere, use a development machine or build approved for your environment.
