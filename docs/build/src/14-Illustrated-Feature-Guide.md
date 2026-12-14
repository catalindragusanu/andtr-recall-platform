---
title: Illustrated Feature Guide
subtitle: Every screen and feature of the application, with screenshots
date: 14 December 2026
status: Screenshots taken from the running application with the seeded demo data on 14 December 2026
---

# 1. About this guide

This guide walks through everything the ANDtr Recall platform does, one screen at a time. Each section explains what the screen is for and what you can do there, followed by a screenshot of the real application. The User Guide (document 05) gives step-by-step instructions; this guide shows what each step looks like.

The screenshots were taken from the running application with the seeded demo data, at a desktop window of 1440 × 1000 pixels unless stated otherwise. They show the two demo accounts below. Every demo account uses the password set in `Seed:DemoPassword` in the development settings.

| Account | Role | Used for |
|---|---|---|
| `employee1@andtr.test` | Employee | Sections 2 to 11 |
| `alice@acme.test` | Customer (Acme Cardio Ltd) | Section 12 |

The application has a dark theme and a light theme. Most screenshots use the dark theme; light-theme and mobile screenshots are included to show that every screen adapts.

> The screenshots are stored in `docs/build/screenshots`. To refresh them after a design change, start the app with the demo data, then run `node take-screenshots.mjs` and `node make-docx.js 14` in `docs/build/tools`. The first command re-takes every screenshot (it only reads, never changes data); the second rebuilds the Word version of this guide.

# 2. Signing in and registering

## 2.1 Login page

Everyone starts at the login page. Employees and customers use the same form; the application then opens the right workspace for their role. Behind the form is an animated 3D scene (wireframe crystals, signals and a floor grid) that responds to the pointer. It can be paused with the **Pause background** button and stops automatically for users who ask their system for reduced motion.

![Figure 1. Login page with the 3D background (dark theme)](../screenshots/01-login.png)

![Figure 2. The same login page in the light theme](../screenshots/02-login-light.png)

## 2.2 Employee registration

New employees register themselves with their name, email and a password (at least 8 characters with upper and lower case, a digit and a symbol, confirmed twice). Their account stays locked until an existing employee approves it (see section 10.1). Customers cannot register: an employee creates their account.

![Figure 3. Employee registration form](../screenshots/03-register.png)

# 3. Projects and reviews dashboard

## 3.1 Dashboard

After signing in, an employee lands on **Projects & reviews**. The top of the page shows four live figures: projects, reviews in progress, reviews done and reviews shared with customers. Below them, a sparkline shows recall activity in the FDA dataset by year, with its peak labelled.

Each project card shows the customer, the device, a risk ring (for example ELEV for elevated or HIGH), counts of reviews in progress, done and shared, and links to its latest reviews. Each card has two actions: **Live overview** (section 3.3) and **Continue review** or **Open project**. The search box finds projects, customers and reviews by name.

![Figure 4. Projects & reviews dashboard](../screenshots/10-projects-dashboard.png)

## 3.2 Filtering by review status

The **Review status** filter limits the dashboard to reviews that are in progress or done. The figure shows the dashboard filtered to completed reviews.

![Figure 5. Dashboard filtered to completed reviews](../screenshots/12-projects-filter-done.png)

## 3.3 Live project overview

**Live overview** opens a pop-up with the whole project at a glance:

- a risk gauge with a plain-language explanation of the risk level;
- figures for reviews, notices, Class I notices, shared reviews and comments;
- review progress bars;
- a donut chart of linked notices by FDA class;
- bars of notices by classification year;
- the companies that appear most often;
- a feed of recent activity and links to each review.

The green **Live** dot shows that the pop-up checks the server for changes every ten seconds while it is open. Figures that change are highlighted.

![Figure 6. Live project overview pop-up](../screenshots/13-project-live-overview.png)

## 3.4 Command palette

Pressing **Ctrl K**, or selecting the **Search or jump to…** box, opens the command palette. Typing searches projects, reviews and notices at once, and the arrow keys and **Enter** open a result. The palette also lists quick actions for the user's role, such as Search notices, New project, New customer account and Approvals.

![Figure 7. Command palette searching for "pump"](../screenshots/14-command-palette.png)

## 3.5 Light theme and mobile layout

The moon or sun button in the top bar switches between the dark and light themes, and the choice is remembered. On a phone, the side menu becomes a bottom navigation bar and the cards stack in one column.

![Figure 8. Dashboard in the light theme](../screenshots/55-projects-light.png)

![Figure 9. Dashboard on a phone (390 × 844)](../screenshots/54-projects-mobile.png)

# 4. Project details and suggested notices

A project page lists its reviews with their status, notice count, sharing state and creation date. A new review can be created from the form below the list.

