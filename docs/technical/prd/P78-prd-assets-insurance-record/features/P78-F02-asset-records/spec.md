# Technical Spec: P78-F02 Asset Records

Complexity: medium (one new entity that points to asset lines, six endpoints, one page with a form, and a router change), over all layers.

## 1. Technical Overview

**What:** A new CashFlow entity, the asset record: a date and one value for each asset line that has one. It is stored in the CashFlow data file, managed through `asset-records` endpoints and an "Assets and insurance" page in the CashFlow section. Asset lines gain the rules for a line that has values.

**Why:** The record replaces the spreadsheet. The Annual summary tab (F03), the suggestions (F04, F05) and the import (F06) all read or write records.

**Included:** create, read, edit, change the date of and delete a record; section totals; the lock on lines with values, in the API and on the Asset lines page; a warning on leaving the page with unsaved values; storage; tests; docs.

**Excluded, with the feature that takes it:**
- The table of all records, and percentages: F03.
- Links to accounts and brokers, and suggested values: F04, F05.
- Loading the spreadsheet: F06.

**Consumes:** F01's asset lines (name, section, currency, note, order, active or not). **Provides:** records (date, value or no value per line, total per totalled section), used by F03, F04, F05 and F06.

**Decisions taken with the user (2026-12-28):** one PR for the whole feature, over the 8 code file limit; a record stores only the lines that have a value and points to them; at least one value per record; an inactive line keeps an existing value, which can be changed or cleared, but gets no new one; Delete on a line with values offers Deactivate, as on the Accounts page; section and currency are then read-only in the line's dialog; notes behind an info button; leaving the page with unsaved values asks first, through React Router's data router.

## 2. Architecture Impact

CashFlow and the web app's start-up file. No Investment change, no new package, no configuration, no data migration.

```mermaid
graph TD
    A["AssetRecordsPage.tsx"] --> B["useAssetRecords.ts"]
    A --> L["useLeaveGuard.ts"]
    B --> C["financialApiClient.ts"]
    C --> D["AssetRecordsController"]
    D --> E["AssetRecordService"]
    E --> F["AssetRecord, AssetValue, AssetRecordLines, AssetSectionTotals (Domain)"]
    E --> G["ICashFlowRepository"]
    H["AssetLineService"] --> G
    G --> I["CashFlowJsonRepository, CashFlowDataConverter"]
```

## 3. Technical Decisions

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|----------|----------------|----------------------|-----------|
| No value | A line that isn't in the record's values has no value | Store an entry with an empty value | Deleting a line that never had a value can't leave a record pointing at nothing |
| Link to the line | `AssetValue` holds the line; the file holds its id, through a reference converter like the investment snapshot's | Copy name, section and currency into the record | A rename shows in old records; the same line never looks like two |
| Values are replaced together | Create and update take the whole list of values | One request per value | One Save, one write; nothing half saved |
| Lines to show | The server returns them, for a saved record and for a new one (`GET asset-records/new`), in one shape: a new record has no id and no date | The page combines asset lines and values itself | The rules for the lines shown and for the totalled sections stay in Domain, and the page has one way to show a record. F04 keeps its own request and matches suggestions to these lines by `assetLineId` |
| One record per date | Checked in the service inside the save lock, as names are | A Domain rule | It needs all records; the service already checks uniqueness this way. A new exception gives 409 |
| Total of a section with no value | None, not zero | Zero | "Nothing recorded" and "worth nothing" stay different, as for a line |
| Lock on a line with values | `AssetLine` refuses a section or currency change when told it has values, as `Account.EnsureSetupCanChange` does; `CashFlowData` tells it | Check in the service only | F06 and any later writer are covered too |
| Leaving the page | `createBrowserRouter` in `main.tsx` and `useBlocker`, plus the browser's own warning on closing or reloading | Warn only when switching record | `useBlocker` works only in a data router. Every page then runs on it, so the whole web suite and the end-to-end tests must pass |
| A page that crashes | "Something went wrong" with a Reload button, as the error element of a route inside `App` that holds every page, so the menu and theme stay; the same element on the root route covers a crash in `App` itself | React Router's default error page | The data router catches render errors, which today leave a blank page; its default page is written for developers |

## 4. Component Overview

