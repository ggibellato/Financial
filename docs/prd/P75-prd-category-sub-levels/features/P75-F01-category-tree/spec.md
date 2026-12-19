# Spec: Category Tree

**Complexity:** medium

## 1. Technical Overview

**What:** A CashFlow category can have a parent category. A category with no parent is top-level, and the 14 existing
categories stay top-level. Sub-levels take the Investment and Tithe flags of their top-level category, a category is
effectively active only while all its ancestors are active, and its full path (`Gleison › Clothes › Sportswear`) is
derived. Names are unique among siblings, and categories never form a loop. The parent is stored as an optional
`ParentId` key, so the data file stays at version 5. Until F05 and F06 add the breakdown, every category total groups
expenses under their top-level category. The categories API gains the parent and the derived fields and lists
categories in tree order.

**Why:** Every later P75 feature builds on the tree: F02 manages it, F03 deletes from it, F04 picks from it, F05 to F07
total and filter with it. Grouping totals by top-level category in F01 keeps every figure right from the day a sub-level
can exist (F01 review, decision 3).

**Scope:**
- Included: everything in §4, in three PRs. Files without parents load and behave exactly as today.
- Excluded: the Categories page tree, the Parent field and the move note (F02); delete with move to parent (F03); path
  pickers and their effective-active filtering (F04); per-category direct amounts and expandable totals (F05, F06);
  paths in transaction grids and the descendant filter (F07); a data migration (none needed, §6).

**PRD traceability:** Provides (category tree) → §3 and §5 (`CategoryDTO`); Capabilities → §3 and §4; Experience → §4
(no visible change apart from the API and the A–Z order of the existing lists); Error Handling → §5; Section 9
`P75-F01-category-tree-01` to `-18` → §7. The cross-feature criteria that name F01 are tested by the features that
consume it (F02 to F07).

