# Technical Spec: P76-F01 Pending Charges Setting

Complexity: simple.

## 1. Technical Overview

**What:** A per-card on/off setting, "Track pending charges", on the CashFlow `Account`. It is stored in the CashFlow data file, carried by the account create, update and read contracts, and edited with a switch in the "Statement" section of the Admin › Accounts dialog.

**Why:** F02 (pending status on a charge) and F03 (totals excluding pending) are gated per card by this setting. F01 delivers the gate and the way to set it; on its own it changes no figure and no other behaviour.

**Scope**

Included:
- Domain: the setting on `Account`, refused on accounts without statements, cleared when the template stops having statements.
- Persistence: an optional field on the account record, written only when on. Data version stays 5.
- Application and API: the field on `AccountCreateDTO`, `AccountUpdateDTO` and `AccountDTO`; validation before save; OpenAPI snapshot and generated web types.
- Web: the switch in the account dialog, sent on create, update and every other path that builds an account update.

Excluded:
- Refusing to turn the setting off while charges are pending (F02, where pending charges first exist).
- Any use of the setting by expenses, statements or totals (F02, F03).

**PRD traceability:** Capabilities → §3 and §6; Experience → §4 Frontend; Error Handling → §5; Section 9 criteria 01–07 → §7. F01 consumes nothing; it provides `Account.TracksPendingCharges` and `AccountDTO.TracksPendingCharges` to F02 and F03.

## 2. Architecture Impact

Layers touched, in dependency order: Domain (`Account`) ← Application (DTOs, `AccountAdminService`, `AccountQueryService`) ← Infrastructure (`AccountJsonConverter`); Presentation is the unchanged `AccountsController` (it returns Application DTOs) and the React account dialog. Domain stays free of Infrastructure: the converter reads and writes through the entity's public setter, as for the other card settings. Only the CashFlow context is touched.

```mermaid
graph TD
    A[User] --> B[AccountFormDialog]
    B --> C[AdminAccountsPage and useAdminAccounts]
    C --> D["PUT or POST accounts"]
    D --> E[AccountAdminService]
    E --> F["Account.SetTracksPendingCharges"]
    E --> G[AccountJsonConverter]
    G --> H["data-cashflow.json"]
    E --> I["AccountQueryService.ToAccountDto"]
    I --> B
```

## 3. Technical Decisions

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|----------|----------------|----------------------|-----------|
| Shape in the domain | A plain `bool TracksPendingCharges` with `SetTracksPendingCharges(bool)` | A value object like `ZeroPercentOfferRule` | The setting has no parameters, so a value object would hold nothing; if F02 or later adds parameters it becomes one then |
| Guard | Turning it on calls `EnsureHasStatements` with a new public message constant `PendingChargesOnCardsOnlyMessage` = "Only credit cards can track pending charges."; turning it off is always allowed in F01 | Guarding in the service only | The entity stays valid on every path, including file load |
| Template change | `ApplyCapabilityDefaults` sets it to false when the account has no `HasStatements` | Refusing the template change | Same behaviour as `StatementSchedule` and `ZeroPercentOffers` |
| Independence from 0% tracking | No link to `ZeroPercentOffers` in either direction | Requiring part-payment tracking | PRD criterion 07 |
| Service validation | A `RequestedTracksPendingCharges(has, requested)` helper beside `RequestedZeroPercentOffers`: throws the domain message when requested on a target template without statements, evaluated before `ApplyAndSaveAsync`; the value is applied inside it after `SetZeroPercentOffers` | Letting the domain setter throw inside the save | Nothing is half-applied when the request is refused; same pattern as the other card settings |
| Request contract | `bool TracksPendingCharges { get; init; }` (not required, default false) on create and update; `required bool` on `AccountDTO` | `bool?` meaning "leave unchanged" | Matches `TracksZeroPercentOffers`. An update that omits it turns it off, so every web path that builds an update must send it |
| Storage | `bool? TracksPendingCharges` on the converter's `AccountRecord` with `JsonIgnore(WhenWritingNull)`; written as `true` when on, null otherwise; read applies the setter only when `true` | A nested record like the other settings; a non-nullable bool | One optional key, absent for every existing account, so existing files load and re-save byte-identical and the version stays 5 |
| Delivery | One PR for the whole feature (10 code files) | Backend first, web second | The generated request types make `tracksPendingCharges` required, so the three web files must change with the contract or the web build fails. The user approved going over the 8-file limit (2026-12-16) |
| Control | Fluent `Switch` inside a `Field` with label and hint, placed directly above "Track 0% offers and part payments" | A checkbox | The section already uses a switch for the other tracking option (PRD updated to match) |