**Domain** (`src/Financial.CashFlow.Domain/`)

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `ValueObjects/AssetValue.cs` | New | A line and its amount; refuses more than two decimal places with `MoneyRounding.ToCents`, as `ExternalPayment` does; zero and negative allowed |
| `Entities/AssetRecord.cs` | New | `Create` and `Update` with a date and values: at least one value, one value per line, no new value on an inactive line. Says whether it has a value for a line |
| `Rules/AssetRecordLines.cs` | New | Whether a line has a value in any of a set of records. The lines to show, in `AssetLineOrder.Of`, given all lines and a set of records: active lines, plus lines with a value in any of them. A new record passes none, a saved one itself, F03 all of them |
| `Rules/AssetSectionTotals.cs` | New | Per totalled section: the sum of a record's values, or none when it has no value there |
| `Rules/AssetSections.cs` | Modified | Whether a section is totalled |
| `Entities/AssetLine.cs` | Modified | Refuses a section or currency change when the line has values |
| `Entities/CashFlowData.cs` | Modified | The `AssetRecords` collection: add and remove. Tells a line whether it has values when it is updated |

**Application** (`src/Financial.CashFlow.Application/`)

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `DTOs/AssetRecordSummaryDTO.cs`, `AssetRecordDTO.cs`, `AssetRecordLineDTO.cs`, `AssetSectionTotalDTO.cs`, `AssetRecordSaveDTO.cs`, `AssetRecordValueDTO.cs` | New | Wire shapes in section 5 |
| `DTOs/AssetLineDTO.cs` | Modified | `hasValues` |
| `Exceptions/DuplicateRecordDateException.cs` | New | A record already exists for the date |
| `Interfaces/IAssetRecordService.cs`, `Services/AssetRecordService.cs` | New | List, new, read, create, update, delete, with every check and change inside `ApplyAndSaveAsync` and the standard span and log shape |
| `Validation/CashFlowReferenceResolver.cs` | Modified | An asset line by id, or the 400 for an unknown one, as for other references |
| `Services/AssetLineService.cs` | Modified | Refuses to delete a line with values (`EntityInUseException`); fills `hasValues` |
| `Interfaces/ICashFlowRepository.cs` | Modified | Get, add and delete records |
| `DependencyInjection/CashFlowApplicationServiceCollectionExtensions.cs` | Modified | Registration |

**Infrastructure** (`src/Financial.CashFlow.Infrastructure/`)

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `Persistence/AssetLineReferenceConverter.cs` | New | Line to id and back |
| `Persistence/ReferenceResolutionContext.cs` | Modified | Asset lines by id |
| `Persistence/CashFlowTypeInfoResolver.cs` | Modified | `AssetRecord` and `AssetValue` as managed types; the line written as `AssetLineId` |
| `Persistence/CashFlowDataConverter.cs` | Modified | Read records after lines (missing means empty); write them only when there is one |
| `Repositories/CashFlowJsonRepository.cs` | Modified | The three repository members |

**API** (`src/Financial.Api/`): `Controllers/AssetRecordsController.cs`, new, with the XML comments the OpenAPI document needs; `Middleware/DomainExceptionMappingMiddleware.cs`, modified, 409 for the new exception.

**Web** (`src/Financial.Web/src/`)

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `main.tsx` | Modified | The same routes in a data router, under a route with the error page |
| `components/PageCrash.tsx` | New | "Something went wrong" with Reload, and the menu as another way out when it is there; still usable without the theme |
| `hooks/useLeaveGuard.ts` | New | Wraps `useDiscardPrompt`, so the page has one set of dialog state: adds `useBlocker` for a move to another page and `useBeforeUnload` for the browser's warning |
| `api/financialApiClient.ts`, `api/types.ts` | Modified | Six calls and the types |
| `utils/assetRecordForm.ts` | New | Typed text to values and back, the messages per field, and the sum of a section's typed values, from `parseNumberInput`, `hasAtMostTwoDecimals` and `sumPence` |
| `hooks/useAssetRecords.ts` | New | The open record or new record and the typed values, built on `useAsyncResource`, `useConfirmedDelete` and `useSuccessToast`. Save uses the record that the server returns |
| `components/AssetRecordForm.tsx` | New | Date, sections with their inputs and totals, Save and Cancel |
| `pages/AssetRecordsPage.tsx`, `AssetRecordsPage.css` | New | Picker, New record, Delete record, dialogs and page states |
| `navigation/lazyPages.tsx`, `routes.tsx`, `navTree.ts` | Modified | `/cashflow/assets-and-insurance`, "Assets and insurance", after Investment snapshots |
| `utils/fieldErrors.ts` | Modified | The summary names the field when its message would be repeated in a section |
| `components/Sidebar.tsx` | Modified | The phone menu closes on every link, also when the move is held back |
| `pages/AssetLinesPage.tsx` | Modified | The "Can't delete" dialog that offers Deactivate, on the shared `ConfirmDialog` |
| `components/AssetLineFormDialog.tsx` | Modified | Section and Currency read-only, with the reason, when the line has values |

