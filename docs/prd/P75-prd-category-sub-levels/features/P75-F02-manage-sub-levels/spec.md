# Spec: Manage Sub-Levels

**Complexity:** medium

## 1. Technical Overview

**What:** The Admin › CashFlow › Categories page shows the category tree from F01 as an indented table with
expand/collapse, adds an **Add sub-category** row action, and gives the category dialog a **Parent** select, so a
category is created under a parent and moved by changing its parent. The Investment and Tithe switches follow the
chosen parent, a move that changes expenses' totals shows a note first, "Show inactive" and the Active column use the
inherited active state, delete is blocked for a category with sub-categories, and a category deleted in the meantime
gets a plain message. The category pickers start filtering on the inherited active state, so a deactivated parent
takes its whole branch out of them.

**Why:** F01 made sub-levels possible through the API only. F02 is the screen that creates, moves, renames and
deactivates them; F03 to F07 assume sub-levels exist.

**Scope:**
- Included: everything in §4, in one PR, web only. The F01 API already resolves the parent, checks names among
  siblings, refuses moves that change a flag or form a loop, and refuses deleting a category with sub-categories.
- Excluded: delete that moves expenses and sub-categories to the parent (F03); paths and type-to-filter in the pickers,
  and the pot withdrawal rule for categories below a Pots account's category in the picker (F04); totals breakdown
  (F05, F06); transaction filters (F07). No backend, contract or data change.

**PRD traceability:** Consumes (category tree) → §3 and §5; Capabilities → §3 and §4; Experience → §3 (tree, dialog,
note, states, keyboard, mobile); Error Handling → §3 (error placement) and §5; Section 9 `P75-F02-manage-sub-levels-01`
to `-14` → §7; the cross-feature criterion "a sub-level created on the Categories page is returned by the tree" → §7.

**Decisions taken with the user (2026-12-20, F02 review, PR #1734):**
1. "Show inactive" filters on `isEffectivelyActive`.
2. The Active column shows the own value, and "Yes (parent inactive)" for a category that is active itself below an
   inactive one.
3. The delete dialog blocks a category with sub-categories until F03.
4. A category deleted in the meantime shows "This category no longer exists." and the table reloads.
5. A duplicate name after a parent change shows on the Parent field.
6. The header button keeps its label, "New category".
7. One stage, web only.

**Decisions taken with the user (2026-12-20, spec interview):**
1. A not-found save closes the dialog, reloads the table and shows the message in the page's action alert (where delete
   errors show), as Income does for an income deleted in the meantime.
2. The move note names the old and new **top-level** categories, the totals that change until F05; when both are the
   same it names one ("Totals of Gleison will change for every month."). The sub-category count includes every level
   below.
3. The category pickers switch from own `active` to `isEffectivelyActive` in F02 rather than F04, because F02 is the
   first feature that can deactivate a parent with sub-levels. F04 keeps the paths, the type-to-filter and the
   below-a-Pots-category withdrawal rule.

## 2. Architecture Impact

Inside `Financial.Web`. A new pure tree helper derives everything the page and dialog need from the flat, tree-ordered
`CategoryDto[]` (parent ids, depth, path); the page and dialog use it; four picker readers change one filter each. No
new dependency, component library or API call.

