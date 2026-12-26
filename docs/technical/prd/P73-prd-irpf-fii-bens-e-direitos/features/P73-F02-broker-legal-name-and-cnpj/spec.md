# Spec: Broker Legal Name and CNPJ

**Complexity:** medium

## 1. Technical Overview

**What:** A broker gets two optional fields, "Legal name" (up to 120 characters) and "CNPJ" (14 digits), accepted only
when the broker's currency is BRL. They are stored on the `Broker` entity in `data-investment.json`, exposed on the
broker create, update and read DTOs, and edited in the broker form of the Brokers page. Saving them on a broker also
sets them on its same-named twin (the active and historic records of one real broker).

**Why:** The IRPF Discriminação text of an FII ends with the broker part, `{BROKER LEGAL NAME} {BROKER CNPJ}` (F05).
Neither value exists in the app today. They are typed once and used for every tax year.

**Scope:**
- Included: everything in §4, in two PRs; the twin rule for saves and for the historic record that archiving creates.
- Excluded: the IRPF text (F05) and the Tax page dialog (F06); looking the values up in a CNPJ service (PRD §7);
  any per-year history of the values; a data migration (none is needed, see §6).

**PRD traceability:** Provides → §5 (`BrokerDTO`) and §6; Capabilities → §3 and §4 Stage 1; Experience → §4 Stage 2;
Error Handling → §3 and §5; Section 9 `P73-F02-broker-legal-name-and-cnpj-01` to `-06` → §7. The cross-feature
criterion `P73-CF-cross-feature-01` is F05's to test, once the text exists.

**Decisions taken with the user (2026-12-07):** saving either field on one record also sets it on its same-named
twin; a CNPJ field component shared by the asset and broker forms; the message "Legal name must be 120 characters or
fewer." (the app's `<Field> must be N characters or fewer.` convention); two stages, the API, then the web; the
values are stored once and used for every tax year.

## 2. Architecture Impact

Additive, inside the Investment bounded context, from the inside out: the Domain, Application DTOs and service, and
the API contract learn the two fields first; then the web shows and sends them. No new project, endpoint or
dependency.

```mermaid
graph TD
    S1["Stage 1: Domain Broker and Investments, Application DTOs and BrokerService, OpenAPI snapshot, generated types"] --> S2["Stage 2: Financial.Web CnpjField, BrokerFormDialog, BrokersPage, AssetFormDialog"]
```

