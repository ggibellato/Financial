# Technical Spec: P78-F06 Spreadsheet Import

Complexity: simple (one command in an existing console tool; no Domain, API, storage or web change).

## 1. Technical Overview

**What:** A command, `import-assets`, in `src/Tools/CashFlowSpreadsheetImport`. It reads the 23 lines and six dated records of `bens.xlsx` and adds them to a copy of the CashFlow data file as asset lines and asset records.

**Why:** The record in the app starts with the history of the spreadsheet it replaces, without retyping it.

**Included:** the command with a dry run and `--write`; reading the workbook; the check against the workbook's total rows; the backup; tests; the steps for the live import in `docs/baseline/12-deployment.md`.

**Excluded:** running it on live data (the user does this); links from lines to accounts or brokers (F04, F05); a general spreadsheet import, or one from inside the app.

**Consumes:** F01's asset lines (name, section, currency, note, order, active or not) and F02's asset records (date, value or no value per line) and section totals. **Provides:** nothing to other features. F03's cross-feature check uses its result.

**Decisions taken with the user (2026-12-28):** a command beside `migrate`, not a new tool; 12 totals compared, nothing written on a difference; repeated spaces in names collapsed; nothing in the spreadsheet affects, or is matched to, any other entity; the live steps follow the Google Drive file; one PR.

## 2. Architecture Impact

Only the console tool. No new package, configuration or data-file version.

```mermaid
graph TD
    P["Program.cs"] --> C["ImportAssetsCommand"]
    C --> A["ImportAssetsArguments"]
    C --> R["AssetsWorkbookReader"]
    R --> W["bens.xlsx, read only"]
    R --> D["CashFlowData with asset lines and records only"]
    C --> F["AssetsDataFile"]
    F --> J["copy of data-cashflow.json"]
    C --> T["AssetsImportReport"]
```

## 3. Technical Decisions

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|----------|----------------|----------------------|-----------|
| Leaving everything else as it was | The import is built in an empty `CashFlowData` that never sees the data file. Only its `AssetLines` and `AssetRecords` lists are put into the JSON of the file | Load the file, add to it and save it all | The two lists come last in the file until the app's next save, and the order of the lists has no meaning. In return, no other list is read, matched or rewritten |
| Finding the sections | Walk column A: the three headings in order, the dates in the next row, lines until an empty cell, then the total row | Fixed row numbers | A line added to the workbook is still read; anything out of order stops the import and names the cell |
| Date of a record | Brazil's date row. Every other section must have the same date in the same column, except 2025-06-30 under United Kingdom, which is 2025-07-01 | Accept any date near it | Only the known difference is accepted |
| Ended lines | Two names listed in the layout, `Apartamento Debora` and `FundApps`; one that isn't found stops the import | Work it out from the values | The names are in the code of a one-time command; nothing is guessed |
| Total check | F02's `AssetSectionTotals` against the total row's value, to the cent | A second sum in the tool | The figures compared are the ones the app will show |
| Values | Numbers only; text that looks like a number is refused | `NumericCellReader`, which reads text such as "17,28" | A changed cell stops the import instead of being guessed |

## 4. Component Overview

All under `src/Tools/CashFlowSpreadsheetImport/`.

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `CommandLine/ImportAssetsArguments.cs` | New | `--workbook`, `--data`, `--write`, and the usage line |
| `CommandLine/ImportAssetsCommand.cs` | New | Refusals, order of the steps, dry run or write, exit code |
| `AssetsImport/AssetsSheetLayout.cs` | New | Headings and their sections, columns, the date exception, the ended lines |
| `AssetsImport/AssetsWorkbookReader.cs` | New | Sheet to lines and records; names the cell it can't read; compares the totals |
| `AssetsImport/AssetsDataFile.cs` | New | Refuses a file that can't be read or already has lines or records; puts the two lists into it |
| `Reporting/AssetsImportReport.cs` | New | The report as text |
| `Program.cs` | Modified | Routes `import-assets` to the command |