## 4. Component Overview

**Backend**

| File Path | New/Modified | Purpose | Key Responsibilities |
|-----------|--------------|---------|---------------------|
| `Financial.CashFlow.Domain/Entities/Account.cs` | Modified | The setting | `TracksPendingCharges`, `SetTracksPendingCharges`, message constant, clear in `ApplyCapabilityDefaults` |
| `Financial.CashFlow.Application/DTOs/AccountCreateDTO.cs` | Modified | Create request | `TracksPendingCharges` |
| `Financial.CashFlow.Application/DTOs/AccountUpdateDTO.cs` | Modified | Update request | `TracksPendingCharges` |
| `Financial.CashFlow.Application/DTOs/AccountDTO.cs` | Modified | Read model | `required bool TracksPendingCharges` |
| `Financial.CashFlow.Application/Services/AccountAdminService.cs` | Modified | Validate and apply | Helper, call in `CreateAsync` and `UpdateAsync` |
| `Financial.CashFlow.Application/Services/AccountQueryService.cs` | Modified | Mapping | `ToAccountDto` maps the setting |
| `Financial.CashFlow.Infrastructure/Persistence/AccountJsonConverter.cs` | Modified | Storage | Optional record field, read and write |

Also changed, not counted as code files: `Tests/Financial.Api.Tests/Contract/openapi-v1.snapshot.json`, the generated `Financial.Web/src/api/generated/openapi.ts`, and the web test fixtures that build a full `AccountDto` or an account request (`Financial.Web/src/test/account.ts` and the test objects `tsc -b` reports), which gain `tracksPendingCharges: false`.

**Frontend**

| File Path | New/Modified | Purpose | Key Responsibilities |
|-----------|--------------|---------|---------------------|
| `Financial.Web/src/components/AccountFormDialog.tsx` | Modified | The switch | Form value, default false, mapping from the account, dirty tracking (`FORM_FIELDS`), switch with hint, value in the submitted request (false when the template has no statements) |
| `Financial.Web/src/pages/AdminAccountsPage.tsx` | Modified | Create mapping | Pass `tracksPendingCharges` from the form request to `createAccount` |
| `Financial.Web/src/hooks/useAdminAccounts.ts` | Modified | Other update paths | `toUpdateRequest` copies the setting so deactivate and reactivate don't drop it |

Docs: `context.md` gains a line on the setting; the PRD's F01 boxes are ticked in their own commit.

**UI states:** the switch has no validation or error state of its own in F01. Initial: off for a new account, the stored value when editing. Loading, saving, server error, disabled and unsaved-changes behaviour are the dialog's existing ones; changing the switch marks the form dirty. Hidden when the selected template has no statements, and its value is then sent as false. Accessible name comes from the `Field` label "Track pending charges"; hint text: "Lets you mark a charge as pending until you have checked it with the card provider."

## 5. API Contracts

No new endpoint. Two existing requests and the account read model gain one field.

**Endpoints:** `POST /api/v1/financial/accounts` (`AccountCreateDTO`), `PUT /api/v1/financial/accounts/{id}` (`AccountUpdateDTO`); every response carrying `AccountDTO`.

**Request field:**

| Field | Type | Required | Validation | Description |
|-------|------|----------|------------|-------------|
| `tracksPendingCharges` | `bool` | No | True only for a template with statements | Default false |

**Request example (update, other fields unchanged):**
```json
{
  "name": "Amex",
  "templateName": "CreditCard",
  "currency": "GBP",
  "isActive": true,
  "statementClosingDay": 5,
  "tracksZeroPercentOffers": false,
  "tracksPendingCharges": true
}
```

**Response field (`AccountDTO`):**

