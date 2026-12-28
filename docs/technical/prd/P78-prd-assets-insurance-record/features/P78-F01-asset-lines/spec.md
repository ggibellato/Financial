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
| Order | The stored list's order. `AssetLineOrder`, a Domain rule, returns the reordered list; the repository replaces its list with it | A position number per line | Nothing to renumber or keep consistent; a move rewrites the list, about 25 items |
| Reorder API | `POST asset-lines/{id}/move` with a direction | Send the whole ordered list of ids | One small request per click; no stale list can overwrite a newer one |
| Move past the edge | Nothing changes, nothing is saved, 200 OK | 400 | A double click at the top isn't an error; the page disables the button there anyway |
| Section and currency | The section owns its currency: BRL for Brazil, GBP for United Kingdom, BRL or GBP for Life insurance. The entity refuses any other pair | Ignore the sent currency in a fixed section | A wrong pair is reported, not silently corrected |
| Changing section | Allowed; the line goes last in its new section | Refuse it | F02 restricts it once values exist |
| Storage | `AssetLines` is written only when there is at least one line, as `ExternalPayments` is | Always write it | Existing files stay byte for byte the same until the first line is added |
| Page layout | One heading and one table per section; a section with no line shows "No lines in this section." | One table with group rows | Each table has its own name for screen readers and the shared focus recovery already handles several tables |
| After a move | The list refreshes silently, focus stays on the line's button, and a status message says the new place | Reload with the loading state | The table never disappears, so several moves in a row work from the keyboard |

## 4. Component Overview

**Domain** (`src/Financial.CashFlow.Domain/`)

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `Enums/AssetSection.cs` | New | `Brazil`, `UnitedKingdom`, `LifeInsurance`, in display order |
| `Enums/MoveDirection.cs` | New | `Up`, `Down` |
| `Rules/AssetSections.cs` | New | Per section: display name and allowed currencies. One place, used by the entity, the service's duplicate message and later the totals (F02) |
| `Rules/AssetLineOrder.cs` | New | Move a line up or down past its nearest neighbour of the same section, or to the end; reports when nothing changes |
| `Entities/AssetLine.cs` | New | `Create` and `Update`: name required, at most 100 characters; note optional, at most 500, blank stored as none; currency allowed in the section. Limits are public constants |
| `Entities/Collections/ItemCollection.cs` | Modified | Replace all items |
| `Entities/CashFlowData.cs` | Modified | The `AssetLines` collection: add, remove, replace the order |