Under **Suggested notices**, the application matches the project's name and device description against the FDA dataset and lists likely related recalls. The keywords it used are shown as chips. Each suggestion can be added to a chosen review with one click. Suggestions that are already in a review are labelled **Already in:** with the review's name.

![Figure 10. Project page with its reviews and suggested notices](../screenshots/16-project-details-full.png)

# 5. Searching recall notices

## 5.1 Search page

**Search notices** searches the FDA recall dataset by keyword (device, product or company), with filters for recall class, company and classification date range, and four sort orders. Each result shows the recall number, product, company, the start of the reason for recall, the class and the classification date.

![Figure 11. Search page](../screenshots/20-notice-search.png)

## 5.2 Filtered search

Every active filter is listed as a chip above the results, with the number of notices found. The figure shows a keyword search for "pump" restricted to Class II recalls classified between 2012 and 2020, sorted by class.

![Figure 12. Search with keyword, class, date range and sort order applied](../screenshots/21-notice-search-filtered.png)

## 5.3 Adding results straight to a review

When **Add results to** names an open review, a banner shows the customer, project and review being filled. Each result then gets an **Add** button, so notices can be added without leaving the list. **Back to review** and **Stop adding** end this mode.

![Figure 13. Search in "add to review" mode](../screenshots/24-notice-search-add-to-review.png)

# 6. Notice details and similar notices

A notice page shows the full read-only FDA record: recall number, class, product, company, affected devices, reason for recall, the classification, posting and termination dates, and a link to the original FDA notice. The **Add to a review** panel adds the notice to any open review.

**Similar notices** ranks other recalls by shared product code, regulation, firm and words in the product name. Each one shows the reasons it matched.

![Figure 14. Notice details with the Add to a review panel and similar notices](../screenshots/23-notice-details-full.png)

# 7. The review editor

## 7.1 Review header, risk profile and notes

A review collects the recall notices that matter for one customer's device. The header shows the customer and project and the review's status, with buttons to **Mark as Done** (or reopen), manage **Sharing**, **Download PDF** and **Find notices to add**.

The **Risk profile** rates the review from its notices' recall classes. It shows a gauge, a plain-language explanation, the date range and a bar split by class.

The **Findings summary** is visible to the customer once the review is shared. **Internal notes** are for employees only and never appear in a shared review or a PDF.

![Figure 15. Review editor: header, risk profile and notes](../screenshots/30-review-editor.png)

## 7.2 Notice timeline and comments

The review's notices appear on a timeline in classification-date order, each with its class, company, comment count and reason for recall. Each can be removed.

The **Comments** thread shows who wrote each comment and when, and whether it is about one notice or the whole review. Employee comments are **Internal** by default and are only shown to the customer when **Visible to customer** is ticked. Customer replies are labelled **Customer feedback**. Employees can edit or delete their own comments.

![Figure 16. Full review editor with the notice timeline and comment thread](../screenshots/31-review-editor-full.png)

## 7.3 Confirming a removal

Removing a notice asks for confirmation first and explains what will happen, so a notice is not removed by accident.

![Figure 17. Confirmation before removing a notice from a review](../screenshots/32-review-confirm-remove.png)

# 8. Sharing a review with the customer

The **Sharing** page previews exactly what the customer will see before anything is shared:

- the customer and project;
- the status;
- the number of notices and the fields shown for each;
- whether the findings summary is included;
- how many comments are marked visible to the customer.

A **Preview PDF** link opens the customer's copy. Once a review is shared, the page shows since when and what access the customer has (read and comment). **Revoke access** withdraws it; revoking cannot recall a PDF that was already downloaded, and the page says so.

![Figure 18. Sharing page with the customer preview and the sharing state](../screenshots/33-review-share.png)

# 9. PDF report

**Download PDF** produces a branded report. The first page shows the review name, the project and customer, the risk gauge and a summary of notices by class and number of firms. The following pages hold the findings summary and every notice with its details. The PDF never includes internal notes or internal comments.

![Figure 19. PDF report generated for a review (first page, with later pages in the side bar)](../screenshots/34-review-pdf.png)

# 10. Administration

## 10.1 Approving employee registrations

**Approvals** lists employee registrations that are waiting, with name, email and the time of the request. An employee can **Approve** or **Reject** each one. The number waiting is shown as a badge on the Approvals menu item.

![Figure 20. Pending employee registrations](../screenshots/40-approvals.png)

## 10.2 Creating a customer account

**New customer** creates a customer login: company name, contact name, email and password. Typing the company name suggests existing customers; if it matches one, the login is linked to that company, otherwise a new customer company is created. Existing customers are listed beside the form.

![Figure 21. Creating a customer account](../screenshots/41-create-customer.png)

# 11. HeartSense HS-5: live heart-rate monitor