| Field | Type | Description |
|-------|------|-------------|
| `tracksPendingCharges` | `bool` | Always present; false for accounts without statements |

**Errors:**

| Condition | HTTP Status | Message |
|-----------|-------------|---------|
| `tracksPendingCharges: true` for a template without statements | 400 (the existing `ArgumentException` mapping) | "Only credit cards can track pending charges." |

## 6. Data Model

`data-cashflow.json`, each entry of the accounts list:

| Key | Type | Present | Description |
|-----|------|---------|-------------|
| `TracksPendingCharges` | `bool` | Only when `true` | The card tracks pending charges |

No migration and no version change: `CashFlowDataFileVersion.Current` stays 5. A file without the key loads with the setting off everywhere; an account with it off is written without the key. A stored `true` on an account without statements fails the load through the domain guard, like the other card settings.

## 7. Testing Strategy

Follow the `testing-guide-Financial` skill for set-up and naming; names below follow the neighbouring tests in each file.

| Test File | Test Type | Target |
|-----------|-----------|--------|
| `Tests/Financial.CashFlow.Domain.Tests/Entities/AccountTests.cs` | Unit | `Account` |
| `Tests/Financial.CashFlow.Application.Tests/Services/AccountAdminServiceTests.cs` | Unit | refusal before save, failed span |
| `Tests/Financial.CashFlow.Infrastructure.Tests/Persistence/AccountJsonConverterTests.cs` | Unit | storage |
| `Tests/Financial.Api.Tests/Acceptance/CardPendingChargesSettingAcceptanceTests.cs` | Integration | criteria 01-04, 06, 07 through the host |
| `Tests/Financial.Api.Tests/OpenApiContractTests.cs` (snapshot) | Contract | wire format |
| `Financial.Web/src/components/__tests__/AccountFormDialog.test.tsx` | Component | the switch |
| `Financial.Web/src/hooks/__tests__/useAdminAccounts.test.ts` | Unit | `toUpdateRequest` |
| `Financial.Web/src/pages/__tests__/AdminAccountsPage.test.tsx` | Component | create mapping |

| Test Function | Description | Criterion |
|---------------|-------------|-----------|
| `TurnItOnForOneCard_ReadsBackOn_AndLeavesTheOtherCardOff` | Update round trip; second card unchanged | 01, 03 |
| `CreateACardWithItOn_ReadsBackOn` | Create round trip | 01 |
| `ExistingCardsAndANewCard_HaveItOff` | Field omitted from the file and from the request | 02 |
| `TurnItOnForABank_Returns400_AndStaysOff` | 400 with the message | 04 |
| `TheFile_HoldsTheKeyOnlyWhileItIsOn_AndStaysAtVersion5` | Key written only while on | 06 |
| `PendingChargesAndZeroPercentTracking_ChangeIndependently` | Each option alone | 07 |
| `SetTracksPendingCharges_OnACard_LeavesTheZeroPercentOfferRule` | On and off, rule kept | 07 |
| `SetZeroPercentOffers_Null_KeepsTrackingPendingCharges` | The reverse | 07 |
| `SetTracksPendingCharges_OnANonCardTemplate_Throws` | Domain guard | 04 |
| `SetTracksPendingCharges_TemplateChangeAwayFromCard_ClearsIt` | Cleared on template change | 04 |
| `TracksPendingCharges_ForABank_ThrowsAndSavesNothing` | Create and update refused before save | 04 |
| `TracksPendingCharges_RoundTrips_AndIsOmittedWhenOff` | Identical bytes on and off | 06 |
| `Read_BankTrackingPendingCharges_Fails` | Invalid file refused | 04 |
| `turns it on/off without changing 0% tracking` | Switch to request, with its hint | 01, 07 |
| `is offered only for templates with statements, and sent off for the others` | Order in the Statement section, hidden for a bank | 05 |
| `asks before discarding a changed switch` | Unsaved changes | - |
| `creates a credit card that tracks pending charges` | Create mapping | 01 |
| `keeps a card tracking pending charges when deactivating it` | `toUpdateRequest` copies it | 01 |

Definition of Done items (lint, `npm run build`, coverage gates, UI review checklist for the dialog) apply as in `docs/rules/implementation.md`.