**Decisions taken with the user (2026-12-19, F01 review, PR #1729):**
1. Top-level categories are sorted A–Z too; the annual and historic tables keep their order until F06.
2. `CategoryDTO` returns inherited Investment and Tithe flags; flags sent for a sub-level are ignored; `active` stays the
   category's own value and a new field says whether it is effectively active. The pickers switch to it in F04.
3. Until F05 and F06, the month totals, annual totals, historic averages and Resultado group expenses under their
   top-level category.
4. The parent is loaded in a second pass, like account round-up and cashback destinations; an unknown parent or a loop
   fails the load.
5. `Category.Create` takes the parent as an optional last parameter, so its 142 callers don't change.
6. Three stages: domain and storage; totals by top-level category; API.

**Decisions taken with the user (2026-12-19, spec interview):**
1. F01 already enforces the PRD's move rule: a parent change that would change the category's effective Investment or
   Tithe flag is refused. F02 adds only the screen and the move note.
2. Stage 3 makes the Categories page's existing edit save send the category's current parent, so editing a sub-level
   before F02 never moves it to the top level.
3. Stage 1 extends the pot withdrawal server check to every category below a Pots account's category, matching the F04
   picker rule.
4. Stage 3 refuses deleting a category that has sub-categories, so no delete can leave a parent id pointing nowhere.

## 2. Architecture Impact

Inside the CashFlow bounded context. `Category` gains a parent reference and the derived tree properties; persistence
reads the parent in a second pass; the flag and active readers use the effective values; the three totals services
group by top-level category; the categories API exposes the tree. No new project, endpoint or dependency.

```mermaid
graph TD
    S1["Stage 1: Category, CashFlowTypeInfoResolver, CashFlowDataConverter, ReferenceResolutionContext, flag and active readers"] --> S2["Stage 2: ExpenseService month totals, CategorySummaryService, HistoricAverageService"]
    S2 --> S3["Stage 3: category DTOs, CategoryService, CategoriesController, CategoriesPage edit save, contract"]
```

Stages run in order 1 → 2 → 3. After stage 1 a sub-level can exist only by editing the data file (tests seed it);
stage 2 makes the totals right for it; stage 3 lets the API create and move sub-levels.

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Parent in the domain | `Category.Parent` (`Category?`, private setter). `Category.Create(name, isInvestment = false, isTithe = false, isActive = true, Category? parent = null)` | A stored `ParentId` resolved through the repository | Effective flags, path and loop checks walk references without a repository, like `Expense.Category` |
| Derived tree properties | Getter-only on `Category`: `TopLevel` (walks to the root), `IsEffectivelyActive` (itself and every ancestor active), `Path` (names from the top level joined by `" › "`), `Depth` (0 for top level), `IsSelfOrDescendantOf(Category)` (used by the loop check and the pot withdrawal rule). The resolver drops setterless properties, so none is written | Stored fields | Derive, don't store; nothing to migrate or keep in step |
| Flags on a sub-level | `IsInvestment` and `IsTithe` keep their names and become the effective values: a top-level category returns its stored value, a sub-level returns `TopLevel`'s. Their setters store a value only for a top-level category, so `Create` and `Update` ignore the flags passed for a sub-level. Every existing reader (tithe total, Resultado, historic averages, pot withdrawal, Pots account category, `CategoryDTO`) then reads the effective flag with no change. A sub-level is written to the file with its inherited values | `EffectiveIsInvestment`/`EffectiveIsTithe` beside stored own flags | One flag pair per category, so no reader can pick the wrong one. PRD decision 2: flags sent for a sub-level are ignored |
| Moving | One private `SetParent` does the loop check (the parent is the category itself or one of its descendants → "A category can't be moved under itself or one of its sub-categories."). `Create` with a parent and the load (`AttachStoredParent`) run only that check. `MoveTo(Category? parent)`, used for API moves, adds the flag rule: a move that would change `IsInvestment` or `IsTithe` → "Moving Offer out of Dizimo would change whether its expenses count as tithe. Change the category on those expenses instead." (names the category, the tree and the flag; "as investment" for Investment). A sub-level of an unflagged tree moved to the top level keeps both flags off | Checks in `CategoryService` | Spec decision 1; the rules need only references, so the domain owns them. The load skips the flag rule because a stored sub-level of Dizimo is read as top-level first |
| Name rule | `Create` and `Update` refuse a name containing `›` → "A category name can't contain ›." (`ArgumentException`) | Escape the separator | The path must split back unambiguously |
| Sibling-unique names | `CategoryService` calls the existing `EnsureNameIsUnique` on the categories with the same `Parent` (case-insensitive, excluding the category's own id) on create, update and move. The helper gains an optional suffix for the parent: top level "A category named \"Clothes\" already exists." (today's), sub-level "A category named \"Clothes\" already exists under Gleison." | A new sibling helper | Only the service sees every category, as today (`Category.cs:32`); one uniqueness helper |
| Persistence write | `CashFlowTypeInfoResolver.ReferenceProperties` maps `(Category, Parent)` to `ParentId`, not required; `PropertiesOmittedWhenNull` gains it, so a top-level category is written without the key | A custom category converter | Same pattern as `PotTransaction.Income` and `InvestmentAccount.SavingsAccount`; version stays 5 |
| Persistence read | Categories keep being read with the unresolved options, where the resolver skips `ParentId` on read. `CashFlowDataConverter.Read` then reads each category element's `ParentId` and queues it in `ReferenceResolutionContext.PendingCategoryParents`; `ApplyPendingCategoryParents()` runs once every category is in the lookup and calls `AttachStoredParent(parent)` for each (loop check only, see Moving) | Read categories with resolved options | The parent can come later in the list; mirrors `PendingDestinations` (`AccountJsonConverter.cs:174`, `ReferenceResolutionContext.cs:22`) |
| Load failures | An unknown parent → `JsonException` "Category '<name>' (<id>) has parent '<parentId>', which is not in the Categories collection."; a loop → `JsonException` naming the category and the domain message. Flags on a stored sub-level are not checked on load | Skip bad parents | PRD: the file fails to load and names the category |
| Active and Pots readers | `CashFlowReferenceResolver.ResolveActiveCategory` and `AccountAdminService` (`:450`) use `IsEffectivelyActive` (today's messages); `PotWithdrawal.EnsureUsableCategory` also refuses a category that `IsSelfOrDescendantOf` a Pots account's category (spec decision 3). Flag readers need no change (see Flags on a sub-level) | Leave readers on own `Active` | PRD: new entries need an effectively active category. `Expense.IsInvestment` reads `Category.IsInvestment`, so it is effective too |
| Totals by top-level category (stage 2) | `ExpenseService.GetCategoryTotalsByMonth` groups by `e.Category.TopLevel.Name`; `CategorySummaryService` iterates top-level categories only and groups by `e.Category.TopLevel.Id`, and Resultado takes the top-level Investment row; `HistoricAverageService` groups by `e.Category.TopLevel.Id` and fills and orders by top-level categories only. No DTO changes | A rolled-up total per node now | Decision 3; F05 and F06 replace the month and annual grouping, the historic averages keep it |
| Category order in the repository | Unchanged (insertion order). The annual and historic services keep iterating that order for the top level | Sort the repository | Decision 1: only the category list is in tree order before F06 |
| Tree order | A private static `OrderAsTree` in `CategoryService` returns parents before their children, siblings at every level sorted by `Name` with `StringComparer.CurrentCultureIgnoreCase`; `GetCategories` uses it | Ordinal | Portuguese names with accents sort as a reader expects; the web renders the list as it comes |
| Category contract | `CategoryDTO` gains `ParentId` (`Guid?`), `Path`, `Depth`, `IsEffectivelyActive`, `HasSubcategories`; `IsInvestment` and `IsTithe` return the effective flags; `Active` stays the own value. `CategoryCreateDTO` and `CategoryUpdateDTO` gain an optional `ParentId` (`Guid?`, not `required`): null means top level | A separate move endpoint | One request per save, as today; F02's dialog uses the same update |
| Parent validation | `CategoryService` resolves `ParentId` before saving; an unknown id is an `ArgumentException` "The parent category was not found." (400, not 404: it is a body field). Then the sibling-name check at the destination, then `MoveTo` inside `ApplyAndSaveAsync` | Let the domain throw for everything | The service owns lookups and uniqueness; the domain owns loops and flags |
| Delete with sub-categories | `CategoryService.DeleteCategoryAsync` refuses a category that has sub-categories, at any level, with `EntityInUseException` "Delete or move the sub-categories of Gleison first." (409), before today's in-use check | Leave delete to F03 | Deleting a parent would leave its children pointing to a missing parent, and the next load would fail (user decision 2026-12-19). F03 keeps this for top-level categories and replaces it for sub-levels with the move to the parent |
| Edit save before F02 | `CategoriesPage` passes `editingCategory.parentId` in the update request; create sends `parentId: null` (the generated request type requires the key) | Server keeps the parent when it's missing | Spec decision 2; null and missing mean the same on the wire |
| No-comments policy | No comments in new or changed code; the `CategoriesController` XML docs that feed OpenAPI are updated, not added to | | CLAUDE.md |

## 4. Component Overview

### Stage 1: Domain and storage (PR 1)

| File | New/Modified | Purpose |
|---|---|---|
| `Financial.CashFlow.Domain/Entities/Category.cs` | Modified | `Parent`, optional `parent` on `Create`, `MoveTo`, `AttachStoredParent`, effective `IsInvestment`/`IsTithe`, `›` rule, `TopLevel`, `IsEffectivelyActive`, `Path`, `Depth`, `IsSelfOrDescendantOf` |
| `Financial.CashFlow.Infrastructure/Persistence/CashFlowTypeInfoResolver.cs` | Modified | `ParentId` wire name, not required, omitted when null, skipped on the unresolved read |
| `Financial.CashFlow.Infrastructure/Persistence/ReferenceResolutionContext.cs` | Modified | `PendingCategoryParents`, `ApplyPendingCategoryParents` with the load errors |
| `Financial.CashFlow.Infrastructure/Persistence/CashFlowDataConverter.cs` | Modified | Queue each category's `ParentId`, apply after the category lookup is filled |
| `Financial.CashFlow.Domain/Rules/PotWithdrawal.cs` | Modified | `EnsureUsableCategory` refuses a category below a Pots account's category |
| `Financial.CashFlow.Application/Services/AccountAdminService.cs` | Modified | Pots account category must be effectively active |
| `Financial.CashFlow.Application/Validation/CashFlowReferenceResolver.cs` | Modified | New entries need an effectively active category |

Tests: `CategoryTests`, `CashFlowDataConverterTests`, `TitheServiceTests`, `PotWithdrawalTests`,
`AccountAdminServiceTests`, `CashFlowReferenceResolverTests`, and
`Tests/Financial.Api.Tests/Acceptance/CategoryTreeAcceptanceTests.cs` (criteria -09, -10, -11 through the host, on a
data file seeding sub-levels). 7 code files.

### Stage 2: Totals by top-level category (PR 2)

| File | New/Modified | Purpose |
|---|---|---|
| `Financial.CashFlow.Application/Services/ExpenseService.cs` | Modified | Month category totals group by top-level name |
| `Financial.CashFlow.Application/Services/CategorySummaryService.cs` | Modified | Annual rows for top-level categories only, expenses grouped by top level, Resultado from the top-level Investment row |
| `Financial.CashFlow.Application/Services/HistoricAverageService.cs` | Modified | Historic averages grouped, filled and ordered by top-level categories |

Tests: `ExpenseServiceTests`, `CategorySummaryServiceTests`, `HistoricAverageServiceTests`, and the totals criteria in
`CategoryTreeAcceptanceTests` (created in stage 1). 3 code files.

### Stage 3: API (PR 3)

| File | New/Modified | Purpose |
|---|---|---|
| `Financial.CashFlow.Application/DTOs/CategoryDTO.cs` | Modified | `ParentId`, `Path`, `Depth`, `IsEffectivelyActive`, `HasSubcategories`; effective flags |
| `Financial.CashFlow.Application/DTOs/CategoryCreateDTO.cs` | Modified | Optional `ParentId` |
| `Financial.CashFlow.Application/DTOs/CategoryUpdateDTO.cs` | Modified | Optional `ParentId` |
| `Financial.CashFlow.Application/Services/CategoryService.cs` | Modified | Parent resolution, sibling-unique names, `MoveTo` on update, delete refused with sub-categories, tree order, `ToDto` |
| `Financial.CashFlow.Application/Validation/EntityLookupExtensions.cs` | Modified | Optional parent suffix on `EnsureNameIsUnique` |
| `Financial.Api/Controllers/CategoriesController.cs` | Modified | XML docs for the parent and the new errors |
| `Financial.Web/src/pages/CategoriesPage.tsx` | Modified | Update sends the current `parentId` |
| `Tests/Financial.Api.Tests/Contract/openapi-v1.snapshot.json`, `Financial.Web/src/api/generated/openapi.ts` | Regenerated | Contract |

Tests: `CategoryServiceTests`, `EntityLookupExtensionsTests`, `CategoryTreeAcceptanceTests` (API criteria),
`OpenApiContractTests` (snapshot), the `CategoriesPage` test. 7 code files.

## 5. API Contracts

**`GET /api/v1/financial/categories`** — unchanged route; every category in tree order.

```json
[
  { "id": "…0007", "name": "Gleison", "parentId": null, "path": "Gleison", "depth": 0, "active": true,
    "isEffectivelyActive": true, "isInvestment": false, "isTithe": false, "hasSubcategories": true, "hasReferences": true },
  { "id": "…0101", "name": "Clothes", "parentId": "…0007", "path": "Gleison › Clothes", "depth": 1, "active": true,
    "isEffectivelyActive": true, "isInvestment": false, "isTithe": false, "hasSubcategories": false, "hasReferences": false }
]
```

**`POST /api/v1/financial/categories`** and **`PUT /api/v1/financial/categories/{id}`** — body gains `parentId`.

| Field | Type | Required | Rule |
|---|---|---|---|
| `name` | string | yes | Not blank, no `›`, unique among the destination's children |
| `active` | bool | yes | Own value |
| `isInvestment`, `isTithe` | bool | yes | Ignored when `parentId` is set |
| `parentId` | uuid or null | no | Null or missing: top level. Must exist, not be the category or one of its descendants, and not change the effective flags (update) |

```json
{ "name": "Clothes", "active": true, "isInvestment": false, "isTithe": false, "parentId": "…0007" }
```

| Case | Status | Message |
|---|---|---|
| Unknown parent | 400 | The parent category was not found. |
| Parent is itself or a descendant | 400 | A category can't be moved under itself or one of its sub-categories. |
| Move changes the effective flags | 400 | Moving Offer out of Dizimo would change whether its expenses count as tithe. Change the category on those expenses instead. |
| Name with `›` | 400 | A category name can't contain ›. |
| Duplicate sibling name | 409 | A category named "Clothes" already exists under Gleison. |
| Duplicate top-level name | 409 | A category named "Clothes" already exists. |
| Unknown category id (PUT) | 404 | Unchanged |

**`DELETE /api/v1/financial/categories/{id}`** — a category with sub-categories is refused with 409 "Delete or move the
sub-categories of Gleison first.", checked before today's in-use rule. `HasReferences` still counts only expenses and
accounts, as today; F03 adds the delete-with-move for sub-levels.

## 6. Data Model

`Categories[]` entries gain an optional `ParentId` (uuid), written only for a sub-level:

```json
{ "Id": "…0101", "Name": "Clothes", "Active": true, "IsInvestment": false, "IsTithe": false, "ParentId": "…0007" }
```

A sub-level's `IsInvestment` and `IsTithe` are written with its inherited values and ignored on read.

No data version change (stays 5) and no migration step: older files have no `ParentId` and load as all top-level.
Writing keeps the repository's insertion order. Expenses keep their `CategoryId`.

## 7. Testing Strategy

Unit tests follow the `testing-guide-Financial` skill; acceptance tests carry `[Trait("AC", "P75-F01-category-tree-NN")]`.

| AC | Test | Stage |
|---|---|---|
| -01 file without parents loads unchanged | `CashFlowDataConverterTests.Read_CategoriesWithoutParentId_AreAllTopLevel` | 1 |
| -02 parent written, top level without key, version 5 | `CashFlowDataConverterTests.Write_SubLevel_WritesParentId_TopLevelOmitsIt` | 1 |
| -03 any depth | `CategoryTests.Create_UnderFourLevels_IsAccepted`; acceptance `CreateCategory_FifthLevel_IsAccepted` | 1, 3 |
| -04 sibling-unique names | `CategoryServiceTests.Create_SameNameUnderDifferentParents_Succeeds` / `_SameNameUnderSameParent_Throws`; acceptance | 3 |
| -05 self or descendant refused | `CategoryTests.MoveTo_Descendant_Throws`, `MoveTo_Self_Throws`; acceptance | 1, 3 |
| -06 `›` refused | `CategoryTests.Create_NameWithSeparator_Throws`, `Update_NameWithSeparator_Throws` | 1 |
| -07 list fields | acceptance `GetCategories_ReturnsPathDepthEffectiveFlagsAndActive` | 3 |
| -08 inherited flags, no own flag | `CategoryTests.Create_UnderTitheCategory_IsTithe_IgnoresFlagsPassed` | 1 |
| -09 expense on parent and on sub-level | `CategoryTreeAcceptanceTests.PostExpense_OnAParentWithSubLevelsAndOnASubLevel_AreBothSaved` | 1 |
| -10 inactive parent refuses new entries | `CashFlowReferenceResolverTests.ResolveActiveCategory_SubLevelOfAnInactiveCategory_Throws`; acceptance `PostExpense_OnASubLevelOfAnInactiveCategory_Returns400WithTheInactiveMessage` | 1 |
| -11 tithe includes sub-level of Dizimo | `TitheServiceTests.GetTitheSummaryAsync_ExpenseOnASubLevelOfDizimo_CountsAsTithe`; acceptance `TitheMonth_ExpenseOnASubLevelOfDizimo_CountsAsTithePaid` | 1 |
| -12 missing parent fails load | `CashFlowDataConverterTests.Read_UnknownParentId_ThrowsNamingCategory` | 1 |
| -13 loop fails load | `CashFlowDataConverterTests.Read_ParentLoop_Throws` | 1 |
| -14 totals under top level (190.00) | `ExpenseServiceTests.CategoryTotalsByMonth_SubLevel_GroupsUnderTopLevel`, `CategorySummaryServiceTests`, `HistoricAverageServiceTests`; acceptance `Totals_SubLevelExpense_ShowUnderTopLevel` | 2 |
| -15 Investimento sub-level in Resultado | `CategorySummaryServiceTests.Resultado_IncludesInvestmentSubLevel` | 2 |
| -16 flags sent for a sub-level ignored | `CategoryTests.Update_SubLevelWithFlags_ReportsTopLevelFlags`; acceptance | 1, 3 |
| -17 tree order, top level included | `CategoryServiceTests.GetCategories_ReturnsTreeOrder` | 3 |
| -18 inactive parent: own Active, not effective | acceptance `GetCategories_SubLevelOfInactive_IsNotEffectivelyActive` | 3 |

Also: `CategoryTests.MoveTo_ChangesEffectiveTithe_Throws` and `MoveTo_SubLevelOfUnflaggedTree_ToTopLevel_Succeeds`
(spec decision 1); `CategoryServiceTests.Delete_WithSubcategories_Throws` and an acceptance test that the delete returns 409
and the file still loads; `PotWithdrawalTests.EnsureUsableCategory_BelowPotsCategory_Throws` (spec decision 3);
`AccountAdminServiceTests` for an inactive-parent Pots category; a `CategoriesPage` test that an edit save sends the
category's `parentId`; `OpenApiContractTests` with the regenerated snapshot.
