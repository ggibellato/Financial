# Technical Spec: P78-F01 Asset Lines

Complexity: simple (one new entity, five endpoints, one page), over all layers.

## 1. Technical Overview

**What:** A new CashFlow entity, the asset line (name, section, currency, note, active), stored in the CashFlow data file, managed through `asset-lines` endpoints and an "Asset lines" page under Admin → CashFlow.

**Why:** Every later P78 feature needs the lines: records (F02), the Annual summary tab (F03), suggestions (F04, F05) and the import (F06).

**Included:** create, edit, activate and deactivate, reorder within a section, delete; storage; API; page; tests; docs.

**Excluded, with the feature that takes it:**
- Refusing delete and section or currency changes on a line with values, and Deactivate in place of Delete: F02.
- What an inactive line means for records: F02.
- Links to accounts and brokers: F04, F05.
- Loading the spreadsheet's lines: F06.

**Provides:** the lines in their order, with name, section, currency, note and active flag (used by F02, F03, F04, F06). **Consumes:** nothing.

**Decisions taken with the user (2026-12-28):** one PR for the whole feature, over the 8 code file limit; order is the stored list's order, with no position; rules about values in records belong to F02; separate messages for an empty and a duplicate name; an "Active" Yes or No column instead of a badge.

## 2. Architecture Impact

CashFlow only. No Investment change, no new package, no configuration, no data migration.

```mermaid
graph TD
    A["AssetLinesPage.tsx"] --> B["useAssetLines.ts"]
    B --> C["financialApiClient.ts"]
    C --> D["AssetLinesController"]
    D --> E["AssetLineService"]
    E --> F["AssetLine, AssetLineOrder (Domain)"]
    E --> G["ICashFlowRepository"]
    G --> H["CashFlowJsonRepository, CashFlowDataConverter"]
```

## 3. Technical Decisions

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|----------|----------------|----------------------|-----------|
| Order | The stored list's order. `CashFlowData` moves a line by swapping it with the neighbour that `AssetLineOrder` finds | A position number per line; a repository "set order" that takes any list | Nothing to renumber, and no operation that could drop or repeat a line |
| Reorder API | `POST asset-lines/{id}/move` with a direction | Send the whole ordered list of ids | One small request and one save per click; no stale list can overwrite a newer one. Taking a line many places takes many clicks |
| Move past the edge | Nothing changes, nothing is saved, 200 OK | 400 | A double click at the top isn't an error; the page disables the button there anyway |
| Section and currency | The section owns its currency: BRL for Brazil, GBP for United Kingdom, BRL or GBP for Life insurance. The entity refuses any other pair. The web keeps its own copy of the pairs for the dialog | Ignore the sent currency in a fixed section; an endpoint for the pairs | A wrong pair is reported, not silently corrected; three fixed sections don't justify an endpoint |
| Changing section | Allowed; `CashFlowData` updates the line and re-adds it last in the same operation | Refuse it | F02 restricts it once values exist |
| Storage | `AssetLines` is written only when there is at least one line, as `ExternalPayments` is | Always write it | Existing files stay byte for byte the same until the first line is added |
| Page layout | One heading and one table per section; a section with no line shows "No lines in this section." | One table with group rows | Each table has its own name for screen readers and the shared focus recovery already handles several tables |
| After a move | The list refreshes silently, focus stays on the line's button, and a status message says the new place | Reload with the loading state | The table never disappears, so several moves in a row work from the keyboard |

## 4. Component Overview

**Domain** (`src/Financial.CashFlow.Domain/`)

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `Enums/AssetSection.cs` | New | `Brazil`, `UnitedKingdom`, `LifeInsurance`, in display order |
| `Enums/MoveDirection.cs` | New | `Up`, `Down` |
| `Rules/AssetSections.cs` | New | Per section: display name and allowed currencies, in the shape of `AccountTemplates`. Used by the entity, the service's duplicate message and later the totals (F02) |
| `Rules/AssetLineOrder.cs` | New | `Of`: the lines by section in display order, each section in its stored order, as `CategoryTreeOrder.Of` does for categories (used here, and by F02 and F03). The nearest line of the same section above or below a line, or none at the edge |
| `Entities/AssetLine.cs` | New | `Create` and `Update` trim the name and note, store a blank note as none, and enforce the limits and pairs of section 5. Limits are public constants |
| `Entities/Collections/ItemCollection.cs` | Modified | Swap two items |
| `Entities/CashFlowData.cs` | Modified | The `AssetLines` collection: add, remove, update (last when the section changed), and move, which says whether anything changed |

