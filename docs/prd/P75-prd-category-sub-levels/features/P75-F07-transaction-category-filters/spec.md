# Spec: Transaction Category Filters

**Complexity:** medium

## 1. Technical Overview

**What:** Transaction rows show the category's full path, and the Category filter's checklist becomes a tree: ticking a
category ticks its sub-levels, and a "(direct)" line stands for the category's own expenses.

**Why:** Two `Clothes` look the same today, and filtering by `Gleison` misses its sub-levels.

**Scope:**
- Included: everything in §4, in one PR on `feature/P75-F07-transaction-category-filters`. Both transaction grids.
- Excluded: the category filters of the month and annual totals (top level only) and the Income tab (no categories).

**Decisions:** the PRD and `summary.md` (F03, F06 and F07 review, 2026-12-21).

**Built in parallel with F03 and F06.** Shared files: the generated OpenAPI snapshot and `openapi.ts` (regenerate after
merging `main`, never merge by hand), the PRD, `summary.md` and `context.md`.

## 2. Architecture Impact

The API adds one field per row. Everything else is in the web filter menu: the selection stays a set of the values the rows
hold, so filtering, the page address and "Clear filters" don't change.

```mermaid
graph TD
    Query[AccountQueryService] -->|categoryPath| Month[MonthTransactionsGrid]
    Query -->|categoryPath| Account[AccountTransactionsGrid]
    Month --> Header["ColumnHeaderFilter (kind: categories)"]
    Account --> Header
    Header --> Menu[ColumnFilterChecklist]
    Flat[ColumnFilterMenu] --> Menu
    Options["utils/categoryFilterOptions"] --> Menu
    Menu -->|"setValues(key, paths, ticked)"| Filters[useColumnFilters]
```

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Row field | `AccountTransactionDTO.CategoryPath`, null without a category. `CategoryName` stays for the parity report | Category id and a category list | A path identifies one category (names are unique among siblings and can't contain `›`) and carries its ancestors |
| Selection | A set of the paths the rows hold, as today | Store the ticked parent | No change to filtering or to the address; a parent's tick is worked out from the values below it |
| Options | `categoryFilterOptions(paths)`: every path plus its ancestors, in tree order (compared level by level, case-insensitive). Each option has its label and the paths it covers. A path that is held by rows and also has something below it gives two options: the category, covering itself and everything below, then "<path> (direct)", covering only itself | Indented names | Pure and testable; full paths match the pickers |
| Tick state | Ticked when all covered paths are selected, partly ticked (Fluent's `mixed`) when some are, unticked when none are. Clicking a partly ticked option ticks everything it covers | — | Standard tree checklist; reaches every combination |
| Setting several values | `useColumnFilters` gains `setValues(columnKey, values, isSelected)`; `toggleValue` uses it | Repeated `toggleValue` calls | One update, so one address change |
| Menu | New `components/grid/ColumnFilterChecklist.tsx`: search, threshold, "(All)" and the list, over options of a label and the values each covers, with its tick state worked out from those values. `ColumnFilterMenu` keeps its props and passes one value per option; the category kind passes `categoryFilterOptions` and the pickers' matcher | A second menu beside `ColumnFilterMenu` | One checklist to maintain; the other users of `ColumnFilterMenu` don't change |
| Search | `matchesCategoryQuery` from `utils/categoryTree`. It hides options only: ticking a shown category still covers all its sub-levels | Contains | Same matching as the pickers |
| Wiring | `ColumnFilterKind` gains `'categories'`; both grids give it to their Category column and filter it like `'values'` | A prop on `'values'` | The kind already chooses the menu |
| Shared text | The path separator and the " (direct)" suffix are exported from `utils/categoryTree.ts` and `utils/categoryBreakdown.ts`; in the second, F07 only adds the export, because F06 is changing that file | New constants | The filter must read like the pickers and the totals tables |
| Long paths | One line, cut at the end, with the full path in a tooltip on hover and keyboard focus. The checklist is shared, so every checklist filter shows long names this way | Cut the start | As F04 decided for pickers |

**States:** "(All)" is partly ticked while only some rows' values are selected, and a search with no match says "No matches", in
every checklist filter. The rest is unchanged. Options are native checkboxes in the existing popover: keyboard operable, named by path, and a partly
ticked one is announced as mixed.

## 4. Component Overview

### Stage 1 (one PR)

| File | New/Modified | Purpose |
|---|---|---|
| `Financial.CashFlow.Application/DTOs/AccountTransactionDTO.cs` | Modified | `CategoryPath` |
| `Financial.CashFlow.Application/Services/AccountQueryService.cs` | Modified | Fills it |
| `Financial.Web/src/utils/categoryFilterOptions.ts` | New | Options, coverage and order |
| `Financial.Web/src/hooks/useColumnFilters.ts` | Modified | `setValues` |
| `Financial.Web/src/components/grid/ColumnFilterChecklist.tsx` | New | Shared checklist with partly ticked options |
| `Financial.Web/src/components/grid/ColumnFilterMenu.tsx` | Modified | Uses it |
| `Financial.Web/src/components/grid/ColumnHeaderFilter.tsx` | Modified | The new kind |
| `Financial.Web/src/components/MonthTransactionsGrid.tsx` | Modified | Path, filter kind, row name |
| `Financial.Web/src/components/AccountTransactionsGrid.tsx` | Modified | Path and filter kind |

9 code files, one over the usual 8, plus the `export` keyword on the two shared constants. Also: OpenAPI snapshot and `openapi.ts`; `ColumnFilterChecklist` in `stryker.components.config.json`; the
`accountTransactionRow` test builder; `ColumnFilterMenu.css` and `ColumnFilterPopover.tsx` (wider, and named after its column); `docs/ui/forms-data-and-visualisations.md`; `context.md`.

## 5. API Contracts

`GET /accounts/transactions/{year}/{month}` and the account transactions endpoint: each transaction gains
`"categoryPath": "Gleison › Clothes"`, or null.

## 6. Data Model

No change.

## 7. Testing Strategy

Server ACs carry `[Trait("AC", "P75-F07-transaction-category-filters-NN")]`; web ones start with `[AC …]`.

| AC | Test |
|---|---|
| -01 | Acceptance for both endpoints; `MonthTransactionsGrid.test` and `AccountTransactionsGrid.test` |
| -02, -03, -05 | `MonthTransactionsGrid.test` with the F05 example's three expenses, including the address |
| -04, -06 | `categoryFilterOptions.test`; `ColumnFilterChecklist.test` (mixed state, "(All)", search). `ColumnFilterMenu.test` passes unchanged |
| -07 | `MonthTransactionsGrid.test` |

`useColumnFilters.test` covers `setValues` from an unfiltered column. `AccountTransactionsGrid.test` proves the wiring with one
filter test.

Cross-feature: acceptance creates a sub-level through the API, posts an expense on it, and reads its path from the month
transactions; the grid test with the same shape proves the filter.

Definition of Done also covers both gates, the regenerated contract, a browser check on dev data at desktop and phone width,
the UI review, and ticking this feature's PRD boxes in their own commit.
