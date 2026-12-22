# Spec: Historic Average Breakdown

**Complexity:** medium

## 1. Technical Overview

**What:** The historic summary averages return sub-levels too, and the Annual Summary "Historic summary average" tab expands
a category to its "(direct)" line and sub-levels, as the "Category totals" tab does. Both tabs share one set of expanded rows.

**Why:** Today a category's history can't be broken down, so a sub-level's trend across years is invisible.

**Scope:**
- Included: everything in §4, in one PR on `feature/P75-F08-historic-average-breakdown`.
- Excluded: any change to the income rows, Total despesas or Resultado figures; a pivoted (row-per-category) endpoint.

**Decisions:** the PRD and `summary.md` (F08 review, 2026-12-22).

## 2. Architecture Impact

`HistoricAverageService` applies F05's `CategoryRollUp` to each month of each year, as `CategorySummaryService` does for one
year, and lists the categories in `CategoryTreeOrder`. The page feeds the historic rows to the shared breakdown helper and
the shared name cell. No data change.

```mermaid
graph TD
    Expenses["Expenses by year and month"] --> RollUp["CategoryRollUp.For"]
    RollUp --> Historic[HistoricAverageService]
    Order["CategoryTreeOrder.Of"] --> Historic
    Historic -->|GET historic-summary-averages| Split["utils/annualSummaryTotals"]
    Split --> Page[AnnualSummaryPage]
    Breakdown["utils/categoryBreakdown"] --> Page
    Cell[CategoryNameCell] --> Page
```

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Figures | Group the expenses (reporting date before the current month, as today) by year and month, run `CategoryRollUp.For` on each group, and build each category's direct and total series per year. Each average uses today's months rule on its own series | Group by top-level name, as today | One rule with F05 and F06, so the current year agrees with the annual totals |
| Rows | Every top-level category, plus each sub-level present in any year's roll-up, in `CategoryTreeOrder`, added to every year with 0.00 where that year has none | Rows per year, as F06 | Review decision: the years are columns, so a row must exist in every column |
| Wire shape | `CategoryAverageDTO` gains `categoryId`, `parentId`, `path` (all nullable) and `directValue` (nullable). Category rows fill all four; the income and totals rows leave them null | A pivoted endpoint; F06's `CategoryAnnualTotalDTO` | Additive, keeps the year-per-column shape the page and the parity report read. F06's DTO carries months, not years |
| Total despesas | Sum of the top-level rows | Sum of every row, as today | Sub-levels would count twice |
| Resultado | Takes the first top-level Investment category in saved order, matched by id, chosen before sorting | Match by name, as today | Same rule as both annual services after F06; a sub-level could share a top-level name |
| Direct line shown | When `directValue` is not zero in at least one year | — | Review decision |
| Web rows | `splitHistoricRows` turns each year's list into breakdown sources. A category row is keyed by `categoryId`; an income row by its name, with no parent, so it stays a top-level row that can't expand. `averageOf(key, year)` and `directAverageOf(key, year)` read the figures | Separate lists for income and category rows | The income rows already sort and filter with the categories today, and the spacer rows after Tax difference and Dividendo/Juros keep working by name |
| Table | `HistoricRow` takes a node as label and an accessible row name, like `AnnualSummaryRow`; the name uses `CategoryNameCell`, reserving the arrow space only when some row can expand | A second row component | The same cell as the other tab |
| Sort and filter | On the top-level rows, before expanding; the filter keeps listing names | — | As F05 and F06 |
| Expand state | The page's existing `expandedCategoryIds`, shared by both tabs; each tab shows only ids it has | One set per tab | Review decision |
| Parity report | `Add-ParityYearFigures` keeps only historic rows with no `parentId`, read as `['parentId']` | Key by path | Its keys are names: two `Clothes` would clash |

**States:** loading, error with retry, the empty table and the filtered-to-nothing message are unchanged. Expanding needs no
request. Collapsed, the tab looks as before.

## 4. Component Overview

### Stage 1 (one PR)

| File | New/Modified | Purpose |
|---|---|---|
| `Financial.CashFlow.Application/DTOs/CategoryAverageDTO.cs` | Modified | Ids, path and direct average |
| `Financial.CashFlow.Application/Services/HistoricAverageService.cs` | Modified | Roll-up per month, sub-level rows, top-level totals, Resultado by id |
| `Financial.Web/src/utils/annualSummaryTotals.ts` | Modified | Breakdown sources and the two average lookups |
| `Financial.Web/src/pages/AnnualSummaryPage.tsx` | Modified | Expandable historic rows sharing the expanded set |
| `scripts/parity/Parity.psm1` | Modified | Historic figures from top-level rows |

5 code files. Also: OpenAPI snapshot and `openapi.ts`; `scripts/parity/README.md` (the `averages` row: top-level rows only);
`context.md`.

## 5. API Contracts

`GET /annual-summary/{year}/historic-summary-averages` keeps its route, its list of years and the existing `category` and
`value` fields. Each `annualAverages` item gains four nullable fields:

```json
{ "category": "Clothes", "value": 12.50, "categoryId": "…12", "parentId": "…11", "path": "Gleison › Clothes", "directValue": 12.50 }
{ "category": "Total despesas", "value": 1830.40, "categoryId": null, "parentId": null, "path": null, "directValue": null }
```

## 6. Data Model

No change.

## 7. Testing Strategy

Server ACs carry `[Trait("AC", "P75-F08-historic-average-breakdown-NN")]`; web ones start with `[AC …]`.

| AC | Test |
|---|---|
| -01, -03, -05 | `HistoricAverageServiceTests`; acceptance in `CategoryTreeAcceptanceTests` with two years, two same-named sub-levels and an unused sub-level |
| -02, -06, -07 | `AnnualSummaryPage.test` |
| -04 | `AnnualSummaryPage.test` with a direct average in one year only, and with every year zero |
| -08 | `HistoricAverageServiceTests` (Total despesas from top-level rows, Resultado keeps the Investment category saved first); `AnnualSummaryPage.test` for rows not moving on expand |

`annualSummaryTotals.test` covers the sources: income rows keyed by name, category rows by id, and both lookups.

Cross-feature: acceptance compares, for the current year, each category's average and direct average with the annual
totals endpoint's `average` and `direct.average`.

Changed: `CategoryTreeAcceptanceTests.Totals_ExpenseOnASubLevel_CountInItsTopLevelCategory` (the historic averages now list
the sub-level), the F06-08 test in `HistoricAverageServiceTests` (sub-level rows now exist; the top-level rows are unchanged),
`Parity.test.ps1` gains two same-named historic sub-levels.

Definition of Done also covers both gates, the regenerated contract, the parity self-test, a browser check on dev data at
desktop and phone width, the UI review, and ticking this feature's PRD boxes in their own commit.
