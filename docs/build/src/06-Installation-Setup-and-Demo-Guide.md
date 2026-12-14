---
title: Installation, Setup and Demo Guide
subtitle: How to build, run, configure, test and demonstrate the application
---

## Current release update (14 December 2026)

Run dotnet run --launch-profile http from the application directory for http://localhost:5131. If the port is occupied, stop the existing development instance or run dotnet run --launch-profile http -- --urls http://localhost:5200. Close the old instance before rebuilding if Windows reports a locked WebApplication1.exe or WebApplication1.dll. The current rich demo seed creates HeartSense HS-5 for employee1, including in existing demo databases where the row is missing. Watch operation requires a compatible browser and an active watch broadcast.

# 1. Requirements

| Item | Version or note |
|---|---|
| .NET SDK | 10.0 (built and tested with 10.0.403) |
| SQL Server | LocalDB (installed with Visual Studio). Check with `sqllocaldb i`, which should list `MSSQLLocalDB` |
| Operating system | Windows. A SQL Server instance elsewhere also works by changing the connection string |
| Browser | Any current browser |
| Git | To obtain the repository |

On Windows with **Smart App Control** switched on, the locally built, unsigned `WebApplication1.dll` can be blocked with error `0x800711C7`. Turn Smart App Control off, or run on a machine that does not use it.

# 2. Get the code and run

```
git clone <repository address>
cd Team-1
git checkout w7
cd WebApplication1/WebApplication1
dotnet run
```

On start-up the application:

1. applies the database migrations (creating the `AndtrRecall` database if it does not exist);
2. creates the `Employee` and `Customer` roles;
3. imports the recall catalogue from `Data/SeedData/fda-notices.json` (safe to repeat);
4. in the Development environment only, creates demo users and two demo projects;
5. in the Development environment only (`Seed:RichDemo`), adds the larger demo data set described in section 4.1.

The address is printed on start-up. By default it is http://localhost:5131 (see `Properties/launchSettings.json`).

# 3. Configuration

| Key | Default | Meaning |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | LocalDB, database `AndtrRecall` | Where data is stored |
| `Import:OnStartup` | `true` | Run the catalogue import on start-up |
| `Seed:Demo` | `false` (`true` in Development) | Create demo users and demo projects |
| `Seed:DemoPassword` | set in `appsettings.Development.json` only | Password for the demo accounts |
| `Seed:RichDemo` | `false` (`true` in Development) | With `Seed:Demo`, add the larger demo data set (section 4.1). Runs once |
| `Policy:EmployeesSeeAllWork` | `false` | `true` lets every employee see every project and review |

Settings can be overridden with environment variables, for example `Policy__EmployeesSeeAllWork=true`.

# 4. Demo accounts (Development only)

| Email | Role | Notes |
|---|---|---|
| employee1@andtr.test | Employee | Owns the demo projects and the demo review |
| employee2@andtr.test | Employee | Sees none of employee1's work by default |
| alice@acme.test | Customer | Acme Cardio Ltd (demo) |
| bob@beta.test | Customer | Beta Ortho Ltd (demo) |

The demo password is in `appsettings.Development.json`. Never enable demo seeding in a shared or production environment.

## 4.1 Additional demo data (`Seed:RichDemo`)

| Email | Role | What to try |
|---|---|---|
| employee3@andtr.test | Employee | Owns *RescuVent R1*; sees none of employee1's work by default |
| priya.pending@andtr.test, tom.pending@andtr.test | Pending registration | Appear on **Approvals**; they can only see the Awaiting approval page |
| amy@acme.test | Customer (Acme) | Second user of the same organisation: sees the same shared reviews as alice |
| carol@gamma.test | Customer (Gamma Respiratory) | Shared *Cuff leak review*; *Ventilator first look* is not shared and is invisible |
| dan@delta.test, dina@delta.test | Customer (Delta Anaesthesia) | Shared *Class I anaesthesia machine recalls*; software review not shared |
| eve@epsilon.test | Customer (Epsilon Pacing) | Done and shared *External pacemaker recall review* |

Useful states for the demo:

- *Heat exchanger recall scan* (Acme) is Done and shared, with a full discussion.
- *Autotransfusion risk review* (Acme) was shared and then revoked. Alice gets a 404, and the Sharing page shows the history.
- *Elbow prosthesis Class II scan* (Beta) is Done and has never been shared.
- *Empty review* shows the empty state.
- *Zeta Diagnostics* has no projects.

To reset the demo data, drop the database (`dotnet ef database drop`) and run the application again.

# 5. Database commands

```
cd WebApplication1/WebApplication1
dotnet ef migrations list
dotnet ef database update
dotnet ef database drop -f
```

`dotnet ef` needs the tool installed (`dotnet tool install --global dotnet-ef`). To start from a clean database, drop it and run the application again: the migrations and the import run automatically.

# 6. Run the automated tests

```
cd WebApplication1
dotnet test
```

The tests start the real application against throw-away LocalDB databases and delete them afterwards. They need LocalDB. The 14 December 2026 run passed 135 tests.

# 7. Demo script (about 5 minutes)

1. **Onboarding.** Open `/Account/Register`, create an employee. You see "Awaiting approval" and no menus. Sign in as employee1, open **Approvals**, approve the new person.
2. **Customer account.** As employee1 open **New customer** and create a customer user.
3. **Search.** Open **Search notices**. Search `cardioplegia`, then the typo `cardioplegai` (note the "similar spellings" message). Filter Class I, set a date range, sort, and page. Open a notice.
4. **Project and review.** Open **Projects & reviews**, create a project for a customer, open it, and create a review.
5. **Add notices.** On a notice page choose customer, project and review and select **Add notice**. Open the review: edit the summary, add an internal comment and a shared comment, try **Remove** (confirmation), then **Mark as Done**.
6. **Share.** Open **Sharing**, read the preview, preview the PDF, tick the confirmation and select **Share review**.
7. **Customer.** In a private window sign in as alice. Open the project, read the shared review, comment on a notice, download the PDF. Sign in as bob in another window: the same addresses answer "not found".
8. **Revoke.** As the employee read alice's comment, then select **Revoke access**. Alice refreshes: the review and the old PDF address answer "not found". Explain that a downloaded copy cannot be recalled.

# 8. Troubleshooting

| Symptom | Cause and fix |
|---|---|
| `0x800711C7` when running or testing | Smart App Control blocks the unsigned DLL. Turn it off or use another machine |
| Cannot connect to `(localdb)\MSSQLLocalDB` | LocalDB is not installed or not started. Run `sqllocaldb start MSSQLLocalDB` |
| Port already in use | Another instance is running. Stop it or pass `--urls http://localhost:5200` |
| Build fails because files are in use | Stop the running application before rebuilding or testing |
| No demo accounts | The environment is not Development, or `Seed:Demo` is false |
| Search shows no notices | The import was disabled or failed; check the start-up log line starting `Catalogue import` |
| Package advisory warnings | `System.Security.Cryptography.Pkcs` is pinned to a patched version in the project file |
