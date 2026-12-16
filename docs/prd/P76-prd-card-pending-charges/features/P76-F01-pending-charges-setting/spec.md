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
| Request contract | `bool TracksPendingCharges { get; init; }` (not required, default false) on create and update; `required bool` on `AccountDTO` | `bool?` meaning "leave unchanged" | Matches `TracksZeroPercentOffers`. An update that omits it turns it off, so every web path that builds an update must send it (stage 2) |
| Storage | `bool? TracksPendingCharges` on the converter's `AccountRecord` with `JsonIgnore(WhenWritingNull)`; written as `true` when on, null otherwise; read applies the setter only when `true` | A nested record like the other settings; a non-nullable bool | One optional key, absent for every existing account, so existing files load and re-save byte-identical and the version stays 5 |
| Between the two stages | After stage 1 the web still sends updates without the field | Shipping both stages in one PR | Harmless: nothing can turn the setting on until stage 2, and stage 2 makes every path send it. One PR would exceed the 8-file limit |
| Control | Fluent `Switch` inside a `Field` with label and hint, placed directly above "Track 0% offers and part payments" | A checkbox | The section already uses a switch for the other tracking option (PRD updated to match) |

## 4. Component Overview

**Backend (stage 1)**

| File Path | New/Modified | Purpose | Key Responsibilities |
|-----------|--------------|---------|---------------------|
| `Financial.CashFlow.Domain/Entities/Account.cs` | Modified | The setting | `TracksPendingCharges`, `SetTracksPendingCharges`, message constant, clear in `ApplyCapabilityDefaults` |
| `Financial.CashFlow.Application/DTOs/AccountCreateDTO.cs` | Modified | Create request | `TracksPendingCharges` |
| `Financial.CashFlow.Application/DTOs/AccountUpdateDTO.cs` | Modified | Update request | `TracksPendingCharges` |
| `Financial.CashFlow.Application/DTOs/AccountDTO.cs` | Modified | Read model | `required bool TracksPendingCharges` |
| `Financial.CashFlow.Application/Services/AccountAdminService.cs` | Modified | Validate and apply | Helper, call in `CreateAsync` and `UpdateAsync` |
| `Financial.CashFlow.Application/Services/AccountQueryService.cs` | Modified | Mapping | `ToAccountDto` maps the setting |
| `Financial.CashFlow.Infrastructure/Persistence/AccountJsonConverter.cs` | Modified | Storage | Optional record field, read and write |

Also in stage 1, not counted as code files: `Tests/Financial.Api.Tests/Contract/openapi-v1.snapshot.json`, the generated `Financial.Web/src/api/generated/openapi.ts`, and the web test fixtures that build a full `AccountDto` (`Financial.Web/src/test/account.ts` and any test object `tsc -b` reports), which gain `tracksPendingCharges: false` so the web build stays green.

**Frontend (stage 2)**

| File Path | New/Modified | Purpose | Key Responsibilities |
|-----------|--------------|---------|---------------------|
| `Financial.Web/src/components/AccountFormDialog.tsx` | Modified | The switch | Form value, default false, mapping from the account, dirty tracking (`FORM_FIELDS`), switch with hint, value in the submitted request (false when the template has no statements) |
| `Financial.Web/src/pages/AdminAccountsPage.tsx` | Modified | Create mapping | Pass `tracksPendingCharges` from the form request to `createAccount` |
| `Financial.Web/src/hooks/useAdminAccounts.ts` | Modified | Other update paths | `toUpdateRequest` copies the setting so deactivate and reactivate don't drop it |

Docs in stage 2: `context.md` where it lists the card settings; the PRD's F01 boxes ticked in their own commit.

**UI states (stage 2):** the switch has no validation or error state of its own in F01. Initial: off for a new account, the stored value when editing. Loading, saving, server error, disabled and unsaved-changes behaviour are the dialog's existing ones; changing the switch marks the form dirty. Hidden when the selected template has no statements, and its value is then sent as false. Accessible name comes from the `Field` label "Track pending charges"; hint text: "Lets you mark a charge as pending until you have checked it with the card provider."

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