About 45 non-test code files, generated files not counted.

**Other files:** `stryker.components.config.json` (form and page), `StubCashFlowRepository` (records held by the same `CashFlowData` as the lines), `src/test/assetLine.ts` and a new `assetRecord.ts` builder, the OpenAPI snapshot and `openapi.ts` (generated), `docs/baseline/05-web-frontend.md`, `06-api.md` and `10-domain-cashflow.md`, and `docs/ui/forms-data-and-visualisations.md` (unsaved changes on a page).

### Page behaviour

- **Opening the page** shows the newest record. The picker is a select of dates, newest first. "New record" is a primary button beside it.
- **New record:** date set to today and every active line, with its value in the newest record or empty (`AssetRecordLines.StartingValues`, returned by `GET asset-records/new`). A line under the title names that record. The form's title is "New record" and its confirm button "Add record"; for a saved record, "Record for 1 Jan 2027" and "Save".
- **Form:** Date first, then one group per section with its heading. Each input is a `NumberField` that allows a minus sign, right-aligned and labelled with the line's name and currency, for example "Chip (GBP)". An inactive line is marked "(inactive)". A line with a note has an info button (`InfoLabel`). The inputs use the form grid: 4, 2 or 1 columns.
- **Totals:** Each section in the record's `totals` shows "Total" with the sum of the amounts typed so far. Life insurance isn't there, so it has none.
- **Save on a changed record** opens `UpdateAssetRecordDialog`: "Update 1 Jul 2026", "Add as new record" or Cancel, which has the focus. A new record takes the typed date, or today when the date is unchanged, without the inactive lines. When that date has a record, the button isn't shown and the text says to change the date. An unchanged record and a new one are saved without asking.
- **After Save** the record stays open and a success message appears at the top. A new record is selected in the picker.
- **Cancel** puts back what was saved, or closes a new record and opens the newest one. It asks first when something was typed.
- **Delete record** is apart from Save, only on a saved record, and asks: "The record for 1 Jan 2027 will be permanently removed." Then the newest record opens.
- **Focus:** Keep editing puts it back in the field last used when the menu link is gone. After Delete, or Cancel on a new record, it goes to the picker, or to New record when no record is left.
- **Unsaved changes:** switching record, New record, Cancel and leaving the page all use `DiscardChangesDialog`. Closing or reloading the tab uses the browser's own message. A move held back while a save runs goes on once the save succeeds.

| State | Behaviour |
|-------|-----------|
| Loading, load error | `LoadingState`, then `ErrorState` with Try again, for the list and for a record. New record is disabled until the list is there |
| Empty | "No records yet." with New record |
| No active lines | New record shows "There are no active lines." with a link to Asset lines |
| Validation | Next to each field on Save, with the summary at the top when there are several (`useFieldErrorSummary`). "Enter at least one value." above the inputs, on Save only, so it never takes the focus while an amount is typed again |
| Date already used | Next to Date, checked against the list before sending; the server's message covers a list that is out of date |
| Saving | Fields disabled, progress on the button, no second save |
| Save or delete error | The server's message; every typed value is kept |

### Asset lines page

- Delete on a line with values opens "Can't delete Chip": "Chip in United Kingdom has values in saved records and cannot be deleted. Deactivate it instead.", with Deactivate and Cancel. For an inactive line the last sentence is "It is already inactive.", with Close only. It repeats the Accounts page's pattern, which is written inline there, with "Asset line deactivated" after it.
- In the edit dialog of a line with values, Section and Currency are `ReadOnlyInput`s with the hint "Can't change: this line has values in saved records."

