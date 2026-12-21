# Spec: Category Pickers with Paths

**Complexity:** medium

## 1. Technical Overview

**What:** Every category picker becomes one shared combobox that lists categories by full path in tree order and filters
as you type (every typed word must appear in the path). A saved category the picker no longer offers stays shown as
"Gleison › Clothes (no longer available)" and stays selected, and the server's active-category check now accepts the
category a saved expense or pot withdrawal already holds. The pot withdrawal list leaves out everything below a Pots
account's category, its default prefers the same-named category nearest the top level, and the inherited-active filter
runs once, in the shared form options.

**Why:** With sub-levels, two categories can share a name (`Gleison › Clothes`, `Ariana › Clothes`); a plain select of
names can't tell them apart and gets long. Editing an old expense whose category was later deactivated must not force a
new category.

**Scope:**
- Included: everything in §4, in one PR (the user accepted the size overage in the F04 review).
- Excluded: totals breakdown (F05, F06); transaction grid paths and filters (F07); delete with move to parent (F03);
  bill payments keeping an inactive category (a bill payment always creates a new expense).

**PRD traceability:** Consumes (category tree) → §3; Capabilities → §3 and §4; Experience → §3 (combobox, options,
truncation, empty filter); Section 9 `P75-F04-category-pickers-with-paths-01` to `-09` → §7; the cross-feature criterion
"a sub-level created in the tree appears in every picker by its full path, and an expense saved with it is stored with
that category" → §7.

**Decisions taken with the user (2026-12-20, F04 review, PR #1737):**
1. A saved category that is no longer offered shows as "<path> (no longer available)", in the expense form too.
2. The server's active-category check accepts the category the saved expense or pot withdrawal already holds; a
   different inactive category, and a bill payment on one, are still refused.
3. Options show the full path with no indentation; a long selected path is cut at the end, full path in the title.
4. Typing matches when every typed word appears in the path, case-insensitive.
5. The pot withdrawal default takes the same-named category nearest the top level.
6. The pot withdrawal list leaves out everything below a Pots account's category (Investment sub-levels are already out
   through the inherited flag).
7. The inherited-active filter runs once, in the shared form options; the repeated checks go.
8. One PR.

**Decisions taken with the user (2026-12-21, spec interview):**
1. The Pots account dialog's kept category uses the same "(no longer available)" label as every other picker, replacing
   "(inactive)".

## 2. Architecture Impact

Web: a new `CategoryCombobox` replaces the four plain category selects; a matcher joins the tree helpers; the shared
form options also carry the unfiltered list so a picker can name a saved category it doesn't offer. Server, CashFlow
Application only: `CashFlowReferenceResolver.ResolveActiveCategory` gains the saved record's current category id, passed
by the expense update and the pot withdrawal update. No contract, DTO or data change.

