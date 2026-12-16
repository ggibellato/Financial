# Spec: Refund Applications

**Complexity:** complex

## 1. Technical Overview

**What:** On a tracked card, the user chooses where a refund goes: closed statements, 0% offers, new purchases or card
credit, from an editable suggestion. The choice is stored on the refund. F03's payment order applies it on the refund
date, so the statements, the offers, "What you owe today" and the payment-due banner follow it. A refund with no choice
works as today.

**Why:** The provider decides where a refund goes, and it isn't always the purchase it refunds: PayPal used two SHEIN
refunds to pay the Backmarket offer. Today a refund can only reduce its own statement, so a refund that cancels an older
debt leaves "£60 due in 3 days" on a card that owes nothing.

**Scope:**
- Included: everything in §4, in four PRs. The first one fixes three gaps in F03's figures that F05 depends on.
- Excluded: "Apply refund" from the "All transactions" tab; refunds on untracked cards; refunds on statements marked paid
  before tracking started; the investment snapshot suggestion, which sums a card month's charges and isn't a balance; any
  data version change (§6).

**PRD traceability:** Consumes (F02 tracking and offers, F03 payment order) → §3 "Walk" and "Suggestion"; Provides → §3
"Stored choice" and §6; Capabilities → §3; Experience → §3 web rows and §4 stage 3; Error Handling → §5; Section 9
`P74-F05-refund-applications-01` to `-15`, `P74-F03-part-payments-23` and the cross-feature criterion that names F05 → §7.

