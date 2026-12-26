# Spec: Delete a Sub-Level in Use

**Complexity:** medium

## 1. Technical Overview

**What:** A sub-level with expenses or sub-categories can be deleted by moving what it holds to its parent, in one save. The
Categories page says what will move before anything is sent.

**Why:** Today the user must re-categorise every expense by hand before deleting.

**Scope:**
- Included: everything in §4, in one PR on `feature/P75-F03-delete-sub-level`.
- Excluded: deleting a top-level category in use, merging categories, undo.

**Decisions:** the PRD and `summary.md` (F03, F06 and F07 review, 2026-12-21).

**Built in parallel with F06 and F07.** Shared files: the generated OpenAPI snapshot and `openapi.ts` (regenerate after
merging `main`, never merge by hand), the PRD, `summary.md` and `context.md`.

## 2. Architecture Impact

`CategoryService` gains the move, using existing entity methods plus one on `RecurringBill`. The delete route gains an
optional query flag. No data change: a missing category id can't remain, because everything moves in the same save.

```mermaid
graph TD
    Page[CategoriesPage] --> Dialog[DeleteCategoryDialog]
    Page -->|"DELETE /categories/{id}?moveToParent=true"| Api[CategoriesController]
    Api --> Service["CategoryService.DeleteCategoryAsync(id, moveToParent)"]
    Service --> Expense["Expense.Relabel"]
    Service --> Category["Category.MoveTo"]
    Service --> Bill["RecurringBill.ReplaceRememberedCategory"]
```

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Counts | `CategoryDTO` gains `expenseCount`, `subcategoryCount` (one level down) and `potsAccountName` (null when none). `hasReferences` and `hasSubcategories` stay, worked out by the server from the counts; the delete dialog reads only the new fields. Removing the two flags is a follow-up, as about 10 test files use them | Counts in the conflict's problem details | The dialog needs them before any request; the refusal can then be plain text, with no new exception type or middleware case |
| Move instruction | `DELETE /categories/{id}?moveToParent=true`; false or missing is a plain delete | A second route | One operation; a single boolean fits the query string |
| Order of checks | Not found; category of a Pots account; top-level with expenses; top-level with sub-categories; in use without the flag; name clash | — | Each refusal names the first thing the user has to fix |
| Moving expenses | `Relabel(expense.Description, parent)` on each expense whose category is the deleted one, including charges on paid statements and pot withdrawal expenses | A new entity method | `Relabel` is the edit already allowed on paid statements; it touches only the category |
| Moving sub-categories | `MoveTo(category.Parent)`; flags can't change because the top-level category stays the same. Each keeps its own Active value, so an active child of an inactive sub-level shows again after the delete (user decision, 2026-12-21) | — | Existing rule, the same as a move in the edit dialog |
| Remembered category | `RecurringBill.ReplaceRememberedCategory(from, to)` changes it only when it equals `from` | A public setter | The entity owns its field. It also runs when an unused sub-level is deleted, so no bill of a deleted sub-level keeps a missing id |
| Atomic save | All of it inside one `ApplyAndSaveAsync` | — | A failed write already restores the document from the last saved JSON |
| Dialog | New `DeleteCategoryDialog` over the shared `ConfirmDialog`, choosing title, message, labels and whether it can be confirmed from the category | More props on `ConfirmDeleteDialog` | The wording has five cases, testable on their own |
| Initial focus | `ConfirmDialog` gains optional `focusesCancel`; only the in-use dialog sets it. Its button row now spans the whole dialog, because the longer confirm label wrapped Cancel onto a second line | Reorder the buttons | The order is shared by every dialog |
| Delete flow | `CategoriesPage` moves from `usePendingDelete` to `useConfirmedDelete`: the dialog stays open while saving, shows a failure inside, and the same button retries | Keep the page alert | The PRD asks for it, and the transaction grids already work this way. The row's own "Deleting" state goes, since the dialog is modal |
| Success message | `useSuccessToast`, for every category delete | Only when something moved | Same feedback for the same action |

**Dialog texts** (titles stay "Delete category"):

| Case | Message | Confirm |
|---|---|---|
| Unused | "“Extras” will be permanently removed." | Delete |
| Sub-level in use | "Delete Gleison › Clothes? Its 42 expenses and 1 sub-category move to Gleison. Gleison's totals don't change. This can't be undone." Parts that are zero are left out; one of something is singular | Move to Gleison and delete |
| Pots account's category | "Reserva › Emergency is the category of the account Pots. Choose another category for that account first." | Disabled |
| Top-level with sub-categories | Today's text | Disabled |
| Top-level with expenses | Today's text | Disabled |

