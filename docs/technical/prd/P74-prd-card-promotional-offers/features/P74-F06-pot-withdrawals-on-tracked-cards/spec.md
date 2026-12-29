# Spec: Pot Withdrawals on Tracked Cards

> **Changed on 2026-12-29 (user decision).** Paying a card no longer writes the investment withdrawal (−X) on the paying bank: the user moves that money by hand, when they want, so the automatic entry made the bank balance wrong. Paying writes only the card payment, the same for every card, and clears the "from Pots" reminder. Current rules: `docs/baseline/10-domain-cashflow.md` §Withdrawals paid by card.

**Complexity:** medium

## 1. Technical Overview

**What:** A card that tracks part payments can pay a pot withdrawal. F03's payment order says which payment covers the
withdrawal's statement, and the app then records the investment withdrawal into that payment's bank, as marking a
statement paid does on an untracked card. There is no button.

**Why:** F03 blocked pot withdrawals on tracked cards because their statements are never marked paid, so nothing recorded
the money coming from the investment and the "from Pots" amounts never cleared. The user wants tracked cards to behave
like the others (2026-12-17).

**Scope:**
- Included: everything in §4, in two PRs.
- Excluded: any change to untracked cards; "Settle pot withdrawals" on tracked cards; a note about pots in the payment
  form or its success message; a data version change or migration (§6).

**PRD traceability:** Consumes → §3 "Covering payment"; Provides and Capabilities → §3; Experience → §3 web rows; Error
Handling → §5; Section 9 `P74-F06-pot-withdrawals-01` to `-12` and the F06 cross-feature criterion → §7.

**Decisions taken with the user (2026-12-17):** tracked cards pay pot withdrawals like the others, with no settle button.
This replaces the decisions of 2026-12-15 in the F03 spec ("Fix after stage 6", both parts).

**Choices accepted by the user (2026-12-17):**
1. A withdrawal is covered by the first payment after which its statement owes nothing on that payment's date. Later
   purchases on the same open statement don't undo it.