**Application** (`src/Financial.CashFlow.Application/`)

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `DTOs/AssetLineDTO.cs`, `AssetLineCreateDTO.cs`, `AssetLineUpdateDTO.cs`, `AssetLineMoveDTO.cs` | New | Wire shapes in section 5 |
| `Interfaces/IAssetLineService.cs` | New | List, create, update, move, delete |
| `Services/AssetLineService.cs` | New | Checks the trimmed name is unique in the section (`EnsureNameIsUnique` with the section's display name as the parent), parses section, currency and direction with `EnumParser.TryParseDefinedName`, which refuses numbers (`TryParseEnum` accepts them), saves through `ApplyAndSaveAsync`, with the standard span and log shape |
| `Interfaces/ICashFlowRepository.cs` | Modified | Get, add, update, delete, move |
| `DependencyInjection/CashFlowApplicationServiceCollectionExtensions.cs` | Modified | Registration |

**Infrastructure** (`src/Financial.CashFlow.Infrastructure/`)

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `Persistence/CashFlowTypeInfoResolver.cs` | Modified | `AssetLine` as a managed type; note left out when there is none |
| `Persistence/CashFlowDataConverter.cs` | Modified | Read `AssetLines` (missing means empty); write it only when not empty |
| `Repositories/CashFlowJsonRepository.cs` | Modified | The five repository members |

**API** (`src/Financial.Api/`): `Controllers/AssetLinesController.cs`, new, with the XML comments the OpenAPI document needs.

**Web** (`src/Financial.Web/src/`)

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `api/financialApiClient.ts`, `api/types.ts` | Modified | Five calls and the types |
| `utils/assetSections.ts` | New | Section labels, order and allowed currencies for the page and dialog |
| `hooks/useAssetLines.ts` | New | `useCrudResource` with silent refresh; create, update and delete; move keeps its own running state and error, worded with `getSaveErrorMessage`, because the resource's own pending mutation words its errors as deletes |
| `components/AssetLineFormDialog.tsx` | New | Name, Section, Currency, Note, Active |
| `pages/AssetLinesPage.tsx`, `AssetLinesPage.css` | New | Section tables, row actions, delete confirmation, status message; the space above a section heading |
| `navigation/lazyPages.tsx`, `routes.tsx`, `navTree.ts` | Modified | `/admin/cashflow/asset-lines`, "Asset lines", between Accounts and Categories |

About 28 non-test code files, generated files not counted.

**Other files:** `src/Financial.Web/stryker.components.config.json` (page and dialog), `StubCashFlowRepository` (its lines are held by a `CashFlowData`, so the order rules aren't copied), the OpenAPI snapshot and `openapi.ts` (generated), `docs/baseline/05-web-frontend.md`, `06-api.md` and `10-domain-cashflow.md`, and `docs/ui/forms-data-and-visualisations.md` (Asset line joins the admin dialogs, and the page's four row icons are a listed exception).

### Page behaviour

Built like `InvestmentAccountsPage` and `InvestmentAccountFormDialog`, with the same hooks and shared parts. What differs:

- **Columns:** Name, Currency, Note, Active (Yes or No), actions. No note shows the shared `MissingValue`. Long names and notes use `TruncatedText`.
- **Row actions:** Move up, Move down, Edit, Delete, each named with the line, for example "Move Chip up". The move buttons are `IconAction`s passed to `RowActionsCell`. Move up on the first line of a section and Move down on the last stay focusable but disabled, with a reason in the tooltip. While a move runs, all move buttons are disabled the same way and the pressed one shows a spinner.
- **After a move:** a message for screen readers (`StatusAnnouncement`; the new place is visible in the table), for example, "Chip moved up. Now 2 of 12 in United Kingdom."
- **Dialog:** Section is a select and starts at Brazil. In Brazil and United Kingdom, Currency is shown read-only. In Life insurance it is a select of BRL and GBP, starting at GBP. Active starts on.
- **Changing section to a fixed one** sets its currency.
- **Delete confirmation** names the section, because the same name can be in two of them: "“Chip” in United Kingdom will be permanently removed."

| State | Behaviour |
|-------|-----------|
| Loading, load error | `AdminEntityPage`: loading, then the error with Try again |
| Empty | "No lines yet. Add the first one." |
| Validation | Next to the field, on Save |
| Saving | Fields disabled and progress on the button (`EntityFormDialog`) |
| Save error | The dialog stays open with what was typed and the server's message; a duplicate name shows on the Name field |
| Saved | The dialog closes and the list refreshes |
| Unsaved changes | Closing the dialog asks first (`DiscardChangesDialog`) |
| Move or delete error | The message above the tables; the list is unchanged |

## 5. API Contracts

Base path `/api/v1/financial`. `section` is `Brazil`, `UnitedKingdom` or `LifeInsurance`; `currency` is `BRL` or `GBP`.

| Method and path | Body | Success | Errors |
|---|---|---|---|
| `GET asset-lines` | none | 200, all lines, sections in display order and lines in their order | none |
| `POST asset-lines` | create | 200, the line | 400, 409 |
| `PUT asset-lines/{id}` | update | 200, the line | 400, 404, 409 |
| `POST asset-lines/{id}/move` | move | 200, no body; the page reads the list again, as after every change | 400, 404 |
| `DELETE asset-lines/{id}` | none | 200 | 404 |

**Create and update request**

| Field | Type | Required | Validation |
|-------|------|----------|------------|
| `name` | string | Yes | Not blank, at most 100 characters after trimming, unique in the section whatever the case |
| `section` | string | Yes | One of the three |
| `currency` | string | Yes | Allowed in the section |
| `note` | string or null | No | At most 500 characters; blank means none |
| `isActive` | boolean | Yes | |

```json
{ "name": "Chip", "section": "UnitedKingdom", "currency": "GBP", "note": "Two ISA accounts", "isActive": true }
```

**Line response**

```json
{ "id": "660e8400-e29b-41d4-a716-446655440001", "name": "Chip", "section": "UnitedKingdom", "currency": "GBP", "note": "Two ISA accounts", "isActive": true }
```

**Move request:** `{ "direction": "Up" }`, `Up` or `Down`.

**Error messages**

| Case | Status | Message |
|------|--------|---------|
| Blank name | 400 | Name is required. |
| Name too long | 400 | Name can have at most 100 characters. |
| Note too long | 400 | Note can have at most 500 characters. |
| Unknown section, currency or direction | 400 | Section 'X' is not recognized. (and the same for the other two) |
| Currency not allowed in the section | 400 | A line in United Kingdom must be in GBP. For Life insurance: A line in Life insurance must be in BRL or GBP. |
| Duplicate name in the section | 409, duplicate-name code | An asset line named "Chip" already exists under United Kingdom. |
| Unknown line | 404 | The shared not-found message |

## 6. Data Model

A new list in the CashFlow data file, written after `ExternalPayments` and only when it has at least one line:

```json
"AssetLines": [
  { "Id": "660e8400-e29b-41d4-a716-446655440001", "Name": "Chip", "Section": "UnitedKingdom", "Currency": "GBP", "Note": "Two ISA accounts", "IsActive": true }
]
```

- `Note` is left out when there is none.
- Lines of different sections may be mixed in the list.
- A file without `AssetLines` loads as an empty list. No data-file version change.
- **Going back to an older version:** the older app ignores `AssetLines` when it loads and drops it on its next save.

## 7. Testing Strategy

Each test class follows `docs/rules/implementation.md` §Tests and the testing guide. Criteria are the PRD's `P78-F01-asset-lines-NN`.

| Test file | Level | Tests | Criteria |
|---|---|---|---|
| `Financial.CashFlow.Domain.Tests/Entities/AssetLineTests.cs` | Unit | Create and update keep the fields; blank name, name and note trimmed; name of 101 and note of 501 refused, 100 and 500 accepted; blank note becomes none; Brazil only BRL, United Kingdom only GBP, Life insurance BRL and GBP but not USD; deactivate and reactivate | 01, 02, 03, 06 |
| `Financial.CashFlow.Domain.Tests/Rules/AssetLineOrderTests.cs` | Unit | The neighbour above and below, also when other sections lie between; none at the edges; `Of` groups by section and keeps the stored order | 01, 04 |
| `Financial.CashFlow.Domain.Tests/Entities/CashFlowDataTests.cs` | Unit | Add and remove; a move swaps two lines, leaves the others in place and changes nothing at the edge; an update that changes section puts the line last, any other update keeps its place | 01, 04, 05 |
| `Financial.CashFlow.Application.Tests/Services/AssetLineServiceTests.cs` | Unit | List by section in order; a new line is last; duplicate refused whatever the case or spaces around it, allowed in another section, own name allowed on update; changing section puts the line last; move saves, a move past the edge doesn't; unknown id, section, currency and direction, a number such as "7" included; delete; failed span on error | 01 to 06 |
| `Financial.CashFlow.Infrastructure.Tests/Persistence/CashFlowDataConverterTests.cs` | Unit | Lines round-trip in order, with and without a note; a file without the list loads empty; no list written when there is no line | 07 |
| `Financial.CashFlow.Infrastructure.Tests/Persistence/CashFlowTypeInfoResolverTests.cs` | Unit | `AssetLine` is managed | 07 |
| `Financial.CashFlow.Infrastructure.Tests/Repositories/CashFlowJsonRepositoryTests.cs` | Integration | Add, reorder and delete survive a reload from the same file | 01, 04, 05 |
| `Financial.Api.Tests/AssetLinesEndpointsTests.cs` | Integration | One case per endpoint and status, the duplicate-name code, and one 400 whose message reaches the body; the exact messages are proved in the unit tests | 01 to 07 |
| `Financial.Api.Tests` contract test | Integration | The regenerated OpenAPI snapshot | |
| `src/api/__tests__/financialApiClient.test.ts` | Web | The five calls: path, method, body | |
| `src/hooks/__tests__/useAssetLines.test.ts` | Web | Load, create, update, delete, move; a failed move keeps the list and gives its message; silent refresh | 04, 08 |
| `src/components/__tests__/AssetLineFormDialog.test.tsx` | Web | Read-only currency in the fixed sections, a select in Life insurance, currency follows a section change; "Name is required."; duplicate on the Name field; typed values kept after an error; unsaved changes ask first | 01, 02, 03, 08 |
| `src/components/__tests__/formDialogContract.test.tsx` | Web | The new dialog joins the shared contract | 08 |
| `src/pages/__tests__/AssetLinesPage.test.tsx` | Web | Sections, order and columns; Active Yes and No; create, edit, delete with confirmation; move by keyboard keeps focus and announces the place; edge buttons disabled with a reason; loading, load error, empty, empty section, move and delete errors | 01, 04, 05, 06, 07, 08 |
| `src/navigation/__tests__/routes.test.tsx` | Web | The route and its menu entry | |

**Not a named test:** the UI review checklist (`docs/ui/review-checklist.md`) on the page and dialog, desktop and mobile widths, and one run of the local app on a copy of the data.

**Cross-feature criteria** that name F01 (CF-01 and CF-06) are proved by F02 and F06.

## Choices confirmed by the user (2026-12-28)

1. The dialog has an Active switch. It is how a line is deactivated and reactivated, as on Investment accounts.
2. Life insurance starts at GBP in the dialog.
3. A line can change section, and then goes last in it.
4. A section with no line still shows its heading, with "No lines in this section."
5. The menu entry is between Accounts and Categories, in alphabetical order.