**Interim behaviour:** the generated web types mark the new properties optional, but `src/api/types.ts` aliases every
DTO through `DeepRequired`, so the web sees them as required and stage 1 changes it too: creating a broker sends both
as null, and updating one sends back the stored values unchanged, so an edit from the web never clears them. Web test
fixtures typed with the broker DTOs gain `legalName: null, cnpj: null`. Stage 2 replaces the interim requests with the
form's values.

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Where the rules live | `Broker` owns them: `MaxLegalNameLength = 120`, the "Legal name must be 120 characters or fewer." message, and `Update(name, currency, legalName, cnpj)`, which normalises the legal name (trim, blank to null, over 120 throws `ArgumentException`) and the CNPJ (`CnpjRules.Normalize`) before assigning any field; `SetLegalIdentity(legalName, cnpj)` is the same update keeping the name and currency | Validate in the service only | Same as the asset's `SetCnpj` and segment rule; the Domain cannot be put in an invalid state by another caller |
| BRL only | `Broker.AcceptsLegalIdentity` is true when `Currency` is `BRL` (ordinal, ignoring case, as `TaxYearCalculator` compares it). `Update` stores both as null when it is false, so a currency change away from BRL clears them | Reject the request with 400 | PRD: "for other currencies both are cleared on save"; criterion `-04` says a GBP request "stores neither", not that it fails |
| Validate before changing anything | The Domain validates first: `Broker.Update` normalises both values before it assigns any field, and `CreateActiveBroker` sets them before it adds the broker, so an invalid value throws before the in-memory graph changes. `BrokerService` passes the request values through | Normalise in `BrokerService` before `ApplyAndSaveAsync` as well | One place for the rule, and no other caller can skip it. The in-memory graph is the process's only copy: a half-applied save would be written by the next unrelated save |
| Twin on save | `RenameBroker` (renamed signature, same method) sets the legal name and CNPJ on the broker and, when it keeps its name (ignoring case), on its same-named twin, the condition under which it already keeps the twin's name in step. A twin whose currency is not BRL stores neither, and a save that leaves the broker itself outside BRL leaves the twin's values as they are | Set them on the twin whatever the new name | A rename to a different name already ends the pairing (`RenameBroker_OneRecordOfANameSharedByActiveAndHistoric_ToADifferentName_LeavesTheOtherRecord`); the record left behind is another broker |
| Twin created by archiving | `ResolveHistoricDestination` copies the active broker's legal name and CNPJ to the historic record it creates, as it copies the name and currency | Leave the new historic record empty | Otherwise archiving an FII from the active XPI creates a historic XPI without the broker part, and criterion `-06` (one entry covers both records) would break silently |
| Clearing | A null or blank value clears the field; the web form always sends what it shows | Keep the stored value when a field is missing | The form is the only writer; "missing means keep" would need a separate clear action |
| Request contract | `LegalName` and `Cnpj` added to `BrokerCreateDTO`, `BrokerUpdateDTO` and `BrokerDTO` as `string?`, not `required` | A separate endpoint for the two fields | They are broker attributes edited in the broker form; one save keeps the twin rule in one place |
| CNPJ field component | Stage 2 extracts the asset form's CNPJ input (label with info hint, masked display, numeric input mode, reveal on blur) into `components/CnpjField.tsx`, used by both forms; validation stays with each form through `utils/cnpj.ts` | Copy the markup into the broker form | Two callers; one place for the mask and the accessible name |
| Currency change warning | When the currency changes from BRL to another one and either field has a value, the Currency field shows the warning "The legal name and CNPJ will be removed when you save." and both fields are hidden | Keep them visible but disabled | Same pattern as the asset form's "The CNPJ will be removed when you save." |
| Data | No migration: the new keys are optional and load as null from older files; the data version stays 11 | A version 12 step that writes the keys | System.Text.Json leaves a missing nullable property null; nothing needs rewriting |

## 4. Component Overview

