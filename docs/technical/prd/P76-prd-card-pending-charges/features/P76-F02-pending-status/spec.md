# Technical Spec: P76-F02 Pending Status on a Charge

Complexity: medium.

## 1. Technical Overview

**What:** A card charge can be pending or confirmed. The status is stored on the expense, set from the expense form, shown as a tag in both transaction grids, and cleared from the form or by a "Confirm" row action. A card's "Track pending charges" switch can't be turned off while the card has pending charges.

**Why:** F03 needs each charge's status to work out the "Excluding pending" amounts. F02 itself changes no amount.

**Scope**

Included:
- Domain: the status on `Expense`, its rules, and confirming.
- Persistence: an optional key on the expense, written only when pending. Data version stays 5.
- Application and API: the status on expense create, update and read; a confirm endpoint; the turn-off guard and the fact the dialog needs for it.
- Web: form checkbox, shared tags in both grids, "Confirm" row action, refusal in the account dialog.

Excluded:
- The "Excluding pending" amounts (F03), and any change to balances, statements, payments, category totals, tithe or calendar events.
- Confirming from the "All transactions" grid, confirming several charges at once, and filtering by status.

**PRD traceability:** Consumes `Account.TracksPendingCharges` (F01). Provides `Expense.IsPending` and `ExpenseDTO.IsPending` to F03. Capabilities → §3, §5, §6; Experience → §4; Error Handling → §5; Section 9 criteria 01-16 → §7.

## 2. Architecture Impact

Domain (`Expense`) ← Application (`ExpenseService`, `AccountAdminService`, `AccountQueryService`, DTOs) ← Infrastructure (`CashFlowTypeInfoResolver`); Presentation adds one controller action and the React changes. Domain learns nothing about storage: the resolver writes the entity's property through reflection, as for every other expense field. Only the CashFlow context is touched.

```mermaid
graph TD
    A[User] --> B[ExpenseForm]
    A --> C["Confirm row action"]
    A --> D[AccountFormDialog]
    B --> E["POST or PUT expenses"]
    C --> F["POST expenses/{id}/confirm"]
    D --> G["PUT accounts/{id}"]
    E --> H[ExpenseService]
    F --> H
    G --> I[AccountAdminService]
    H --> J["Expense.SetPending and Expense.Confirm"]
    H --> K["data-cashflow.json"]
    I --> L["Any pending charge on the card?"]
    H --> M["ExpenseDTO.IsPending"]
    M --> N["Tags in both grids"]
```

