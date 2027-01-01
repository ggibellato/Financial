# Technical Spec: P78-F04 Suggested Values from CashFlow Accounts

Complexity: medium (one optional reference on an existing entity, one new read endpoint, changes to one dialog and one form, and a wider delete check for accounts), over all layers.

## 1. Technical Overview

**What:** An asset line can point to a bank, Savings or Pots account. While a record is filled in, the page shows that account's balance on the record's date beside the line's input, and the user accepts it or types another value.

**Why:** The app already knows these balances; today the user copies them by hand.

**Included:** the link on the line, in the file, the API and the line dialog; `GET asset-records/suggestions`; the suggestions, "Use" and "Use all suggestions" on the Assets and insurance page; the protection of a linked account; the same protection for a savings account linked to an investment account, which was missing; tests; docs.

**Excluded:** brokers as a source, and "Source no longer exists" (F05). Any reading of investment snapshots. Any matching of accounts by a line's name.

**Consumes:** F01's lines (currency) and F02's records (date). **Provides:** the link and the suggestion shape (suggested value, source description, or the reason there is none), used by F05.

**Decisions taken with the user (2026-12-28):** one PR with no file limit; the link field is hidden when there is nothing to link in the line's currency; the currency and the link can change in the same save, as long as they match; a linked account can't be deleted; no suggestion before the balance start date; "Use all suggestions" fills only empty lines; the user links by hand.

## 2. Architecture Impact

CashFlow and the web app. No Investment change, no new package, no configuration, no data migration.

```mermaid
graph TD
    A["AssetLinesPage, AssetLineFormDialog"] --> C["financialApiClient.ts"]
    B["AssetRecordsPage, AssetRecordForm"] --> H["useAssetSuggestions.ts"]
    H --> C
    C --> D["AssetLinesController"]
    C --> E["AssetRecordsController"]
    D --> F["AssetLineService"]
    E --> G["AssetSuggestionService"]
    F --> I["AssetLine.SourceAccount (Domain)"]
    G --> J["AccountBalanceRule, Account.BalanceStartsAfter (Domain)"]
    K["AccountAdminService"] --> L["AccountReferenceReader"]
    L --> I
```

## 3. Technical Decisions

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|----------|----------------|----------------------|-----------|
| The link | `AssetLine.SourceAccount`, an optional reference saved as `SourceAccountId` | A source type plus an id, as `InvestmentAccount.Source` | One account field covers the three kinds. F05 adds a broker name beside it and the rule that only one is set |
| Which accounts can be linked | `Account.CanBeAssetSource`: it has an opening balance or pots | A list of templates | The rule follows what the account can do, as `CanPay` does. Cards and Settlement accounts have neither |
| Currency | `AssetLine` refuses a source that isn't in the line's currency, on every create and update | Lock the currency while linked | The request carries both, so one rule is enough |
| Optional parameters | The source is the last, optional parameter of `AssetLine.Create`, `CashFlowData.UpdateAssetLine` and the repository | Required | F06 is built at the same time and creates unlinked lines |
| A linked account | `AccountReferenceReader` reads asset lines, and the savings account of investment accounts | Load a missing account as "no link" | The existing check covers delete and the template and currency lock. The lock is right for a link: a bank turned into a card could not be a source |
| The messages about it | One text that names transactions and links | The exact reason per account | True for every link, with no new API field. A Pots account whose pots were never used is still described this way, as before |
| Suggestions | Their own service, `AssetSuggestionService` | A method on `AssetRecordService` | F05's broker port is added there, without touching how records are saved |
| Before the start date | `Account.BalanceStartsAfter(date)` decides; the service gives the reason | A change to `AccountBalanceRule.Balance` | Other screens use that rule and must not change |
| Rounding | A suggestion is rounded to cents | The raw balance | A record accepts at most two decimals, and not every transaction amount is checked for that |
| When to ask | On the date in the form, only when its year has four digits | On every change of the date input | While a year is typed the browser reports dates such as 0202-01-01 |

## 4. Component Overview

**Domain** (`src/Financial.CashFlow.Domain/`)

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `Entities/AssetLine.cs` | Modified | `SourceAccount`, with its three checks: kind of account, currency, and `ActiveAccountRule` |
| `Entities/Account.cs` | Modified | `CanBeAssetSource`, `BalanceStartsAfter`, and the text of the template and currency lock |
| `Entities/CashFlowData.cs` | Modified | Passes the source on update |