The dialog and the success message share their wording in `utils/categoryDelete.ts`, over `subcategoryCountLabel`, moved from
`CategoryFormDialog` to `utils/categoryTree.ts`. When only one thing moves the verb is singular: "Its 1 expense moves to Gleison."

When the parent is itself a sub-level, the message uses its full path and the button its name.

**API messages:** plain delete of a sub-level in use: "Clothes has 42 expenses and 1 sub-category. Move them to Gleison to
delete it." Name clash: `Gleison already has a sub-category named "Sportswear". Rename one of them first.` The others are
the PRD's. All are 409.

**States:** saving disables both buttons and shows progress on confirm; a category already deleted elsewhere shows the
server's message in the dialog, and after that or any refusal the table reloads behind it, so opening Delete again shows the
current case; loading, load error and empty are unchanged.

## 4. Component Overview

### Stage 1 (one PR)

| File | New/Modified | Purpose |
|---|---|---|
| `Financial.CashFlow.Domain/Entities/RecurringBill.cs` | Modified | `ReplaceRememberedCategory` |
| `Financial.CashFlow.Application/DTOs/CategoryDTO.cs` | Modified | Counts and Pots account name |
| `Financial.CashFlow.Application/Interfaces/ICategoryService.cs` | Modified | `moveToParent` parameter |
| `Financial.CashFlow.Application/Services/CategoryService.cs` | Modified | Checks, move, counts |
| `Financial.Api/Controllers/CategoriesController.cs` | Modified | Query flag and its documentation |
| `Financial.Web/src/api/financialApiClient.ts` | Modified | `deleteCategory(id, moveToParent)` |
| `Financial.Web/src/hooks/useCategories.ts` | Modified | `deleteCategory` returns its promise and refreshes |
| `Financial.Web/src/components/DeleteCategoryDialog.tsx` | New | The five cases |
| `Financial.Web/src/utils/categoryDelete.ts` | New | What moves, and the success message |
| `Financial.Web/src/components/ConfirmDialog.tsx` | Modified | `focusesCancel`; button row across the dialog |
| `Financial.Web/src/pages/CategoriesPage.tsx` | Modified | New flow and success message |
| `Financial.Web/src/utils/categoryTree.ts`, `Financial.Web/src/components/CategoryFormDialog.tsx` | Modified | Share `subcategoryCountLabel` |

13 code files, over the usual 8; two of them only share a label. Also: OpenAPI snapshot and `openapi.ts`; `DeleteCategoryDialog` in
`stryker.components.config.json`; the `category` test builder; `context.md`.

## 5. API Contracts

`GET /categories` rows gain:

```json
{ "expenseCount": 42, "subcategoryCount": 1, "potsAccountName": null }
```

`DELETE /categories/{id}?moveToParent=true` → 200, 404, or 409 with the messages above.

## 6. Data Model

No change. The version stays 5.

## 7. Testing Strategy

Server ACs carry `[Trait("AC", "P75-F03-delete-a-sub-level-in-use-NN")]`; web ones start with `[AC …]`.

| AC | Test |
|---|---|
| -01 | `CategoryServiceTests`; `DeleteCategoryDialog.test`; `CategoriesPage.test` |
| -02 | `DeleteCategoryDialog.test` (texts, plural and singular, focus on Cancel); `CategoriesPage.test` sends nothing before confirming |
| -03, -04 | Acceptance: delete with expenses in two months, one on a paid card statement, and a sub-category; month totals of the parent before and after; the saved file has no reference to the deleted id |
| -05 | `RecurringBillTests`; `CategoryServiceTests`; acceptance |
| -06, -07, -08, -09 | Acceptance: message, and the saved file unchanged |
| -10 | `CategoryServiceTests` (failed span) and `FailedSaveRollbackTests` (nothing moved after a rejected write); `CategoriesPage.test` keeps the dialog open and retries |

Cross-feature: acceptance reads the tree's counts, deletes, and reads the tree again.

Changed: the `CategoriesPage.test` cases for the row's "Deleting" state are replaced by the dialog's saving state.

Definition of Done also covers both gates, the regenerated contract, a browser check on dev data at desktop and phone width,
the UI review, and ticking this feature's PRD boxes in their own commit.