## 5. API Contracts

Base path `/api/v1/financial`.

| Method and path | Body | Success | Errors |
|---|---|---|---|
| `GET asset-records` | none | 200, id and date of every record, newest first | none |
| `GET asset-records/new` | none | 200, a record with no id and no date: the active lines without values, and totals with none | none |
| `GET asset-records/{id}` | none | 200, the record | 404 |
| `POST asset-records` | save | 200, the record | 400, 409 |
| `PUT asset-records/{id}` | save | 200, the record | 400, 404, 409 |
| `DELETE asset-records/{id}` | none | 200 | 404 |

**Save request**

| Field | Type | Required | Validation |
|-------|------|----------|------------|
| `date` | date | Yes | No other record has it; past or future |
| `values` | list | Yes | At least one; each line once |
| `values[].assetLineId` | uuid | Yes | A known line; an inactive one only if the record already has a value for it |
| `values[].value` | number | Yes | At most two decimal places; zero and negative allowed |

```json
{ "date": "2027-01-01", "values": [ { "assetLineId": "660e8400-e29b-41d4-a716-446655440001", "value": 65143.03 } ] }
```

**Record response**

```json
{
  "id": "770e8400-e29b-41d4-a716-446655440001",
  "date": "2027-01-01",
  "lines": [
    { "assetLineId": "660e8400-e29b-41d4-a716-446655440001", "name": "Chip", "section": "UnitedKingdom", "currency": "GBP", "note": "Two ISA accounts", "isActive": true, "value": 65143.03 },
    { "assetLineId": "660e8400-e29b-41d4-a716-446655440002", "name": "Barclays", "section": "UnitedKingdom", "currency": "GBP", "note": null, "isActive": true, "value": null }
  ],
  "totals": [
    { "section": "Brazil", "currency": "BRL", "total": null },
    { "section": "UnitedKingdom", "currency": "GBP", "total": 65143.03 }
  ]
}
```

`GET asset-records/new` returns the same shape with `id` and `date` null. `GET asset-records` returns `[{ "id": "...", "date": "2027-01-01" }]`. `AssetLineDTO` gains `"hasValues": true`.

**Error messages**

| Case | Status | Message |
|------|--------|---------|
| Date already used | 409 | There is already a record for 1 Jan 2027. Open it or choose another date. |
| No value | 400 | Enter at least one value. |
| More than two decimal places | 400 | Enter an amount with at most 2 decimal places. |
| A line twice | 400 | A line can have only one value in a record. |
| Unknown line | 400 | Asset line 'X' is not recognized. |
| New value on an inactive line | 400 | This line is inactive and has no value in this record. |
| Unknown record | 404 | The shared not-found message |
| Delete a line with values | 409 | This line has values in saved records. Deactivate it instead. |
| Section or currency change on a line with values | 400 | The section and currency can't change after a value was saved. |

Dates in server messages are written in the invariant culture, so they don't depend on the machine.

## 6. Data Model

A new list in the CashFlow data file, written after `AssetLines` and only when it has at least one record:

```json
"AssetRecords": [
  { "Id": "770e8400-e29b-41d4-a716-446655440001", "Date": "2027-01-01", "Values": [ { "AssetLineId": "660e8400-e29b-41d4-a716-446655440001", "Value": 65143.03 } ] }
]
```

- A line that isn't in `Values` has no value. Totals are not in the file.
- `AssetLines` is read first, so each id resolves to its line. An id with no line stops the load with the shared message, as for other references.
- A file without `AssetRecords` loads as an empty list. No data-file version change.
- **Going back to an older version:** the F01 version ignores `AssetRecords` when it loads and drops it on its next save.

## 7. Testing Strategy

Each test class follows `docs/rules/implementation.md` §Tests and the testing guide. Criteria are the PRD's `P78-F02-asset-records-NN`.