| Test File | Test Type | Target | Stage |
|-----------|-----------|--------|-------|
| `Tests/Financial.CashFlow.Domain.Tests/Entities/AccountTests.cs` | Unit | `Account` | 1 |
| `Tests/Financial.CashFlow.Application.Tests/Services/AccountAdminServiceTests.cs` | Unit | create and update | 1 |
| `Tests/Financial.CashFlow.Application.Tests/Services/AccountQueryServiceTests.cs` | Unit | `ToAccountDto` | 1 |
| `Tests/Financial.CashFlow.Infrastructure.Tests/Persistence/AccountJsonConverterTests.cs` | Unit | storage | 1 |
| `Tests/Financial.Api.Tests/Contract/OpenApiContractTests` (snapshot) | Contract | wire format | 1 |
| `Financial.Web/src/components/__tests__/AccountFormDialog.test.tsx` | Component | the switch | 2 |
| `Financial.Web/src/hooks/__tests__/useAdminAccounts.test.ts` | Unit | `toUpdateRequest` | 2 |
| `Financial.Web/src/pages/__tests__/AdminAccountsPage.test.tsx` | Component | create mapping | 2 |

| Test Function | Description | Criterion |
|---------------|-------------|-----------|
| `SetTracksPendingCharges_OnACard_TracksPendingCharges` | On for a card reads back on | 01 |
| `Create_ACard_DoesNotTrackPendingCharges` | New card is off | 02 |
| `SetTracksPendingCharges_OnANonCardTemplate_Throws` | Bank account refused with the message | 04 |
| `SetTracksPendingCharges_False_OnANonCardTemplate_IsAllowed` | Off never throws | 04 |
| `ChangeSetup_AwayFromACard_StopsTrackingPendingCharges` | Cleared on template change | 04 |
| `SetTracksPendingCharges_LeavesZeroPercentOffersAlone` and the reverse | Each tracking option changes without the other | 07 |
| `CreateAsync_WithTracksPendingCharges_SavesAndReturnsIt` | Create round trip | 01 |
| `CreateAsync_WithoutTracksPendingCharges_IsOff` | Default | 02 |
| `UpdateAsync_TurnsPendingChargesOnAndOff` | Update round trip, both directions | 01 |
| `UpdateAsync_OnOneCard_LeavesOtherCardsAlone` | Second card unchanged | 03 |
| `CreateAsync_TracksPendingChargesOnABank_Throws` / `UpdateAsync_…` | Refused before save, repository not saved | 04 |
| `UpdateAsync_PendingChargesWithoutZeroPercentTracking_Saves` | Independent of 0% tracking | 07 |
| `GetAccounts_MapsTracksPendingCharges` | DTO mapping | 01 |
| `Read_WithoutTracksPendingCharges_IsOff` | Version 5 file without the key | 06 |
| `Write_WhenOff_OmitsTracksPendingCharges` | Key absent | 06 |
| `RoundTrip_WhenOn_KeepsTracksPendingCharges` | Key written as true and read back | 06 |
| `shows the pending charges switch only for templates with statements` | Card: shown above the 0% switch; bank: absent | 05 |
| `submits tracksPendingCharges from the switch` | On → true in the request; off → false | 01 |
| `loads the stored pending charges setting when editing` | Switch reflects the account | 01 |
| `marks the form dirty when the pending charges switch changes` | Unsaved-changes behaviour | 05 |
| `submits pending charges independently of 0% tracking` | Each switch alone | 07 |
| `keeps tracksPendingCharges when deactivating an account` | `toUpdateRequest` copies it | 01 |
| `passes tracksPendingCharges when creating an account` | Create mapping | 01 |

Criterion 03 and the "every existing card is off" half of 02 are also covered by the persistence tests (no key → off). Definition of Done items (lint, `npm run build`, coverage gates, UI review checklist for the dialog) apply per stage as in `docs/rules/implementation.md`.
