---
title: Decisions, Assumptions and Source Audit
subtitle: What was decided, what was assumed, which sources were read and what remains unverified
---

## Current release update (14 December 2026)

Release decisions include same-origin CSP, local app fonts, a ten-second authorised project refresh while its dialog is open, and browser-only capture for the HeartSense proof of concept. The app uses Web Bluetooth for live readings and distinguishes simulated preview from real readings. The original decision log retains its historical context.

# 1. Decision log

| No | Topic | Decision | Reason | How to reverse |
|---|---|---|---|---|
| D1 | Database | SQL Server (LocalDB) with EF Core | Matches earlier team work and gives reproducible migrations | Change provider and connection string; regenerate migrations |
| D2 | Employee authorisation | Self-registration creates a role-less account; an approved employee grants the role | Registering must not grant privileges (agreed scope note) | Add a dedicated approver role |
| D3 | Sharing target | A review is shared with the customer organisation that owns its project | Project-customer boundary is the safest starting point | Relax the check in `ShareAsync` |
| D4 | Employee visibility | Employees see only what they created | Conservative default for an undecided question | `Policy:EmployeesSeeAllWork=true` |
| D5 | Internal content | Review internal notes and comments marked internal never reach customers or the PDF; employee comments default to internal | Avoids accidental disclosure | None needed |
| D6 | Meaning of Done | A label; Done reviews refuse new notices until reopened; sharing and PDF still work | Matches the notice-details wireframe note | Block sharing until Done |
| D7 | Notice removal | Deletes the link and that notice's comments in that review, after a confirmation that shows the count | A comment needs a valid target | Move comments to review level instead |
| D8 | Report versioning | None; PDF regenerated per request | Not yet decided by the team | Add a stored report table |
| D9 | Recall dates | "Classification date" (FDA centre classification) drives filters and sorting; posted and termination dates shown separately | The dataset has no initiation date; the agreed notes require accurate labels | Change the date column used |
| D10 | Typo tolerance | Only when an exact search finds nothing; words of 4 to 7 letters allow one edit, 8 or more allow two; an adjacent swap counts as one edit | Keeps normal searches precise | Adjust `MaxDistance` |
| D11 | Concurrency | Serializable transactions with a bounded deadlock retry around adding and removing notices and around employee and customer comments; unique indexes for names and active shares; single-statement status updates | Prevents comments after revocation or on removed notices | Use row versions or locks |
| D12 | Not-found instead of forbidden | Out-of-scope records answer 404 | Does not reveal that a record exists | Return 403 |
| D13 | PDF library | QuestPDF Community licence | Code-first, paginates | Another library |
| D14 | Time-to-market-withdrawal prediction | Out of scope | Excluded pending clarification in the agreed list | None |
| D15 | Package pin | `System.Security.Cryptography.Pkcs` pinned to a patched version | Clears advisory warnings from a transitive dependency | Remove when upstream updates |

# 2. Assumptions

| Assumption | Risk if wrong |
|---|---|
| The source reference links in the JSON are correct (the workbook has no link column) | Wrong or dead links in notice details and reports |
| One customer organisation can have several users, and any of them can read a shared review | Over-sharing inside an organisation |
| A shared review means read plus comment access | Customers may expect edit rights (the agreed notes exclude them) |
| Employee passwords are chosen by the employee; customer passwords are set by an employee | Weak customer passwords |
| Course practice SQL (Takeaway, Classicmodels, Sakila) is not project data | None |

# 3. Source audit

| Source | Used for | Status |
|---|---|---|
| Live Brief PDF (pages 1 to 2) | Domain, users, workflows, nice-to-have items | Read |
| User stories and wireframe mapping PDF (pages 1 to 2) | 25 stories, 10 wireframes, scope notes | Read |
| Assignment PDF (13 slides) | Assessment structure, AI-use expectations | Read |
| Report template DOCX | Report sections, page limits, test-log format | Read |
| Example report PDF (another module) | Style and structure reference only | Read (text) |
| All 11 wireframe files in `docs/Wireframes/week 4` | Comparison with built screens | Viewed (the two SVG files duplicate their PNGs) |
| Figma project | Not used | Not accessed (needs the team's private link) |
| Starter `WebApplication1` project | Base project | Inspected |
| Earlier team work in `template/template` (removed from the repository in December 2026; still in the git history) | Ideas, the FDA JSON, search strategy | Inspected; code was rewritten rather than copied |
| Original dataset `FDAdataset (1).xlsx`, now `Data/SeedData/source/FDAdataset.xlsx` | Data verification | Read in full and compared row by row with the JSON (see the Data Import Guide) |
| Course lectures and tutorials, weeks 1 to 11 (PDF text and slide titles) | Database techniques: requirements, ERD, EERD, normalisation, implementation, SQL queries, functions | Read at outline level (tutorial text and slide titles); not studied slide by slide |
| Hospital Management System brief (assigment folder) | Deliverable pattern: ERD, data dictionary, schema, query pack, validation report, architecture notes | Read; the SQL Query Pack and Validation Report document follows its deliverable list |

# 4. Independent review status

Two AI tools were used: **Claude** (Anthropic's AI coding assistant, used through Claude Code) wrote the code and the tests, and **Codex CLI** (OpenAI) reviewed the code without changing it. The Test Plan and Test Report, section 1.1, explains what each one did.

The original plan was to run five Claude agents and five ChatGPT or Codex reviewers, each checking one area. This table shows what was actually done:

| Planned role | What actually happened |
|---|---|
| Five Claude specialist agents | Not run as separate agents. All of the work was done in a single Claude session |
| Five independent ChatGPT or Codex reviewers | Not run as five reviewers. **Codex CLI carried out four read-only code reviews**: security and workflow; views, identity, import, state changes and search; a third full review in November; and a final review in December (section 4.1). Claude fixed the findings of the first three |
| Browser and accessibility reviewer | Partly: structural accessibility audit and a phone-width check in the built-in browser; no live keyboard or screen-reader run |
| Requirements and coursework reviewer | Pending |
| Data and migration reviewer | Pending (the import and concurrent-import behaviour were tested) |

## 4.1 December 2026 review

Claude reviewed the whole repository again, fixed ten issues (see `CHANGELOG.md`) and added the rich demo data set. Codex then ran a final read-only review, using the instructions in `CODEX_REVIEW_PROMPT.md`. Its findings are listed in `CODEX_REVIEW_FINDINGS.md`. They were not fixed before submission and remain known issues.

New decision: **Done locks the notice list in both directions.** Previously only adding was blocked. Notes, comments and sharing are still allowed on a Done review. Switch: remove the status check in `WorkspaceService.RemoveNoticeCore`.

# 5. Open questions for the team

1. Where is the approved dataset (the original workbook or an agreed file)?
2. Should customers from different organisations ever share one review?
3. Should employees be able to see each other's reviews?
4. Who is allowed to approve new employees?
5. Should Done block sharing, and should reports be saved as versions?
6. Which recall date should the team treat as the main one?

# 6. Licences of third-party components

| Component | Licence | Note |
|---|---|---|
| Bootstrap and jQuery (vendored under `wwwroot/lib`) | MIT | A formal inventory with versions is still to be completed |
| ASP.NET Core, EF Core, Identity | MIT / Apache-2.0 (Microsoft) | No conditions for this use |
| QuestPDF | QuestPDF Community licence | Check eligibility before commercial use |
| xUnit, Microsoft.AspNetCore.Mvc.Testing | Apache-2.0 / MIT | Test projects only |
| FDA recall data | Public record of the US FDA | Confirm terms of the team's dataset |