**Stage 1 — API** (branch `feat/p73-f02-broker-legal-name-api`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Investment.Domain/Entities/Broker.cs` | Modified | Broker entity | `LegalName` and `Cnpj` (private setters); `MaxLegalNameLength`, `LegalNameTooLongMessage`, `AcceptsLegalIdentity`; `Update(name, currency, legalName, cnpj)` validates both before changing anything and stores them only for BRL; `SetLegalIdentity` |
| `Financial.Investment.Domain/Entities/Investments.cs` | Modified | Broker aggregate root | `CreateActiveBroker(name, currency, legalName, cnpj)` and `RenameBroker(currentName, newName, newCurrency, legalName, cnpj, preferHistoric)` set the fields, the latter on the same-named twin too; `ResolveHistoricDestination` copies them to the historic record it creates |
| `Financial.Investment.Application/DTOs/BrokerCreateDTO.cs` | Modified | Create request | `LegalName`, `Cnpj` (`string?`) |
| `Financial.Investment.Application/DTOs/BrokerUpdateDTO.cs` | Modified | Update request | `LegalName`, `Cnpj` (`string?`) |
| `Financial.Investment.Application/DTOs/BrokerDTO.cs` | Modified | Broker read model | `LegalName`, `Cnpj` (`string?`, 14 digits) |
| `Financial.Investment.Application/Services/BrokerService.cs` | Modified | Broker create/update | Pass both values to `CreateActiveBroker` and `RenameBroker`; map them in `ToDto` |
| `Financial.Api/Controllers/BrokersController.cs` | Modified | Broker endpoints | XML docs of create and update name the legal name and CNPJ (they feed the OpenAPI document) |
| `Financial.Web/src/pages/BrokersPage.tsx` | Modified | Brokers page | Interim requests: create sends both as null, update sends back the stored values |
| `Tests/Financial.Api.Tests/Contract/openapi-v1.snapshot.json` | Regenerated | Contract snapshot | Three schemas gain `legalName` and `cnpj` |
| `Financial.Web/src/api/generated/openapi.ts` | Regenerated | Web types | Same |

Tests: `BrokerTests`, `InvestmentsTests` and a new
`Tests/Financial.Api.Tests/Acceptance/BrokerLegalIdentityAcceptanceTests.cs` (see §7), plus the web test files whose
broker fixtures gain the two keys (`financialApiClient`, `AssetFormDialog`, `BrokerFormDialog`, `formDialogContract`,
`PortfolioFormDialog`, `useBrokers`, `AssetsPage`, `BrokersPage`, `PortfoliosPage`). Eight code files, two generated,
twelve test files.

**Stage 2 — Web** (branch `feat/p73-f02-broker-legal-name-web`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Web/src/components/CnpjField.tsx` | New | Shared CNPJ input | Fluent `Field` + `InfoLabel` + `Input` with the hint passed in, `inputMode="numeric"`, masked value, `onBlur` to reveal validation; validation state and message passed in |
| `Financial.Web/src/components/AssetFormDialog.tsx` | Modified | Asset form | Use `CnpjField` in place of its inline markup; behaviour unchanged |
| `Financial.Web/src/components/BrokerFormDialog.tsx` | Modified | Broker form | "Legal name" and "CNPJ" (via `CnpjField`) below Cost basis method when the currency is BRL; inline validation; the currency-change warning; `onSubmit` receives one values object (name, currency, cost basis method, legal name, CNPJ digits) |
| `Financial.Web/src/pages/BrokersPage.tsx` | Modified | Brokers page | Send `legalName` and `cnpj` (null when blank or not BRL) on create and update |

Tests: `CnpjField.test.tsx` (new), `BrokerFormDialog.test.tsx`, `BrokersPage.test.tsx`; `AssetFormDialog.test.tsx`
must pass unchanged (see §7). Four code files, three test files.

**Field hints (stage 2):** Legal name: "The broker's registered name, as written in the IRPF declaration, for example XP
INVESTIMENTOS CCTVM S/A." CNPJ: "The broker's CNPJ, written after its legal name in the IRPF Bens e Direitos text."

## 5. API Contracts

No endpoint is added. Three schemas of the existing broker endpoints gain two nullable properties:
`BrokerCreateDTO` (`POST /api/v1/financial/brokers`), `BrokerUpdateDTO` (`PUT /api/v1/financial/brokers/{name}?scope=`)
and `BrokerDTO` (their responses and `GET /api/v1/financial/brokers`).

**Request** (update the active XPI):

```json
{
  "name": "XPI",
  "currency": "BRL",
  "legalName": "  XP INVESTIMENTOS CCTVM S/A ",
  "cnpj": "02.332.886/0001-04"
}
```

**Response** 200:

```json
{
  "name": "XPI",
  "currency": "BRL",
  "status": "Active",
  "portfolioCount": 3,
  "costBasisMethod": "AverageCost",
  "legalName": "XP INVESTIMENTOS CCTVM S/A",
  "cnpj": "02332886000104"
}
```

The historic XPI returned by `GET /brokers` has the same `legalName` and `cnpj`.

| Case | Status | Body |
|---|---|---|
| CNPJ fails the check digits, has another length, or has all digits equal | 400 | Problem details, detail "Enter a valid 14-digit CNPJ."; nothing saved |
| Legal name over 120 characters after trimming | 400 | Problem details, detail "Legal name must be 120 characters or fewer."; nothing saved |
| Currency not BRL | 200 | `legalName` and `cnpj` null, whatever the request sent |
| Blank or null value | 200 | That field null (cleared) |

## 6. Data Model

**Investment data file (`data-investment.json`)**, per broker in `ActiveBrokers[]` and `HistoricBrokers[]`:

| Key | Type | Rule |
|---|---|---|
| `LegalName` | nullable string, at most 120 characters, trimmed | Null unless `Currency` is BRL |
| `Cnpj` | nullable string, 14 digits, valid check digits | Null unless `Currency` is BRL |

No migration and no version change (stays 11): a file without the keys loads them as null, and the next save writes
them. Same-named twins hold their own copies; the twin rule keeps them equal on every save.

## 7. Testing Strategy

| Test File | Type | Stage | Target |
|---|---|---|---|
| `Tests/Financial.Investment.Domain.Tests/Domain/BrokerTests.cs` | Unit | 1 | Normalisation, BRL rule, clearing |
| `Tests/Financial.Investment.Domain.Tests/Domain/InvestmentsTests.cs` | Unit | 1 | Twin rule, archive copy, validate-first |
| `Tests/Financial.Api.Tests/Acceptance/BrokerLegalIdentityAcceptanceTests.cs` | Integration (AC) | 1 | Criteria `-01` to `-06` through the host |
| `Financial.Web/src/components/__tests__/CnpjField.test.tsx` | Unit (Vitest) | 2 | Accessible name, hint, validation display |
| `Financial.Web/src/components/__tests__/BrokerFormDialog.test.tsx` | Unit | 2 | Fields, validation, warning, submitted values |
| `Financial.Web/src/pages/__tests__/BrokersPage.test.tsx` | Unit (page) | 2 | Requests carry the fields; failure keeps the form |
| `Financial.Web/src/components/__tests__/AssetFormDialog.test.tsx` | Unit | 2 | Unchanged; proves the extraction kept behaviour |

| Test Function | Stage | Description | Assertions |
|---|---|---|---|
| `BrokerTests.SetLegalIdentity_OnABrlBroker_StoresTheTrimmedNameAndTheCnpjDigits` | 1 | `"  XP … S/A "`, `02.332.886/0001-04` | `LegalName` trimmed; `Cnpj` `02332886000104` |
| `BrokerTests.SetLegalIdentity_OnANonBrlBroker_StoresNeither` | 1 | GBP broker | Both null |
| `BrokerTests.SetLegalIdentity_WithALegalNameOf121Characters_ThrowsAndKeepsTheStoredValues` (theory 120 accepted / 121 rejected) | 1 | Boundary | 120 stored; 121 throws `ArgumentException` with the message; prior values unchanged |
| `BrokerTests.SetLegalIdentity_WithAnInvalidCnpj_ThrowsAndKeepsTheStoredValues` | 1 | `02.332.886/0001-05` | Throws "Enter a valid 14-digit CNPJ."; legal name not changed either |
| `BrokerTests.SetLegalIdentity_WithBlankValues_ClearsBoth` | 1 | `"  "`, null | Both null |
| `InvestmentsTests.RenameBroker_KeepingTheName_SetsTheLegalIdentityOnTheSameNamedTwin(preferHistoric)` | 1 | Active and historic XPI, save on either | Both records hold the values |
| `InvestmentsTests.RenameBroker_ToADifferentName_LeavesTheOtherRecordsLegalIdentity` | 1 | Rename active XPI to Clear | Historic XPI keeps its own values |
| `InvestmentsTests.RenameBroker_WithANonBrlTwin_SetsNeitherOnTheTwin` | 1 | Twin in GBP | Twin's fields null |
| `InvestmentsTests.CreateActiveBroker_WithAnInvalidCnpj_ThrowsAndAddsNoBroker` | 1 | Validate first | Broker count unchanged |
| `InvestmentsTests.ArchiveAsset_CreatingTheHistoricBroker_CopiesTheLegalIdentity` | 1 | Archive from an active BRL broker with values and no historic record | New historic broker has the same legal name and CNPJ |
| `BrokerLegalIdentityAcceptanceTests.UpdateBroker_OnABrlBroker_ReturnsTheLegalNameAndCnpjDigits` `[Trait AC -01]` | 1 | PUT with the masked CNPJ; GET brokers | 200; `cnpj` `02332886000104`; GET agrees |
| `BrokerLegalIdentityAcceptanceTests.CreateBroker_WithTheLegalNameAndCnpj_ReturnsBoth` `[Trait AC -01]` | 1 | POST a BRL broker with both | 200; both returned |
| `BrokerLegalIdentityAcceptanceTests.UpdateBroker_WithAnInvalidCnpj_Returns400AndSavesNothing` `[Trait AC -02]` | 1 | `02.332.886/0001-05` | 400 "Enter a valid 14-digit CNPJ."; GET shows the previous values |
| `BrokerLegalIdentityAcceptanceTests.UpdateBroker_WithALegalNameOf121Characters_Returns400` `[Trait AC -03]` | 1 | 121 characters | 400 "Legal name must be 120 characters or fewer."; nothing saved |
| `BrokerLegalIdentityAcceptanceTests.SaveBroker_InGbp_StoresNeither` `[Trait AC -04]` | 1 | Create and update a GBP broker with both set | 200; both null |
| `BrokerLegalIdentityAcceptanceTests.UpdateBroker_HistoricScope_StoresBoth` `[Trait AC -05]` | 1 | `?scope=historic` on a historic-only broker | 200; GET shows both on the historic record |
| `BrokerLegalIdentityAcceptanceTests.UpdateBroker_OnEitherRecordOfATwin_SetsBoth(scope)` `[Trait AC -06]` | 1 | Seed active and historic XPI; save on one scope | GET shows the values on both records |
| `CnpjField`: labelled "CNPJ", shows the hint, shows a passed validation message, calls `onBlur` | 2 | Render | Accessible name; message text; handler called |
| `BrokerFormDialog`: `[AC P73-F02-broker-legal-name-and-cnpj-01] submits the legal name and CNPJ digits of a BRL broker` | 2 | Type both, save | `onSubmit` gets the trimmed name and `02332886000104` |
| `BrokerFormDialog`: `[AC …-02] blocks saving with an invalid CNPJ` | 2 | `02.332.886/0001-05`, save | "Enter a valid 14-digit CNPJ." shown; `onSubmit` not called; other fields kept |
| `BrokerFormDialog`: `[AC …-03] blocks saving a legal name over 120 characters` | 2 | 121 characters | Message shown; `onSubmit` not called |
| `BrokerFormDialog`: `[AC …-04] shows neither field for a GBP broker` | 2 | Currency GBP | No "Legal name" or "CNPJ" textbox |
| `BrokerFormDialog`: currency change from BRL with values shows the warning and submits null for both | 2 | Edit BRL broker with values, pick USD | Warning text; `onSubmit` gets null legal name and CNPJ |
| `BrokerFormDialog`: editing shows the stored CNPJ masked | 2 | Broker with `02332886000104` | Input value `02.332.886/0001-04` |
| `BrokersPage`: create and update requests carry `legalName` and `cnpj`; a historic edit sends `scope=historic` (`[AC …-05]`); a failed save keeps the form open with the values | 2 | `financialApiClient` mocked | Request bodies; dialog still open with the values; error shown |

`…-NN` above abbreviates `P73-F02-broker-legal-name-and-cnpj-NN`; every tag and test title uses the full ID.

**Definition of Done checks:** stage 1 runs `dotnet test` and the contract regeneration of CLAUDE.md; stage 2 runs
`npm run lint`, `npm test` and `npm run build` in `Financial.Web`, the `docs/ui/review-checklist.md` items for the
broker form, and a browser check on a copy of the data file (never the live file). The PRD's F02 boxes are ticked in
stage 2, in their own commit; `P73-CF-cross-feature-01` stays open for F05.