```mermaid
graph TD
    API["GET /categories (F01, tree order)"] --> Hook["useCategories (unchanged)"]
    Hook --> Page["CategoriesPage: tree rows, collapse state, Add sub-category, not-found alert, delete block"]
    Tree["utils/categoryTree.ts"] --> Page
    Tree --> Dialog["CategoryFormDialog: Parent select, inherited switches, move note, error placement"]
    Page --> Dialog
    Hook --> Pickers["activeCategories, account category list, expense default, withdrawal categories"]
```

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Tree helper | New `utils/categoryTree.ts`, pure functions over `CategoryDto[]` (already in tree order from F01): `descendantIds(categories, id)` (every level below), `visibleCategoryRows(categories, collapsedIds, showInactive)` (drops rows below a collapsed id, and effectively inactive rows unless `showInactive`), `parentOptions(categories, editingId)` (every category except the edited one and its descendants, tree order), `topLevelName(category)` (first segment of `path`), `selfAndAncestorIds(categories, id)` (the category, then its ancestors) | Build a nested tree object | The list is already ordered and carries `parentId`, `depth` and `path`; flat helpers keep rendering a plain map and are trivially unit-tested |
| Expand/collapse | Page state `collapsedIds: Set<string>`, empty on mount (fully expanded, not remembered). The chevron is an `IconAction` inside the Name cell before the name, `aria-expanded`, label "Show sub-categories of {path}" / "Hide sub-categories of {path}"; a row without sub-categories gets an empty spacer of the same width so names align | `ExpandToggleCell` in its own column | PRD: the control sits in the indented Name cell, so it indents with the name; reuses the Tax page's button and labelling |
| Indentation | Name cell `paddingInlineStart: calc(depth × tokens.spacingHorizontalM)` inline style; the row's accessible name is the full path (`aria-label` on the `TableRow`, visible text stays the name). Below 600 px, where rows stack into cards and the name is right-aligned, the parent path ("Gleison › ") shows before the name in a muted colour, hidden from screen readers | CSS class per depth | Unbounded depth; 12 px per level keeps three levels readable at 375 px in the card layout |
| Show inactive | `visibleCategoryRows` filters on `isEffectivelyActive` | Own `active` | Review decision 1 |
| Active column | "Yes", "No", or "Yes (parent inactive)" when `active && !isEffectivelyActive` | Icon or colour | Review decision 2; text, not colour |
| Row actions | `RowActionsCell` gains the Add sub-category button as its `children` (`AddRegular` icon, label "Add sub-category under {path}"), before Edit and Delete; Edit and Delete are labelled by path too ("Edit Gleison › Clothes"), so two same-named sub-levels stay distinguishable | A menu | Existing slot; one click like Edit |
| Delete block | The confirmation dialog's message and `confirmDisabled` check `hasSubcategories` first: "Delete or move the sub-categories of “{name}” first."; then `hasReferences` as today | Hide Delete | Review decision 3; matches the server order (sub-categories checked before references) |
| Dialog state | `CategoryFormDialog` gets `categories: CategoryDto[]` and `initialParentId: string \| null` props; state `parentId`. `onSubmit(name, active, isInvestment, isTithe, parentId)`. The page passes the row for Add sub-category, `null` for New category, and the edited category's `parentId` for Edit | Page owns the parent | The dialog owns its fields, as it does for the rest |
| Parent select | Fluent `Field` + `Select`, label "Parent", first option "None (top level)" (value ""), then `parentOptions` labelled by `path`, placed below Name. Add sub-category focuses Name (the dialog focuses its first field) | Combobox | PRD: plain select; the combobox is F04 |
| Inherited switches | When `parentId` is set, Investment and Tithe show the chosen parent's `isInvestment`/`isTithe` (the parent DTO already carries the effective flags), `disabled`, with the field hint "Inherited from {topLevelName(parent)}". When "None", they are editable and keep the dialog's own state, starting from the edited category's current values | Hide the switches | PRD Capabilities; the values sent for a sub-level are ignored by the server anyway |
| Move note | In edit, when `parentId !== initialParentId` and (`hasReferences` or `hasSubcategories`): an info `MessageBar` above the actions: "Moves this category[ and its N sub-categories] to {new parent name, or "the top level"}. Totals of {old top} [and {new top}] will change for every month." N = `descendantIds` length ("sub-category" when 1); old top = `topLevelName(category)`, new top = `topLevelName(newParent)` or the category's own name for "None" | Confirmation dialog | PRD Experience; spec decision 2 |
| Error placement | `useDuplicateNameField` unchanged; the dialog routes its `nameError` to the Parent field (and attaches the focus ref to the Select) when `parentId !== initialParentId`, otherwise to Name. The flag-rule refusal (400) shows in the dialog's summary error with the server message | Change the hook | Review decision 5 with one conditional in the dialog |
| Not found | `CategoriesPage.handleFormSubmit` catches `isNotFound(err)`: closes the dialog, calls `retry()` and sets a page message "This category no longer exists." shown through `AdminEntityPage`'s `actionError` (`deleteError ?? notFoundMessage`); the message clears on the next dialog open or delete. Other errors rethrow to the dialog as today | Message in the dialog | Spec decision 1 |
| Saved row visible | After a save, remove the saved category's parent and its ancestors (`selfAndAncestorIds` of the parent) from `collapsedIds` (create uses the returned DTO's id) | Re-expand everything | PRD: the saved row is visible |
| Pickers | `activeCategories` (`useAccountFormOptions.ts`), `categoryOptions` and its "(inactive)" label (`AccountFormDialog.tsx`), the expense default (`useExpenseForm.ts`) and `withdrawalExpenseCategories` filter on `isEffectivelyActive` | Wait for F04 | Spec decision 3 |

## 4. Component Overview

### Stage 1: Manage sub-levels (one PR)

| File | New/Modified | Purpose |
|---|---|---|
| `Financial.Web/src/utils/categoryTree.ts` | New | `descendantIds`, `selfAndAncestorIds`, `visibleCategoryRows`, `parentOptions`, `topLevelName` |
| `Financial.Web/src/pages/CategoriesPage.tsx` | Modified | Tree rows with indentation and chevron, collapse state, Active column text, Add sub-category, delete block, not-found alert, saved row visible, effective Show inactive |
| `Financial.Web/src/components/CategoryFormDialog.tsx` | Modified | Parent select, inherited switches and hint, move note, error placement, `parentId` in `onSubmit` |
| `Financial.Web/src/hooks/useAccountFormOptions.ts` | Modified | `activeCategories` on `isEffectivelyActive` |
| `Financial.Web/src/components/AccountFormDialog.tsx` | Modified | Pots category options and "(inactive)" label on `isEffectivelyActive` |
| `Financial.Web/src/hooks/useExpenseForm.ts` | Modified | Default category is the first effectively active one |
| `Financial.Web/src/utils/withdrawalExpenseCategories.ts` | Modified | Effectively active filter |