**Application** (`src/Financial.CashFlow.Application/`)

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `DTOs/AssetLineDTO.cs`, `AssetLineCreateDTO.cs`, `AssetLineUpdateDTO.cs` | Modified | `sourceAccountId`, optional |
| `DTOs/AssetSuggestionsDTO.cs`, `AssetSuggestionDTO.cs`, `AssetSuggestionSkippedDTO.cs` | New | Wire shapes in section 5 |
| `Interfaces/IAssetSuggestionService.cs`, `Services/AssetSuggestionService.cs` | New | A suggestion or a reason for each linked line; saves nothing |
| `Services/AssetLineService.cs`, `Validation/CashFlowReferenceResolver.cs` | Modified | Resolve the account by id, inside the save lock |
| `Services/AccountReferenceReader.cs`, `Services/AccountAdminService.cs` | Modified | The two missing references, and the delete message |
| `Interfaces/ICashFlowRepository.cs`, `DependencyInjection/CashFlowApplicationServiceCollectionExtensions.cs` | Modified | The optional source on update; registration |

**Infrastructure** (`src/Financial.CashFlow.Infrastructure/`): `Persistence/CashFlowTypeInfoResolver.cs` (the reference, left out when there is none) and `Repositories/CashFlowJsonRepository.cs`, modified.

**API** (`src/Financial.Api/`): `Controllers/AssetRecordsController.cs`, modified, the new endpoint.

**Web** (`src/Financial.Web/src/`)

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `api/financialApiClient.ts`, `api/types.ts` | Modified | One call and its types |
| `utils/assetLineSources.ts` | New | The accounts a line in a currency can link to: active ones, plus the one it has |
| `hooks/useAssetLines.ts` | Modified | Loads the accounts with the lines, so the dialog never opens without them and a save can't lose a link |
| `components/AssetLineFormDialog.tsx`, `pages/AssetLinesPage.tsx` | Modified | "Suggest value from"; Deactivate keeps the link |
| `utils/assetSuggestions.ts` | New | Which suggestion to show for a line, and which lines "Use all" fills |
| `hooks/useAssetSuggestions.ts` | New | The suggestions for a date, on `useAsyncResource`, which ignores late answers |
| `hooks/useAssetRecords.ts` | Modified | Several amounts set at once |
| `components/AssetAmountField.tsx` | New | One line's input with its suggestion, reason and "Use" |
| `components/AssetSuggestionsBar.tsx` | New | Loading, the failed request with Try again, and "Use all suggestions" |
| `components/AssetRecordForm.tsx`, `pages/AssetRecordsPage.tsx` | Modified | Put them together |
| `components/AccountFormDialog.tsx`, `pages/AdminAccountsPage.tsx` | Modified | The two messages |

**Other files:** `stryker.components.config.json`, `StubCashFlowRepository`, `src/test/assetLine.ts`, the OpenAPI snapshot and `openapi.ts` (generated), `docs/baseline/06-api.md` and `10-domain-cashflow.md`.

### Line dialog

- "Suggest value from" is after Currency: a select with "None" first, then the accounts by name. An inactive account shows only when the line has it, marked "(inactive)".
- It is hidden when no account can be linked in the chosen currency. The line is then saved without a link.

### Record page

- Under a linked line's input: "Suggested: **£1,234.56** — Chase balance on 1 Jan 2027", with only the amount in bold, tied to the input as its description, and a primary "Use" button named "Use the suggestion for Chip".
- "Use" fills the input and puts the focus in it, because the button goes away.
- A suggestion equal to what the input holds isn't shown.
- "No suggestion: Chase's balance starts on 5 Nov 2026." stays whatever the input holds.
- "Use all suggestions" is beside Date and shows while there is a line it can fill: an empty one or, in a new record, one that still has its starting value. It fills only those, puts the focus in the first one filled and is announced.

| State | Behaviour |
|-------|-----------|
| Loading | "Loading suggestions…" beside Date; typing and saving stay available |
| Load error | "Suggestions couldn't be loaded." with Try again, beside Date; typing and saving stay available. After Try again the focus goes to Date |
| No complete date | No request and no suggestions |
| Nothing linked | The request is still made, because the record doesn't say which lines are linked. Once it is answered the form looks as it did in F02 |
| Date changed | The old suggestions go at once; a late answer for the old date is ignored |
| Saving | The buttons are disabled with the fields |

## 5. API Contracts

Base path `/api/v1/financial`.

`AssetLineDTO`, `AssetLineCreateDTO` and `AssetLineUpdateDTO` gain `"sourceAccountId": "<uuid>"` or null. An update without it removes the link, as with every other field.

| Method and path | Success | Errors |
|---|---|---|
| `GET asset-records/suggestions?date=2027-01-01` | 200, the suggestions for every linked line | 400 for a missing or invalid date |

```json
{
  "suggestions": [
    { "assetLineId": "660e8400-e29b-41d4-a716-446655440001", "suggestedValue": 1234.56, "sourceDescription": "Chase balance on 1 Jan 2027" }
  ],
  "notSuggested": [
    { "assetLineId": "660e8400-e29b-41d4-a716-446655440002", "reason": "Monzo's balance starts on 5 Nov 2026." }
  ]
}
```

