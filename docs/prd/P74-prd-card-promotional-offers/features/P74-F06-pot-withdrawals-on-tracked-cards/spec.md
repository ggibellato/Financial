# Spec: Pot Withdrawals on Tracked Cards

**Complexity:** medium

## 1. Technical Overview

**What:** A card that tracks part payments can pay a pot withdrawal. F03's payment order says which payment covers the
withdrawal's statement, and the app then records the investment withdrawal into that payment's bank, as marking a
statement paid does on an untracked card. There is no button.

**Why:** F03 blocked pot withdrawals on tracked cards because their statements are never marked paid, so nothing recorded
the money coming from the investment and the "from Pots" amounts never cleared. The user wants tracked cards to behave
like the others (2026-12-17).

**Scope:**
- Included: everything in §4, in three PRs.
- Excluded: any change to untracked cards; "Settle pot withdrawals" on tracked cards; a note in the payment form before
  saving; a data version change or migration (§6).

**PRD traceability:** Consumes → §3 "Covering payment"; Provides and Capabilities → §3; Experience → §3 web rows; Error
Handling → §5; Section 9 `P74-F06-pot-withdrawals-01` to `-13` and the F06 cross-feature criterion → §7.

**Decisions taken with the user (2026-12-17):** tracked cards pay pot withdrawals like the others, with no settle button.
This replaces the decisions of 2026-12-15 in the F03 spec ("Fix after stage 6", both parts).

**Assumptions to check with the user:**
1. A withdrawal is covered by the first payment after which its statement owes nothing on that payment's date. Later
   purchases on the same open statement don't undo it.