| Test file | Level | Tests | Criteria |
|---|---|---|---|
| `Financial.CashFlow.Domain.Tests/ValueObjects/AssetValueTests.cs` | Unit | Zero, negative and two decimals accepted; three refused | 03, 04 |
| `Financial.CashFlow.Domain.Tests/Entities/AssetRecordTests.cs` | Unit | Past and future dates; no values and a line twice refused; update replaces date and values; an inactive line: existing value changed and cleared, new value refused; a refused update changes nothing | 01, 03, 06, 07 |
| `Financial.CashFlow.Domain.Tests/Rules/AssetRecordLinesTests.cs` | Unit | New record: active lines in order. Saved record: also its inactive lines with a value, not the other inactive ones | 06 |
| `Financial.CashFlow.Domain.Tests/Rules/AssetSectionTotalsTests.cs` | Unit | Sum with missing values left out, negative included, none with no value, no Life insurance total | 11 |
| `Financial.CashFlow.Domain.Tests/Entities/AssetLineTests.cs`, `CashFlowDataTests.cs` | Unit | Section and currency locked with values, name and note still editable; records added and removed; a line with and without values | 05, 10 |
| `Financial.CashFlow.Application.Tests/Services/AssetRecordServiceTests.cs` | Unit | List newest first; new, read, create, update, delete; date already used, own date allowed on update; unknown line and unknown record; one Domain refusal passed on; reading saves nothing; failed span and what is not logged | 01 to 04, 06 to 08, 11 |
| `Financial.CashFlow.Application.Tests/Services/AssetLineServiceTests.cs` | Unit | Delete refused with values and allowed after the record is gone; `hasValues` | 10 |
| `Financial.CashFlow.Infrastructure.Tests/Persistence/CashFlowDataConverterTests.cs` | Unit | A file with records loads and saves byte for byte the same; none writes no key; an unknown line id stops the load; no total in the file | 03, 11 |
| `Financial.CashFlow.Infrastructure.Tests/Repositories/CashFlowJsonRepositoryTests.cs` | Integration | A record survives a reload with its values | 01 |
| `Financial.Api.Tests/AssetRecordsEndpointsTests.cs` | Integration | One case per endpoint and status; a new line shows in a new record in its section and order; changing an account balance and a line's name leaves the values as they were; data file unchanged by reads | 01 to 08, 10, 11, CF-01 |
| `Financial.Api.Tests` contract test | Integration | The regenerated OpenAPI snapshot | |
| `src/api/__tests__/financialApiClient.test.ts` | Web | The six calls: path, method, body | |
| `src/utils/__tests__/assetRecordForm.test.ts` | Web | Empty against 0, negative, three decimals, not a number, section sum | 03, 04 |
| `src/hooks/__tests__/useLeaveGuard.test.tsx` | Web | In a memory data router: holds back a move to another page only while there are changes, and lets it go on Discard; the tab warning is on only then | 09 |
| `src/components/__tests__/PageCrash.test.tsx` | Web | A page that throws shows the message and Reload, inside the app's frame | |
| `src/hooks/__tests__/useAssetRecords.test.ts` | Web | Load, open, new; a failed save keeps the values; a late answer for another record is ignored | 09 |
| `src/components/__tests__/AssetRecordForm.test.tsx` | Web | Labels, notes, inactive mark, totals only where the record has them, a message shown next to its field | 03, 04, 06, 11 |
| `src/pages/__tests__/AssetRecordsPage.test.tsx` | Web | Every state; create, edit, change date, delete naming the date; asks before switching record and leaving | 01, 02, 07, 09 |
| `src/pages/__tests__/AssetLinesPage.test.tsx`, `src/components/__tests__/AssetLineFormDialog.test.tsx` | Web | Deactivate offered in place of Delete; already inactive; read-only section and currency with the reason | 10 |
| `src/navigation/__tests__/routes.test.tsx`, `src/components/__tests__/Sidebar.test.tsx` | Web | The route and its place in the menu | |

**Not a named test:** the UI review checklist on the page, the form and the changed Asset lines page, at desktop and mobile widths; one run of the local app on a copy of the data, including every menu entry on the new router, the Back button with unsaved values, and a reload with unsaved values.

**Cross-feature criteria** that name F02: CF-01 is proved here. CF-02 is proved by F03, CF-03 by F04, CF-04 by F05, CF-06 by F06.

## Choices confirmed by the user (2026-12-28)

1. The page opens on the newest record.
2. A section with no value at all shows no total, not 0.00.
3. After Save, the record stays open.
4. The inputs are in the app's form grid, up to four in a row, not one per row.
5. A page that crashes shows "Something went wrong" with a Reload button, with the menu still there. Today it is blank.
