---
title: Database Design and Data Dictionary
subtitle: Entities, relationships, constraints, normalisation and indexes
---

## Current release update (14 December 2026)

HeartSense HS-5 is seeded as an ordinary Projects row when rich demo data is enabled. Watch readings, browser connection state and session statistics stay in memory in the browser. There is no telemetry table or schema migration for this feature. Project overview charts and recall summaries are derived from existing project, review, notice, comment and share records.

# 1. Overview

The database is SQL Server (LocalDB in development) managed by Entity Framework Core migrations. The schema is created by the migration `InitialCreate` in `Data/Migrations`. ASP.NET Core Identity adds its standard tables (`AspNetUsers`, `AspNetRoles`, `AspNetUserRoles` and related tables); the application adds seven tables.

# 2. Entities and relationships

| Entity (table) | Meaning |
|---|---|
| Customers | Customer organisations |
| AspNetUsers | Accounts (employees and customer users). Customer users reference one customer organisation |
| Projects | A device project; belongs to one customer, created by one employee |
| Reviews | A named analysis inside a project; owned by one employee |
| Notices | Imported recall records (source data) |
| ReviewNotices | Which notices are in which review |
| Comments | Comments on a review, or on a notice within a review |
| ReviewShares | Grants of a review to a customer organisation, with revocation history |

## 2.1 Relationships and cardinality

| Relationship | Cardinality | Optionality | Delete rule |
|---|---|---|---|
| Customer to Project | one to many | A project must have a customer | Restrict |
| Customer to User | one to many | A user may have no customer (employees) | Restrict |
| User (employee) to Project (creator) | one to many | Required | Restrict |
| Project to Review | one to many | Required | Cascade |
| User (employee) to Review (owner) | one to many | Required | Restrict |
| Review to ReviewNotice | one to many | Required | Cascade |
| Notice to ReviewNotice | one to many | Required | Restrict |
| Review to Comment | one to many | Required | Cascade |
| Notice to Comment | one to many | Optional (null means a review-level comment) | Restrict |
| User to Comment (author) | one to many | Required | Restrict |
| Review to ReviewShare | one to many | Required | Cascade |
| Customer to ReviewShare | one to many | Required | Restrict |

Review and Notice are linked many-to-many through ReviewNotices.

## 2.2 Entity relationship diagram (text form)

```
Customer 1 ---- * Project 1 ---- * Review 1 ---- * ReviewNotice * ---- 1 Notice
    |1                                |1  \
    *                                 *   \--- * ReviewShare * ---- 1 Customer
AspNetUsers                       Comment (optional link to Notice, author = AspNetUsers)
```

An image of the ERD for the coursework report can be exported from this structure or from the Mermaid source in the repository document `docs/build/DESIGN_AND_SOURCES.md`.

# 3. Data dictionary

## 3.1 Customers

| Column | Type | Null | Notes |
|---|---|---|---|
| CustomerId | int | No | Primary key, identity |
| Name | nvarchar(200) | No | Unique |
| CreatedAt | datetime2 | No | UTC |

## 3.2 AspNetUsers (application columns)

| Column | Type | Null | Notes |
|---|---|---|---|
| Id | nvarchar(450) | No | Primary key (Identity) |
| Email, UserName | nvarchar(256) | Yes | Email is unique by configuration |
| PasswordHash | nvarchar(max) | Yes | Hashed by Identity, never stored in clear |
| DisplayName | nvarchar(120) | No | Shown in comments |
| CustomerId | int | Yes | Foreign key to Customers; set for customer users only |
| EmployeeRequested | bit | No | True when the user registered as an employee |
| CreatedAt | datetime2 | No | UTC |

Role membership (Employee or Customer) is stored in `AspNetUserRoles`. Registering never creates a role row.

## 3.3 Projects

| Column | Type | Null | Notes |
|---|---|---|---|
| ProjectId | int | No | Primary key |
| CustomerId | int | No | Foreign key |
| Name | nvarchar(200) | No | Unique per customer |
| DeviceDescription | nvarchar(2000) | Yes | |
| CreatedByUserId | nvarchar(450) | No | Foreign key to the creating employee |
| CreatedAt | datetime2 | No | |

## 3.4 Reviews

| Column | Type | Null | Notes |
|---|---|---|---|
| ReviewId | int | No | Primary key |
| ProjectId | int | No | Foreign key |
| Name | nvarchar(200) | No | Unique per project |
| Status | nvarchar(20) | No | Check constraint: `In progress` or `Done` |
| OwnerId | nvarchar(450) | No | Employee who owns the review |
| Summary | nvarchar(4000) | Yes | Customer-visible findings summary |
| InternalNotes | nvarchar(4000) | Yes | Employee only; never shown to customers or in the PDF |
| CreatedAt, CompletedAt | datetime2 | No, Yes | CompletedAt set when marked Done |

## 3.5 Notices (source data)