**Docs:** `docs/baseline/12-deployment.md` (the command and the live steps), `10-domain-cashflow.md` (one line), and the testing guide's `console-tools.md`.

### Command

```
CashFlowSpreadsheetImport import-assets --workbook <bens.xlsx> --data <copy.json> [--write]
```

1. Refuse the live data file, a missing file, another data version, or a file with lines or records.
2. Read the workbook. Lines are created active and in the sheet's order, records oldest first, then the ended lines are made inactive.
3. Compare the totals.
4. Print the report. With `--write`, back up the data file and write it.

| Exit code | Meaning |
|---|---|
| 0 | Written, or a clean dry run |
| 1 | Refused, or a file couldn't be read or written |
| 2 | Missing or invalid arguments |

### Reading rules

- **Columns:** names in A, values in B, D, F, G, H and I, notes in J. C and E hold percentages and are not read.
- **Name:** trimmed, repeated spaces collapsed. Under life insurance it must end in "(R$)" or "(£)", which sets the currency and is left out. A name used twice in a section is refused, whatever the case.
- **Value:** empty is no value, 0 is zero, a formula is its result. Rounded to cents.
- **Total row:** the row after the last line of Brazil and United Kingdom. Each of its six cells must hold a number. A section with no values counts as 0. Life insurance has no total row, so a value in the row after its last line is refused.

### Messages

Each refusal goes to the error output and ends with "Nothing was written.", except bad arguments, which print the usage.

| Case | Message |
|------|---------|
| Live data file | Refusing to change the live data file. Pass a copy. |
| Lines or records already there | This file already has asset lines or records. |
| Heading | Cell A15: expected the heading 'Reino Unido', found 'X'. |
| Date | Cell F16: expected the date 2025-07-01, found 2025-08-01. |
| Value | Cell B7: 'abc' is not a number. |
| Value on a row without a name, under life insurance | Cell B36: this value has no line name. |
| Line refused by a Domain rule | Cell A7: and the rule's own message |
| Total | United Kingdom on 2026-07-01: the workbook's total is 310,705.12 (cell B29), its lines add up to 310,705.02. |

A total message is printed for each difference.

## 5. API Contracts

None.

## 6. Data Model

No change. The command writes the `AssetLines` and `AssetRecords` lists as F01 and F02 define them, through the app's serializer.

## 7. Testing Strategy

The tests build a small workbook in code, with invented names and amounts; only the two ended lines keep the names the command looks for. Criteria are the PRD's `P78-F06-spreadsheet-import-NN`. All are in `src/Tests/Financial.CashFlowSpreadsheetImport.Tests/`.

| Test file | Level | Tests | Criteria |
|---|---|---|---|
| `AssetsImport/AssetsWorkbookReaderTests.cs` | Unit | Sections, order, notes, collapsed spaces, currency from the name; 2025-06-30 in the 2025-07-01 record; arithmetic, empty and zero cells; rounding; ended lines inactive; each refusal names its cell; a different total names the date and section | 02 to 08 |
| `CommandLine/ImportAssetsArgumentsTests.cs` | Unit | Accepted and refused arguments | |
| `CommandLine/ImportAssetsCommandTests.cs` | Integration | Dry run changes no file and prints the report; `--write` backs up, writes and reloads; the rest of a file with accounts, investment accounts and a list the app doesn't know is unchanged, and lines named like an account hold no link; refusals leave the file and folder as they were | 01, 02, 07, 08, 09 |

**Recorded checks, not named tests:** a dry run and `--write` with the real workbook on a temp copy of the data, compared with the workbook cell by cell (02 to 06), and the result opened in a local app: one imported line renamed and deactivated, one record edited (F06's part of CF-06).

**Cross-feature criteria** that name F06: CF-05 also needs F03 and CF-06 also needs F04, so neither is ticked here unless that feature has merged.

## Assumptions

- The workbook has one sheet; the first is read.
- The order of the refusals is not part of the contract.