## 3. Technical Decisions

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|----------|----------------|----------------------|-----------|
| Shape | `bool IsPending` on `Expense`, with `SetPending(bool)` and `Confirm()` | A new value of `ExpensePaymentStatus` | Payment status is derived (bank, card, settled) and read by every balance rule; pending is independent of it and must not change them |
| Entity rule | A charge may be pending only when it has a card, no bank and a positive value (a pot withdrawal's card charge too, since 2026-12-18) ("Only an unpaid card charge can be pending."), and the card tracks pending charges ("This card doesn't track pending charges."). Checked by `SetPending(true)` and by `UpdateDetails` when the expense is pending, with the new card and value | Checking in the service | Same shape as `EnsureOfferFits`; the entity stays valid on every path |
| Paid statement | `ExpenseService.UpdateExpenseAsync` refuses the change from confirmed to pending when the charge is on a paid statement ("A charge on a paid statement can't be pending."). A charge already pending there may stay so. Creating on a paid statement is already refused | In the entity | The paid state belongs to `CardStatement`, which the entity doesn't see |
| Update order | When the request is not pending, the status is cleared before `UpdateDetails`; when it is, `SetPending(true)` runs after it | One call after | Lets a pending charge be confirmed and changed in one save without tripping the entity rule. A failure inside `ApplyAndSaveAsync` already restores the stored data |
| Update contract | `bool IsPending` on create and update, default false, so an update that omits it confirms the charge | `bool?` meaning "leave unchanged" | Matches `TracksPendingCharges` and `OfferEndDate`. The expense form is the only caller of both endpoints |
| Confirm | `POST expenses/{id}/confirm`, no body, returns the `ExpenseDTO`. `Expense.Confirm()` refuses a charge that isn't pending ("This charge is not pending.") and an inactive card (existing `EnsureCardIsActive` message). No paid-statement check and no calendar notification | `PUT` with the whole expense | `PUT` is refused on a paid statement when locked fields differ and would need the full record from the grid. No amount changes, so the calendar has nothing to update |
| Storage | `OmitWhenNull` in `CashFlowTypeInfoResolver` only drops nulls, so the resolver gets a second set, properties omitted when false, holding `Expense.IsPending` | A nullable bool | No meaningless third state; confirmed charges are written exactly as today |
| Turn-off guard | `AccountAdminService.UpdateAsync` refuses before the save when the request turns tracking off and any expense on the card is pending | Confirming them automatically | PRD rule. A template change can't bypass it: `EnsureSetupCanChange` refuses one once the account has transactions |
| Telling the dialog | `AccountDTO` gains `required bool HasPendingCharges`, filled as `HasZeroPercentOfferCharges` is: one pass over the expenses for the list | Letting the server refuse on save | The switch can refuse at once, as the 0% switch does |
| Dialog refusal | The switch stays on and shows the message; any later change in the dialog clears it | The 0% switch's flag, which never clears | Avoids a stale error (F01 UI review) |
| Tags | A new `ChargeDescription` component: truncated text, then "Pending" and "0% until <date>" badges. Replaces `DescriptionWithOffer`, and is used by `AccountTransactionsGrid` and `MonthTransactionsGrid` | A second copy in the month grid | One place for both tags. The month grid gains the 0% tag, which it lacks today |
| Tag look | `Badge appearance="outline"`; "Pending" uses `color="warning"` with `colorStatusWarningForeground1` text, the 0% tag keeps `informative` | Same colour for both | The text carries the meaning; colour only helps tell them apart. Fluent's own yellow text is below 4.5:1 on hovered and linked rows in light, and the ADR-005 `Foreground3` is 4.47:1 on a hovered dark row; `Foreground1` passes on every row |
| Confirm on the row | `IconAction` with a checkmark icon, first in the row's actions, shown when the row's expense is pending and the account is active, whatever `canEdit` says. A `useConfirmCharge` hook holds the running charge id and the error; one confirm runs at a time | Reusing `useConfirmedDelete` | That hook is built around a dialog; this action has none |
| Four icons on a pending row | Confirm, Move, Edit and Delete stay direct icons, recorded as an exception in `docs/ui/forms-data-and-visualisations.md` | The guide's "More actions" menu at four actions | User decision, 2026-12-16: Confirm is temporary, and Move and Delete keep their place on every row |
| Open forms | "Confirm" runs through `guardChange`, which prompts when a form is dirty and closes open forms | Closing only that charge's form | Already the rule for every other change on the page |
| Delivery | One PR, about 23 code files | Four PRs of at most 8 | User decision, 2026-12-16 |

## 4. Component Overview

**Backend (11)**

| File Path | New/Modified | Purpose | Key Responsibilities |
|-----------|--------------|---------|---------------------|
| `Financial.CashFlow.Domain/Entities/Transactions/Expense.cs` | Modified | Status | `IsPending`, `SetPending`, `Confirm`, rule and messages, check in `UpdateDetails` |
| `Financial.CashFlow.Infrastructure/Persistence/CashFlowTypeInfoResolver.cs` | Modified | Storage | Omit `IsPending` when false |
| `Financial.CashFlow.Application/DTOs/ExpenseCreateDTO.cs` | Modified | Create request | `IsPending` |
| `Financial.CashFlow.Application/DTOs/ExpenseUpdateDTO.cs` | Modified | Update request | `IsPending` |
| `Financial.CashFlow.Application/DTOs/ExpenseDTO.cs` | Modified | Read model | `required bool IsPending` |
| `Financial.CashFlow.Application/DTOs/AccountDTO.cs` | Modified | Read model | `required bool HasPendingCharges` |
| `Financial.CashFlow.Application/Interfaces/IExpenseService.cs` | Modified | Contract | `ConfirmExpenseAsync` |
| `Financial.CashFlow.Application/Services/ExpenseService.cs` | Modified | Use cases | Create, update, confirm, paid-statement rule, mapping |
| `Financial.CashFlow.Application/Services/AccountAdminService.cs` | Modified | Guard | Refuse turning tracking off |
| `Financial.CashFlow.Application/Services/AccountQueryService.cs` | Modified | Mapping | `HasPendingCharges` |
| `Financial.Api/Controllers/ExpensesController.cs` | Modified | Endpoint | `POST {id}/confirm` |

**Frontend (12)**

| File Path | New/Modified | Purpose | Key Responsibilities |
|-----------|--------------|---------|---------------------|
| `Financial.Web/src/api/financialApiClient.ts` | Modified | Client | `confirmExpense` |
| `Financial.Web/src/hooks/formSettings.ts` | Modified | Card settings | `tracksPendingCharges` on `LockedCard` |
| `Financial.Web/src/hooks/useAccountActionForms.ts` | Modified | Card settings | Fill it from the card's account |
| `Financial.Web/src/hooks/useExpenseForm.ts` | Modified | Form state | Value, load on edit, reset after a kept-open save, dirty tracking, payload |
| `Financial.Web/src/components/ExpenseForm.tsx` | Modified | Checkbox | "Pending", above "0% offer" |
| `Financial.Web/src/components/ChargeDescription.tsx` | New | Tags | Description with both badges |
| `Financial.Web/src/components/AccountTransactionsGrid.tsx` | Modified | Card grid | Use the tags; "Confirm" action; column width |
| `Financial.Web/src/components/MonthTransactionsGrid.tsx` | Modified | Month grid | Use the tags |
| `Financial.Web/src/hooks/useConfirmCharge.ts` | New | Action state | Call, progress, error |
| `Financial.Web/src/pages/AccountScreenPage.tsx` | Modified | Wiring | Checkbox props, confirm, error above the grid, refresh, toast |
| `Financial.Web/src/components/AccountFormDialog.tsx` | Modified | Refusal | Keep the switch on with the message |
| `Financial.Web/src/styles/data-table.css` | Modified | Width | Actions column for four icons on a card that tracks pending charges |

Not counted as code files: the OpenAPI snapshot, `src/api/generated/openapi.ts`, and test fixtures that build a full expense or account. `ChargeDescription.tsx` is added to `Financial.Web/stryker.components.config.json`.

Docs: `context.md` line on pending charges updated; the PRD's F02 boxes ticked in their own commit, with the cross-feature box on the data file ending identical, which F01 and F02 complete together.

**UI states**

| State | Form checkbox | Confirm action | Account switch |
|---|---|---|---|
| Initial | Off for a new charge, the stored value on edit | Shown on pending rows | Stored value |
| Hidden | Card doesn't track pending charges, refund, bank expense, or locked by a paid statement | Confirmed rows, inactive card, "All transactions" | Template without statements |
| Saving | Form's existing disabled fieldset | Spinner, "Confirming <row name>"; other Confirm buttons unavailable; that row's Edit is unavailable until the refreshed rows arrive, so a save can't put the charge back to pending | Dialog's existing |
| Success | Existing toast | Tag and action disappear, toast "Charge confirmed" | Existing toast |
| Error | Server message in the form's existing alert | `ActionErrorAlert` above the grid; cleared by the next attempt, or once the screen shows other rows or another tab | Message under the switch; cleared by the next change |
| Unsaved changes | Part of the form's dirty tracking | "Discard unsaved changes?" first | Existing |

**Accessibility:** the action's name is "Confirm <row name>". After success its button is gone, so focus moves to another action in that row or, failing that, the Transactions heading, never to the page body. The tags are text. Grid rows keep one-line descriptions with wrapping badges, as the 0% tag does today. Checked at desktop and 375px widths, in light and dark.

## 5. API Contracts

**Create and update:** `POST /api/v1/financial/expenses`, `PUT /api/v1/financial/expenses/{id}`

| Field | Type | Required | Description |
|-------|------|----------|-------------|
| `isPending` | `bool` | No | Default false. Omitting it on an update confirms the charge |

```json
{
  "date": "2026-12-06",
  "description": "Train tickets",
  "value": 50.00,
  "categoryId": "7a1e0000-0000-0000-0000-000000000201",
  "creditCardId": "7b1e0000-0000-0000-0000-000000000001",
  "countsAsTithe": true,
  "isPending": true
}
```

**Confirm:** `POST /api/v1/financial/expenses/{id}/confirm`, no body. 200 with the `ExpenseDTO`.

**Responses:** `ExpenseDTO.isPending` (`bool`, always present); `AccountDTO.hasPendingCharges` (`bool`, always present, false for accounts without statements).

**Errors**

| Condition | Status | Message |
|-----------|--------|---------|
| Pending on a card that doesn't track it | 400 | "This card doesn't track pending charges." |
| Pending on a bank expense or a refund | 400 | "Only an unpaid card charge can be pending." |
| Marking pending on a paid statement | 400 | "A charge on a paid statement can't be pending." |
| Confirming a charge that isn't pending | 400 | "This charge is not pending." |
| Confirming on an inactive card | 400 | The existing inactive-card message |
| Confirming an unknown expense | 404 | Existing |
| Turning tracking off with pending charges | 400 | "Confirm this card's pending charges before turning pending charges off." |

A pot withdrawal charge can't be updated through this endpoint at all (existing linked-operation refusal, 409). Since 2026-12-18 its pending status is set through the withdrawal's own request (`IsPending` on `PotWithdrawalRequestDTO`, echoed on `PotOperationDTO`), and a withdrawal locked by a paid statement or a card payment refuses a change of it with the existing locked-change message; "Confirm" on its card row works as for any charge.

## 6. Data Model

`data-cashflow.json`, each entry of `Expenses`:

| Key | Type | Present | Description |
|-----|------|---------|-------------|
| `IsPending` | `bool` | Only when `true` | The charge is not yet checked with the provider |

No migration; the version stays 5. A file without the key loads every charge as confirmed.

## 7. Testing Strategy

Follow the `testing-guide-Financial` skill. Each assertion sits at the lowest layer that proves it; acceptance tests go through the host.

| Test File | Type | Target |
|-----------|------|--------|
| `Tests/Financial.CashFlow.Domain.Tests/Entities/ExpenseTests.cs` | Unit | Entity rules |
| `Tests/Financial.CashFlow.Application.Tests/Services/ExpenseServiceTests.cs` | Unit | Paid-statement rule, update order, confirm, failed spans |
| `Tests/Financial.CashFlow.Application.Tests/Services/AccountAdminServiceTests.cs` | Unit | Turn-off guard |
| `Tests/Financial.CashFlow.Infrastructure.Tests/Persistence/CashFlowTypeInfoResolverTests.cs` | Unit | Key written only when pending |
| `Tests/Financial.Api.Tests/Acceptance/CardPendingStatusAcceptanceTests.cs` | Integration | Criteria through the host |
| `OpenApiContractTests` | Contract | Wire format |
| Web: `ExpenseForm`, `useExpenseForm`, `useAccountActionForms`, `ChargeDescription`, `AccountTransactionsGrid`, `MonthTransactionsGrid`, `useConfirmCharge`, `AccountScreenPage`, `AccountFormDialog`, `financialApiClient` tests | Unit, page | UI behaviour |

| Criterion | Test |
|-----------|------|
| 01 | `CreateAPendingCharge_ReadsBackPending`; form test sends `isPending` |
| 02 | `PendingOnACardThatDoesNotTrackIt_Returns400`; form hides the checkbox |
| 03 | `ChargeDescription` shows "Pending" only when pending; one test per grid |
| 04 | Both tags together, one test per grid |
| 05 | `ConfirmAPendingCharge_ClearsTheStatus`; page test: one click, no dialog, tag gone, toast; not offered on confirmed rows |
| 06 | `UpdateWithoutPending_ConfirmsTheCharge`; form test unticks and sends false |
| 07 | `PendingCharge_FollowsTheClosingDay`: 5 December on December, 6 December on January |
| 08 | `MoveOrRedateAPendingCharge_KeepsItPending` |
| 09 | `MarkPendingOnAPaidStatement_Returns400`; `ConfirmOnAPaidStatement_Succeeds`; grid shows Confirm on a paid row |
| 10 | `PayAStatementWithAPendingCharge_KeepsItPending` |
| 11 | Domain theory: bank expense, refund; `SetPending_PotWithdrawalCharge_MarksIt` |
| 12 | `TheFile_HoldsTheKeyOnlyWhilePending_AndStaysAtVersion5` |
| 13 | `MarkingAndConfirming_ChangeNoFigure`: amount to pay, minimum payment, total owed, breakdown, category totals and tithe, for a tracked card, against literal values |
| 14 | `TurnTrackingOffWithAPendingCharge_Returns400_ThenSavesOnceConfirmed`; dialog keeps the switch on with the message, which clears on the next change |
| 15 | Page test: a failed confirm keeps the tag, shows the message and can be retried |
| 16 | `ConfirmOnAnInactiveCard_Returns400`; grid hides Confirm |
| Cross-feature: identical file | `TurnOn_MarkPending_ConfirmAll_TurnOff_LeavesTheFileIdentical` |

Also: a dirty form prompts before confirming; focus lands inside the page after confirming; the checkbox resets to off after a kept-open save.

Definition of Done items (Release build, lint, web build, coverage gates, UI review checklist for every touched view) apply as in `docs/rules/implementation.md`.
