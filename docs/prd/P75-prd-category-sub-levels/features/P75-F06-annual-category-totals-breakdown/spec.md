# Spec: Annual Category Totals Breakdown

**Complexity:** medium

## 1. Technical Overview

**What:** The annual category totals return sub-levels too, and the Annual Summary "Category totals" tab expands a category to
its "(direct)" line and sub-levels, as the month table does. Both category tabs list categories A–Z.

**Why:** The year's breakdown is only visible one month at a time today.

**Scope:**
- Included: everything in §4, in one PR on `feature/P75-F06-annual-category-totals`.
- Excluded: sub-levels in the "Historic summary average" tab; a fixed category column (there is none today).

**Decisions:** the PRD and `summary.md` (F03, F06 and F07 review, 2026-12-21).

**Built in parallel with F03 and F07.** Shared files: the generated OpenAPI snapshot and `openapi.ts` (regenerate after
merging `main`, never merge by hand), the PRD, `summary.md` and `context.md`.

## 2. Architecture Impact

`CategorySummaryService` applies F05's `CategoryRollUp` to each month and `CategoryTreeOrder` to the rows. The web breakdown
helper becomes generic, so both tables walk the same rows. No data change.

```mermaid
graph TD
    Expenses["Year's expenses by month"] --> RollUp["CategoryRollUp.For"]
    RollUp --> Service[CategorySummaryService]
    Order["CategoryTreeOrder.Of"] --> Service
    Order --> Historic[HistoricAverageService]
    Service -->|GET category-totals| Page[AnnualSummaryPage]
    Breakdown["utils/categoryBreakdown (generic)"] --> Page
    Breakdown --> Month[CategoryTotalsGrid]
    Cell[CategoryNameCell] --> Page
```

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Monthly figures | Run `CategoryRollUp.For` once per month and read each category's direct amount and total from the twelve results. Every average, Total despesas and Resultado included, takes its own series with the current and later months set to zero, which is today's rule | A yearly roll-up rule | One rule for month and year, so the two always agree |
| Rows | Every top-level category, plus each sub-level present in any month's roll-up, in `CategoryTreeOrder` | Every sub-level | Review decision. The roll-up already includes the ancestors of a used category |
| Total despesas and Resultado | Summed from the top-level rows. In both annual services, Resultado takes the first top-level Investment category in saved order, chosen before sorting | Sum all rows; choose after sorting | Sub-levels would count twice, and with two Investment categories the A–Z order could change which one is used |
| Direct figures | `direct`, with the same three figures as the row (`monthlyTotals`, `annualTotal`, `average`), from the server | Three separate fields; work them out in the web app | The page picks the row or its `direct` once. Averages leave out the current month, a rule the server owns. Rounded averages of the lines may differ from the parent's by a cent |
| Direct line shown | When any monthly direct amount is not zero | When the year's is not zero | A refund in another month would hide it and the month columns would not add up |
| Shared breakdown | `categoryBreakdown.ts` becomes generic over a source with `categoryId`, `parentId`, `category` and `path`; `rowsBelow` takes `hasDirect(source)`. `breakdownAmount` stays for the month table | A second helper | Same walk, different figures |
| Table | `AnnualSummaryPage` keeps its own table; `AnnualSummaryRow` accepts a node as label and an accessible row name; the name uses `CategoryNameCell`, reserving the arrow space only when a row can expand | `TotalsGrid` | The table has income rows, spacers and two footers that `TotalsGrid` doesn't cover |
| Sort and filter | On the top-level rows, before expanding | — | As F05 |
| Expand state | `useState` in the page: it survives year and tab changes, and each year shows only ids it has | The address | As F05 |
| Set toggle | `utils/toggled.ts`, used here and in `AccountsPage`. The copies in `useTaxWorkbook`, `useRealisedGains` and `CategoriesPage` are a follow-up | Replace every copy now | Keeps the PR small and away from the page F03 is changing |
| Historic tab | Top-level categories in `CategoryTreeOrder`, and the comment about the saved order goes; "Reserva" leaves the set of rows followed by a gap | Keep saved order | Review decision |
| Parity report | `Add-ParityYearFigures` in `Parity.psm1` drops annual rows that have a `parentId`, read as `['parentId']` | Key by path | Its keys are names: two `Clothes` would stop the report |