Tests: new `utils/__tests__/categoryTree.test.ts`; `pages/__tests__/CategoriesPage.test.tsx`,
`components/__tests__/CategoryFormDialog.test.tsx`, `hooks/__tests__/useAccountFormOptions.test.ts`,
`components/__tests__/AccountFormDialog.test.tsx`,
`utils/__tests__/withdrawalExpenseCategories.test.ts`, `hooks/__tests__/useExpenseForm.test.ts`. The shared
`test/category.ts` builder gains nothing: overrides already set `parentId`, `path`, `depth` and `isEffectivelyActive`.
7 code files.

## 5. API Contracts

No change. F02 uses the F01 contract:

- `GET /categories` — tree order; per category `parentId`, `path`, `depth`, `active`, `isEffectivelyActive`, effective
  `isInvestment`/`isTithe`, `hasSubcategories`, `hasReferences`.
- `POST /categories`, `PUT /categories/{id}` — `parentId` (`null` for top level); flags ignored for a sub-level.

| Server response | Shown |
|---|---|
| 409 duplicate name (`isDuplicateName`) | On Parent when the parent changed, else on Name: "A category named "Clothes" already exists under Ariana." |
| 400 move changes a flag | Dialog summary error, server text ("Moving Offer out of Dizimo would change whether its expenses count as tithe. Change the category on those expenses instead.") |
| 400 under itself or a descendant | Dialog summary error (not reachable from the UI: the select doesn't offer those) |
| 400 parent not found | Dialog summary error, server text |
| 404 on update | Dialog closes, table reloads, page alert "This category no longer exists." |
| 409 delete with sub-categories | Not reached from the UI (the dialog blocks it); the existing delete error alert if it races |

## 6. Data Model

No change.

## 7. Testing Strategy

Tests follow the `testing-guide-Financial` skill; acceptance tests are named `[AC P75-F02-manage-sub-levels-NN] …`.

| AC | Test |
|---|---|
| -01 indented, keyboard expand/collapse | `CategoriesPage.test`: sub-levels render under their parent with the path as accessible name; the chevron toggles with Enter/Space, `aria-expanded` follows, collapsed rows disappear |
| -02 Add sub-category prefills Parent | `CategoriesPage.test`: the row action opens the dialog with that row selected as Parent and focus on Name |
| -03 move sends the new parent | `CategoryFormDialog.test`: changing Parent submits the new `parentId`; `CategoriesPage.test`: the update call carries it and the moved row shows under the new parent after reload |
| -04 Parent never offers self or descendants | `categoryTree.test` `parentOptions`; `CategoryFormDialog.test` option list |
| -05 inherited switches disabled | `CategoryFormDialog.test`: with a parent, switches disabled, show the parent's flags and "Inherited from Gleison" |
| -06 flag-changing move refused | `CategoryFormDialog.test`: a 400 with the "would change" message shows in the dialog and keeps the values (the four cases are enforced and tested server-side in F01) |
| -07 unflagged sub-level to top level | `CategoryFormDialog.test`: choosing "None" enables the switches, both off, and submits `parentId: null` |
| -08 deactivated parent hides branch | `categoryTree.test` `visibleCategoryRows`; `CategoriesPage.test` with Show inactive off/on; picker tests for `activeCategories`, `AccountFormDialog`, `withdrawalExpenseCategories`, the expense default |
| -09 "Yes (parent inactive)" | `CategoriesPage.test` |
| -10 delete blocked with sub-categories | `CategoriesPage.test`: message shown, confirm disabled |
| -11 not found | `CategoriesPage.test`: a 404 from update closes the dialog, reloads and shows the alert |
| -12 duplicate after parent change on Parent | `CategoryFormDialog.test` |
| -13 rename updates sub-level paths | `CategoriesPage.test`: after a rename the reloaded rows show the new path as accessible names (paths come from the server, F01 tests derive them) |
| -14 states | Existing `CategoriesPage`/`CategoryFormDialog` tests for loading, empty, validation, saving and unsaved changes stay green; one new test for the move note text, including the one-top-level and no-sub-category variants |

Cross-feature: "a sub-level created on the Categories page is returned by the tree with the right parent, path and
inherited flags" — `CategoriesPage.test` creates under a parent and checks the create request's `parentId`; the server
side is covered by the F01 acceptance tests (`CategoryTreeAcceptanceTests`).

Definition of Done also covers: `npm run lint`, `npm run build`, the full Vitest run, the UI review checklist
(`docs/ui/review-checklist.md`) for the Categories page and dialog, and ticking the F02 PRD boxes in their own commit.