An unlinked line is in neither list. An inactive line is included; the page shows only the lines of its record.

**Error messages**

| Case | Status | Message |
|------|--------|---------|
| Unknown account | 400 | Source account 'X' is not recognized. |
| Card or Settlement account | 400 | Chase Card can't suggest a value. |
| Another currency | 400 | Chase isn't in BRL. |
| New link to an inactive account | 400 | Chase is inactive. |
| Delete a linked account | 409 | Chase has transactions or is linked to an asset line, investment account or income source, so it cannot be deleted. Deactivate it instead. |
| Template or currency change of a linked account | 400 | Template and currency can't change once the account has transactions or is linked. |

## 6. Data Model

An asset line in the CashFlow data file gains an optional key, written only when the line is linked:

```json
{ "Id": "660e8400-e29b-41d4-a716-446655440001", "Name": "Chip", "Section": "UnitedKingdom", "Currency": "GBP", "IsActive": true, "SourceAccountId": "880e8400-e29b-41d4-a716-446655440001" }
```

- Accounts are read before lines, so the id resolves. An unknown id stops the load, as for every other reference; the delete check keeps that from happening.
- A file without the key loads as before. No data-file version change.
- **Going back to an older version:** it ignores the key when it loads and drops it on its next save.

## 7. Testing Strategy

Criteria are the PRD's `P78-F04-suggested-values-from-cashflow-accounts-NN`.

| Test file | Level | Tests | Criteria |
|---|---|---|---|
| `Financial.CashFlow.Domain.Tests/Entities/AssetLineTests.cs` | Unit | Bank, Savings and Pots linked and unlinked; card and Settlement refused; another currency refused; currency and link changed together; inactive account refused when new, kept when existing; a refused update changes nothing | 01 |
| `Financial.CashFlow.Domain.Tests/Entities/AccountTests.cs` | Unit | `BalanceStartsAfter` the day before, on the day, unset and for Pots | 07 |
| `Financial.CashFlow.Application.Tests/Services/AssetSuggestionServiceTests.cs` | Unit | Balance at the end of the date for the three kinds, later transactions left out; reason before the start date; unset start date; unlinked line in neither list; rounding; nothing saved; failed span | 02, 03, 07 |
| `Financial.CashFlow.Application.Tests/Services/AssetLineServiceTests.cs` | Unit | Link created, returned, changed and removed; unknown account | 01 |
| `Financial.CashFlow.Application.Tests/Services/AccountAdminServiceTests.cs` | Unit | Delete and template change refused for an account linked to a line; delete refused for a savings account linked to an investment account | 08 |
| `Financial.CashFlow.Infrastructure.Tests/Persistence/CashFlowDataConverterTests.cs` | Unit | The link loads and saves; no key without one | 01 |
| `Financial.Api.Tests/AssetSuggestionsEndpointsTests.cs` | Integration | The balance on the record's date, following a changed date; missing date 400; file unchanged by the request; linked accounts not deleted and the file still loads | 02, 03, 07, 08, CF-03 |
| `Financial.Api.Tests` contract test | Integration | The regenerated OpenAPI snapshot | |
| `src/utils/__tests__/assetLineSources.test.ts`, `assetSuggestions.test.ts` | Web | Which accounts are offered; which suggestion shows and which lines are filled | 01, 03, 04 |
| `src/hooks/__tests__/useAssetSuggestions.test.ts` | Web | No request for a half-typed date; late answer ignored; failure and retry | 02, 06 |
| `src/hooks/__tests__/useAssetLines.test.ts`, `useAssetRecords.test.ts` | Web | Accounts loaded with the lines; several amounts at once | 01, 03 |
| `src/components/__tests__/AssetLineFormDialog.test.tsx` | Web | Link, unlink, hidden for BRL, dropped when the currency changes, inactive account kept | 01 |
| `src/components/__tests__/AssetAmountField.test.tsx`, `AssetSuggestionsBar.test.tsx` | Web | Suggestion, reason, "Use" and focus; loading, error, "Use all" | 02 to 04, 06, 07 |
| `src/pages/__tests__/AssetRecordsPage.test.tsx` | Web | Use and Use all save nothing until Save; a failed request blocks neither typing nor saving; the date changes the suggestions | 02 to 04, 06, 07, CF-03 |
| `src/pages/__tests__/AssetLinesPage.test.tsx`, `AdminAccountsPage.test.tsx` | Web | Deactivate keeps the link; the new messages | 01, 08 |

**Not a named test:** the UI review checklist on the line dialog, the record form and the Accounts dialogs, at desktop and mobile widths; one run of the local app on a copy of the data.