**States:** loading, error with retry, and the filtered-to-nothing message are unchanged. Expanding needs no request.

## 4. Component Overview

### Stage 1 (one PR)

| File | New/Modified | Purpose |
|---|---|---|
| `Financial.CashFlow.Application/DTOs/CategoryAnnualTotalDTO.cs` | Modified | Ids, path and direct figures |
| `Financial.CashFlow.Application/DTOs/AnnualFiguresDTO.cs` | New | The three figures of `direct` |
| `Financial.CashFlow.Application/Services/CategorySummaryService.cs` | Modified | Roll-up per month, rows in tree order |
| `Financial.CashFlow.Application/Services/HistoricAverageService.cs` | Modified | A–Z order |
| `Financial.Web/src/utils/categoryBreakdown.ts` | Modified | Generic source |
| `Financial.Web/src/utils/toggled.ts` | New | Set toggle |
| `Financial.Web/src/components/CategoryTotalsGrid.tsx` | Modified | Passes `hasDirect` |
| `Financial.Web/src/components/CategoryNameCell.tsx` | Modified | The arrow no longer makes its row taller than the income and total rows |
| `Financial.Web/src/pages/AccountsPage.tsx` | Modified | Uses `toggled` |
| `Financial.Web/src/pages/AnnualSummaryPage.tsx` | Modified | Expandable rows; no gap after Reserva |
| `scripts/parity/Parity.psm1` | Modified | Annual figures from top-level rows |

11 code files, three over the usual 8. Also: OpenAPI snapshot and `openapi.ts`;
`scripts/parity/README.md`; a `categoryAnnualTotal` test builder; `context.md`.

## 5. API Contracts

`GET /annual-summary/{year}/category-totals` keeps its route and existing fields. Each `categoryTotals` row gains:

```json
{
  "categoryId": "…12", "parentId": "…11", "path": "Gleison › Clothes",
  "direct": { "monthlyTotals": [50.00, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], "annualTotal": 50.00, "average": 4.17 }
}
```

`GET /annual-summary/{year}/historic-summary-averages` changes only the order of its category rows.

## 6. Data Model

No change.

## 7. Testing Strategy

Server ACs carry `[Trait("AC", "P75-F06-annual-category-totals-breakdown-NN")]`; web ones start with `[AC …]`.

| AC | Test |
|---|---|
| -01, -04, -06 | `CategorySummaryServiceTests`; acceptance in `CategoryTreeAcceptanceTests` with an Investment sub-level and an unused sub-level |
| -02, -05, -09 | `AnnualSummaryPage.test` |
| -03 | `AnnualSummaryPage.test` with -50.00 and 50.00 direct in two months, and with every month zero |
| -07 | `CategorySummaryServiceTests`; `HistoricAverageServiceTests`; `AnnualSummaryPage.test` only for the gap removed after Reserva |
| -08 | `HistoricAverageServiceTests` |

Both service tests also check that Resultado keeps the Investment category saved first when a second one sorts before it.

Cross-feature: acceptance compares each month of the annual rows with the month totals endpoint, direct and total, and checks
order and paths against `GET /categories`.

Changed: `CategoryTreeAcceptanceTests.Totals_ExpenseOnASubLevel_CountInItsTopLevelCategory` (annual now lists the sub-level),
`categoryBreakdown.test`, tests that assert the saved order; `Parity.test.ps1` gains two same-named annual sub-levels.

Definition of Done also covers both gates, the regenerated contract, the parity self-test, a browser check on dev data at
desktop and phone width, the UI review, and ticking this feature's PRD boxes in their own commit.