**Decisions taken with the user (2026-12-16, PRD review #1688):** a refund with no choice works as today; leaving a
refund not applied raises the card's total owed everywhere; a refund lowers what a closed statement asks for, never its
minimum; excess becomes card credit with "Check refund"; a purchase with a refund applied is protected; changing a
refund's amount, date or card clears the choice; left-over money pays "Earlier statements" before becoming credit; the
panel is its own component and saves everything at once; three stages after the first small PR. Decided later, during
stage 1: "Excluding pending" (P76 F03) leaves out the part of a refund applied to a pending 0% purchase together with
that purchase.

**Assumptions to check with the user:**
1. The first PR also fixes two gaps found while writing this spec, both reproduced with a failing test before the fix: the calendar event of a tracked card takes its amount from the pre-F03 ledger, which ignores part
   payments, offers and minimums; and "Refund credit to bank" on a tracked card checks the credit against that same
   ledger, so credit from an overpayment can be refused.
2. Turning tracking off with a decided refund gets its own message, because F02's says "0% offers or part payments".
3. Several refunds on the same day are applied in a fixed order (by id), as payments already are.
4. A refund moved to another statement keeps its choice: the move changes only where it counts for categories.
5. Changing the card of a 0% purchase that a refund is applied to is refused, like deleting it.
6. The panel doesn't open by itself when only a refund's description or category was changed.

## 2. Architecture Impact

Inside the CashFlow bounded context. Domain owns the stored choice, its rules, the walk and the suggestion; Application
adds one service and its DTOs; the API adds one resource under an expense; the web adds one panel. No new project or
dependency. Domain learns nothing of storage: the resolver writes the property as it does for every other expense field.

```mermaid
graph TD
    U[User] --> P["RefundApplicationPanel"]
    P --> E["GET, PUT, DELETE expenses/{id}/refund-application"]
    E --> S["CardRefundService"]
    S --> G["CardRefundSuggestion"]
    G --> O["CardPaymentOrder (F03)"]
    S --> X["Expense.DecideRefund and ClearRefundChoice"]
    X --> O
    X --> B["AccountBalanceRule: total owed"]
    O --> F["Statements, offers, breakdown, banner"]
    B --> F
```

Order: first PR → stage 1 → stage 2 → stage 3. `main` can be deployed after each: until stage 2 no choice can be made, so
every refund works as today.

P76 F02 (pending charges) changes `Expense`, `ExpenseService`, `useExpenseForm`, the card grid and `AccountScreenPage`.
The stages here start after it merges.

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Earlier statements | In the walk, money left after closed statements, offers and new purchases pays the pre-tracking shortfalls, oldest first, before it becomes credit. A payment line of kind `EarlierStatements` tells the toast: "£15.00 to earlier statements". A shortfall counts only from the day that statement's payment is compared with its charges, so a payment dated before it stays credit until then | Clear them only when every other balance is 0.00 | PRD payment order step 4. It follows steps 1 to 3, so nothing else is paid later because of it |
| Calendar amount | For a tracked card, `GetAmountDueForPeriod` reads the payment order: a closed statement gives its remaining required amount, an open one its standard balance so far, and there is no event (null) when that is 0.00. Untracked cards keep the ledger. Limit: the calendar syncs only after an edit or a manual sync, so once a statement closes its event keeps the earlier amount until then, and a month with only 0% offers has no event for its minimum yet | No event until the statement closes | User decision 2026-12-16. The calendar already takes its due date from the payment order, so the amount was the only part left on the ledger; an open statement had an event before, and nothing runs a sync when it closes |
| Credit refund check | For a tracked card, "had enough credit on that date" compares the refund with the card's credit balance on that date. Untracked cards keep the ledger check. Limit: when a refund was moved by hand to a later statement, sending its credit to a bank makes the current statement ask for that amount until the later one closes | The payment order's credit on that date | F05 can create credit that the ledger doesn't see. The balance equals the payment order's credit when nothing is owed, and also counts a refund on a statement still open, which becomes credit in the order only when the statement closes and which the ledger check accepted |
| Stored choice | `Expense.RefundTargets`: an optional list. Absent = not decided; empty = not applied; otherwise one entry per target with its amount | A status field plus a list | The status follows from the list, so nothing derivable is stored |
| Target | `RefundTarget` value object: a 0% purchase (by charge id), a statement (by month, closed or not) or card credit (neither), and an amount above 0.00 with at most two decimals. Each target appears once | Three subclasses | One JSON shape. A statement month covers both "closed statement" and "new purchases", which are the same thing before and after closing |
| Entity rules | `DecideRefund(targets)`: only an unpaid refund on a tracked, active card (an inactive card refuses every new entry; an earlier choice can still be removed), and the amounts add up to no more than the refund. `ClearRefundChoice()` is allowed on any refund. `UpdateDetails` clears the choice when the value, date or card changes | Check in the service | The entity stays valid on every path, as with offers |
| Balance | `ContributionTo` on the card returns the applied total for a decided refund, and the whole refund otherwise | Adjust the total in each service | Every balance (header, Accounts, month ends, breakdown) already goes through it |
| Walk | Refunds are events between the pre-tracking credit and the payments of the same day. Each target takes at most what it owes on that date; the excess, and the credit target, go to the walk's credit once every refund of that day has reached its targets. That credit is used the same day, in the payment order, so a statement it covers is Paid from the refund date. What a refund's credit (the credit target or the excess) pays on a closed statement that day lowers what it asks for, as a refund applied to it does ("Lower ask"). Credit already waiting is spent first on that date, so if any is left nothing is owed and the two never pay the same statement twice; other credit keeps its own rule. Accepted: an applied refund also makes card credit that is waiting pay what is owed on its date, as a payment does. A refund left not applied does nothing on its date. A decided refund is no longer an item of its own statement | Turn it into a payment | It must not count as paid, and it goes where the user said, not down the list |
| Lower ask | A closed statement keeps the total of refunds applied to it since it closed, directly or as refund credit. It asks for the larger of its standard balance less that total and its minimum, capped as today, less what was paid. `RequiredAmount` keeps the figure at closing; only `RemainingRequired` goes down | Lower `RequiredAmount` | The Required column must match the provider's statement |
| Check refund | `CardPaymentPicture` gains the figures of each refund that can be applied: its status, the part not applied (worked out from the choice) and the excess. Excess above 0.00 → "Check refund" | Store a flag | It depends on later edits, so it's worked out live |
| Suggestion | New `CardRefundSuggestion.For(refund, records)`: runs the walk as of the refund date (`CardPaymentOrder.JustBefore`) without this refund and without that day's payments and credit sent to a bank, but with the other refunds decided on that day, so two refunds are never suggested for the same money. Then it lists the targets that owe money. Exact-amount 0% purchase first, then the payment order; what is left goes to card credit. Two matching purchases → the one ending first | Suggest from today's figures | PRD: "on the refund date" |
| Exact amount | Compared with the purchase's amount, not with what it still owes. If payments already reduced it, it's suggested up to what it owes | Compare with what is owed | PRD |
| Same limits for suggesting and saving | The service checks the request against the same targets `CardRefundSuggestion` returns, with `CardRefundSuggestion.EnsureAllows`; `Expense.DecideRefund` checks the total and that no target is listed twice | A second calculation | One rule; a stale panel gets the same message |
| Refund status | `NotDecided`, `Applied`, `PartlyApplied`, `NotApplied`, `Check`. Null on untracked cards, on settled charges and on statements closed before tracking, where nothing can be applied | Work it out in the web | Business rule |
| Grid data | `AccountTransactionDTO` gains an optional `Refund` (status, amount not applied), filled only on a card's own rows | Put it on `ExpenseDTO` | The status needs the walk; `ExpenseDTO` is also returned by calls that don't run it |
| Excluding pending (stage 2) | In the run without pending charges, a decided refund's target that is a left-out purchase is left out too, with its amount, instead of becoming credit. The refund's other targets stay. The rule sits in `CardRecords.WithoutPendingCharges`, which uses a copy of the refund without those targets that `Expense` makes; the stored refund never changes. Until then only the statement amount uses that method and the total filters the records itself: the total now takes its expenses from there too, with the other records unchanged. Only a 0% purchase can be such a target: a refund applied to a statement month isn't tied to one purchase | Let it become credit, as after stage 1 | User decision 2026-12-16. Otherwise a closed statement that asks for £100.00 shows £0.00 when a pending £200.00 offer has its £200.00 refund applied. Accepted limit: a refund applied to "Not yet on a statement" isn't tied to one purchase, so when the purchase it paid is an ordinary pending one, the amount excluding pending can be too low once that statement closes |
| Purchase guards | `ExpenseService` refuses to delete a purchase that is a refund's target, remove its offer or change its card. Lowering its amount below what is covered is refused with the refund message when a refund is applied to it, and with F03's message otherwise | Let it become excess | PRD |
| Tracking off | `AccountAdminService` refuses while the card has a decided refund | Clear the choices | PRD |
| Service | New `ICardRefundService` / `CardRefundService`: get, apply, remove, with the usual spans and logs, then a calendar sync of the card when something was stored. Removing a choice that doesn't exist changes nothing. | Grow `ExpenseService` | Its own use case and dependencies |
| Panel | New `RefundApplicationPanel.tsx` and `useRefundApplication.ts`, in the page's form area. Table with Target, Still owes, Amount and Include, like "Suggest values". Reuses `NumberField`, the form panel styles, `LoadingState` and `ErrorState` | Extend `SuggestedValuesPanel` | That one saves row by row and is tied to snapshots |
| Opening | After a refund is saved on a tracked card's screen, when the saved refund is not decided: new refund, or amount, date or card changed. A charge typed or changed to a negative amount is a refund too. Also from the row action. Through the same unsaved-changes guard as every form | Always | PRD |
| Panel buttons | "Apply N suggestions" ("Apply 1 suggestion" for one; primary, disabled with no included row), "Leave not applied", "Decide later". With an earlier choice, "Remove choice" too, and "Decide later" reads "Close", as it does while loading and after a load error | One button and an empty selection | Three different outcomes |
| Panel states | Loading; load error with retry; ready; nothing owed (only the Card credit row); saving (fields disabled, progress); server error above the buttons with the amounts kept; stale figures → the message, then the new figures: rows the user edited keep their amounts, the others take the new suggestion. Edited and unsaved → the discard prompt, also on "Decide later" and "Close", whose names don't say that edits are lost | — | CLAUDE.md UI invariant 5 |
| Row texts | Target: "December statement", "Robert Dyas (0% until 5 Feb 2027)", "Not yet on a statement", "Card credit". A closed statement of another year adds the year. With several open statements, each adds its month: "Not yet on a statement (January 2027)". Amounts in the card's currency. A line above the table says that Still owes is the amount on the refund date, before this refund, because "What you owe today" can show another figure. Card credit shows the app's missing-value dash under Still owes | Codes | Same words as "What you owe today" |
| Status texts | A `Badge` after the description: "Not decided", "Applied", "Partly applied (£X not applied)", "Not applied", "Check refund" (warning colour with an icon) | Colour only | WCAG 1.4.1 |
| Inactive card | "Apply refund" on a refund with no choice is blocked, with the same reason as the row's Edit and Delete. A refund with a choice still opens, so the choice can be removed; applying there is refused by the API | Open it and let the API refuse | Nothing could be saved from that panel |
| Toast position | Every success toast shows at the top centre of the window (`position="top"` on the app's `Toaster`) | Bottom right, as before | User decision 2026-12-16: at the bottom it covered the buttons of the lowest row. On the account screen it covers no button at 375 px or on desktop; for 7 s it can cover part of the account header's text, and at 375 px the edge of the "Accounts" breadcrumb link, when the page is scrolled to the top. On Mensais at 375 px, scrolled to the top, it covers the top edge of "New bill" and "Reset all to Unset" for those 7 s |
| Announcements | Focus goes to the panel's heading when it opens and back to the row or the button that opened it when it closes; the result is a toast | — | Same as the other forms |

## 4. Component Overview

**First PR — Payment order gaps** (branch `fix/p74-f03-payment-order-gaps`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Domain/Rules/CardPaymentOrder.cs` | Modified | Walk | Left-over money pays earlier statements; new line kind |
| `Financial.CashFlow.Application/Services/CardStatementService.cs` | Modified | Calendar amount | Tracked cards from the payment order |
| `Financial.CashFlow.Application/Services/AccountTransferService.cs` | Modified | Credit refund | Tracked cards checked against their balance on the refund date |
| `Financial.Web/src/hooks/useRecordCardPaymentForm.ts` | Modified | Toast | "to earlier statements" |

Tests: `CardPaymentOrderTests`, `CardStatementServiceTests`, `CreditCardCalendarSyncServiceTests`,
`AccountTransferServiceTests`, `useRecordCardPaymentForm.test.ts`. Four code files. Ticks `P74-F03-part-payments-23`.

**Stage 1 — Rules and storage** (branch `feat/p74-f05-refund-rules`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Domain/ValueObjects/RefundTarget.cs` | New | Target | Kinds, amount rule |
| `Financial.CashFlow.Domain/Entities/Transactions/Expense.cs` | Modified | Choice | `RefundTargets`, decide, clear, balance |
| `Financial.CashFlow.Domain/Rules/CardPaymentOrder.cs` | Modified | Walk | Refund events, lower ask, refund figures |
| `Financial.CashFlow.Domain/Rules/CardRefundSuggestion.cs` | New | Suggestion | Targets on the refund date, order, limits |
| `Financial.CashFlow.Infrastructure/Persistence/CashFlowTypeInfoResolver.cs` | Modified | Storage | Optional key, left out when absent |
| `Financial.CashFlow.Application/Services/ExpenseService.cs` | Modified | Guards | Protected purchase |
| `Financial.CashFlow.Application/Services/AccountAdminService.cs` | Modified | Guard | Tracking off |

Tests: `ExpenseTests`, `RefundTargetTests` (new), `CardPaymentOrderTests`, `CardRefundSuggestionTests` (new),
`CashFlowTypeInfoResolverTests`, `FailedSaveRollbackTests`, `ExpenseServiceTests`, `AccountAdminServiceTests`, and the shared
`TrackedCardScenario`. Seven code files.

**Stage 2 — API** (branch `feat/p74-f05-refund-api`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Application/DTOs/RefundApplicationDTO.cs` | New | Read contract | Refund, status, targets (§5) |
| `Financial.CashFlow.Application/DTOs/RefundApplicationUpdateDTO.cs` | New | Write contract | Targets and amounts |
| `Financial.CashFlow.Application/DTOs/AccountTransactionDTO.cs` | Modified | Grid row | Optional refund status |
| `Financial.CashFlow.Application/Interfaces/ICardRefundService.cs` | New | Service contract | Get, apply, remove |
| `Financial.CashFlow.Application/Services/CardRefundService.cs` | New | Use cases | Suggest, check, save, sync the calendar |
| `Financial.CashFlow.Application/Services/AccountQueryService.cs` | Modified | Mapping | Status of each refund row; "Excluding pending" leaves out refund targets that are pending purchases |
| `Financial.CashFlow.Domain/Entities/Transactions/Expense.cs` | Modified | Excluding pending, limits | A copy of a refund without given purchases; an inactive card refuses a new choice |
| `Financial.CashFlow.Application/DependencyInjection/CashFlowApplicationServiceCollectionExtensions.cs` | Modified | DI | Register the service |
| `Financial.Api/Controllers/ExpensesController.cs` | Modified | Endpoints | §5 |

Tests: `CardRefundServiceTests` (new), `AccountQueryServiceTests`, `ExpenseTests`, `CardRefundApplicationAcceptanceTests`
(new), plus the generated snapshot and `openapi.ts`. Nine code files, one over the limit since "Excluding pending" was
added; the user approved the overage on 2026-12-16.

**Stage 3 — Screen** (branch `feat/p74-f05-refund-panel`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Web/src/api/financialApiClient.ts` | Modified | Client | Get, apply, remove, and their types |
| `Financial.Web/src/hooks/useRefundApplication.ts` | New | Panel state | Load, edit, check, save, retry |
| `Financial.Web/src/components/RefundApplicationPanel.tsx` | New | Panel | Table, buttons, states |
| `Financial.Web/src/components/AccountTransactionsGrid.tsx` | Modified | Grid | Status badge, "Apply refund" action |
| `Financial.Web/src/hooks/useExpenseForm.ts` | Modified | After saving | Pass on the saved refund |
| `Financial.Web/src/hooks/useAccountActionForms.ts` | Modified | Opening | Open after a save or from the row; unsaved changes |
| `Financial.Web/src/pages/AccountScreenPage.tsx` | Modified | Wiring | Panel in the form area; refresh after saving |
| `Financial.Web/src/api/types.ts` | Modified | Types | Aliases for the DTOs |
| `Financial.Web/src/App.tsx` | Modified | Toasts | Shown at the top of the window |

Tests: the tests of each file above, and `RefundApplicationPanel.tsx` added to
`Financial.Web/stryker.components.config.json`. Nine code files, one over the limit since the toast position was added; the
user approved it on 2026-12-16. The row's four icons fit the column P76 F02 made for Confirm. The last commit ticks the F05
boxes and the cross-feature box.

## 5. API Contracts

All under `/api/v1/financial/expenses/{id}/refund-application`, with no authentication, as the rest of the API.

**GET** — the refund, its choice and the suggestion. 200 with `RefundApplicationDTO`:

| Field | Type | Description |
|---|---|---|
| `expenseId` | guid | The refund |
| `currency` | string | The card's currency |
| `refundAmount` | decimal | Positive |
| `status` | string | §3 "Refund status" |
| `notApplied` | decimal | The part left not applied; 0.00 when not decided |
| `targets` | array | In suggestion order |

Each target: `kind` (`Statement`, `Offer`, `NewPurchases`, `Credit`, as on the refund date), `year?`, `month?` (the statement), `chargeId?`,
`description?`, `offerEndDate?`, `owed?` (null for credit), `suggestedAmount` (0.00 when nothing is suggested there),
`appliedAmount?` (null when this target isn't in the choice). A target in the choice that owes nothing any more is still
listed, after the ones that owe money and before card credit, with `owed` and `suggestedAmount` 0.00.

```json
{
  "expenseId": "550e8400-e29b-41d4-a716-446655440000",
  "currency": "GBP",
  "refundAmount": 80.00,
  "status": "NotDecided",
  "notApplied": 0.00,
  "targets": [
    { "kind": "Statement", "year": 2026, "month": 12, "owed": 60.00, "suggestedAmount": 60.00 },
    { "kind": "Offer", "chargeId": "6f1e0000-0000-0000-0000-000000000001", "description": "Robert Dyas",
      "offerEndDate": "2027-02-05", "owed": 97.94, "suggestedAmount": 20.00 },
    { "kind": "Credit", "owed": null, "suggestedAmount": 0.00 }
  ]
}
```

Fields with no value are returned as null; the example leaves most of them out.

**PUT** — stores the choice. Body `{ "targets": [ { "kind", "year", "month", "chargeId", "amount" } ] }`; an empty list
leaves the refund not applied, and a body without `targets` is a 400. 200 with the new `RefundApplicationDTO`. `Statement` and
`NewPurchases` name the same target, a statement month, so either is accepted.

```json
{
  "targets": [
    { "kind": "Statement", "year": 2026, "month": 12, "amount": 60.00 },
    { "kind": "Offer", "chargeId": "6f1e0000-0000-0000-0000-000000000001", "amount": 15.00 }
  ]
}
```

**DELETE** — removes the choice. 200 with the new `RefundApplicationDTO`, `NotDecided`.

**Account transactions** — rows gain `refund`: `{ "status": "PartlyApplied", "notApplied": 5.00 }`, null when there is
nothing to apply.

**Errors**

| HTTP Status | When | Message |
|---|---|---|
| 400 | The expense isn't a refund on a tracked card, or its statement was closed before tracking | "Only a refund on a card that tracks part payments can be applied." |
| 400 | Amounts add up to more than the refund | "You can apply at most £X of this refund." |
| 400 | An amount is larger than the target owes | "<target> only owes £X." |
| 400 | An amount is 0 or negative, or has more than two decimals | "Enter an amount greater than 0, or untick the row." |
| 400 | A target isn't on the card, owes nothing on that date, or is listed twice | "This refund can't be applied there." |
| 400 | A target has an unknown kind, or lacks its month or its purchase | "This refund can't be applied there." |
| 400 | The month isn't from 1 to 12 | "The statement month is not a valid month." (existing message) |
| 400 | Applying on an inactive card | "Credit card '<card>' is inactive and cannot be used for new entries." (existing message) |
| 400 | Deleting a purchase a refund is applied to, removing its offer, changing its card or lowering it too far | "A refund is applied to this offer. Change the refund first." |
| 400 | Turning tracking off with a decided refund | "This card has refunds you've applied or left not applied. Remove those choices before turning tracking off." |
| 404 | No such expense | The existing not-found message |

When saving fails for another reason, the panel shows "The refund couldn't be applied. Try again." When
removing a choice fails that way, it shows "The refund's choice couldn't be removed. Try again." With errors on several
rows, the list at the top names the row before a message that doesn't: "December statement: Enter an amount greater than
0, or untick the row." When the panel can't load,
it shows the server's message, or "Couldn't load where this refund can go.", with "Try again".

## 6. Data Model

`data-cashflow.json`, each entry of `Expenses`:

| Key | Type | Present | Description |
|---|---|---|---|
| `RefundTargets` | array | Only when the user decided | Empty = left not applied |
| `RefundTargets[].ChargeId` | guid | 0% purchase only | The purchase |
| `RefundTargets[].StatementMonth` | date | Statement only | First day of the month |
| `RefundTargets[].Amount` | decimal | Always | Above 0.00 |

Neither `ChargeId` nor `StatementMonth` = card credit. No migration, and the version stays 5. A file without the key
loads every refund as not decided. Removing a choice leaves the entry as it was before it was made.

## 7. Testing Strategy

Tests follow the `testing-guide-Financial` skill. Dates come from a fixed `TimeProvider` or an explicit `today`.

| Test | Criterion | What | Asserts |
|---|---|---|---|
| `CardPaymentOrderTests.LeftOverMoney_PaysEarlierStatementsBeforeCredit_*` | F03-23 | £15.00 short; payment of £10.00, £15.00 and £20.00 left over; two short statements; next statement; refund after the payment | Shortfall, credit and payment line; asks for its whole balance |
| `CardStatementServiceTests.AmountDue_OnATrackedCard_*` | — | Part paid; minimum only; nothing asked for; statement still open | Remaining required; minimum; null; balance so far |
| `CreditCardCalendarSyncServiceTests.ResyncAsync_TrackedCard_EventFollowsWhatItsStatementAsksFor` | — | Minimum only, then a purchase, a part payment and the rest | Event created, changed twice, removed |
| `AccountTransferServiceTests.CreditRefund_OnATrackedCard_*` | — | Credit from an overpayment; a refund on an open statement; not enough on that date | Saved; saved; refused |
| `useRecordCardPaymentForm.test.ts` "says what went to earlier statements" | F03-23 | `EarlierStatements` line | Toast text |
| `CardRefundSuggestionTests.ExactOffer_IsFirst_*` | 01 | £192.99 refund and purchase; part paid; two matching purchases; purchase dated after the refund | Purchase first; capped; soonest ending; not offered |
| `CardRefundSuggestionTests.FollowsThePaymentOrder_*` | 02 | Two closed statements, two offers, new purchases, left over; payment on the same day | Order and amounts; payment not counted |
| `CardRefundApplicationAcceptanceTests.ApplyWayfairRefund` | 01 | Through the API | Offer Paid off, other figures unchanged |
| `CardRefundServiceTests.Apply_*`, `LeaveNotApplied_*` | 03 | Edited amounts; fewer targets; empty list | Stored as sent; status; category totals unchanged |
| `CardPaymentOrderTests.UndecidedRefund_WorksAsBefore` | 04 | Same card with and without F05's fields | Same picture |
| `CardRefundApplicationAcceptanceTests.NotApplied_RaisesTheTotalEverywhere` | 05 | Whole and part | Account, group, breakdown: same total, `addsUp` true |
| `CardRefundServiceTests.Apply_Rejects_*` | 06 | Each 400 of §5 | Message, nothing stored |
| `CardRefundServiceTests.Remove_*`; `AccountScreenPage.test.tsx` "applies a refund from its row" | 07 | Change, remove | New figures; no reload |
| `CardRefundServiceTests.Get_OnAnUntrackedCard_IsRefused`; `AccountTransactionsGrid.test.tsx` | 08 | Untracked card | 400; no action or badge |
| `CardPaymentOrderTests.RefundOnAClosedStatement_LowersWhatItAsks_*` | 09 | £30.00 and £98.00 of £100.00 with a £5.00 minimum and open offers; after a £20.00 payment; applied elsewhere; missed statement | £70.00; £5.00; £50.00; £100.00; minimum still asked |
| `CardPaymentOrderTests.RefundLeftNotApplied_*` | 03, 05 | Refund left not applied, with and without card credit waiting | Total higher by the whole refund; statements, offers and credit as without the refund |
| `CardPaymentOrderTests.RefundToCardCredit_*`, `RefundsOnTheSameDay_*` | — | Credit while a statement owes; credit before the next closing; several refunds on one day | Paid from the refund date; pays the next statement; no excess |
| `CardPaymentOrderTests.RefundToCardCredit_PayingAClosedStatement_*`, `ExcessRefund_PayingAClosedStatement_*`; `CardRefundApplicationAcceptanceTests.RefundSentToCardCredit_*` | 09 | Offers open, £5.00 minimum; before and after the due date; after a payment; with other credit | Same figures as a refund applied to the statement; header, statements, breakdown and banner agree |
| `CardPaymentOrderTests.RefundWhoseTargetOwesNothing_BecomesCreditAndDoesNotFail` | — | Purchase that isn't in the records, or is dated later; statement without records or closed before tracking | Credit, Check refund |
| `FailedSaveRollbackTests.UpdateExpenseAsync_RefusedAfterTheDetailsChanged_KeepsTheRefundAndItsChoice` | 12 | Update refused part-way | Amount and choice kept |
| `CardPaymentOrderTests.ExcessRefund_BecomesCredit` | 10 | Payment added with an earlier date | Credit, excess, lines add up |
| `ExpenseServiceTests.PurchaseWithARefundApplied_*` | 11 | Delete, remove the offer, change card, lower | Message, nothing changed |
| `ExpenseTests.UpdateDetails_ClearsTheRefundChoice_*` | 12 | Amount, date, card; description, category | Cleared; kept |
| `useAccountActionForms.test.ts` "opens Apply refund after" | 12 | New refund; changed amount; changed description; untracked card | Opens; opens; doesn't; doesn't |
| `AccountAdminServiceTests.TurnTrackingOff_WithADecidedRefund_IsRefused` | 13 | Applied; not applied; choice removed | Refused; refused; allowed |
| `CardRefundApplicationAcceptanceTests.RefundThatCancelsTheDebt` | 14 | £60.00 statement and refund | Nothing to pay in the breakdown and the banner |
| `AccountQueryServiceTests.ExcludingPending_LeavesOutARefundWithItsPendingPurchase_*` (stage 2) | — | Closed statement asking for £100.00 and a pending £200.00 offer: its £200.00 refund applied to it; a £150.00 refund split, £120.00 to the offer and £30.00 to the statement | Statement and total excluding pending £100.00; both £70.00. The stored choice is unchanged |
| `CardRefundApplicationAcceptanceTests.DecemberStatement2026` | 15 | The PRD's example, whole | Every figure in the criterion |
| `CashFlowTypeInfoResolverTests.RefundTargets_*` | — | Not decided, not applied, applied; file without the key | Key absent, empty, full; loads as not decided |
| `ExpenseTests.DecideRefund_*`, `RefundTargetTests` | — | Bank expense, purchase, untracked card, too much, twice the same target | Refused |
| `RefundApplicationPanel.test.tsx`, `useRefundApplication.test.ts` | 01, 03, 06, 07 | Every state and text of §3 and §5 | Texts, disabled fields, kept amounts, focus |

**Cross-feature criterion:** "A refund application from F05 reduces its targets in F03 on the refund date; the part left
not applied reduces none of F03's statements or offers" → `CardPaymentOrderTests.DecidedRefund_ReducesOnlyItsTargets_OnItsDate`.

**Generated check:** stage 1 repeats the check F04's verifier used: many generated cards, now with decided refunds, whose
breakdown lines always add up to the total owed. The generator isn't committed; the PR describes what it checked.

**Checked in the browser** on a copy of `data/dev/data-cashflow.json`, with `ui-reviewer` and every item of
`docs/ui/review-checklist.md`: 375 px, 400 % zoom, keyboard, dark theme, a refund with one and with six targets.