| Column | Type | Null | Notes |
|---|---|---|---|
| NoticeId | int | No | Primary key |
| SourceKey | nvarchar(80) | No | Unique; `RecallNumber` + `\|` + `ProductCode` |
| RecallNumber | nvarchar(30) | No | Indexed, not unique |
| ProductCode, ProductCodeName, RegulationNumber | nvarchar | Yes | 20, 200, 30 characters |
| WebAddress | nvarchar(400) | Yes | Source reference URL |
| ProductDescription | nvarchar(max) | Yes | Affected devices |
| TradeName | nvarchar(300) | Yes | |
| RecallClass | nvarchar(10) | Yes | 1, 2 or 3 |
| CenterClassificationDate | date | Yes | Indexed; used for filtering and sorting |
| PostedInternetDate, TerminationDate | date | Yes | |
| FeiNumber | nvarchar(30) | Yes | |
| FirmName | nvarchar(300) | Yes | Indexed |
| ManufacturerRecallReason | nvarchar(max) | Yes | |
| ImportSource | nvarchar(100) | Yes | Provenance label of the import |
| ImportedAt | datetime2 | No | |

## 3.6 ReviewNotices

| Column | Type | Null | Notes |
|---|---|---|---|
| ReviewId | int | No | Part of the composite primary key |
| NoticeId | int | No | Part of the composite primary key; the key makes duplicate pairs impossible |
| AddedAt | datetime2 | No | |
| AddedByUserId | nvarchar(max) | No | Employee who added the notice; stored as text, not a foreign key |

## 3.7 Comments

| Column | Type | Null | Notes |
|---|---|---|---|
| CommentId | int | No | Primary key |
| ReviewId | int | No | Foreign key |
| NoticeId | int | Yes | Null means a review-level comment. The notice must be in the review (checked in the service) |
| AuthorId | nvarchar(450) | No | Foreign key to the author |
| Body | nvarchar(2000) | No | |
| IsInternal | bit | No | True hides the comment from customers. Customer comments are never internal |
| CreatedAt, EditedAt | datetime2 | No, Yes | |

## 3.8 ReviewShares

| Column | Type | Null | Notes |
|---|---|---|---|
| ReviewShareId | int | No | Primary key |
| ReviewId | int | No | Foreign key |
| CustomerId | int | No | Customer organisation that receives access |
| GrantedByUserId | nvarchar(max) | No | Employee who shared; stored as text, not a foreign key |
| GrantedAt | datetime2 | No | |
| RevokedAt | datetime2 | Yes | Null while the share is active |
| RevokedByUserId | nvarchar(max) | Yes | Employee who revoked; stored as text, not a foreign key |

# 4. Constraints and indexes

| Constraint or index | Purpose |
|---|---|
| Unique `Customers.Name` | No duplicate organisations |
| Unique `Projects (CustomerId, Name)` | A customer cannot have two projects with the same name |
| Unique `Reviews (ProjectId, Name)` | Review names unique within a project |
| Check `Reviews.Status` | Only the two valid statuses |
| Unique `Notices.SourceKey` | Stable identity for repeatable import |
| Index `Notices.RecallNumber` (not unique) | Fast lookup; one recall can have several product codes |
| Indexes on `Notices.CenterClassificationDate` and `FirmName` | Date and company filters |
| Primary key `ReviewNotices (ReviewId, NoticeId)` | Unique review-notice pairs |
| Index `Comments (ReviewId, NoticeId)` | Loading comments per review and notice |
| Filtered unique index `ReviewShares (ReviewId, CustomerId)` where `RevokedAt IS NULL` | At most one active grant, while keeping revoked grants as history |

# 5. Normalisation

The design is in third normal form.

- **First normal form.** Every column holds one value. Review-to-notice membership is a separate table, not a list column.
- **Second normal form.** Tables with composite keys (`ReviewNotices`) contain no attribute that depends on only part of the key apart from audit columns that describe the pair.
- **Third normal form.** Customer details live only in `Customers`; project, review and comment tables refer to them by key. The recall record keeps all its source attributes together in `Notices` because they describe the same recall row, and each source row is identified by its own key.

A deliberate choice: recall number is **not** unique. In the supplied data 583 distinct recall numbers cover 616 rows, because 33 recalls have several product codes.

# 6. Behaviour rules that affect the data

| Situation | Rule |
|---|---|
| Removing a notice from a review | The `ReviewNotices` row is deleted together with all comments on that notice in that review. The source notice is unchanged. The confirmation screen shows how many comments will be deleted |
| Revoking a share | `RevokedAt` is set; the row is kept as history. Comments already made are kept |
| Re-sharing after revoke | A new `ReviewShares` row is created |
| Deleting a project | Cascades to its reviews, links, comments and shares. There is no delete-project screen in the application |
| Notice import | Rows are matched on `SourceKey`; changed values are updated; users never edit notices |

# 7. Useful queries

```
-- Recall numbers that appear with more than one product code (legitimate)
SELECT RecallNumber, COUNT(*) FROM Notices GROUP BY RecallNumber HAVING COUNT(*) > 1;

-- Active shares per customer
SELECT c.Name, COUNT(*) FROM ReviewShares s JOIN Customers c ON c.CustomerId = s.CustomerId
WHERE s.RevokedAt IS NULL GROUP BY c.Name;

-- Reviews with no notices
SELECT r.ReviewId, r.Name FROM Reviews r
LEFT JOIN ReviewNotices rn ON rn.ReviewId = r.ReviewId WHERE rn.ReviewId IS NULL;
```
