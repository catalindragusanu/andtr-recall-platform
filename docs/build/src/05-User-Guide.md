---
title: User Guide
subtitle: Step-by-step instructions for employees and customers
---

## Current release update (14 December 2026)

On Projects & reviews or My projects, use Live overview to see project figures, charts, activity and review links. The dialog checks for updates every ten seconds while open. In Search notices, use Add results to to select an open review and add results without leaving the list. The Sharing page previews findings and the PDF.

To use the watch, sign in as the HeartSense HS-5 project creator (employee1 for seeded demo data). Open the project in Chrome or Edge on this laptop at http://localhost:5131 or over HTTPS. Turn on HR Data Broadcasts in the Huawei watch's Settings, then select Connect watch and choose HUAWEI WATCH HR. If the filtered chooser is empty, try Show all Bluetooth devices. The heart animates at the received BPM, the trend shows the last two minutes, and the pulse trace is illustrative. Preview (simulated) demonstrates the animation using sample BPM. Disconnect to end the session. Readings stay in the tab.

For a screenshot of every screen described here, see the Illustrated Feature Guide (document 14, `14-Illustrated-Feature-Guide.md`).

# 1. Signing in and out

1. Open the application address (by default http://localhost:5131).
2. Choose **Log in**, enter your email and password, and select **Log in**.
3. Employees land on **Projects & reviews**. Customers land on **My projects**.
4. To finish, select **Log out** in the top navigation bar. You are returned to the sign-in page.

If the password is wrong you see "Invalid email or password". After five wrong attempts the account is locked for five minutes.

> Customers cannot register themselves. An ANDtr employee creates the account and gives you a temporary password.

# 2. Employee guide

## 2.1 Registering as a new employee

1. On the sign-in page select **Employee registration**.
2. Enter your name, email and a password (at least 8 characters with upper and lower case, a digit and a symbol) and select **Request employee account**.
3. You see "Awaiting approval". You cannot use any employee feature yet.
4. An approved employee opens **Approvals** and selects **Approve** or **Reject** next to your name.
5. Log out and log in again. Your navigation now shows the employee menu.

## 2.2 Approving registrations

Open **Approvals** in the navigation. Each pending person is listed with the time they registered. **Approve** gives them the employee role. **Reject** deletes the registration.

## 2.3 Creating a customer account

1. Open **New customer**.
2. Type the customer organisation name (pick an existing one from the suggestions or type a new one).
3. Enter the contact's name, email and a temporary password.
4. Select **Create customer account** and give the password to the customer securely.

## 2.4 Searching for notices

1. Open **Search notices**.
2. Type keywords for the device, product or company. Several words must all match. A misspelling is tolerated only when nothing matches exactly; the page then says "no exact match, showing similar spellings".
3. Narrow the results with **Recall class**, **Company** and the date range. The date filter and sort use the FDA classification date, and both ends of the range are included.
4. Choose a sort order: date (newest or oldest first) or class (I to III or III to I).
5. Use **Previous** and **Next** to page through results. Your keywords, filters and sort stay in place.
6. Select **View** to open a notice, then use **Back to results** to return to the same search.

## 2.5 Reading a notice

The notice page shows the recall number and class, product, company, affected devices, reason for recall, the classification, posted and termination dates, and the source reference link. Notices are read-only.

## 2.6 Creating a project

1. Open **Projects & reviews**.
2. In **New device project** choose the customer, enter the project name and an optional description, and select **Create project**.
3. A customer cannot have two projects with the same name.

## 2.7 Creating a review

1. Open a project from the dashboard.
2. Under **New review name** type a name and select **Create review**. Names must be unique within the project.

## 2.8 Adding notices to a review

1. Open a notice from the search results.
2. In **Add to a review** choose *customer, project, review* and select **Add notice**.
3. A notice cannot be added twice to the same review. Reviews marked Done are not offered; reopen the review first.

## 2.9 Working in the review editor

| Task | How |
|---|---|
| Write the customer-visible summary | Type in **Findings summary** and select **Save notes**. It appears on the customer page and in the PDF |
| Write private notes | Type in **Internal notes**. Employees only; never shared or in the PDF |
| Remove a notice | Select **Remove** next to it, read the confirmation (it states how many comments will be deleted) and confirm. The source notice is unchanged. Not available while the review is **Done** (reopen it first) |
| Rename the review | Use the rename option on the review page |
| Mark as Done | Select **Mark as Done**. The status badge changes and the button becomes **Reopen**. While Done, the notice list is locked (no adding or removing); notes and comments can still be edited |
| Download the report | Select **Download PDF** |

## 2.10 Comments

- Under **Comments** choose **Whole review** or a specific notice, write the comment and select **Add comment**.
- By default a comment is **internal**. Tick **Visible to customer** to include it in what the customer sees.
- Open **Edit / delete** under one of your own comments to change its text or visibility, or to delete it. You cannot change other people's comments.
- Customer comments are labelled **Customer feedback**.

## 2.11 Sharing a review

1. Open the review and select **Sharing**.
2. Read the preview: customer, status, number of notices, whether a summary is included, number of shared employee comments.
3. Select **Preview PDF** to see exactly what the customer can download.
4. Tick the confirmation box and select **Share review**.
5. The sharing state shows the customer and the time shared.

## 2.12 Revoking access

On the sharing page select **Revoke access** and confirm. The customer immediately loses access to the review page and the PDF. Their earlier comments are kept. Revoking cannot recall a PDF they already downloaded. You can share the review again later.

## 2.13 Finding saved reviews

The top of **Projects & reviews** shows four summary cards: your projects, reviews in progress, reviews done and reviews currently shared with customers. Each review row shows its status, number of notices and whether it is shared. Use the breadcrumb at the top of any project or review page to go back up.

On **Projects & reviews** use **Find project, customer or review** and the **Review status** filter, then open the review from the list.

# 3. Customer guide

## 3.1 My projects

After signing in you see your projects. Under each project are the reviews that ANDtr has shared with you and their status (In progress or Done). If nothing has been shared yet, the project says so.

## 3.2 Reports in a project

Select a project to see **Reports available to you**. Use **Read online** to open the review or **Download PDF** to save the report.

## 3.3 Reading a shared review

The review page shows the status, the findings summary, and each notice with product, company, affected devices, reason for recall, class, the classification, posted and termination dates, and the source reference. Comments from employees and from you are labelled **(Employee)** or **(Customer)**.

## 3.4 Commenting

- To comment on one notice open **Comment on this notice** under it.
- To comment on the whole review use the box under **Review discussion**.
- You can add comments but you cannot edit or delete notices or employee comments.

## 3.5 When access is withdrawn

If ANDtr revokes access, the review disappears from your list and the page and PDF links stop working (the page answers "not found"). Contact your ANDtr employee if this was unexpected.

# 4. Tips and troubleshooting

| Problem | What to do |
|---|---|
| "Invalid email or password" | Check the email and password. Locked after five failures, wait five minutes |
| "Awaiting approval" after registering | Ask an approved employee to approve you, then sign in again |
| Search finds nothing | Use fewer keywords, widen the dates, or check spelling |
| Cannot add a notice to a review | The review may be Done (reopen it) or already contains the notice |
| Customer says they cannot see a review | Check the sharing page: it must show **Shared** for the project's customer |
| Page says not found | You may not have access to that record, or access was revoked |

# 5. Messages and error pages (added December 2026)

| You see | Meaning |
|---|---|
| **Page not found** (404) | The page does not exist, or it is not available to your account, for example a review that was never shared with you or whose access was withdrawn |
| **The request could not be processed** (400) | A form or link contained invalid data; nothing was changed |
| **The "from" date was after the "to" date, so the two were swapped** | On the notice search, a reversed date range is corrected automatically |
| **This review is marked Done. Reopen it before removing notices.** | The notice list of a Done review is locked |