2. A statement completed by a refund or card credit waits for the next payment on the card, which gives the bank and date.
3. Once recorded, only the description and category can change, as on a paid statement.
4. A change that makes the statement owe money again on the covering payment's date removes the recorded withdrawal.
5. The payment form shows no note before saving; only the success message names the pots amount.
6. A new purchase or withdrawal can still be added to a tracked statement that is already paid (F03's rule). On an
   untracked card this is refused.

## 2. Architecture Impact

Inside the CashFlow bounded context. Domain owns the rule "which payment covers which withdrawal", in the payment order.
Application compares the result with what is recorded and writes the difference through `ICashFlowRepository`, which
Application already declares, so Domain learns nothing of storage. Single responsibility: one class does the comparison and
every service that changes a card calls it. No new project, endpoint or dependency.

```mermaid
graph TD
    C["Payment, charge, refund or withdrawal saved"] --> S["Application service"]
    S --> R["CardInvestmentWithdrawals.Sync, in the same save"]
    R --> O["CardPaymentOrder: covered withdrawals"]
    R --> P["PotOperation.WithdrawFromInvestment"]
    P --> B["Bank entry from the pots"]
    B --> F["Bank balance, categories, from Pots amounts"]
```

Order: stage 1 → stage 2 → stage 3. `main` can be deployed after each. After stage 1, withdrawals already on a tracked
card work; after stage 2, new ones can be added.

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Covering payment | The walk in `CardPaymentOrder` notes, after each payment, every pot-withdrawal charge dated on or before it, on a statement that isn't closed before tracking, that isn't covered yet and whose statement owes nothing on that date. `CardPaymentPicture` returns them as pairs of charge and payment | Use the statement's Paid status | A paid status needs the statement to be closed and follows later purchases; this is fixed by the payments' dates and also works for a statement paid before it closes |
| Closed statement | Once closed, "owes nothing" counts every charge of the statement, as the walk does today; while open, only the charges dated on or before the payment | One rule for both | Same balance the payment order uses, so the two never disagree |
| Refund or credit | Not a payment, so it covers nothing. A statement it completes is covered at the next payment | Ask for a bank | The user wants no extra step |
| Recorded entry | The existing `PotOperation.WithdrawFromInvestment(bank, date)`: a negative bank expense in the Pots account's category, linked to the operation, reported in the statement's month | Work the entry out live | The bank's balance, reports and transactions read stored expenses; untracked cards store the same entry |
| Sync | New `CardInvestmentWithdrawals.Sync(repository, card, today)`, internal static like `CardStatementCreation`. For a tracked card it compares the covered pairs with the recorded entries on statements not closed before tracking, adds what is missing, deletes what is no longer covered, and replaces an entry whose bank, date, amount or statement month differs. An entry that already matches isn't touched. It does nothing on an untracked card | One call per kind of change | One rule, and running it twice changes nothing |
| When | Inside the `ApplyAndSaveAsync` of each change: payment added, edited, deleted; credit sent to a bank added or deleted; charge added, edited, deleted, moved (both cards when the card changes); refund applied or its choice removed; withdrawal added, edited, deleted; statement unmarked or unsettled (stage 2) | Only on payments | The entry never disagrees with the screen, and a failed save leaves nothing half done |
| Not a trigger | Due dates, minimum payments, confirming a pending charge, the card's settings | Sync there too | The first three don't change which payment covers a statement. After a closing-day change, the next save on the card syncs |
| Lock | A withdrawal whose investment withdrawal is recorded takes the same path as one on a paid statement: `RelabelLockedAsync`, and no delete. `ExpenseService.MoveToStatementAsync` refuses it too. On a tracked card the message is §5's | Let it change and sync | Same as untracked cards |
| "from Pots" amounts | `CardChargeFilter.PotLinkedOwed` and `PotLinkedOnStatement` leave out a charge whose operation has a bank entry | Leave out paid statements | One place feeds the header, the statements and the Accounts page |
| Allowing it | `PotWithdrawalValidator` drops the tracked-card check, `AccountActions` gives every card "Withdraw from pots", `AccountAdminService` drops the check when tracking is turned on, `CardStatementService` drops the one on unmarking and unsettling | Keep some | Each existed only because nothing recorded the money |
| Unmarking | Deletes the recorded entries as today, then syncs, because an existing payment or credit may already cover the reopened statement | Delete only | Keeps the sync rule |
| Payment result | `CardPaymentResultDTO` gains `PotsTaken`: the total of the withdrawals this payment covers, 0.00 when none. The toast uses it with the chosen bank's name | A list per pot | One short sentence |
| Form texts | Pending: "Investment withdrawal: Pending — taken when a payment covers the <month> statement". Locked on a tracked card, with no delete: "This withdrawal is paid. To change or delete it, first change or delete the card payment, or unmark the statement." | Two locked texts | The form doesn't know whether the statement was paid before tracking started; the text covers both |
| Existing records | No migration. The first save on the card after the deploy syncs it | A start-up step | A restart never changes data |

## 4. Component Overview

**Stage 1 — Record the withdrawal** (branch `feat/p74-f06-record-withdrawals`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Domain/Rules/CardPaymentOrder.cs` | Modified | Walk | Covered withdrawals and their payment |
| `Financial.CashFlow.Domain/Rules/CardChargeFilter.cs` | Modified | Amounts | "from Pots" without recorded withdrawals |
| `Financial.CashFlow.Application/Services/CardInvestmentWithdrawals.cs` | New | Sync | Compare, add, replace, delete |
| `Financial.CashFlow.Application/Services/AccountTransferService.cs` | Modified | Trigger | Payments and credit sent to a bank |
| `Financial.CashFlow.Application/Services/ExpenseService.cs` | Modified | Trigger, lock | Charges; refuse moving a paid withdrawal |
| `Financial.CashFlow.Application/Services/CardRefundService.cs` | Modified | Trigger | Refund choices |
| `Financial.CashFlow.Application/Services/PotsService.cs` | Modified | Trigger, lock | Withdrawals on the card |
| `Financial.Web/src/components/PotWithdrawalForm.tsx` | Modified | Texts | Pending and locked |

Tests: `CardPaymentOrderTests`, `CardChargeFilterTests`, `AccountTransferServiceTests`, `ExpenseServiceTests`,
`CardRefundServiceTests`, `PotsServiceTests`, `PotWithdrawalForm.test.tsx`. Eight code files, 15 in total.

**Stage 2 — Allow the withdrawal** (branch `feat/p74-f06-allow-withdrawals`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Domain/Rules/AccountActions.cs` | Modified | Action | "Withdraw from pots" on every card |
| `Financial.CashFlow.Application/Validation/PotWithdrawalValidator.cs` | Modified | Rule | Accept tracked cards |
| `Financial.CashFlow.Application/Services/PotsService.cs` | Modified | Clean-up | Stop passing the current card, which only that rule used |
| `Financial.CashFlow.Application/Services/AccountAdminService.cs` | Modified | Rule | Turning tracking on |
| `Financial.CashFlow.Application/Services/CardStatementService.cs` | Modified | Rule, trigger | Unmark and unsettle, then sync |
| `Financial.Web/src/hooks/usePotWithdrawalForm.ts` | Modified | Cards | Offer tracked cards |
| `Financial.Web/src/components/PotWithdrawalForm.tsx` | Modified | Text | The hint when no card can pay |
| `Financial.Web/src/components/CardStatementsTab.tsx` | Modified | Dialog | Unmark works as on other cards |

Tests: `AccountActionsTests`, `PotsServiceTests`, `AccountAdminServiceTests`, `CardStatementServiceTests`,
`CardZeroPercentOfferAcceptanceTests`, `PotWithdrawalForm.test.tsx`, `CardStatementsTab.test.tsx`. Eight code files,
15 in total.

**Stage 3 — Payment message and acceptance** (branch `feat/p74-f06-payment-message`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Application/DTOs/CardPaymentResultDTO.cs` | Modified | Contract | `PotsTaken` |
| `Financial.CashFlow.Application/Services/AccountTransferService.cs` | Modified | Result | Fill it from the payment order |
| `Financial.Web/src/hooks/useRecordCardPaymentForm.ts` | Modified | Toast | "£30.84 taken from pots into Barclays." |

Tests: `AccountTransferServiceTests`, `TrackedCardPotWithdrawalsAcceptanceTests` (new), `useRecordCardPaymentForm.test.ts`,
the generated snapshot and `openapi.ts`. Three code files. The last commit ticks the F06 boxes.

## 5. API Contracts

No new endpoint. `POST` and `PUT /api/v1/financial/accounts/card-payments` return one more field:

| Field | Type | Description |
|---|---|---|
| `potsTaken` | decimal | Total this payment took from the pots into its bank; 0.00 when none |

```json
{
  "transferId": "550e8400-e29b-41d4-a716-446655440000",
  "amount": 113.24,
  "lines": [{ "kind": "Statement", "year": 2026, "month": 12, "amount": 113.24 }],
  "potsTaken": 30.84
}
```

**Errors**

| HTTP Status | When | Message |
|---|---|---|
| 400 | Changing a locked field of, deleting or moving a withdrawal paid by a tracked card's payment | "This pot withdrawal is paid. Change or delete its card payment first." |
| 400 | The withdrawal's statement was marked paid before tracking started | The existing "Unmark the statement paid…" messages |
| 400 | The Pots account has no category when a payment covers a withdrawal | "Set a category on <Pots account> first." (existing message) |
| 400 | The covering payment's bank is now inactive and the entry has to be recorded again | The existing inactive-account message |

**Removed:** the 400s for a pot withdrawal on a tracked card, for turning tracking on with unpaid pot withdrawals, and for
unmarking or unsettling a statement with pot withdrawals on a tracked card.

## 6. Data Model

No new field, no migration, and the version stays 5. The recorded entry is the same `Expenses` record untracked cards
already write: negative `Value`, `PaymentSourceAccountId`, `OperationId`, `ReportingMonth`.

## 7. Testing Strategy

Tests follow the `testing-guide-Financial` skill. Dates come from a fixed `TimeProvider` or an explicit `today`.

| Test | Criterion | What | Asserts |
|---|---|---|---|
| `CardPaymentOrderTests.CoveredWithdrawals_*` | 02, 04, 06, 07 | Paid in full; in part; in two payments; before closing, then a later purchase; completed by a refund, by credit; statement closed before tracking; offers open | The covering payment, or none |
| `CardChargeFilterTests.PotLinked_LeavesOutRecordedWithdrawals_*` | 03 | Recorded and pending on the same card | Only the pending amount, in both figures |
| `AccountTransferServiceTests.CardPayment_RecordsThePotWithdrawals_*` | 02, 04, 12, 13 | Covering; partial; second bank; withdrawal paid before the feature, then any later payment; untracked card | One entry with bank, date, amount, category, month; none; Chase; the original payment's bank and date; nothing |
| `AccountTransferServiceTests.CardPaymentChanged_CorrectsThePotWithdrawals_*` | 05 | Deleted; lowered; bank; date; note only | Removed; removed; replaced; replaced; same entry id |
| `AccountTransferServiceTests.CardPayment_WithoutAPotsCategory_SavesNothing` | — | Pots account with no category | Message; payment and entry not saved |
| `ExpenseServiceTests.TrackedCharge_SyncsThePotWithdrawals_*` | 06, 12 | Purchase after the payment; purchase dated before it; delete; change of card | Kept; removed; recorded; both cards synced |
| `ExpenseServiceTests.MovePaidPotWithdrawal_IsRefused` | 08 | Move the charge | Message; nothing changed |
| `CardRefundServiceTests.RefundChoice_SyncsThePotWithdrawals_*` | 07 | Refund completes the statement, next payment; choice removed | None, then recorded; removed |
| `PotsServiceTests.PaidWithdrawalOnATrackedCard_*` | 08 | Relabel; change the amount; delete | Saved on both records; refused; refused |
| `PotsServiceTests.Withdraw_OnATrackedCard_*` | 01 | New; edited; card changed | Saved on the chosen statement |
| `AccountActionsTests` | 01 | Tracked card | Has "Withdraw from pots" |
| `AccountAdminServiceTests.TurnTrackingOn_WithUnpaidPotWithdrawals_IsAllowed` | 09 | Unpaid withdrawal | Saved |
| `CardStatementServiceTests.Unmark_TrackedCardWithPotWithdrawals_*`, `Unsettle_TrackedCard_*` | 10 | No payment; credit only; payment that covers it | Entries removed; removed; recorded again |
| `PotWithdrawalForm.test.tsx`, `CardStatementsTab.test.tsx` | 01, 08, 10 | Card list, pending and locked texts, unmark dialog | Texts; no delete |
| `useRecordCardPaymentForm.test.ts` | 11 | With and without pots | Toast texts |
| `TrackedCardPotWithdrawalsAcceptanceTests.PayPalDecember2026` | 02, 03, 12 | Through the API: £82.40 of purchases and withdrawals of £1.36 and £29.48, paid £113.24; the same on an untracked card | Bank −£82.40; "from Pots" 0.00 in December, January and February; pot balance unchanged; same bank and category totals on both cards |
| `TrackedCardPotWithdrawalsAcceptanceTests.TurnTrackingOnThenPay` | 09 | Through the API | Recorded by the next payment |

**Cross-feature criterion:** `CardPaymentOrderTests.CoveredWithdrawals_FollowRefundApplications`.

**Generated check:** the PR of stage 1 repeats F05's check over many generated cards, now with pot withdrawals: after any
sequence of changes, the recorded entries are exactly the covered ones, and a second sync changes nothing.

**Checked in the browser** on copies of `data/dev/data-cashflow.json` and the Investment example file, with `ui-reviewer`
and every item of `docs/ui/review-checklist.md`: withdraw from a tracked card, pay in part, pay the rest, delete the
payment; 375 px, keyboard, dark theme.
