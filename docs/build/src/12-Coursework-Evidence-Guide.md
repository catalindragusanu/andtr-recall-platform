---
title: Coursework Evidence Guide
subtitle: What evidence exists for the MOD003263 report and what each student must add
---

## Current release update (14 December 2026)

The verified current suite passed 135 automated tests. For a live demonstration, capture the project dialog under employee and customer roles and enable the GT 5 broadcast before opening HeartSense. Record an actual browser session separately from the Windows-native Bluetooth probe and from the simulated animation preview.

# 1. Purpose

The module requires an **individual** report (maximum 15 pages) based on the team application. This guide lists the evidence the project already contains for each report section and what each student must supply personally. It does not contain any student's claims, analysis or reflection, which must be the student's own work.

# 2. Assessment overview

| Element | Weight | When |
|---|---|---|
| In-class test (C#, MVC, Agile, Git and GitHub) | 50% of the module | Week 10 |
| Coursework: report and application (progress reviews in weeks 4 and 8, 5 marks each) | 35% of the module | Week 12 |
| Coursework: final demonstration | 15% of the module | Week 12 |

The qualifying mark for each element is 30. Each team member must contribute to every sprint and provide evidence of contribution to design, implementation and testing. Git and GitHub are required. AI may be used as an assistant, but the student must understand, explain, test, modify and maintain what they submit.

# 3. Report rules from the template

- Maximum 15 pages. No source code in the report: use screenshots, diagrams and selected evidence and refer to the repository.
- Reference any external material.
- Around 12 user stories (no more than 15); each student aims to work on 3 to 4.
- Explain GitHub evidence (commits, branches, pull requests); do not only paste a history screenshot.
- Record at least 20 manual tests, including failures.

# 4. Section map

| Section | Marks and pages | Evidence in this project | What the student must supply |
|---|---|---|---|
| 1 Case study and requirements | 10 marks, 1 page | Overview and Requirements document; 25-story table | Choose about 12 stories, say how they were prioritised, describe own contribution to requirements |
| 2 Software design | 20 marks, 3 pages | Wireframes in `docs/Wireframes/week 4`; ERD and data dictionary; MVC structure in the Software Design document | Pick up to six wireframes, one ERD and one MVC diagram; mark the parts personally designed and explain why |
| 3 Implementation | 20 marks, 3 pages | Traceability Matrix (entry points per story); problems and fixes in the Test Plan and Test Report | For own stories: view, controller, model, commit or branch, problems and solutions |
| 4 Testing | 15 marks, 2 pages | Manual test log (36 entries) and automated test inventory | Run and record own at least 20 manual tests with actual results; optional own unit tests |
| 5 Software maintenance | 5 marks, half page | Maintenance and Operations Plan, including issues linked to specific functionality | At least one issue tied to own work |
| 6 Individual contribution | 10 marks, 1 page | Nothing yet: it comes from your own work | Table of own contribution by area with evidence (stories, wireframes, ERD, MVC, views, controllers, testing, bug fixing) |
| 7 Individual reflection | 10 marks, 1 page | Real problems recorded in the Test Plan and Test Report | Own reflection referring to specific evidence |

The marks follow the Canvas marking scheme. The week 4 and week 8 progress reviews are worth 5 marks each, which makes 100. The report template gives slightly different weights (20 for testing, 15 for contribution); where the two differ, the Canvas scheme is the one used for marking.

# 5. Real incidents usable as raw material

These happened during development and are documented with their causes and fixes.

1. Search ignored its filters because an action parameter name clashed with a model property. Automated service tests passed because they bypassed the controller; browsing found it.
2. One recall number appears with several product codes (33 of 583), so recall number cannot be the unique key.
3. Windows Smart App Control blocked the unsigned local build until turned off by the machine owner.
4. A transitive package had a security advisory and was pinned to a patched version.
5. Two concurrency bugs (a comment saved after revocation, an orphaned comment after notice removal) were found by parallel-request tests and fixed with serializable transactions.
6. A swapped-letter typo needed two edits under plain Levenshtein distance and found nothing; changing the distance function fixed it.

# 6. Test evidence available

| Evidence | Location |
|---|---|
| Automated test results (135 passed) | `dotnet test` output; Test Plan and Test Report |
| Manual test log | Test Plan and Test Report, section 5 |
| Bug list with fixes | Test Plan and Test Report, section 6 |
| Story-to-test mapping | User Story Traceability Matrix |
| Security tests | Security and Access Control, section 6 |
| SQL query pack and constraint validation with real output | SQL Query Pack and Validation Report |
| Verification of the data against the original workbook | Data Import Guide, section 2 |

# 7. Git evidence to collect (student)

At the time of writing all work was uncommitted on branch `w7`. Before the report each student should:

1. commit their own work in small, meaningful commits under their own name;
2. choose, for each story they own, a branch, pull request or commit that shows the work;
3. choose a commit that fixed a bug and a commit that added tests;
4. explain what each piece of evidence shows in their own words.

# 8. Progress review and demo preparation

| Item | Preparation |
|---|---|
| Week 4 and 8 progress reviews | Show wireframes, the story list, the ERD and a running slice; each member explains own contribution |
| Final demonstration | Use the demo script in the Installation, Setup and Demo Guide; rehearse the revoke step and the access test with two customers |
| In-class test (week 10) | Revise C#, MVC, Agile and Git using this application's controllers, models and commits as examples |

# 9. Course technique mapping (to cite)

| Technique | Where it appears in the application |
|---|---|
| ERD, keys and cardinality (weeks 2 to 4) | Database Design document |
| Normalisation to third normal form (week 5) | Database Design, section 5 |
| Relational schema, constraints and referential actions (week 6) | Constraints and delete rules in the Database Design document and `ApplicationDbContext` |
| Query predicates, ranges, sorting and joins (weeks 7 to 10) | Search service, project queries, example queries in the Database Design document |
| Views, functions and triggers (week 11) | Not used; the application uses code and constraints instead |
