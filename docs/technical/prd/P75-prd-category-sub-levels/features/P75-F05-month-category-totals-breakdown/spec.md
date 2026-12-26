# Spec: Month Category Totals Breakdown

**Complexity:** medium

## 1. Technical Overview

**What:** The month category totals return one row per category at every level, with its direct amount and its rolled-up
total, in tree order. The Category totals grid on Accounts › Summary shows the top-level rows collapsed, and each category
expands to its "(direct)" line and its sub-levels.

**Why:** Since F01 a sub-level's amounts are only visible inside its top-level total. The breakdown shows where the money
went while every top-level figure stays what it is today.

**Scope:**
- Included: everything in §4, in one PR (the user accepted the size overage).
- Excluded: the annual table (F06), which reuses the roll-up rule, the tree order, the name cell and the breakdown rows; the
  historic averages and Resultado; transaction filters (F07).

**PRD traceability:** Consumes (category tree) and Provides (roll-up rule) → §3; Capabilities → §3 and §5; Experience → §3;
Section 9 `P75-F05-month-category-totals-breakdown-01` to `-12` → §7; the cross-feature criterion "moving a sub-level to
another parent moves its amounts to the new parent's total" → §7.

**Decisions taken with the user (2026-12-21, F05 review, PR #1746):**
1. Rows are listed A–Z in tree order.
2. Sorting reorders the top-level rows only.
3. The expand arrow sits inside the name cell, as on the Categories page.
4. The Category filter lists top-level categories only.
5. Expanded rows are kept through month and tab changes; sorting and filter reset with the month.

**Decisions taken with the user (2026-12-21, spec interview):**
1. One PR, although it needs 12 code files, not the 9 estimated in the review (13 with the parity script, found while
   reviewing this spec). Three of them (`CategoryTreeOrder`,
   `CategoryService`, `CategoriesPage`) only move or reuse code the Categories page already has.

## 2. Architecture Impact

Domain gains two stateless rules: the tree order, moved from `CategoryService`, and the roll-up. `ExpenseService` maps the
roll-up to the existing endpoint's DTO, which gains fields and loses none. Web keeps the shared `TotalsGrid` and gives it
rows to show below a row; the breakdown itself is built in a pure helper. No data change.

```mermaid
graph TD
    Expenses["Month's expenses"] --> RollUp["CategoryRollUp.For"]
    Order["CategoryTreeOrder.Of"] --> RollUp
    Order --> CategoryService
    RollUp --> ES["ExpenseService.GetCategoryTotalsByMonth"]
    ES -->|GET category-totals| Tab[AccountsSummaryTab]
    Page["AccountsPage (expanded ids)"] --> Tab
    Tab --> Grid[CategoryTotalsGrid]
    Breakdown["utils/categoryBreakdown"] --> Grid
    Grid --> TotalsGrid
    Cell[CategoryNameCell] --> Grid
    Cell --> CategoriesPage
```

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Tree order | `CategoryTreeOrder.Of(categories)` in Domain `Rules/`: `CategoryService`'s private `InTreeOrder`, moved unchanged (parents first, siblings by name, case-insensitive). `CategoryService` and the roll-up call it | A second copy in `ExpenseService` | Two call sites now, a third in F06 |
| Roll-up rule | `CategoryRollUp.For(expenses)` in Domain `Rules/` returns `CategoryTotal(Category, Direct, Total)` in tree order, for every category that has an expense in the set and every ancestor of one. Each expense adds its value to its category's direct amount and to the total of the category and all its ancestors | A recursive sum in the service | F06 uses the same rule; one pass; a category whose amounts cancel out keeps its row, because presence follows the expenses and not the sum |
| Month selection | `GetCategoryTotalsByMonth` keeps its reporting-date filter and passes the expenses to the rule | — | "Expenses are placed in a month by the same reporting date as today" |
| Category total and month result | Unchanged: `AccountGroupSummaryService` already sums the month's expenses directly | Sum the top-level rows in the web app | Same figure, already tested |
| Rows in the web app | `utils/categoryBreakdown.ts`: `topLevelRows(totals)` and `rowsBelow(totals, row, expandedIds)`. A row holds its source total, its depth, whether it is the "(direct)" line and whether it can expand; its key, name, path and amount (`directValue` on a direct line, `totalValue` otherwise) are read from the source. A category can expand when another row has it as parent. Expanded, it gives its "(direct)" line first, when the direct amount is not zero, then each sub-level followed by its own rows when expanded | Nested tables, or one flat list filtered by ancestors | Pure and testable; the grid only draws rows; F06 can walk the same rows with its own figures |
| Grid | `TotalsGrid` gains two optional props: `rowsBelow(row)`, drawn right after each sorted row, and `rowLabel(row)`, the row's accessible name. Sorting, the filter count and the empty message keep working on `rows`, the top-level ones | A second grid component | Sorting and filtering stay top level without new code; the other grids that use it are unaffected |
| Filter | `useColumnFilters` runs on the top-level rows by name, as today | Paths | Review decision 4; top-level names are unique |
| Name cell | New `components/CategoryNameCell.tsx`, extracted from `CategoriesPage`: indent by depth, arrow or its spacer, parent path on narrow screens, name. Props: `name`, `path`, `depth`, `isExpanded` (undefined when it can't expand), `onToggle`, `reservesArrow`. The parent path comes from `path` and `name`, and the arrow's label is "Show/Hide sub-categories of <path>", both as today | Copy the cell; `ExpandToggleCell` | Review decision 3; `ExpandToggleCell` is a column of its own |
| Long paths on phones | The name cell stays right-aligned when it wraps below its label, keeps no indent or arrow space on phones, and shortens the parent path before the name. The Categories page gets the same small fix | Leave as extracted | Found in the browser check: a third-level path wrapped and drifted to the left. The UI review found that a deep path could hide the name at 320px |
| Space for the arrow | The grid reserves it only when some row can expand; the Categories page always does, as today | Always | A month without sub-levels looks as it does today |
| Direct line | Named "<category> (direct)", one level below its category, no arrow; its path, also its accessible name, is "<path> (direct)" | — | PRD text; two `Clothes (direct)` lines stay distinguishable |
| Parity report | `Add-ParityCategoryFigures` in `scripts/parity/Parity.psm1` drops the rows that have a parent as soon as it fetches them, so the `categories` figures, `monthly/categoryTotalsSum` and the zero rows of `monthTransactions` all keep using top-level rows. It reads the field as `['parentId']`, so an API from before this PR reads the same | Key the figures by path | Its keys are category names and a repeated key stops the report, so two `Clothes` would break it, and its month sum would count sub-levels more than once |
| Expand state | `AccountsPage` holds the expanded category ids and passes them with the toggle through `AccountsSummaryTab`. Nothing is written to the address or storage | Keep it in the tab | The tab is rebuilt on every month change (`key={monthKey}`) and on tab changes; an id absent from a month has no row and does nothing |

**States:** loading, load error with retry, and "No expenses recorded for this month." are unchanged. Expanding needs no
request. The arrow is a button with `aria-expanded`, operable by keyboard, and focus stays on it.

## 4. Component Overview

### Stage 1: Month totals breakdown (one PR)

| File | New/Modified | Purpose |
|---|---|---|
| `Financial.CashFlow.Domain/Rules/CategoryTreeOrder.cs` | New | Tree order, moved from `CategoryService` |
| `Financial.CashFlow.Domain/Rules/CategoryRollUp.cs` | New | Direct amount and total per category |
| `Financial.CashFlow.Application/DTOs/CategoryTotalDTO.cs` | Modified | Adds category id, parent id, path and direct amount |
| `Financial.CashFlow.Application/Services/ExpenseService.cs` | Modified | Month totals through the roll-up |
| `Financial.CashFlow.Application/Services/CategoryService.cs` | Modified | Uses `CategoryTreeOrder` |
| `Financial.Web/src/utils/categoryBreakdown.ts` | New | Top-level rows and the rows below one |
| `Financial.Web/src/components/CategoryNameCell.tsx` | New | Indented name with its arrow |
| `Financial.Web/src/pages/CategoriesPage.tsx` | Modified | Uses `CategoryNameCell`; no visible change on desktop |
| `Financial.Web/src/components/TotalsGrid.tsx` | Modified | `rowsBelow` and `rowLabel` |
| `Financial.Web/src/components/CategoryTotalsGrid.tsx` | Modified | Expandable rows |
| `Financial.Web/src/components/AccountsSummaryTab.tsx` | Modified | Passes the expanded ids and the toggle |
| `Financial.Web/src/pages/AccountsPage.tsx` | Modified | Holds the expanded ids |
| `scripts/parity/Parity.psm1` | Modified | Month category figures from top-level rows only |

Also: `scripts/parity/README.md` (the `categories` row); the OpenAPI snapshot and `src/api/generated/openapi.ts` (regenerated); `stryker.components.config.json` gains
`CategoryNameCell` and `CategoryTotalsGrid`; a `categoryTotal(id, name, overrides)` builder in
`src/test/category.ts`.

Tests: new `CategoryRollUpTests`, `CategoryTreeOrderTests` (the `CategoryServiceTests` order test, moved),
`categoryBreakdown.test.ts`, `CategoryNameCell.test.tsx`; changed `CategoryTreeAcceptanceTests` (its month assertion now has
the sub-level's row, plus the three `MonthTotals_…` tests, which reuse its data and helpers), `ExpenseServiceTests` (the
sub-level and negative-value month tests go, covered by `CategoryRollUpTests`), `CategoryTotalsGrid.test`,
`AccountsPage.test`; `AccountsSummaryTab.test`, `useAccountsSummary.test` and `financialApiClient.test` switch to the
builder; `scripts/parity/Parity.test.ps1` gains a month with two same-named sub-levels and checks that
`monthly/categoryTotalsSum` equals the top-level total.

## 5. API Contracts

`GET /api/v1/financial/expenses/month/{year}/{month}/category-totals` keeps its route. `category` and `totalValue` keep
their names; the other fields are new.

```json
[
  { "categoryId": "…11", "parentId": null, "category": "Gleison", "path": "Gleison", "directValue": 40.00, "totalValue": 190.00 },
  { "categoryId": "…12", "parentId": "…11", "category": "Clothes", "path": "Gleison › Clothes", "directValue": 50.00, "totalValue": 150.00 },
  { "categoryId": "…13", "parentId": "…12", "category": "Sportswear", "path": "Gleison › Clothes › Sportswear", "directValue": 100.00, "totalValue": 100.00 }
]
```

A client that sums every `totalValue` would now count sub-levels twice. Two clients read the endpoint: the web app, which sums
none, and the parity report, which changes with this PR (§3).

## 6. Data Model

No change.

## 7. Testing Strategy

Tests follow the `testing-guide-Financial` skill; web acceptance tests are named
`[AC P75-F05-month-category-totals-breakdown-NN] …`, server ones carry the matching `[Trait("AC", …)]`.

| AC | Test |
|---|---|
| -01 direct and total at three levels | `CategoryRollUpTests` (40, 50 and 100 example); acceptance `MonthTotals_ThreeLevels_ReturnDirectAndTotalPerCategory` |
| -02 collapsed: one `Gleison` row, 190.00 | `CategoryTotalsGrid.test` |
| -03 expanded lines at both levels | `CategoryTotalsGrid.test` expanding `Gleison`, then `Clothes` |
| -04 no "(direct)" line at zero | `categoryBreakdown.test` |
| -05 two `Clothes` under different parents | `CategoryRollUpTests`; `CategoryTotalsGrid.test` with both parents expanded |
| -06 Category total and month result unchanged | Acceptance `MonthTotals_WithSubLevels_KeepTheCategoryTotalSum` (group summary equals the sum of the top-level rows) |
| -07 refund on a sub-level | `CategoryRollUpTests` |
| -08 -50.00 and 50.00 keep a 0.00 row | `CategoryRollUpTests`; `categoryBreakdown.test` gives both lines |
| -09 no sub-levels: same rows, A–Z, no arrow | `CategoryRollUpTests` returns rows in tree order; `CategoryTotalsGrid.test` no arrow and no reserved space |
| -10 sorting top level only | `CategoryTotalsGrid.test` by Total and by Category with `Gleison` expanded |
| -11 filter top level only | `CategoryTotalsGrid.test` checklist values and leaving `Gleison` out while expanded |
| -12 expanded after month and tab changes | `AccountsPage.test` |

Also: `CategoryNameCell.test` (no arrow, with and without the reserved space; parent path hidden from assistive technology).
The existing `CategoriesPage.test` passes unchanged, which proves the extraction and covers the arrow's label and
`aria-expanded`.

Cross-feature: acceptance `MonthTotals_AfterMovingASubLevel_CountUnderTheNewParent` moves a category through
`PUT /categories/{id}` and reads the month again.

Definition of Done also covers: the web gate (`npm run lint`, `npm run build`, full Vitest), the backend gate
(`dotnet build`, `dotnet test --filter "Category!=E2E&Category!=Live"`), the regenerated API contract, a browser check on the
dev data at desktop and phone width, the UI review checklist for the Summary tab and the Categories page, and ticking the F05
PRD boxes plus the cross-feature box in their own commit.