**Application** (`src/Financial.CashFlow.Application/`)

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `DTOs/AssetLineDTO.cs`, `AssetLineCreateDTO.cs`, `AssetLineUpdateDTO.cs`, `AssetLineMoveDTO.cs` | New | Wire shapes in section 5 |
| `Interfaces/IAssetLineService.cs` | New | List, create, update, move, delete |
| `Services/AssetLineService.cs` | New | Trims the name, checks it is unique in the section (`EnsureNameIsUnique` with the section's display name as the parent), parses section, currency and direction with the shared `EnumParser`, saves through `ApplyAndSaveAsync`, with the standard span and log shape |
| `Interfaces/ICashFlowRepository.cs` | Modified | Get, add, delete, set order |
| `DependencyInjection/CashFlowApplicationServiceCollectionExtensions.cs` | Modified | Registration |

**Infrastructure** (`src/Financial.CashFlow.Infrastructure/`)

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `Persistence/CashFlowTypeInfoResolver.cs` | Modified | `AssetLine` as a managed type; note left out when there is none |
| `Persistence/CashFlowDataConverter.cs` | Modified | Read `AssetLines` (missing means empty); write it only when not empty |
| `Repositories/CashFlowJsonRepository.cs` | Modified | The four repository members |

**API** (`src/Financial.Api/`): `Controllers/AssetLinesController.cs`, new, with the XML comments the OpenAPI document needs.

**Web** (`src/Financial.Web/src/`)

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `api/financialApiClient.ts`, `api/types.ts` | Modified | Five calls and the types |
| `utils/assetSections.ts` | New | Section labels, order and allowed currencies for the page and dialog |
| `hooks/useAssetLines.ts` | New | `useCrudResource` with silent refresh; create, update, delete, and move with its own pending line and error message |
| `components/AssetLineFormDialog.tsx` | New | Name, Section, Currency, Note, Active |
| `pages/AssetLinesPage.tsx` | New | Section tables, row actions, delete confirmation, status message |
| `navigation/lazyPages.tsx`, `routes.tsx`, `navTree.ts` | Modified | `/admin/cashflow/asset-lines`, "Asset lines", between Accounts and Categories |

About 28 non-test code files, generated files not counted.

**Other files:** `src/Financial.Web/stryker.components.config.json` (page and dialog), `StubCashFlowRepository`, the OpenAPI snapshot and `openapi.ts` (generated), `docs/baseline/05-web-frontend.md`, `06-api.md` and `10-domain-cashflow.md`.

### Page behaviour

- **Columns:** Name, Currency, Note, Active (Yes or No), actions. No note shows the shared `MissingValue`. Long names and notes use `TruncatedText`.
- **Row actions:** Move up, Move down, Edit, Delete, each named with the line, for example "Move Chip up". Move up on the first line of a section and Move down on the last stay focusable but disabled, with a reason in the tooltip. While a move runs, the other move buttons are disabled the same way.
- **After a move:** the status message is, for example, "Chip moved up. Now 2 of 12 in United Kingdom."
- **Dialog:** Section is a select and starts at Brazil. In Brazil and United Kingdom, Currency is shown read-only. In Life insurance it is a select of BRL and GBP, starting at GBP. Active starts on.
- **Changing section to a fixed one** sets its currency.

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
| `POST asset-lines/{id}/move` | move | 200, all lines in the new order | 400, 404 |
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
- The list order is the display order within each section. Lines of different sections may be mixed in the list.
- A file without `AssetLines` loads as an empty list. No data-file version change.
- **Going back to an older version:** the older app ignores `AssetLines` when it loads and drops it on its next save.

## 7. Testing Strategy

Each test class follows `docs/rules/implementation.md` §Tests and the testing guide. Criteria are the PRD's `P78-F01-asset-lines-NN`.

| Test file | Level | Tests | Criteria |
|---|---|---|---|
| `Financial.CashFlow.Domain.Tests/Entities/AssetLineTests.cs` | Unit | Create and update keep the fields; blank name, name of 101 and note of 501 refused, 100 and 500 accepted; blank note becomes none; Brazil only BRL, United Kingdom only GBP, Life insurance BRL and GBP but not USD; deactivate and reactivate | 01, 02, 03, 06 |
| `Financial.CashFlow.Domain.Tests/Rules/AssetLineOrderTests.cs` | Unit | Up and down swap with the nearest line of the same section when other sections lie between; first up and last down change nothing; other sections keep their order; move to the end | 01, 04 |
| `Financial.CashFlow.Domain.Tests/Entities/CashFlowDataTests.cs` | Unit | Add, remove and replace the order of lines | 01, 05 |
| `Financial.CashFlow.Application.Tests/Services/AssetLineServiceTests.cs` | Unit | List by section in order; a new line is last; name trimmed; duplicate refused whatever the case, allowed in another section, own name allowed on update; changing section puts the line last; move saves, a move past the edge doesn't; unknown id, section, currency and direction; delete; failed span on error | 01 to 06 |
| `Financial.CashFlow.Infrastructure.Tests/Persistence/CashFlowSerializerAdapterTests.cs` | Unit | Lines round-trip in order, with and without a note; a file without the list loads empty; no list written when there is no line | 07 |
| `Financial.CashFlow.Infrastructure.Tests/Persistence/CashFlowTypeInfoResolverTests.cs` | Unit | `AssetLine` is managed | 07 |
| `Financial.CashFlow.Infrastructure.Tests/Repositories/CashFlowJsonRepositoryTests.cs` | Integration | Add, reorder and delete survive a reload from the same file | 01, 04, 05 |
| `Financial.Api.Tests/AssetLinesEndpointsTests.cs` | Integration | Each endpoint's success and error statuses, the duplicate-name code, and the messages of section 5 | 01 to 07 |
| `Financial.Api.Tests` contract test | Integration | The regenerated OpenAPI snapshot | |
| `src/api/__tests__/financialApiClient.test.ts` | Web | The five calls: path, method, body | |
| `src/hooks/__tests__/useAssetLines.test.ts` | Web | Load, create, update, delete, move; a failed move keeps the list and gives its message; silent refresh | 04, 08 |
| `src/components/__tests__/AssetLineFormDialog.test.tsx` | Web | Read-only currency in the fixed sections, a select in Life insurance, currency follows a section change; "Name is required."; duplicate on the Name field; typed values kept after an error; unsaved changes ask first | 01, 02, 03, 08 |
| `src/components/__tests__/formDialogContract.test.tsx` | Web | The new dialog joins the shared contract | 08 |
| `src/pages/__tests__/AssetLinesPage.test.tsx` | Web | Sections, order and columns; Active Yes and No; create, edit, delete with confirmation; move by keyboard keeps focus and announces the place; edge buttons disabled with a reason; loading, load error, empty, empty section, move and delete errors | 01, 04, 05, 06, 07, 08 |
| `src/navigation/__tests__/routes.test.tsx` | Web | The route and its menu entry | |

**Not a named test:** the UI review checklist (`docs/ui/review-checklist.md`) on the page and dialog, desktop and mobile widths, and one run of the local app on a copy of the data.

**Cross-feature criteria** that name F01 (CF-01 and CF-06) are proved by F02 and F06.

## Assumptions to check

The PRD doesn't say these; they were chosen here:

1. The dialog has an Active switch. It is how a line is deactivated and reactivated, as on Investment accounts.
2. Life insurance starts at GBP in the dialog.
3. A line can change section, and then goes last in it.
4. A section with no line still shows its heading, with "No lines in this section."
5. The menu entry is between Accounts and Categories, in alphabetical order.
