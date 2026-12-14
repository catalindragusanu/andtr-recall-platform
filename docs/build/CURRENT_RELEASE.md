# Current release guide

Updated 14 December 2026 against the working application.

## Run locally

From `WebApplication1/WebApplication1`, run `dotnet run --launch-profile http` and open <http://localhost:5131>. The application needs Windows, the .NET 10 SDK and SQL Server LocalDB. Development startup applies EF migrations, imports the 616-row recall catalogue and creates or extends the demo data. The configured demo password is in `appsettings.Development.json`.

If another instance owns port 5131, stop that instance or run `dotnet run --launch-profile http -- --urls http://localhost:5200`. If the build reports a file lock on the executable or DLL, stop the instance using that output before rebuilding.

## What is available

| Area | Current behaviour |
|---|---|
| Login and navigation | 3D sign-in background with pause and reduced-motion support, dark and light themes, and a signed-in search palette |
| Recall search | Visible filters, match highlights and one-click linking to a selected open review |
| Projects | Employee and customer cards with up to two review previews and contextual actions |
| Live overview | Authorised data for review progress, deduplicated notices, recall classes, classification years, manufacturers and activity. The dialog checks every 10 seconds while open and uses ETags to avoid repeating unchanged payloads. |
| Sharing and PDF | Findings preview, active-share checks on customer reads and downloads, and a PDF generated from the current customer-visible review |
| HeartSense HS-5 | Creator-only demo panel for live watch BPM, a beating heart, a two-minute trend and an illustrative pulse trace |

## Connect a Huawei Watch GT 5

1. Sign in as the owner of HeartSense HS-5. With the seeded demo data, use `employee1@andtr.test`.
2. Open **Projects & reviews**, then **HeartSense HS-5**. Use Chrome or Edge on the laptop at localhost or over HTTPS.
3. On the watch, activate **Settings → HR Data Broadcasts**. Click **Connect watch** and choose the device whose name starts with **HUAWEI WATCH HR**. If it is absent from the filtered chooser, try **Show all Bluetooth devices**.
4. Wait for BPM and the **Live from** status. The animated pulse trace is an illustration driven by BPM. **Preview (simulated)** runs without the watch and is labelled separately.
5. Click **Disconnect** to end capture. A failed connection times out after 15 seconds. The display clears the current BPM after 12 seconds without a valid reading.

The connection runs through Web Bluetooth and readings stay in the open tab. No device address or measurements are written to SQL Server, included in PDF reports or sent to customers.

## Verification

The suite passed **135 tests, 0 failures** on 14 December 2026. Run from the application directory with `dotnet test ../WebApplication1.Tests --no-restore` after restoring packages. The tests use isolated LocalDB databases.

A Windows-native Bluetooth probe received a real GT 5 measurement. A JavaScript check verified beat timing, stale-reading handling and recovery from a stalled connection. Live capture through the browser and visual validation of the 3D effects remain to be recorded. See [Test report](TEST_REPORT.md) and [Setup and demo](SETUP_AND_DEMO.md).
