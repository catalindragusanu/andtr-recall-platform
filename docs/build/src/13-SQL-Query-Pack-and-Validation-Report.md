---
title: SQL Query Pack and Validation Report
subtitle: Schema script, demonstration queries with real output, and constraint validation
---

## Current release update (14 December 2026)

The checked-in SQL query output records its original run. New demo projects change sample row counts on an upgraded development database. Current features use the same schema, and there are no HeartSense measurement rows to query.

# 1. Purpose

This document gives the database evidence a reviewer expects beside the ERD and data dictionary: the executable schema, a pack of demonstration queries with their actual output, and a validation report that proves the constraints reject bad data. The techniques follow the database module material (joins, grouping, ranges, sorting, subqueries, constraints and referential actions) applied to the ANDtr data.

All results were produced on 12 November 2026 against the development database (`AndtrRecall` on SQL Server LocalDB) containing the 616 imported notices and the demo projects.

# 2. Files

| File | Content |
|---|---|
| `docs/build/sql/schema.sql` | Complete idempotent schema script generated from the EF Core migrations (`dotnet ef migrations script --idempotent`) |
| `docs/build/sql/query_pack.sql` | Ten read-only queries |
| `docs/build/sql/query_pack_output.txt` | Captured output of the query pack |
| `docs/build/sql/validation_tests.sql` | Ten constraint tests; every test is always rolled back and passes only on the expected SQL Server error number |
| `docs/build/sql/validation_output.txt` | Captured output of the validation tests |

How to run (from `docs/build/sql`):

```
sqlcmd -S "(localdb)\MSSQLLocalDB" -d AndtrRecall -E -C -W -i query_pack.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -d AndtrRecall -E -C -W -i validation_tests.sql
```

The script turns quoted identifiers on itself, which SQL Server requires for tables with filtered indexes. It stops with a clear message if the demo data it needs is missing.

# 3. Query pack

| No | Business purpose | Techniques | Result observed |
|---|---|---|---|
| Q1 | How many recalls are in each class | GROUP BY, ORDER BY | Class 1: 175, class 2: 429, class 3: 12 |
| Q2 | Show that one recall can cover several product codes | GROUP BY, HAVING | 33 recall numbers have more than one product code (for example Z-0156-2015 has 2) |
| Q3 | The search the application performs: keyword, class, date range, stable sort, first page | WHERE, LIKE, BETWEEN, ORDER BY, OFFSET and FETCH | 5 rows for `cardioplegia`, class 2, 2014 to 2015, newest first with notice id as tie-break; note Z-0156-2015 appears twice because it has two product codes |
| Q4 | Which companies appear most often | Aggregate, TOP | Nellcor Puritan Bennett Inc. (dba Covidien Ltd) 56, Terumo Cardiovascular Systems Corp 40, Haemonetics Corporation 39 |
| Q5 | Notices per classification year | YEAR function, NULL handling | 2010 has the most (164), then 2020 (43) and 2018 (42) |
| Q6 | Which notices are in which customer's project and review | Four-table JOIN | The demo review "Initial recall review" in project CardioPump X1 for Acme Cardio Ltd (demo) holds 3 class 2 notices |
| Q7 | Active shares per customer | LEFT JOIN with a condition in the join | Both demo customers: 0 active shares |
| Q8 | Reviews that contain no notices | Anti-join (LEFT JOIN with IS NULL) | No rows |
| Q9 | Firms with more class 1 notices than the average firm | Subquery in HAVING | Nellcor Puritan Bennett 56, GE Medical Systems China 18, Cook 17, Draeger Medical 11, GE Healthcare 11 |
| Q10 | Comments with author role and visibility | JOIN, CASE | One internal employee comment present at the time of the run |

The complete output is in `query_pack_output.txt`.

## 3.1 Explanation of selected results

- **Q2 and Q3** show why the recall number cannot be a unique key: the same recall number repeats with different product codes. The application treats the pair (recall number, product code) as the identity of a notice.
- **Q3** is the same shape as the search the application runs: an AND of filters, ordered by date then by id so that paging is stable.
- **Q7** is the check an administrator can use to confirm that nothing is shared when they expect no access.

# 4. Validation report

Each negative test tries to break a rule. It passes only if SQL Server raises the expected error number (duplicate key 2601 or 2627, constraint or foreign key 547, NULL 515); a wrongly accepted change or an unrelated error is reported as a failure. Every test runs inside a transaction that is rolled back whether or not the change was accepted, so the data is unchanged afterwards (616 notices, 2 projects, 1 review and 3 review-notice links before and after).

| Test | Rule tested | Attempt | Result |
|---|---|---|---|
| N1 | Unique source key | Insert a notice with an existing SourceKey | Pass: rejected by unique index on SourceKey |
| N2 | Review status check | Set status to "Finished" | Pass: rejected by check constraint `CK_Review_Status` |
| N3 | Unique review-notice pair | Add the same notice to the same review twice | Pass: rejected by primary key `PK_ReviewNotices` |
| N4 | Foreign key from project to customer | Insert a project for customer id -1 | Pass: rejected by foreign key to Customers |
| N5 | One active share per review and customer | Insert two active shares for the same review and customer | Pass: rejected by the filtered unique index on ReviewShares |
| N5b | Revoked grants are history | Insert a revoked share and then a new active share for the same review and customer | Pass: allowed, because the unique index covers active shares only |
| N6 | Unique customer name | Insert a customer with an existing name | Pass: rejected by unique index on Customers.Name |
| N7 | Restrict delete | Delete a customer that is still referenced (users, projects) | Pass: rejected by a foreign key reference |
| N8 | Required recall number | Insert a notice with NULL RecallNumber | Pass: rejected by NOT NULL |
| P1 | Cascade delete | Delete a project | Pass: its review and review-notice links were removed (4 rows before, 0 after; the review ids are captured before the delete so orphaned links would be detected) |

All ten tests passed (nine rejection or allowance checks plus the cascade check). The application also prevents the same problems with friendly messages; these tests show the database does not rely on the application alone.

# 5. Architecture notes for the database

| Topic | Decision |
|---|---|
| Security | Passwords are stored only as hashes in `AspNetUsers`; access rules are enforced in the application services, with constraints as a second line of defence |
| Audit | Share and revoke history is kept in `ReviewShares`; comments record author, creation time and edit time. A general audit log is a recommended future addition |
| Indexing | Indexes on recall number, classification date and firm name support the search; a filtered unique index supports the share rule |
| Backup | Daily full backup with a tested restore is recommended; the notice catalogue can be re-imported but reviews, comments and shares cannot |
| Scalability | The typo-tolerant search scans candidate rows in memory; plan full-text search if the catalogue grows to many thousands of rows |
| Interoperability | Recall class and product code are kept as source values; external coding systems would need an extra table with code and version |

# 6. Limits

- The query outputs reflect the demo data at the time of the run; counts of projects, comments and shares will differ on other databases.
- The negative tests were run manually with `sqlcmd`; the same rules are also exercised through the application by the automated test suite. They need the demo data (one customer, project, review with a notice, user and notice) to exist.
- No performance measurement of these queries was made.