2. A statement completed by a refund or card credit waits for the next payment on the card, which gives the bank and date.
3. Once recorded, only the description and category can change, as on a paid statement.
4. A change that makes the statement owe money again on the covering payment's date removes the recorded withdrawal.
5. Neither the payment form nor its success message mentions the pots. The entry shows in the bank's transactions.
6. A new purchase or withdrawal can still be added to a tracked statement that is already paid (F03's rule). On an
   untracked card this is refused.

## 2. Architecture Impact

Inside the CashFlow bounded context. Domain owns both rules: which payment covers which withdrawal, in the payment
order, and which recorded entries to add or delete. Application writes the difference through `ICashFlowRepository`, which
it already declares, so Domain learns nothing of storage. Single responsibility: one class saves and syncs, and every
service that changes a card calls it. No new project, endpoint or dependency.

```mermaid
graph TD
    C["Payment, charge, refund or withdrawal saved"] --> S["Application service"]
    S --> R["CardInvestmentWithdrawals, in the same save"]
    R --> O["CardPaymentOrder: covered withdrawals"]
    R --> P["PotOperation.WithdrawFromInvestment"]
    P --> B["Bank entry from the pots"]
    B --> F["Bank balance, categories, from Pots amounts"]
```

Order: stage 1 → stage 2. `main` can be deployed after each. After stage 1, withdrawals already on a tracked
card work; after stage 2, new ones can be added.

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Covering payment | The walk in `CardPaymentOrder` notes, after each payment, every pot-withdrawal charge dated on or before it, on a statement that isn't closed before tracking, that isn't covered yet and whose existing `StatementState.OwedOn(payment.Date)` is 0. They go in that payment's `CardPaymentAllocation`, as `CoveredWithdrawals` | Use the statement's Paid status | A paid status needs the statement to be closed and follows later purchases; this is fixed by the payments' dates and also works for a statement paid before it closes. `OwedOn` already treats closed and open statements as the payment order does |
| Refund or credit | Not a payment, so it covers nothing. A statement it completes is covered at the next payment | Ask for a bank | The user wants no extra step |
| Recorded entry | The existing `PotOperation.WithdrawFromInvestment(bank, date)`: a negative bank expense in the Pots account's category, linked to the operation, reported in the statement's month | Work the entry out live | The bank's balance, reports and transactions read stored expenses; untracked cards store the same entry |
| Sync | Domain compares and Application writes. Next to `PotOperation.WithdrawFromInvestment`, a Domain rule takes the covered withdrawals and the card's operations on statements not closed before tracking, and returns the entries to add and to delete: missing, no longer covered, or with another bank or date (a delete and an add). Amount and statement month can't differ, because a recorded withdrawal is locked. `CardInvestmentWithdrawals`, internal static like `CardStatementCreation`, applies them. It does nothing on an untracked card or one with no pot withdrawals | Compare in Application | What makes an entry right stays in one layer, testable without a repository; running it twice changes nothing |
| When | `CardInvestmentWithdrawals.SaveAsync(repository, cards, today, change)` wraps `ApplyAndSaveAsync`: the change, then the sync of the cards it touches, in one save. Used for: payment added, edited, deleted; credit sent to a bank added or deleted; charge added, edited, deleted, moved (both cards when the card changes); refund applied or its choice removed; withdrawal added, edited, deleted; in stage 2, statement unmarked or unsettled and the card's settings saved | A sync call written in each save | The entry never disagrees with the screen, and a failed save leaves nothing half done |
| Not a trigger | Due dates, minimum payments, confirming a pending charge | Sync there too | They don't change which payment covers a statement |
| Lock | One rule on `PotOperation`: locked when its investment withdrawal is `Done` or its statement is paid, and which message applies. `PotsService` uses it to take `RelabelLockedAsync` and refuse a delete, and `ExpenseService.MoveToStatementAsync` to refuse the move. On a tracked card the message is §5's | Let it change and sync | Same as untracked cards |
| "from Pots" amounts | `CardChargeFilter.PotLinkedOwed` and `PotLinkedOnStatement` leave out a charge whose operation has a bank entry, looked up in a set of operation ids built once per call | Leave out paid statements | One place feeds the header, the statements and the Accounts page |
| Allowing it | `PotWithdrawalValidator` drops the tracked-card check, `AccountActions` gives every card "Withdraw from pots", `AccountAdminService` drops the check when tracking is turned on, `CardStatementService` drops the one on unmarking and unsettling | Keep some | Each existed only because nothing recorded the money |
| Unmarking | Deletes the recorded entries as today, then syncs, because an existing payment or credit may already cover the reopened statement | Delete only | Keeps the sync rule |
| Form texts | Pending: "Investment withdrawal: Pending — taken when a payment covers the <month> statement". Locked on a tracked card, with no delete: "This withdrawal is paid. To change or delete it, first change or delete the card payment, or unmark the statement." | Two locked texts | The form doesn't know whether the statement was paid before tracking started; the text covers both |
| Unmark dialog | On a tracked card: "This also removes N investment withdrawals, unless another payment on this card covers them." ("it" for one), and for a settled statement "This removes its N investment withdrawals, unless another payment on this card covers them." Decided by the user (2026-12-17) | The text of other cards | The same save can record the entry again, and a reopened statement may not be "Nothing due" |
| Existing records | No migration. The first save on the card after the deploy syncs it | A start-up step | A restart never changes data |

## 4. Component Overview

**Stage 1 — Record the withdrawal** (branch `feat/p74-f06-record-withdrawals`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Domain/Rules/CardPaymentOrder.cs` | Modified | Walk | Covered withdrawals and their payment |
| `Financial.CashFlow.Domain/Rules/PotOperation.cs` | Modified | Entries, lock | Entries to add and delete; one lock rule |
| `Financial.CashFlow.Domain/Rules/CardChargeFilter.cs` | Modified | Amounts | "from Pots" without recorded withdrawals |
| `Financial.CashFlow.Application/Services/CardInvestmentWithdrawals.cs` | New | Save and sync | Run the change, then write the entries to add and delete |
| `Financial.CashFlow.Application/Services/AccountTransferService.cs` | Modified | Trigger | Payments and credit sent to a bank |
| `Financial.CashFlow.Application/Services/ExpenseService.cs` | Modified | Trigger, lock | Charges; refuse moving a paid withdrawal |
| `Financial.CashFlow.Application/Services/CardRefundService.cs` | Modified | Trigger | Refund choices |
| `Financial.CashFlow.Application/Services/PotsService.cs` | Modified | Trigger, lock | Withdrawals on the card |
| `Financial.Web/src/components/PotWithdrawalForm.tsx` | Modified | Texts | Pending and locked on a tracked card |

Tests: `CardPaymentOrderTests`, `PotOperationTests`, `CardChargeFilterTests`, `AccountTransferServiceTests`,
`ExpenseServiceTests`, `CardRefundServiceTests`, `PotsServiceTests`, `PotWithdrawalForm.test.tsx`, and the shared seeding
helper `Tests/Financial.TestUtilities/TestPotWithdrawals.cs`. Nine code files, 18 in total, accepted by the user
(2026-12-17): the form said that a withdrawal on a tracked card isn't recorded, which stops being true in this stage.

**Stage 2 — Allow the withdrawal** (branch `feat/p74-f06-allow-withdrawals`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Domain/Rules/AccountActions.cs` | Modified | Action | "Withdraw from pots" on every card |
| `Financial.CashFlow.Application/Validation/PotWithdrawalValidator.cs` | Modified | Rule | Accept tracked cards |
| `Financial.CashFlow.Application/Services/PotsService.cs` | Modified | Clean-up | Stop passing the current card, which only that rule used |
| `Financial.CashFlow.Application/Services/AccountAdminService.cs` | Modified | Rule, trigger | Turning tracking on; sync after the settings are saved |
| `Financial.CashFlow.Application/Services/CardStatementService.cs` | Modified | Rule, trigger | Unmark and unsettle, then sync |
| `Financial.Web/src/hooks/usePotWithdrawalForm.ts` | Modified | Cards | Offer tracked cards |
| `Financial.Web/src/components/PotWithdrawalForm.tsx` | Modified | Text | The hint when no card can pay |
| `Financial.Web/src/components/CardStatementsTab.tsx` | Modified | Dialog | Unmark is confirmed, with the tracked-card text (§3) |

Tests: `AccountActionsTests`, `PotsServiceTests`, `AccountAdminServiceTests`, `CardStatementServiceTests`,
`CardZeroPercentOfferAcceptanceTests`, `PotWithdrawalForm.test.tsx`, `CardStatementsTab.test.tsx`,
`TrackedCardPotWithdrawalsAcceptanceTests` (new). Eight code files, 16 in total. The last commit ticks the F06 boxes.

## 5. API Contracts

No new endpoint and no new field, so the contract snapshot doesn't change.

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
| `PotOperationTests.InvestmentWithdrawalChanges_*`, `Lock_*` | 05, 08 | Missing; matching; other bank; other date; no longer covered. Recorded; on a paid statement; neither | The entries to add and delete, none when they match; locked or not, and which message |
| `CardChargeFilterTests.PotLinked_LeavesOutRecordedWithdrawals_*` | 03 | Recorded and pending on the same card | Only the pending amount, in both figures |
| `AccountTransferServiceTests.CardPayment_RecordsThePotWithdrawals_*` | 02, 04, 11, 12 | Covering; partial; second bank; withdrawal paid before the feature, then any later payment; untracked card | One entry with bank, date, amount, category, month; none; Chase; the original payment's bank and date; nothing |
| `AccountTransferServiceTests.CardPaymentChanged_CorrectsThePotWithdrawals_*` | 05 | Deleted; lowered; bank; date; note only | Removed; removed; replaced; replaced; same entry id |
| `AccountTransferServiceTests.CardPayment_WithoutAPotsCategory_SavesNothing` | — | Pots account with no category | Message; payment and entry not saved |
| `ExpenseServiceTests.TrackedCharge_SyncsThePotWithdrawals_*` | 06, 11 | Purchase after the payment; purchase dated before it; delete; change of card | Kept; removed; recorded; both cards synced |
| `ExpenseServiceTests.MovePaidPotWithdrawal_IsRefused` | 08 | Move the charge | Message; nothing changed |
| `CardRefundServiceTests.RefundChoice_SyncsThePotWithdrawals_*` | 07 | Refund completes the statement, next payment; choice removed | None, then recorded; removed |
| `PotsServiceTests.PaidWithdrawalOnATrackedCard_*` | 08 | Relabel; change the amount; delete | Saved on both records; refused; refused |
| `PotsServiceTests.Withdraw_OnATrackedCard_*` | 01 | New; edited; card changed | Saved on the chosen statement |
| `AccountActionsTests` | 01 | Tracked card | Has "Withdraw from pots" |
| `AccountAdminServiceTests.TurnTrackingOn_WithUnpaidPotWithdrawals_IsAllowed` | 09 | Unpaid withdrawal | Saved |
| `AccountAdminServiceTests.UpdateAsync_ClosingDayOfATrackedCard_KeepsOnlyTheEntriesItsPaymentStillCovers` | 05 | Same closing day; an earlier one, which the payment no longer covers | Same entry; removed, in one save |
| `CardStatementServiceTests.Unmark_TrackedCardWithPotWithdrawals_*`, `Unsettle_TrackedCard_*` | 10 | No payment; credit only; payment that covers it | Entries removed; removed; recorded again |
| `PotWithdrawalForm.test.tsx`, `CardStatementsTab.test.tsx` | 01, 08, 10 | Card list, pending and locked texts, unmark dialog | Texts; no delete |
| `TrackedCardPotWithdrawalsAcceptanceTests.PayPalDecember2026` | 02, 03, 11 | Through the API: £82.40 of purchases and withdrawals of £1.36 and £29.48, paid £113.24; the same on an untracked card | Bank −£82.40; "from Pots" 0.00 in December, January and February; pot balance unchanged; same bank and category totals on both cards |
| `TrackedCardPotWithdrawalsAcceptanceTests.TurnTrackingOnThenPay` | 09 | Through the API | Recorded by the next payment |

**Cross-feature criterion:** `CardPaymentOrderTests.CoveredWithdrawals_FollowRefundApplications`.

**Generated check:** the PR of stage 1 checks many generated cards with pot withdrawals, as F05's did (its generator wasn't
committed, so it is written again): after any sequence of changes, the recorded entries are exactly the covered ones, and a second sync changes nothing.

**Checked in the browser** on copies of `data/dev/data-cashflow.json` and the Investment example file, with `ui-reviewer`
and every item of `docs/ui/review-checklist.md`: withdraw from a tracked card, pay in part, pay the rest, delete the
payment; 375 px, keyboard, dark theme.
