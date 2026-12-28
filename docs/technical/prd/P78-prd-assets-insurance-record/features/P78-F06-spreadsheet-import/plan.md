# Implementation Plan: Spreadsheet Import

**Prerequisites:**
- F01 and F02 merged. Branch `feature/P78-F06-assets-import` off `origin/main`.
- No new package, configuration or environment variable.
- No comments in code.
- The real workbook is only read and never committed. Local checks run on copies of a data file outside the repo, never on `data/` or live data, and on free ports.
- `/code-review` and `/simplify` before the push, on the final code.

One stage, one PR: the user set no limit on its files (2026-12-28).

### Stage 1: The import command (PR 1)

**1. Workbook reader** - Read the three sections into asset lines and records, with the exceptions and refusals in the spec, and compare the section totals with the workbook's.

**2. Command** - Add the arguments, the checks on the data file, the report, the backup and the write that leaves everything else in the file as it was, and route the new command from the program's start.

**3. Docs** - Describe the command and the steps for the live import in the deployment document, and update the CashFlow domain document and the testing guide.

**4. Check on copies** - Run the dry run and the write with the real workbook on a temp copy, compare the result with the workbook, and open it in a local app.

**5. Review and criteria** - Run the reviews and the full back-end suite, then tick this feature's PRD boxes in their own commit.