The **HeartSense HS-5** project shows a live heart-rate panel. It connects over Bluetooth to a HUAWEI WATCH GT 5 (or any watch that broadcasts the standard Bluetooth heart-rate service) from Chrome or Edge.

The panel shows:

- a 3D anatomical heart. It shows the ventricles, atria, aorta with its branches, vena cava, pulmonary trunk and coronary vessels. It beats at the measured rate: the atria contract first, then the ventricles;
- the current beats per minute;
- an illustrative ECG-style pulse trace;
- the session's minimum, average and maximum, and a two-minute trend.

**Preview (simulated)** demonstrates the animation with sample readings and is clearly labelled **SIMULATED**. Readings stay in the browser tab and are not stored.

![Figure 22. Heart-rate panel before connecting a watch](../screenshots/50-heart-monitor-idle.png)

![Figure 23. Heart-rate panel running the simulated preview](../screenshots/51-heart-monitor-live.png)

![Figure 24. Heart-rate panel in the light theme](../screenshots/52-heart-monitor-light.png)

![Figure 25. Heart-rate panel on a phone (390 × 844)](../screenshots/53-heart-monitor-mobile.png)

# 12. The customer workspace

## 12.1 My projects

A customer sees only their own company's projects, under **My projects**, and only reviews that have been shared with them. Each project card also has the **Live overview** pop-up.

![Figure 26. A customer's projects](../screenshots/70-customer-projects.png)

## 12.2 A customer project

The project page lists the reviews shared with the customer, with their status and a link to each.

![Figure 27. A project as the customer sees it](../screenshots/71-customer-project.png)

## 12.3 Reading a shared review

A shared review shows the status, the risk profile, the findings summary and every supporting notice in full. **Review discussion** holds the comments shared with the customer, where the customer can reply. Internal notes and internal comments are never shown. **Download PDF** gives the customer the same report shown in section 9.

![Figure 28. A shared review as the customer sees it (light theme)](../screenshots/72-customer-review.png)

![Figure 29. The customer's PDF copy of the review](../screenshots/75-customer-review-pdf.png)

## 12.4 Access control

A customer who opens an employee page, such as Projects & reviews, sees **Access denied** with a link back to their own start page. They do not see employee data.

![Figure 30. Access denied when a customer opens an employee page](../screenshots/74-customer-access-denied.png)

# 13. Error and information pages

A missing page or record shows a friendly **Page not found** message, instead of a technical error. The message also covers a review that was never shared with the user or whose access was withdrawn, so it never reveals whether that record exists. Similar pages cover invalid requests (400), refused actions (403) and server errors (500). The **Privacy** page explains what personal data the platform stores (name, email, hashed password and review data) and who can see review findings.

![Figure 31. Page not found](../screenshots/60-not-found.png)

![Figure 32. Privacy page](../screenshots/04-privacy.png)

# 14. Feature summary

| Feature | Who | Where | Figure |
|---|---|---|---|
| Sign in with a 3D animated login page | Everyone | Login | 1, 2 |
| Employee self-registration, approved by another employee | Employees | Register, Approvals | 3, 20 |
| Dashboard with figures, recall sparkline and risk rings | Employees | Projects & reviews | 4 |
| Search and filter projects and reviews by status | Employees | Projects & reviews | 5 |
| Live project overview with charts, refreshed every 10 seconds | Employees, customers | Live overview | 6, 26 |
| Command palette (Ctrl K) | Everyone signed in | Top bar | 7 |
| Dark and light themes, mobile layout | Everyone | Every page | 2, 8, 9, 25 |
| Create projects and reviews | Employees | Project page | 10 |
| Suggested notices matched to a project | Employees | Project page | 10 |
| Keyword search with class, company, date and sort filters | Employees | Search notices | 11, 12 |
| Add search results straight into a review | Employees | Search notices | 13 |
| Full notice record and similar-notice ranking | Employees | Notice page | 14 |
| Risk profile from recall classes | Employees, customers | Review, PDF | 15, 19, 28 |
| Findings summary and internal notes | Employees | Review editor | 15 |
| Notice timeline, removal with confirmation | Employees | Review editor | 16, 17 |
| Internal and customer-visible comments | Employees, customers | Review editor, shared review | 16, 28 |
| Share and revoke with a customer preview | Employees | Sharing | 18 |
| Branded PDF report without internal content | Employees, customers | Download PDF | 19, 29 |
| Create customer accounts | Employees | New customer | 21 |
| Live watch heart rate with 3D beating heart | Project creator | HeartSense HS-5 | 22–25 |
| Customer workspace limited to shared reviews | Customers | My projects | 26–28 |
| Role-based access control | Everyone | Access denied | 30 |
| Friendly error pages and privacy notice | Everyone | Error, Privacy | 31, 32 |
