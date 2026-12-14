---
title: Data Import Guide
subtitle: Recall catalogue source, mapping, validation, repeat imports and provenance
---

## Current release update (14 December 2026)

The checked-in FDA catalogue currently contains 616 records. The import handles recall catalogue data. The recent project seed batches reuse catalogue notices, and the live watch panel reads measurements in the browser without importing them.

# 1. Summary

The recall catalogue is loaded by a repeatable importer (`Data/CatalogImporter.cs`). It runs at application start-up and can be called with any JSON file in the same shape. It can be run as many times as needed: existing rows are matched by a stable key and updated or left unchanged instead of duplicated.

# 2. Data source and provenance

| Item | Status |
|---|---|
| Original source | The team's Canvas workbook `FDAdataset.xlsx`, now stored in the repository at `Data/SeedData/source/FDAdataset.xlsx` (one sheet, 13 columns, 616 data rows) |
| File used by the importer | `Data/SeedData/fda-notices.json`, taken from the team's earlier work in `template/template` (that folder is now removed but stays in the git history) |
| Verified against the original | **Yes, for the 13 columns the workbook contains.** All 616 rows are present in the same order, with the same recall number and product code keys; every shared column matches. Text differs only in whitespace and the spreadsheet escape `_x000D_`, which the conversion turned into line breaks. Recall class is stored as text in most cells and as a number in 26 cells; both read as the same class. Dates are mostly text in month/day/year form (932 date cells have a second part above 12 and none have a first part above 12), and 18 cells are real dates; all agree with the JSON |
| Not verifiable from this workbook | `webAddress` (the source reference link). The workbook has no link column and no hyperlinks, so the 616 links in the JSON come from an earlier version of the file that is not available. They follow the FDA address pattern but are not checked against the original |
| Contents | 616 rows, 583 distinct recall numbers, 33 recall numbers with several product codes, no duplicate (recall number, product code) pairs, classes I (175), II (429) and III (12), classification dates 2003-01-29 to 2026-09-16 |
| Repeat the check | `python scripts/verify_fda_dataset.py` (needs `openpyxl`), and the automated test `Imported_catalogue_matches_the_original_workbook_row_for_row`, which reads the workbook directly and compares it with the imported database |
| Acceptance | Core data accepted. Confirm the source reference links with the team before relying on them |

The practice SQL dumps in the course weeks (Takeaway, Classicmodels, Sakila) are not recall data and are not used.

# 3. Field mapping

| JSON field | Notices column | Rule |
|---|---|---|
| `recallNumber` | RecallNumber | Required, up to 30 characters |
| `productCode` | ProductCode | Up to 20 characters |
| `productCodeName` | ProductCodeName | Up to 200 |
| `regulationNumber` | RegulationNumber | Up to 30 |
| `webAddress` | WebAddress | Source reference, up to 400 |
| `productDescription` | ProductDescription | Affected devices |
| `tradeName` | TradeName | Up to 300 |
| `recallClass` | RecallClass | Must be 1, 2 or 3 or empty |
| `centerClassificationDate` | CenterClassificationDate | Parsed as a date |
| `postedInternetDate` | PostedInternetDate | Parsed as a date |
| `terminationDate` | TerminationDate | Parsed as a date |
| `feiNumber` | FeiNumber | Up to 30 |
| `firmName` | FirmName | Up to 300 |
| `manufacturerRecallReason` | ManufacturerRecallReason | Reason text |
| (generated) | SourceKey | `RecallNumber` + `\|` + `ProductCode`; unique |
| (generated) | ImportSource, ImportedAt | Provenance label and time |

Empty or whitespace text becomes null. Text is trimmed.

# 4. Validation and outcomes

| Situation | Result |
|---|---|
| Missing recall number | Row rejected with a message |
| Invalid recall class | Row rejected |
| A field longer than its column | Row rejected (other rows still import) |
| Same source key twice in one file | First row kept, later rows rejected as duplicates |
| Source key already in the database (any letter case) | Updated if values changed; otherwise counted as unchanged |
| New source key | Inserted |

Each run reports one line, for example `read=616 inserted=0 updated=0 unchanged=616 rejected=0`. Row-level messages are returned with the result. All changes of one run are saved in a transaction.

# 5. Why recall number is not the key

One recall can cover several product codes. In the supplied data 33 recall numbers appear more than once, each with different product codes. Using the pair (recall number, product code) avoids both duplicates and lost rows. The check that separates the two cases:

```
-- true duplicates (should return no rows)
SELECT SourceKey, COUNT(*) FROM Notices GROUP BY SourceKey HAVING COUNT(*) > 1;
-- legitimate multiple product codes
SELECT RecallNumber, COUNT(*) FROM Notices GROUP BY RecallNumber HAVING COUNT(*) > 1;
```

# 6. Running an import

At start-up (default): nothing to do. To disable it set `Import:OnStartup` to `false`.

To import another file, replace `Data/SeedData/fda-notices.json` with a file of the same shape (an array of objects with the field names above) and start the application, or call `CatalogImporter.ImportFileAsync(path, label)` from your own code. Use a descriptive label so that `ImportSource` records where the data came from.

# 7. Retry and concurrency safety

- Re-running the same file changes nothing (tested: 616 unchanged, no new rows).
- If two application instances import at the same moment, the second one catches the unique-key conflict, reloads and retries once (tested with two parallel importers: 616 rows, no duplicates).
- Letter-case differences in product codes do not create duplicates.

# 8. Notices and existing reviews

Updating a notice changes the stored source record. Reviews refer to notices by id, so existing reviews, comments and reports show the updated values the next time they are viewed or downloaded. Because reports are not versioned, a report downloaded earlier is not changed, but a new download will reflect the update.

# 9. Open items

- Obtain the version of the workbook that contains the web-address column and confirm the source reference links.
- Decide whether notices that disappear from a newer file should be marked inactive. The current importer never deletes notices.
- Confirm which date the team treats as the recall date (classification, posted or initiation) and keep the labels accurate.
