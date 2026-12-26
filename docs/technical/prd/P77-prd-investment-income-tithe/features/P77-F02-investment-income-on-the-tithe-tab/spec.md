# Technical Spec: P77-F02 Investment Income on the Tithe Tab

Complexity: trivial.

## 1. Technical Overview

**What:** The Tithe tab shows where each month's income base comes from: the CashFlow incomes and the investment income that F01 added. The Tithe card gets "Income" and "Investment income" lines above "Income base", and the year table gets "Income" and "Investment income" columns before "Income base", each with a total.

**Why:** Since F01 the income base includes credits of brokers marked "Include in tithe" from January 2027, but the tab shows only the sum, so the user can't see how much of the base came from investments.

**Scope**

Included:
- `Financial.Web/src/components/TitheTab.tsx`: two card lines and two table columns, read from the `income` and `investmentIncome` fields F01 added to `TitheSummaryDto`.
- `context.md`: the Tithe tab description names the new lines and columns.

Excluded:
- Any API or backend change (F01 already returns both figures).
- Any new control, state or saving behaviour.
- Showing which brokers or credits make up the investment income.

**PRD traceability:** Experience "Tithe card" and "Year table" → §3, §4; "States" → §6; "Tests" and Section 9 F02 criteria and the cross-feature criterion (screen part) → §7. F02 consumes `income` and `investmentIncome` from F01 (API Contracts §5 of the F01 spec).

**Decisions taken with the user (2026-12-18):** PRD decisions: investment income is its own line on the Tithe tab; labels "Income" and "Investment income" (the "(UK brokers)" suffix was dropped when brokers became opt-in). F02 review: the PRD text matches the code, so nothing changes in the PRD.

## 2. Architecture Impact

Presentation only. `TitheTab` already renders the card from a list of lines (`CalculationCard`) and the year table from a column list (`HISTORY_COLUMNS`), with totals worked out per column. Both new figures are added to those lists; no new component, hook or API call.

## 3. Technical Decisions

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|----------|----------------|----------------------|-----------|
| Card groups | `CalculationCard` lines can be marked `isSubtotal` (rule above, semibold) or `startsGroup` (extra space above); the Tithe card marks Income base as the subtotal and "Tithe (10%)" as the start of the tithe group. Other cards are unchanged | A second card, or nested tables | Added after release at the user's request (2026-12-19): read as one flat list, the card hid that Income base is a total and Tithe is 10% of it |
| Card lines | `Income` and `Investment income` as the first two `CalculationCard` lines, before `Income base`, formatted with `formatN2` | A nested "breakdown" under Income base | The card is already a flat list of labelled lines; two more keep it readable and need no component change |
| When to show | Always, including months before the start month (0.00) | Hide when investment income is 0 | PRD criterion: months before the start month show 0.00; a line that comes and goes would move the other figures |
| Table columns | Two `HISTORY_COLUMNS` entries before `Income base`, numeric (right-aligned), each with a `total` | Investment income only | PRD; the two columns add up to Income base, which stays |
| Narrow screens | Existing `DataTableCell` labels | Hide columns on mobile | The table already shows each cell with its column label on narrow screens and scrolls in `historyScroll` |
| Table width | The table takes the shared `data-table--fit-content` class | Keep Fluent's fixed layout | Found in the browser: with nine columns Fluent's equal fixed widths overlapped the figures at 1024px; fit-content sizes columns to their content and `historyScroll` scrolls sideways |
| Empty month text | Unchanged: "No income this month." when `incomeBase` is 0 | Also when `income` is 0 | A month with only investment income still has income |

## 4. Component Overview

| File Path | New/Modified | Purpose | Key Responsibilities |
|-----------|--------------|---------|---------------------|
| `Financial.Web/src/components/TitheTab.tsx` | Modified | Tithe tab | Two card lines, two history columns with totals |
| `Financial.Web/src/components/__tests__/TitheTab.test.tsx` | Modified | Tests | Card lines, columns and totals, zero investment income |
| `context.md` | Modified | Docs | Tithe tab description |

## 5. API Contracts

None changed. Reads `TitheSummaryDto.income` and `TitheSummaryDto.investmentIncome` (both required numbers since F01) from `GET tithe/month/{year}/{month}` and each `summary` of `GET tithe/year/{year}`.

## 6. Error Handling

Loading, error and empty states are the tab's existing ones (`LoadingState`, `ErrorState` with Try again for the card and the table separately). There is nothing to save, so no saving, validation or unsaved-changes state.

## 7. Testing Strategy

Per the `testing-guide-Financial` skill; Vitest + Testing Library; `apiClient` mocked as the file already does.

**`Financial.Web/src/components/__tests__/TitheTab.test.tsx`**
- The card shows "Income", "Investment income" and "Income base" in that order with their values, for a month with investment income (AC 01).
- The history header is `Month, Income, Investment income, Income base, Tithe, Tithe paid, Carry-in, Included, Balance`; a row shows both new figures, right-aligned (numeric class), and the footer totals both (AC 02).
- A month with no investment income shows 0.00 on the card and in its row (AC 03).
- The new card lines are table rows with row headers, and the new cells carry their column labels for narrow screens (AC 04).
- Existing tests are updated for the two extra lines and columns; "No income this month." still shows only for a zero income base.
- `docs/ui/review-checklist.md` for the Tithe tab at desktop and mobile widths (Definition of Done).

**PRD Section 9 map**

| Criterion | Where |
|-----------|-------|
| P77-F02-...-01 card lines | TitheTab test |
| P77-F02-...-02 table columns with totals, right-aligned | TitheTab test |
| P77-F02-...-03 0.00 before the start month | TitheTab test (zero `investmentIncome`) |
| P77-F02-...-04 screen readers, desktop and mobile | TitheTab test (row headers, cell labels) + review checklist |
| P77-CF-cross-feature-01 screen part | TitheTab test shows a month's investment income; backend part proven in F01 |