```mermaid
graph TD
    Opts["useAccountFormOptions: categories (effectively active) + allCategories"] --> ExpenseForm
    Opts --> Withdrawal["usePotWithdrawalForm / PotWithdrawalForm"]
    Mensais["useMensais (activeCategories)"] --> Bill["BillExpenseFields (pay bill, UK prompt)"]
    AccountDlg["AccountFormDialog (Pots category)"]
    Picker["CategoryCombobox + categoryTree.matchesCategoryQuery"] --> ExpenseForm
    Picker --> Withdrawal
    Picker --> Bill
    Picker --> AccountDlg
    ExpenseForm -->|PUT expense| ES["ExpenseService.UpdateExpense"]
    Withdrawal -->|PUT withdrawal| PS["PotsService.UpdateWithdrawalAsync"]
    ES --> R["CashFlowReferenceResolver.ResolveActiveCategory(categories, id, currentCategoryId)"]
    PS --> R
```

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Shared picker | New `components/CategoryCombobox.tsx`: Fluent `Field` + `Combobox` (not freeform) with props `label`, `validation`, `categories` (offered, tree order), `savedCategory` (optional), `value` (id or `''`), `hint`, `placeholder`, `disabled`, `onChange(id)`. The only local state is the typed query (null when nothing is being typed): the input shows the query, or the selected option's text when it is null, and closing the list or leaving the field clears it. Opening the list selects the text, so typing replaces the shown path. Forms pass `disabled` while saving, because Fluent's chevron ignores a disabled fieldset. `selectedOptions` is `[value]` and `onOptionSelect` calls `onChange` | Extend `TickerCombobox` or reuse `useFreeformCombobox` | Both are built for freeform text, and `useFreeformCombobox` closes the popup when nothing matches (`open: isOpen && hasOptions`), which would hide "No categories match" |
| Options | One `Option` per category, `value` id, text = `path`; no indentation, no groups. No category at all: "No active categories". Empty filter: a disabled-looking `Option` "No categories match" (Fluent's no-options pattern, `aria-disabled`). With no text typed all options show, so a top-level pick takes the same actions as today | Indent by depth | Review decision 3 |
| Saved value not offered | The form resolves `savedCategory` from the unfiltered list when the id the record was opened with isn't offered, so it stays in the list after another category is picked; the picker adds it first as an ordinary option with text "<path> (no longer available)", filtered like the others, and keeps it selected | A separate read-only label; `allCategories` on the picker | Review decision 1; stays selected so the save sends it back (decision 2); one optional prop instead of a second list |
| Matcher | `matchesCategoryQuery(path, query)` in `utils/categoryTree.ts`: split the trimmed query on whitespace; true when every word is a case-insensitive substring of the path; an empty query matches everything | Fluent `useComboboxFilter` | Review decision 4; the Fluent filter matches one substring |
| Truncation | The input keeps Fluent's default overflow (cut at the end); `title` on the input is the selected path | Cut at the start | Review decision 3 |
| Shared options | `useAccountFormOptions` keeps `categories` (filtered by `activeCategories`) and adds `allCategories` (unfiltered) to the shared options; `useAccountActionForms` passes it to the expense and pot withdrawal hooks, which resolve `savedCategory` for their forms. The Pots account dialog already receives the raw list and resolves its own | A lookup per form from a new API call | One list already loaded |
| Repeated filters | `useExpenseForm`'s default category becomes `categories[0]?.id ?? ''` and `eligibleWithdrawalCategories` drops its `isEffectivelyActive` check, since both receive the filtered list | Keep them | Review decision 7 |
| Pot withdrawal list | `eligibleWithdrawalCategories(categories, excludedIds)` also leaves out every `descendantIds` of an excluded (Pots account) category | — | Review decision 6; the server refuses them since F01 |
| Pot withdrawal default | `defaultExpenseCategoryId` takes, among same-named eligible categories, the one with the lowest `depth` (first in tree order on a tie) | First match | Review decision 5 |
| Pots account dialog | `categoryOptions` keeps its rule (effectively active and not Investment, or the kept id) and returns tree order (the API order) instead of sorting by name; the kept category shows through the picker's "(no longer available)" option | Keep "(inactive)" | Spec decision 1 |
| Server check | `ResolveActiveCategory(categories, categoryId, Guid? currentCategoryId = null)`: an unknown id is refused as today; the inherited-active check is skipped when `categoryId == currentCategoryId`. `ExpenseService.UpdateExpense` passes the expense's current category id (through `ValidateFields`); `AddExpense` passes none. `PotWithdrawalValidator.ResolveCategory` and `ResolvePayment` take the current category id; `PotsService` passes `existing.Category?.Id` on update (both the rebuild and the relabel path) and none on create. `PotWithdrawal.EnsureUsableCategory` still runs on a kept category. `MensaisService` is unchanged | Per-service checks | Review decision 2; one check, like `AccountAdminService.ResolveCategory`'s kept Pots category |
| Test helper | New `test-utils/categoryCombobox.ts` with `chooseCategory(path, label)` (opens the combobox by its label, Category by default, and clicks the option by path), `categoryCombobox(label)` (the input) and `comboboxOptionNames(label)` (the combobox counterpart of `optionNames`, which only reads a native select); the existing tests swap their `selectOption`/`fireEvent.change`/`optionNames` calls for them. Typing tests stay local to `CategoryCombobox.test`. Playwright specs click the combobox and the option by role and name | Edit each test by hand | One place to change if the picker's interaction changes |

## 4. Component Overview

### Stage 1: Category pickers with paths (one PR)

| File | New/Modified | Purpose |
|---|---|---|
| `Financial.Web/src/components/CategoryCombobox.tsx` | New | Shared picker: filtered options by path, saved-value option, empty message, title |
| `Financial.Web/src/utils/categoryTree.ts` | Modified | `matchesCategoryQuery` |
| `Financial.Web/src/components/ExpenseForm.tsx` | Modified | Uses the picker with `savedCategory` |
| `Financial.Web/src/components/BillExpenseFields.tsx` | Modified | Uses the picker (pay recurring bill, UK expense prompt) |
| `Financial.Web/src/components/PotWithdrawalForm.tsx` | Modified | Uses the picker with `savedCategory`; drops the generic "Saved category" option |
| `Financial.Web/src/components/AccountFormDialog.tsx` | Modified | Pots category through the picker with its own `savedCategory`, tree order |
| `Financial.Web/src/hooks/useAccountFormOptions.ts` | Modified | `allCategories` in the shared options |
| `Financial.Web/src/hooks/useAccountActionForms.ts` | Modified | Passes the unfiltered list to the expense and withdrawal hooks |
| `Financial.Web/src/hooks/useExpenseForm.ts` | Modified | Default category without the repeated filter; resolves `savedCategory` |
| `Financial.Web/src/hooks/usePotWithdrawalForm.ts` | Modified | Resolves `savedCategory` |
| `Financial.Web/src/utils/withdrawalExpenseCategories.ts` | Modified | Descendants of Pots categories out, nearest-top default, no repeated filter |
| `Financial.CashFlow.Application/Validation/CashFlowReferenceResolver.cs` | Modified | Optional current category id |
| `Financial.CashFlow.Application/Services/ExpenseService.cs` | Modified | Update passes the expense's category id |
| `Financial.CashFlow.Application/Validation/PotWithdrawalValidator.cs` | Modified | Current category id through `ResolvePayment` and `ResolveCategory` |
| `Financial.CashFlow.Application/Services/PotsService.cs` | Modified | Update passes the operation's category id |

Also: new `Financial.Web/src/test-utils/categoryCombobox.ts`; `stryker.components.config.json` gains `CategoryCombobox`.

Tests: new `components/__tests__/CategoryCombobox.test.tsx`; `utils/__tests__/categoryTree.test.ts`,
`withdrawalExpenseCategories.test.ts`; the tests that drive a category select switch to the helper:
`ExpenseForm`, `BillExpenseFields`, `PayRecurringBillForm`, `UkExpensePromptDialog`, `PotWithdrawalForm`,
`AccountFormDialog`, `AdminAccountsPage`, `MensaisPage`, `AccountScreenPage.actions`,
`AccountScreenPage.bankCardPaymentsAndPayInOut`, `AccountScreenPage.depositsAndWithdrawals`, plus
`useAccountFormOptions`, `useExpenseForm`, `usePotWithdrawalForm`; Playwright `tests/e2e/add-expense.spec.ts` and
`remembered-month.spec.ts`. Server: `CashFlowReferenceResolverTests` and acceptance tests in `Tests/Financial.Api.Tests/Acceptance/CategoryPickerAcceptanceTests.cs`.
15 code files and about 20 test files (see §1 Scope).

## 5. API Contracts

No route or DTO change. Behaviour change on two endpoints:

| Endpoint | Before | After |
|---|---|---|
| `PUT /api/v1/financial/expenses/{id}` with the expense's own category, now inactive | 400 "Category 'X' is inactive and cannot be used for new entries." | 200, category kept |
| `PUT /api/v1/financial/accounts/{potsId}/withdrawals/{operationId}` with the withdrawal's own category, now inactive | 400 (same message) | 200, category kept |
| Either update with a different inactive category, or any `POST` (expense, pot withdrawal, bill payment) with an inactive category | 400 | 400 (unchanged) |

## 6. Data Model

No change.

## 7. Testing Strategy

Tests follow the `testing-guide-Financial` skill; web acceptance tests are named `[AC P75-F04-category-pickers-with-paths-NN] …`,
server ones carry `[Trait("AC", "P75-F04-category-pickers-with-paths-NN")]`.

| AC | Test |
|---|---|
| -01 lists by path, tree order, in the four pickers | `CategoryCombobox.test` options in order; one test per form (`ExpenseForm`, `BillExpenseFields`, `PotWithdrawalForm`, `AccountFormDialog`) that the sub-level shows by path |
| -02 "sport" finds Sportswear; nothing → "No categories match" | `categoryTree.test` `matchesCategoryQuery` ("sport", "gle clo", empty, no match); `CategoryCombobox.test` typing and the empty message |
| -03 inactive ancestor not offered | `useAccountFormOptions.test` (from F02) |
| -04 pot withdrawal leaves out Investment, a Pots category and their sub-levels | `withdrawalExpenseCategories.test` |
| -05 default nearest the top level | `withdrawalExpenseCategories.test` `defaultExpenseCategoryId` with a deeper match first in tree order |
| -06 remembered sub-level preselected | `useExpenseForm.test` |
| -07 tithe field for a sub-level of Dizimo | `ExpenseForm.test` |
| -08 saved category not offered shown "(no longer available)" and kept on save | `CategoryCombobox.test`; `ExpenseForm`/`PotWithdrawalForm` tests that the save sends it; acceptance `UpdateExpense_KeepsItsInactiveCategory` and `UpdateWithdrawal_KeepsItsInactiveCategory`, plus `UpdateExpense_ToADifferentInactiveCategory_Returns400` |
| -09 keyboard and accessible names | `CategoryCombobox.test`: arrow keys move through options, Enter selects, each option's name is its path |

Server unit tests: `CashFlowReferenceResolverTests` (current id skips the active check; another inactive id throws;
and an unknown id is refused). The expense and withdrawal updates are proven once, by the acceptance tests of -08;
`MensaisService` bill payment still refuses (existing test).

Cross-feature: "a sub-level created in the tree appears in every picker by its full path, and an expense saved with it is
stored with that category" — the per-form path tests above, and `ExpenseForm`'s save test sends the sub-level's id; the
server stores it (F01 acceptance `PostExpense_OnAParentWithSubLevelsAndOnASubLevel_AreBothSaved`).

Definition of Done also covers: the web gate (`npm run lint`, `npm run build`, full Vitest), the backend gate
(`dotnet build`, `dotnet test --filter "Category!=E2E&Category!=Live"`), the Playwright specs touched, the UI review
checklist for the four forms, and ticking the F04 PRD boxes plus the cross-feature box in their own commit.
