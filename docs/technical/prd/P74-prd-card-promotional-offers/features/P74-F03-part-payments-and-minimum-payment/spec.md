# Spec: Part Payments and Minimum Payment

**Complexity:** complex

## 1. Technical Overview

**What:** On a card that tracks 0% offers and part payments (F02), the user records any number of payments from a bank,
each a new kind of card payment transfer not tied to a statement. Every figure is worked out live by one domain
calculator, the card payment order: each payment goes to the standard balance of closed statements (oldest first), then
to 0% offers (soonest end date first), then to purchases not yet on a closed statement, and the rest is card credit.
From that walk each statement gets its statement balance, standard balance, minimum payment (estimated from the card's
minimum payment rule, or typed from the provider's statement), required amount, amount paid, remaining required and
status, and each offer its amount paid and amount owed. The statements tab of a tracked card shows these columns,
"Record payment" replaces "Pay statement" for the card, and the user can type a statement's minimum.

**Why:** PayPal Credit takes any number of payments a month and applies them in its own order, keeps 0% offers only
while the minimum is paid, and charges interest on standard balance left unpaid. Today a card statement is paid by one
transfer for its full amount, which can't describe that.

**Scope:**
- Included: everything in §4, in six PRs; untracked cards keep today's statement flow exactly.
- Excluded: the balance breakdown panel, warnings and the payment-due banner's tracked amounts (F04), including the
  per-offer list endpoint, which F04's panel is the first to read (§3 "Offer figures"); refund applications (F05); the
  F01 and F02 follow-ups; a data migration (none needed, §6); any automatic change to existing records.

**PRD traceability:** Consumes (F01 closing and due dates; F02 tracking and offer charges) → §3 "Payment order"; Provides
(per-statement and per-offer figures, total owed) → §3, §5 (`AccountStatementDTO`, `CardPaymentResultDTO`) and the
calculator; Capabilities → §3 and §4; Experience → §4 stages 4 to 6; Error Handling → §5; Section 9
`P74-F03-part-payments-01` to `-22` and the cross-feature criteria that name F03 → §7.

**Decisions taken with the user (2026-12-14, PRD review #1647):** a payment is a new card transfer not tied to a
statement, edited and deleted from the card's transactions; statements closed before tracking (paid or settled) stay as
they are, their charges count as paid and are left out of the order; a tracked card's statements are never marked
paid, so they have no paid locks; tracking can't be turned off while the card has any recorded payment; settled
statements keep today's Settled status; the order uses each charge's stored statement; the future-date message is the
existing "Date must not be in the future."; the minimum is edited from a row button and a panel, like due dates.

**Decisions taken with the user (2026-12-14, spec interview):**
1. A statement that hasn't closed yet shows its closing date, due date and standard balance so far; statement balance,
   minimum, required and remaining show a dash, and its status is "Open".
2. Six stages (§4), each within the PR limit, instead of the four proposed in the review.
3. PayPal's December 2026 statement is the worked example: statement balance £211.18, standard balance £113.24,
   minimum £5.00, required £113.24, due 30 December; PayPal's rule is 2 % with a lowest amount of £5.00.

## 2. Architecture Impact

Additive, inside the CashFlow bounded context. A `MinimumPaymentRule` value object on `Account`, a typed minimum on
`CardStatement`, a `Transfer.CreateCardPayment` factory and a new domain rule `CardPaymentOrder` that computes every
figure. Application services map the figures to DTOs and record, edit and delete payments; the web adds the tracked
statement columns, the minimum panel and the Record payment form. No new project or dependency.

```mermaid
graph TD
    S1["S1 Domain + JSON: MinimumPaymentRule, Account, CardStatement, Transfer, CardPaymentOrder, CardDueDate, persistence"] --> S2["S2 API figures: account rule fields, tracking-off, statement figures"]
    S1 --> S3["S3 API payments: record/edit/delete, result, offer floor, grid rows, no Pay"]
    S2 --> S3
    S2 --> S4["S4 Web: account form minimum line, tracked statement columns"]
    S3 --> S4
    S4 --> S5["S5 Typed minimum: endpoint + row panel"]
    S4 --> S6["S6 Web: Record payment action, form, toast, hint, row edit/delete"]
    S5 --> S6
```

Stages run in order 1 → 6. Stage 3 refuses "Pay statement" on a tracked card and stage 4 hides the row "Pay", while the
web can record a payment only from stage 6: **deploy F03 only after stage 6 merges**. `main` builds, passes the tests
and starts after every stage; untracked cards are unaffected throughout.

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Minimum payment rule | `Domain/ValueObjects/MinimumPaymentRule.cs`: `Percentage` (`decimal?`, 0.01–100.00, at most 2 decimals) and `LowestAmount` (decimal 0.00–10,000.00, at most 2 decimals), created by `MinimumPaymentRule.Create(percentage, lowestAmount)` throwing `ArgumentException` with the PRD messages; `Estimate(statementBalance)` | Loose fields on `Account` | Same shape as `StatementSchedule` and `ZeroPercentOfferRule` |
| Estimate | `Estimate(balance)`: 0.00 when the balance is 0.00 or less; otherwise the larger of `LowestAmount` and `Percentage` × balance rounded up to the penny (no percentage → `LowestAmount`), capped at the balance. 2 % of £500.00 → £10.00; of £211.14 → £5.00 (£4.22 raised); of £3.20 → £3.20 | Round half up | PRD: rounded up, never more than the statement balance |
| Rule on the card | `Account.MinimumPayment` (`MinimumPaymentRule?`), `Account.SetMinimumPayment(rule?)`: setting needs a tracking card, else "Only a card that tracks part payments has a minimum payment rule."; `SetZeroPercentOffers(null)` and `ApplyCapabilityDefaults` clear it | Its own on/off switch | The rule exists only on tracked cards |
| Tracked card without a rule | Estimates use 0.00 (no lowest amount, no percentage) until the rule is saved; the account form prefills £5.00 when tracking is on and the rule is empty | A fixed £5.00 default in the domain | No hard-coded provider value; PayPal (tracked since the F02 deploy) gets its rule on its next form save |
| Typed minimum | `CardStatement.MinimumPayment` (`decimal?`) and `SetMinimumPayment(decimal?)`: 0.00–10,000.00, at most 2 decimals, else "Enter an amount from 0.00 to 10,000.00 with up to 2 decimal places."; null clears | A field on `Account` per month | The provider's figure belongs to that statement, like `DueDate` |
| Card payment | `Transfer.CreateCardPayment(date, bank, card, amount, note, today)` and `Transfer.UpdateCardPayment(date, bank, amount, note, today)`: the card must track part payments ("Only a card that tracks part payments can record a payment."); `TransferPairRules.StatementPayment`; the bank active (existing "{name} is inactive."); same currency (existing message); amount > 0 (existing "Transfer amount must be greater than zero."); `TransactionDateRule` ("Date must not be in the future."); note at most 200 characters | A stored `Kind` | Derive, don't store: a bank-to-card transfer that no statement's `PaymentTransferId` names is a recorded payment. Today every bank-to-card transfer is created by `CreateStatementPayment` and linked, and unmarking deletes it, so none is unlinked (checked on a copy of the live file before stage 1 merges) |
| Recorded payments | `CardPaymentOrder.RecordedPaymentsOn(card, transfers, statements)`: bank-to-card transfers to the card whose id is no statement's `PaymentTransferId` | A flag on `Transfer` | One place decides it |
| Payment order | New `Domain/Rules/CardPaymentOrder.cs`, `CardPaymentOrder.For(card, expenses, statements, transfers, today)` → `CardPaymentPicture` (statements, offers, allocations per payment, credit, total owed). Rules in "The walk" below | Extend `CardStatementLedger` | The ledger models one transfer per statement for untracked cards; a separate rule leaves untracked behaviour untouched |
| Statements closed before tracking | A stored statement with `IsClosed` (paid or settled) is "pre-tracking": its counted charges and refunds take no money from the order, and its row keeps today's ledger figures and status. Offers on it stay in the order | Rebuild them | PRD review decision; no history rebuild |
| Due date of a tracked card | `CardDueDate.For` on a tracked card with due days uses the oldest closed statement whose remaining required is above 0.00 (Unpaid or Overdue), else the next statement to close | Keep today's ledger | Today it reads the ledger's Unpaid flag, which never clears on a tracked card once statements stop being marked paid; calendar sync and the expense form's default follow |
| Statement figures in the API | `AccountStatementDTO` gains `ClosingDate`, `StatementBalance`, `StandardBalance`, `MinimumPayment`, `MinimumPaymentSource` (`Estimated` / `FromStatement`), `RequiredAmount`, `AmountPaid`, `RemainingRequired` (all nullable, set only on tracked cards); `Status` gains `Open`, `PaidLate` and `Overdue` | A new endpoint | The statements tab already reads `GET accounts/{id}/statements` |
| Open statement | A statement whose closing date is today or later: `ClosingDate`, `DueDate`, `StandardBalance` (charges dated up to today less money already applied) and `AmountPaid` 0.00 are set; `StatementBalance`, `MinimumPayment`, `RequiredAmount`, `RemainingRequired` are null; `Status` = `Open` | Projected figures | User decision 1 |
| Offer figures | The calculator gives each offer's amount, amount paid, amount owed, end date and status; F03 exposes them in the payment result (each `Offer` line carries the amount owed after the payment) and as `AccountDTO.ZeroPercentOffersOwed` (the hint's "an offer is owed"). The per-offer list endpoint is built in F04 with its panel | An F03 endpoint nobody reads | No scaffolding without a first user; the PRD's F03 story is met by the toast (PRD review finding 9) |
| Account contract | `AccountCreateDTO`, `AccountUpdateDTO`, `AccountDTO` gain `decimal? MinimumPaymentPercentage` and `decimal? LowestMinimumPayment`; `AccountDTO` gains `bool HasRecordedCardPayments` and `decimal? ZeroPercentOffersOwed`. With tracking off both are ignored and the rule cleared; with tracking on, both null → no rule; a percentage without a lowest amount → the lowest-amount message | Required fields | A client that doesn't send them yet (the web before stage 4) keeps working |
| Turning tracking off | `AccountAdminService.UpdateAsync` also refuses when the card has a recorded payment, with F02's message "This card has 0% offers or part payments. Remove them before turning tracking off."; the form puts the switch back on from `HasRecordedCardPayments`, as F02 does with offers | A tracking-on date | PRD review decision 4 |
| Payment endpoints | `AccountTransferService` gains `AddCardPaymentAsync`, `UpdateCardPaymentAsync`, `DeleteCardPaymentAsync`; `AccountTransfersController` gains `POST accounts/card-payments`, `PUT accounts/card-payments/{id}`, `DELETE accounts/card-payments/{id}`; add and update return `CardPaymentResultDTO` | A new service | Credit refunds already live there; the generic `transfers/{id}` routes keep refusing bank-to-card transfers with today's message |
| Payment result | `CardPaymentResultDTO { TransferId, Amount, Lines[] }`, each line `{ Kind: Statement \| NewPurchases \| Offer \| EarlierStatements \| Credit, Year?, Month?, ExpenseId?, Description?, OfferEndDate?, OfferOwedAfter?, Amount }`, the payment's allocation after saving | Text from the server | The web formats the toast (currency and dates as elsewhere) |
| Offer amount floor | `ExpenseService.UpdateExpenseAsync`: a 0% charge whose new value is below its offer's amount paid (from the calculator before the change) → "£X has already been paid towards this offer, so the amount can't be lower." (£ and `F2`, invariant culture, like F02's minimum message) | A domain check on `Expense` | The amount paid comes from the card's payments, which `Expense` doesn't see |
| No "Pay" on tracked cards | `CardStatementService.MarkStatementPaidAsync` refuses a tracked card: "This card tracks part payments; record a payment instead." (400). Unmarking a pre-tracking statement keeps working, unless it has pot withdrawals (changed after stage 6, see "Fix after stage 6: unmarking a statement with pot withdrawals"). `AccountQueryService.GetPayableStatements` leaves tracked cards out, so the bank's "Pay card statement" doesn't list them | Hide it only in the web | The server enforces it |
| Grid rows | A recorded payment row gets `Kind` `CardPartPayment`, description "{Card} payment", no `Statement`, `Transfer` set, `CanEdit` when the account is active | Reuse `CardPayment` | Its edit and delete differ from a statement payment's |
| Record payment action | `AccountAction.RecordCardPayment`, allowed on an active card that tracks part payments; label "Record payment" | A row action | PRD: the card's action bar |
| Record payment form | Date (default today), Amount (default: the oldest closed statement's remaining required, else empty), From (banks that can pay, in the card's currency, from the existing transfer-sources list), optional Note. Hint under the date when the date is before the next statement's closing date and `ZeroPercentOffersOwed` > 0: "Paid before the statement closes, this goes to your 0% offers first. To clear the statement's standard balance, pay after <closing date>." | A dialog per statement | PRD Experience |
| Toast | From the result: "£78.01 recorded: £52.93 to the November statement, £25.08 to Robert Dyas (0% until 5 Feb 2027)."; `NewPurchases` reads "£X to purchases since <closing date>"; a `Credit` line adds "£X is more than the card owes; it is kept as card credit." | A generic "Payment saved" | PRD Experience and Error Handling |
| Typed minimum endpoint | `PUT accounts/{id}/statements/{year}/{month}/minimum-payment` (`StatementMinimumPaymentUpdateDTO { MinimumPayment? }`), a new `StatementMinimumPaymentService` mirroring `StatementDueDateService` (creates the statement through `CardStatementCreation.EnsureFor`); refused on an untracked card ("Only a card that tracks part payments has a minimum payment.") and on a pre-tracking statement ("This statement closed before tracking started.") | Extend the due-date service | One responsibility per service, as today |
| Minimum panel | Row button "Minimum" opens `StatementMinimumPaymentForm` above the table, like `StatementDueDateForm`: amount field, Save, Clear (when typed), Cancel; toasts "Minimum saved" / "Minimum cleared" | In-cell editing | PRD review decision 8 |
| Minimum badge | "Estimated" (with tooltip "2 % of £500.00, at least £5.00"; no percentage → "At least £5.00, percentage unknown"; no rule → "No minimum payment rule set") or "From statement", text not colour alone | Colour only | WCAG 1.4.1 |
| Criteria ids | `P74-F03-part-payments-NN` (01–22), added to the PRD in their own docs commit with this spec | Literal kebab of the feature name | Short and readable, like F02's |

**The walk (`CardPaymentOrder.For`).** For a tracked card:
1. *Statements*: every statement month from the earliest month holding a charge, a refund or a stored statement up to
   the statement that today's date belongs to. Closing date: `StatementSchedule.ClosingDate`, else the last day of the
   month. A statement is closed on a date d when its closing date is before d.
2. *Standard items*: on each statement that isn't pre-tracking, the charges and refunds the existing ledger counts
   towards its amount to pay (0% charges excluded, as F02).
3. *Offers*: every charge with an `OfferEndDate`, owing its value until money is applied.
4. *Events* in date order: credit from pre-tracking statements, recorded payments (by date, then id), credit refunds to a
   bank, then statement closings (on its own date, credit from a pre-tracking statement pays only
   statements already closed; the rest waits as unapplied credit for the next event); only events dated up to today run,
   and a statement closes only when its closing date is before today. After the last event, unapplied credit is applied as of today. On a closing, unapplied credit
   is applied in the order as of the day after closing; then the statement's figures are taken: standard balance = its
   items less money applied to them (a negative total becomes credit); statement balance = the standard balance still
   owed on every closed statement that isn't pre-tracking plus every offer owed whose charge is dated on or before the
   closing date.
5. *Applying a payment* dated d, together with any credit: (1) standard balance of statements closed on d, oldest
   first; (2) offers whose charge is dated on or before d, soonest end date first, then charge date, then id; (3) items
   dated on or before d on statements not closed on d, oldest statement first; (4) what pre-tracking statements were
   paid short, oldest first (added with F05's first PR); (5) the rest is credit. Each step's amounts are the payment's
   allocation lines (`Statement`, `Offer`, `NewPurchases`, `EarlierStatements`, `Credit`).
6. *Credit refunds to a bank* (card to bank) reduce credit on their date; any part above the credit is an item, dated
   on the refund date, of the statement that date belongs to (ignored when that statement is pre-tracking). A
   pre-tracking statement adds to credit its linked payment less its counted charges and refunds, when that is above
   0.00, on the later of the payment date (settled: the settled date) and its latest charge or refund.
7. *Per statement*: minimum = typed, else the rule's estimate of the statement balance (0.00 without a rule); required =
   the larger of standard balance and minimum, capped at the statement balance; amount paid and
   remaining are worked out payment by payment, before the money is applied: a payment counts towards what each closed
   statement still asks for, oldest first, so no money counts twice; the rest counts towards the first statement still short
   that isn't missed, else the first one whose due date hasn't passed. Remaining = required
   less paid, at most what is still owed of the statement's own balance (its standard balance and the older ones' still
   owed, plus what is owed on offers it includes). It only goes down, so paying exactly what a statement asks for
   always clears it; the one exception is credit from a pre-tracking statement that is still unapplied: it counts as of
   today, and purchases on the next statement to close can take it first. A missed statement (still short after the next closing and its due
   date) also has the credit applied to it since it closed taken off. Status: `Open` (closing date today or later),
   `NothingDue` (required 0.00), `Paid` (nothing remaining by the due date, or no due date), `PaidLate` (nothing remaining
   after the due date), `Unpaid` (due date not passed, or no due date), `Overdue`. Refunds never count as paid.
8. *Per offer*: amount, amount paid, amount owed, end date; status `Open`, `EndingSoon` (30 days or fewer to the end
   date with money owed), `PaidOff`, `EndedUnpaid`.
9. *Total owed* = standard balance still owed on every statement (items dated up to today) + offers owed − credit; it
   equals the card's balance-based `CardChargeFilter.TotalOwed` when no pre-tracking statement was paid less than its
   counted charges.

## 4. Component Overview

**Stage 1 — Domain and data file** (branch `feat/p74-f03-part-payments-domain`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Domain/ValueObjects/MinimumPaymentRule.cs` | New | Rule value object | `Create` with validation; `Estimate` |
| `Financial.CashFlow.Domain/Entities/Account.cs` | Modified | Rule on the card | `MinimumPayment`, `SetMinimumPayment`, cleared with tracking and on template change |
| `Financial.CashFlow.Domain/Entities/CardStatement.cs` | Modified | Typed minimum | `MinimumPayment`, `SetMinimumPayment` |
| `Financial.CashFlow.Domain/Entities/Transactions/Transfer.cs` | Modified | Card payment | `CreateCardPayment`, `UpdateCardPayment` |
| `Financial.CashFlow.Domain/Rules/CardPaymentOrder.cs` | New | Payment order | The walk; recorded payments; result records |
| `Financial.CashFlow.Domain/Rules/CardDueDate.cs` | Modified | Tracked due date | Oldest closed statement with remaining required |
| `Financial.CashFlow.Infrastructure/Persistence/AccountJsonConverter.cs` | Modified | Persistence | `MinimumPaymentRuleRecord`, written only when set |
| `Financial.CashFlow.Infrastructure/Persistence/CashFlowTypeInfoResolver.cs` | Modified | Persistence | `CardStatement.MinimumPayment` omitted when null |

Tests: `MinimumPaymentRuleTests` (new), `AccountTests`, `CardStatementTests`, `TransferTests`, `CardPaymentOrderTests`
(new), `CardDueDateTests`, `AccountJsonConverterTests`, `CashFlowTypeInfoResolverTests`. Eight code files.

**Stage 2 — API figures** (branch `feat/p74-f03-statement-figures-api`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Application/DTOs/AccountCreateDTO.cs`, `AccountUpdateDTO.cs` | Modified | Requests | `MinimumPaymentPercentage`, `LowestMinimumPayment` |
| `Financial.CashFlow.Application/DTOs/AccountDTO.cs` | Modified | Read model | Same, plus `HasRecordedCardPayments`, `ZeroPercentOffersOwed` |
| `Financial.CashFlow.Application/DTOs/AccountStatementDTO.cs` | Modified | Statement figures | The eight fields of §3 |
| `Financial.CashFlow.Application/Services/AccountAdminService.cs` | Modified | Create/update | Build the rule before saving; refuse tracking off with recorded payments |
| `Financial.CashFlow.Application/Services/AccountQueryService.cs` | Modified | Read mapping | Statement figures and status from `CardPaymentOrder` on tracked cards; account fields |
| `Financial.Web/src/components/AccountFormDialog.tsx`, `hooks/useAdminAccounts.ts`, `pages/AdminAccountsPage.tsx` | Modified | Requests | Send the two rule fields, which the generated request types require: an edit keeps the card's current rule, a create sends none, a deactivation carries them (stage 4 adds the form line) |
| contract snapshot, `openapi.ts` | Regenerated | Contract | Schemas gain the fields |

Tests: `AccountAdminServiceTests`, `AccountQueryServiceTests`, new
`Tests/Financial.Api.Tests/Acceptance/CardPartPaymentAcceptanceTests.cs` (seeded payments), web fixtures typed with
`AccountDto` / `AccountStatementDto` (`src/test/statement.ts` holds an untracked statement's null figures). Nine code
files, two generated.

As built: a tracked card's statements list runs through the payment order's last statement (the open one, which can
be the month after today's), so the open row is listed; a pre-tracking row carries `ClosingDate` and `AmountPaid` and
keeps the ledger's status and `IsPaid`; `AccountDetailDTO.ViewedStatement` carries the same figures;
`ZeroPercentOffersOwed` counts offers whose charge is dated today or earlier. `Total` and `IsPaid` keep the ledger's
values on tracked rows; `OutstandingTotal` did too until the fix after stage 4 (below).

**Stage 3 — API payments** (branch `feat/p74-f03-card-payments-api`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Application/DTOs/CardPaymentRequestDTO.cs` | New | Request | `CardId`, `BankId`, `Date`, `Amount`, `Note?` |
| `Financial.CashFlow.Application/DTOs/CardPaymentResultDTO.cs` | New | Result | Transfer id, amount, allocation lines |
| `Financial.CashFlow.Application/Interfaces/IAccountTransferService.cs` | Modified | Interface | Three methods |
| `Financial.CashFlow.Application/Services/AccountTransferService.cs` | Modified | Payments | Add, update, delete; result from the walk |
| `Financial.Api/Controllers/AccountTransfersController.cs` | Modified | Routes | `card-payments` POST, PUT, DELETE |
| `Financial.CashFlow.Application/Services/ExpenseService.cs` | Modified | Offer floor | Refuse lowering below the amount paid |
| `Financial.CashFlow.Application/Services/CardStatementService.cs` | Modified | No Pay | Refuse marking a tracked card's statement paid |
| `Financial.CashFlow.Application/Services/AccountQueryService.cs` | Modified | Rows, payable list | `CardPartPayment` rows; tracked cards out of payable statements |
| contract snapshot, `openapi.ts` | Regenerated | Contract | New routes and schemas |

Tests: `AccountTransferServiceTests`, `ExpenseServiceTests`, `CardStatementServiceTests`, `AccountQueryServiceTests`,
the acceptance class. Eight code files, two generated.

As built: the result's lines are their own `CardPaymentLineDTO.cs` (one class per file), and the offers owed as of a
date moved into `CardPaymentPicture.OffersOwedOn`, so `CardPaymentOrder.cs` changes too; a tracked statement month the ledger doesn't list takes its row from
`CardStatementLedger.EmptyMonth`, the ledger's own rule for a month with nothing on it (11 code files, approved by the
user). A `CardPartPayment` row needs
the card to track part payments: an unlinked bank-to-card transfer on an untracked card keeps today's read-only
`CardPayment` row. An update whose `CardId` is not the payment's card is not found (404). The offer floor applies only
while the update keeps the offer; removing it lowers the charge freely. Until stage 6 the web treats a `CardPartPayment`
row as an ordinary transfer, which the generic routes refuse; the web can't create one before then.

**Stage 4 — Web figures** (branch `feat/p74-f03-statement-figures-web`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Web/src/components/AccountFormDialog.tsx` | Modified | Account form | "Minimum payment: [percentage] % of the statement balance, at least [amount]" under the offer rule with tracking on (percentage placeholder "Unknown", amount `NumberField` in the card's currency, prefilled 5.00); validation; switch returns to on with recorded payments; dirty tracking; `toRequest` |
| `Financial.Web/src/hooks/useAdminAccounts.ts` | Modified | Deactivate | Carries the two values |
| `Financial.Web/src/pages/AdminAccountsPage.tsx` | Modified | Create | Sends the two values |
| `Financial.Web/src/components/CardStatementsTab.tsx` | Modified | Statements tab | Tracked cards use the tracked table; no row "Pay" for them |
| `Financial.Web/src/components/TrackedStatementsTable.tsx` | New | Tracked columns | Statement, Closes, Due (source badge), Statement balance, Standard balance, Minimum (badge and tooltip), Required, Paid, Remaining, Status (text and icon); numbers right-aligned; dashes for an open statement; pre-tracking rows with their paid amount and status; row actions "Due date" and today's "Unmark" for pre-tracking rows |

Tests: `AccountFormDialog.test.tsx`, `useAdminAccounts.test.ts`, `AdminAccountsPage.test.tsx`,
`CardStatementsTab.test.tsx`, `TrackedStatementsTable.test.tsx` (new). Five code files.

As built: the account screen reads only `AccountDetailDTO`, so it gains `TracksPartPayments`,
`MinimumPaymentPercentage` and `LowestMinimumPayment` (`AccountQueryService` maps them; contract regenerated) and
`AccountScreenPage` passes them to the statements tab, which picks its table before the statements load and builds the
"Estimated" tooltip from the rule (user decision, option A). Both tables' columns live in
`components/statementColumns.tsx` rather than a separate `TrackedStatementsTable.tsx`, so loading, empty, sorting and
the viewed month stay in `CardStatementsTab`; the tracked table uses the shared `data-table--fit-content` modifier and
scrolls sideways. `useAdminAccounts` and `AdminAccountsPage` are unchanged: stage 2 already sends the two values.
`AccountStatementDTO` gains `ClosedBeforeTracking`, and a pre-tracking row's `AmountPaid` is the ledger's paid amount
(a statement paid before transfers were linked has no `LinkedPayment`, so the order gave 0.00); the web shows dashes
("Closed before tracking") for the figures such a row doesn't have, and the open row's dashes read "Not closed yet". A
legend under the table explains each kind of dash shown, and the "Estimated" badge carries its rule as visually hidden
text, like `PriceBadge`. "Settle pot withdrawals" stays on tracked rows until stage 6 refuses pot-withdrawal settling.
The tooltip formats the percentage as the app does ("2.00% of £500.00, at least £5.00") and adds "capped at the
statement balance" when the estimate is below the lowest amount. The lowest amount is required only with a percentage
(both empty → no rule), as the API rules. Tests: `AccountQueryServiceTests`, `AccountFormDialog.test.tsx`,
`CardStatementsTab.test.tsx`, `AccountScreenPage.test.tsx`. Eight code files and the generated contract.

**Fix after stage 4: account header and accounts list** (branch `fix/p74-f03-tracked-card-header`). Both still read the
ledger's figures on tracked cards. Decided with the user (2026-12-15):

| Status | Header's "<Month> statement" | Accounts list's month column |
|---|---|---|
| Unpaid, Overdue | Remaining required, the status, "Statement due <date>" | Remaining required |
| Open | Standard balance so far, "Open", no due line | Standard balance so far |
| Paid, Paid late | Amount paid, "Paid" / "Paid late" | "Paid" |
| Nothing due | 0.00, "Nothing due" | 0.00 |

Pre-tracking statements and untracked cards are unchanged. The amount still to pay is one domain rule,
`CardStatementFigures.AmountToPay`; an open statement in credit counts as 0.00, as in the ledger. A tracked row's
`AccountStatementDTO.OutstandingTotal` and the list's `AccountGroupStatementDTO` (`OutstandingTotal`, `IsPaid`) carry it,
so the list's footer total follows and the contract doesn't change. The list's "Next statement" is
`CardPaymentPicture.NextToPay`: the oldest closed statement with remaining required above 0.00, else the first open one
with a standard balance, else none. A tracked statement's `PotLinkedTotal` is set only while it awaits payment (Open,
Unpaid, Overdue), so the header hides "X from Pots" once it is paid or has nothing due; its `CreditIn` and
`CreditCarried` are 0.00, since the ledger's credit doesn't know the payments. `AccountStatementDTO.IsPaid` stays the
ledger's "marked paid", while the list's `IsPaid` means covered. The header also finds a stored statement in a month the
ledger has no row for, as the statements tab does.

Not changed here, and closed later by not allowing pot withdrawals on tracked cards ("Fix after stage 6: due dates and
pot withdrawals"): the pot amounts of a tracked card ("Next from Pots" and "Owed
from Pots" in the list, and "X from Pots" in the header) are the full pot-linked charges. They don't go down as payments
cover them, so after a part payment they can be more than the amount still to pay, because the payment order doesn't say
which charges a payment covers. The payment-due banner is F04's. Tests: `CardPaymentOrderTests`,
`AccountQueryServiceTests`, `AccountGroupSummaryServiceTests`, `CardPartPaymentAcceptanceTests`, `AccountHeader.test.tsx`,
`CardStatementsTab.test.tsx`. Six code files.

**Stage 5 — Typed minimum** (branch `feat/p74-f03-typed-minimum`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Application/DTOs/StatementMinimumPaymentUpdateDTO.cs` | New | Request | `MinimumPayment?` |
| `Financial.CashFlow.Application/Interfaces/IStatementMinimumPaymentService.cs`, `Services/StatementMinimumPaymentService.cs` | New | Service | Set or clear; refusals |
| `Financial.CashFlow.Application/DependencyInjection/CashFlowApplicationServiceCollectionExtensions.cs` | Modified | DI | Register the service |
| `Financial.Api/Controllers/StatementMinimumPaymentsController.cs` | New | Route | `PUT accounts/{id}/statements/{year}/{month}/minimum-payment` |
| `Financial.Web/src/api/financialApiClient.ts` | Modified | Client | `setStatementMinimumPayment` |
| `Financial.Web/src/hooks/useStatementMinimumPaymentForm.ts`, `components/StatementMinimumPaymentForm.tsx` | New | Panel | Amount, Save, Clear, Cancel, validation, toasts |
| `Financial.Web/src/components/TrackedStatementsTable.tsx` | Modified | Row button | "Minimum" opens the panel |
| contract snapshot, `openapi.ts` | Regenerated | Contract | New route |

Tests: `StatementMinimumPaymentServiceTests` (new), the acceptance class, `useStatementMinimumPaymentForm.test.ts`,
`StatementMinimumPaymentForm.test.tsx`, `TrackedStatementsTable.test.tsx`. Nine code files (one over the limit; needs
the user's approval at the spec review).

As built: the row button and the panel are in `CardStatementsTab.tsx` (stage 4 put the tracked columns in
`statementColumns.tsx`, and there is no `TrackedStatementsTable.tsx`), with tests in `CardStatementsTab.test.tsx` (no
separate `StatementMinimumPaymentForm.test.tsx`).
`useCardStatements.ts` also changes: the panel joins it so that it closes with the other forms and counts as unsaved
changes. That makes ten code files, approved by the user. "Minimum" shows only on statements closed since tracking
started, not on the open row or a pre-tracking row (user decision); the server enforces only the two refusals of §5, and
refuses an inactive card as the due date does. Saving triggers the calendar sync, as a typed minimum can change which
statement is due next. `setStatementMinimumPayment` takes the amount and builds the body itself, typed from
the generated contract rather than an alias in `types.ts`, to stay within the approved ten files.

**Stage 6 — Record payment** (branch `feat/p74-f03-record-payment`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Domain/Enums/AccountAction.cs`, `Rules/AccountActions.cs` | Modified | Action | `RecordCardPayment` on tracked cards |
| `Financial.Web/src/api/financialApiClient.ts` | Modified | Client | Add, update, delete card payment |
| `Financial.Web/src/hooks/useRecordCardPaymentForm.ts`, `components/RecordCardPaymentForm.tsx` | New | Form | Fields, defaults, hint, validation, edit load, toast text, save failure text |
| `Financial.Web/src/components/accountActions.ts` | Modified | Actions and rows | Label; `CardPartPayment` row edit opens the form; delete goes to the card-payment route |
| `Financial.Web/src/hooks/useAccountActionForms.ts` | Modified | Openers | Opens the form from the action bar and row edit |
| `Financial.Web/src/pages/AccountScreenPage.tsx` | Modified | Screen | Renders the form; toast through `notifySaved` |
| contract snapshot, `openapi.ts` | Regenerated | Contract | Action enum |

Tests: `AccountActionsTests`, `useRecordCardPaymentForm.test.ts`, `RecordCardPaymentForm.test.tsx`,
`accountActions.test.ts`, `useAccountActionForms.test.ts`, `AccountScreenPage.test.tsx`. Eight code files. The PRD's
F03 boxes, and the cross-feature boxes whose features have all shipped, are ticked here in their own commit.

As built: the delete route is chosen in `useAccountRowDelete.ts`, not `accountActions.ts`. "Settle pot withdrawals" is
refused on a tracked card by `CardStatementService` with the no-Pay message, and `CardStatementsTab.tsx` doesn't offer it
there (user decision from stage 3); unmarking a statement settled before tracking still worked, until the fix
"unmarking a statement with pot withdrawals" below. The contract doesn't
change, because `allowedActions` is a list of strings. The From list comes from the accounts already loaded on the screen
(banks that can pay bills, in the card's currency), because the transfer-sources list leaves out cards' payers. The form
also names the card, so that it reads the same when a payment is edited from the bank's screen. The hint shows only when
the payment would go to the offers first: not while a statement closed before the payment date still owes its standard
balance, since the payment order pays that first. Its "next statement" is the one still open on the payment date, and the
closing day itself counts as before closing, as in the walk. When a payment is edited, its own amount is left out of what
the statement has been paid. A failed save shows the server's message when there is one, else the §5 text. A payment on
purchases of several statements is one "purchases since" amount in the toast.

Known limits of the hint: the web compares each closed statement's standard balance with its amount paid, so a statement
cleared by a refund, or left short because a payment first covered a missed minimum, still looks owed and the hint stays
hidden. An exact hint needs the standard balance still owed per
statement from `CardPaymentOrder`, which F04's panel also needs. When an edited payment paid off the last offer, the hint
doesn't show.

The bank's investment withdrawal of a pot withdrawal charged to a tracked card can't be recorded, now that neither marking
paid nor settling is possible there; closed by not allowing those withdrawals ("Fix after stage 6: due dates and pot
withdrawals"). Eleven code files, approved by the user.

**Fix after stage 6: missed statements** (branch `fix/p74-f03-missed-statement`). A statement still short when the next one
closed stayed Overdue for good, because later payments no longer counted towards it. Decided with the user (2026-12-15): it
becomes Paid late once later payments cover what it was short, and those payments count once, oldest missed statement first
(§3, walk rule 7). January requires £100.00 with £70.00 paid, and February requires £50.00:

| Later payment | January | February |
|---|---|---|
| £20.00 | £90.00 paid, £10.00 remaining, Overdue | £50.00 remaining |
| £30.00 | £100.00 paid, Paid late | £50.00 remaining |
| £50.00 | £100.00 paid, Paid late | £20.00 paid, £30.00 remaining |
| £80.00 | £100.00 paid, Paid late | £50.00 paid, Paid |

A missed minimum works the same way: £14.90 paid after missing November's £5.00 minimum leaves £5.00 of December's £14.90
to pay, until it is paid. Once everything on the card is paid, no statement asks for anything: the missed £100.00 also gives
the next statement a £5.00 minimum, which goes when the £100.00 is paid. The account header, the accounts list's "Next statement", the calendar due date and the form's suggested amount
read the same figures, so they move on too. The counting moved into the walk, because what a missed statement still asks for
depends on what is owed on the payment's date. A cleared statement without a due date shows Paid, as it can't be late;
on such a card the calendar keeps using the latest typed due date, as before.

Known limit: a minimum typed from the provider's statement that already includes arrears asks for them twice, as the missed
statement asks for them too. Type the minimum without the arrears.

Consequence to know when existing records are fixed by hand (PRD §7): an old statement whose minimum was paid outside
"Record payment" counts as missed and takes the next payments, so each later month looks short by the same amount. Typing
0.00 as that statement's minimum clears it. Tests: `CardPaymentOrderTests`, `CardDueDateTests`. One code file.

**Fix after stage 6: due dates and pot withdrawals** (branch `fix/p74-f03-due-date-and-pots`).

*Due dates.* Saving a due date on a tracked card's open next-month statement with no charges gave a 404: the statements tab
lists the months of the payment order, while `StatementDueDateService` looked only through today's month. Both now read the
same list, `AccountQueryService.ListedStatementMonths`; a month the tab doesn't list is still refused.

*Replaced by F06 (2026-12-17):* tracked cards pay pot withdrawals again. See the F06 spec.

*Pot withdrawals.* Decided with the user (2026-12-15): a tracked card can't pay a pot withdrawal, as nothing would record
the withdrawal from the investment and the "from Pots" amounts would never clear. `PotWithdrawalValidator` refuses it, for
a new withdrawal and for one changed to a tracked card: "PayPal Credit tracks part payments, so it can't pay a pot
withdrawal. Choose a bank or another card." (400). The form doesn't offer tracked cards, and `AccountActions` gives them no
"Withdraw from pots". A withdrawal already on a tracked card keeps it: it can be edited, moved to a bank or another card,
or deleted, and the form says that its investment withdrawal won't be recorded until it moves.

*Turning tracking on.* Also decided with the user: `AccountAdminService.UpdateAsync` refuses it while the card has pot
withdrawals on unpaid statements, the same amount the card shows as "from Pots" (`CardChargeFilter.PotLinkedOwed`):
"This card has pot withdrawals on unpaid statements. Pay or settle those statements, or change the withdrawals to a bank or
another card, before turning tracking on." (400). A card that already tracks can still be saved. Tests:
`StatementDueDateServiceTests`, `PotsServiceTests`, `AccountAdminServiceTests`, `AccountActionsTests`,
`CardZeroPercentOfferAcceptanceTests`, `PotWithdrawalForm.test.tsx`. Eight code files.

*Replaced by F06 (2026-12-17):* the statement can be unmarked. See the F06 spec.

**Fix after stage 6: unmarking a statement with pot withdrawals** (branch `fix/p74-f03-unmark-pot-withdrawals`). Decided
with the user (2026-12-15), changing the stage 3 decision: on a tracked card, `CardStatementService` refuses to unmark a
statement paid or settled before tracking started when it has pot withdrawals: "This statement has pot withdrawals, and this
card tracks part payments, so their investment withdrawals couldn't be recorded again. Turn tracking off before unmarking
it, which needs the card to have no 0% offers or part payments." (400). Unmarking deletes the bank's investment withdrawals, and "Record payment" doesn't write them again, so the
bank's balance would stay wrong by their amount. A statement without pot withdrawals can still be unmarked. The
Statements tab's Unmark dialog gives the reason with nothing to confirm, and the withdrawal's form says that its statement
can't be unmarked while the card tracks. Also in the pot withdrawal form, the note that the investment withdrawal won't be
recorded now follows the card chosen in the form, and no "Pending" note shows while no statement is chosen. Tests:
`CardStatementServiceTests`, `CardStatementsTab.test.tsx`, `PotWithdrawalForm.test.tsx`. Five code files.

## 5. API Contracts

**Account requests and read model** (`POST /api/v1/financial/accounts`, `PUT /api/v1/financial/accounts/{id}`,
`GET /api/v1/financial/accounts`):

| Field | Type | Validation | Description |
|---|---|---|---|
| `minimumPaymentPercentage` | `decimal?` | 0.01–100.00, at most 2 decimals | Empty = unknown |
| `lowestMinimumPayment` | `decimal?` | 0.00–10,000.00, at most 2 decimals; required with a percentage | Both empty = no rule |
| `hasRecordedCardPayments` | `bool` | Read only | The card has a recorded payment |
| `zeroPercentOffersOwed` | `decimal?` | Read only | Total owed on the card's offers today; null when not tracking |

**Statements** (`GET /api/v1/financial/accounts/{id}/statements`), tracked card, December 2026:

```json
{ "year": 2026, "month": 12, "closingDate": "2026-12-05", "dueDate": "2026-12-30", "dueDateSource": "Calculated",
  "statementBalance": 211.18, "standardBalance": 113.24, "minimumPayment": 5.00, "minimumPaymentSource": "Estimated",
  "requiredAmount": 113.24, "amountPaid": 0.00, "remainingRequired": 113.24, "status": "Unpaid" }
```

**Card payments**: `POST /api/v1/financial/accounts/card-payments`, `PUT /api/v1/financial/accounts/card-payments/{id}`
(same body), `DELETE /api/v1/financial/accounts/card-payments/{id}` (204):

```json
{ "cardId": "…", "bankId": "…", "date": "2026-11-17", "amount": 78.01, "note": null }
```
```json
{ "transferId": "…", "amount": 78.01, "lines": [
  { "kind": "Statement", "year": 2026, "month": 11, "amount": 52.93 },
  { "kind": "Offer", "expenseId": "…", "description": "Robert Dyas", "offerEndDate": "2027-02-05", "offerOwedAfter": 77.86, "amount": 25.08 } ] }
```

**Typed minimum**: `PUT /api/v1/financial/accounts/{id}/statements/{year}/{month}/minimum-payment`,
`{ "minimumPayment": 7.50 }` (null clears), 204.

| Case | Status | Detail |
|---|---|---|
| Lowest minimum payment out of range, or missing with a percentage | 400 | "Enter an amount from 0.00 to 10,000.00 with up to 2 decimal places." |
| Percentage 0, above 100 or with more than 2 decimals | 400 | "Enter a percentage from 0.01 to 100 with up to 2 decimal places, or leave it empty." |
| Tracking turned off with recorded payments | 400 | "This card has 0% offers or part payments. Remove them before turning tracking off." |
| Payment amount 0 or negative | 400 | "Transfer amount must be greater than zero." (the web shows "Enter an amount greater than 0." first) |
| Payment dated in the future | 400 | "Date must not be in the future." |
| Paying from an inactive bank | 400 | "{name} is inactive." |
| Paying from a bank in another currency | 400 | "The paying account must be in the card's currency (GBP)." |
| Payment to an untracked card | 400 | "Only a card that tracks part payments can record a payment." |
| Payment not found, or not a recorded payment (update, delete) | 404 | Existing not-found shape |
| Lowering a 0% charge below its amount paid | 400 | "£25.08 has already been paid towards this offer, so the amount can't be lower." |
| Pay statement on a tracked card | 400 | "This card tracks part payments; record a payment instead." |
| Unmark a paid or settled statement with pot withdrawals on a tracked card (replaced by F06, 2026-12-17: no longer refused) | 400 | "This statement has pot withdrawals, and this card tracks part payments, so their investment withdrawals couldn't be recorded again. Turn tracking off before unmarking it, which needs the card to have no 0% offers or part payments." |
| Typed minimum out of range | 400 | The lowest-amount message |
| Typed minimum on an untracked card / a pre-tracking statement | 400 | "Only a card that tracks part payments has a minimum payment." / "This statement closed before tracking started." |
| Save or delete fails (web) | — | The server's message or the app's connection message, else "The payment couldn't be saved. Try again." (delete: "The record could not be deleted. Try again."); the screen changes only after the server confirms |

## 6. Data Model

**CashFlow data file (`data-cashflow.json`)**:

| Key | Type | Rule |
|---|---|---|
| `Accounts[].MinimumPayment.Percentage` | decimal 0.01–100.00, omitted when null | Only on tracked cards |
| `Accounts[].MinimumPayment.LowestAmount` | decimal 0.00–10,000.00 | Present whenever the rule is |
| `CardStatements[].MinimumPayment` | decimal 0.00–10,000.00, omitted when null | Typed from the provider |
| `Transfers[]` | existing shape | A recorded payment is a bank-to-card transfer no statement links |

No migration; the data version stays 5. Existing files load with no rule, no typed minimums and no recorded payments.
Before stage 1 merges, a copy of the live file is checked for bank-to-card transfers that no statement links (expected
none); the live file itself is never opened for writing. After deploy the user fixes the PayPal records by hand (PRD §7):
Robert Dyas back to £102.94 on October as a 0% offer until 5 February 2027 and the £5.00 expense of 3 December turned
into a payment dated 30 November, together.

## 7. Testing Strategy

| Test File | Type | Stage | Target |
|---|---|---|---|
| `Tests/Financial.CashFlow.Domain.Tests/ValueObjects/MinimumPaymentRuleTests.cs` | Unit | 1 | Validation, estimate |
| `…/Entities/AccountTests.cs`, `CardStatementTests.cs`, `TransferTests.cs` | Unit | 1 | Rule on the card, typed minimum, card payment rules |
| `…/Rules/CardPaymentOrderTests.cs` | Unit | 1 | The walk, figures, statuses, the PayPal example |
| `…/Rules/CardDueDateTests.cs` | Unit | 1 | Tracked card's due date |
| `Tests/Financial.CashFlow.Infrastructure.Tests/Persistence/AccountJsonConverterTests.cs`, `CashFlowTypeInfoResolverTests.cs` | Unit | 1 | Round trip, omitted when null |
| `AccountAdminServiceTests`, `AccountQueryServiceTests` | Unit | 2–3 | Rule saving, tracking off, figures mapping, rows, payable list |
| `AccountTransferServiceTests`, `ExpenseServiceTests`, `CardStatementServiceTests`, `StatementMinimumPaymentServiceTests` | Unit | 3, 5 | Payments, offer floor, no Pay, typed minimum |
| `Tests/Financial.Api.Tests/Acceptance/CardPartPaymentAcceptanceTests.cs` | Integration (AC) | 2–6 | Criteria `-01` to `-22` and the cross-feature criteria |
| `AccountFormDialog`, `useAdminAccounts`, `AdminAccountsPage`, `CardStatementsTab`, `TrackedStatementsTable` tests | Unit (Vitest) | 4–5 | Form line, columns, badges, dashes, no Pay, panel |
| `useRecordCardPaymentForm`, `RecordCardPaymentForm`, `accountActions`, `useAccountActionForms`, `AccountScreenPage` tests | Unit (Vitest) | 6 | Form, hint, toast, row edit and delete |

| Test Function | Stage | Description | Assertions |
|---|---|---|---|
| `MinimumPaymentRuleTests.Create_OutOfRange_Throws` (percentage 0, 100.01, 2.001; lowest −0.01, 10,000.01) | 1 | Validation | §5 messages |
| `MinimumPaymentRuleTests.Estimate` (2 %/£5.00: £500.00 → £10.00, £211.14 → £5.00, £3.20 → £3.20, £0.00 → £0.00; no percentage: £500.00 → £5.00) `[AC -12, -13]` | 1 | Estimate | Amounts |
| `AccountTests.SetMinimumPayment_OnAnUntrackedCard_Throws`; `…_TrackingCleared_ClearsIt` | 1 | Guard | Throws; null |
| `CardStatementTests.SetMinimumPayment_OutOfRange_Throws`; `…_Null_Clears` | 1 | Typed minimum | Message; null |
| `TransferTests.CreateCardPayment_Rejected` (untracked card, inactive bank, other currency, 0, future date) | 1 | Rules | Messages |
| `CardPaymentOrderTests.Payment_PaysClosedStandardBalanceThenTheOffer` `[AC -04]` | 1 | £52.93 standard, £102.94 offer, £78.01 | Statement £52.93, offer £25.08, owed £77.86, Paid |
| `CardPaymentOrderTests.PaymentBeforeClosing_GoesToTheSoonestOffer` `[AC -05]` | 1 | Closed statements covered | Offer reduced; next standard unchanged |
| `CardPaymentOrderTests.LargePayment_CoversNewPurchasesThenCredit` `[AC -06]` | 1 | Pays everything | `NewPurchases`, then `Credit` |
| `CardPaymentOrderTests.MinimumOnly_RequiresTheMinimum` `[AC -07]` | 1 | Standard £0.00, minimum £5.00, offer open | Required £5.00; £5.00 → Paid, offer −£5.00 |
| `CardPaymentOrderTests.RefundBetweenClosingAndDue_IsNotPaid` `[AC -08]` | 1 | Refund in the window | Amount paid unchanged |
| `CardPaymentOrderTests.Status_PaidLate`; `…_Overdue`; `…_Open`; `…_NothingDue` `[AC -10, -11]` | 1 | Statuses | Status |
| `CardPaymentOrderTests.TypedMinimum_ReplacesTheEstimate` `[AC -14]` | 1 | £7.50 typed | Source FromStatement; required max(standard, £7.50) |
| `CardPaymentOrderTests.PreTrackingStatement_TakesNoMoney` `[AC -21]` | 1 | Statement paid before tracking | Its charges out of the order; status Paid |
| `CardPaymentOrderTests.PayPalDecember2026_WithoutRefundApplications` | 1 | Closing day 5, due 25 days, 2 %/£5.00; November closed with standard £0.00 and Robert Dyas £102.94 (to 5 Feb 2027); December charges £19.76, £18.27, £14.90, £1.36, £58.95; one £5.00 payment on 30 Nov (Backmarket, its refunds and the £78.01 that cleared it are F05's full example) | November required £5.00, paid £5.00, Paid; Robert Dyas owes £97.94; December standard £113.24, statement balance £211.18, minimum £5.00 Estimated, required £113.24, due 30 Dec |
| `CardPaymentOrderTests.TotalOwed_EqualsTheBalance` | 1 | Mixed card | Equals `CardChargeFilter.TotalOwed` |
| `CardDueDateTests.TrackedCard_UsesTheOldestStatementStillShort` | 1 | Paid by payments | Next statement's due date |
| `AccountJsonConverterTests.MinimumPayment_RoundTrips_AndIsOmittedWhenNull`; `CashFlowTypeInfoResolverTests.CardStatement_MinimumPayment_…` | 1 | Persistence | Values; no key |
| `CardPartPaymentAcceptanceTests.SaveRuleWithoutPercentage_ReturnsIt` `[AC -01]`; `PercentageOutOfRange_Returns400` `[AC -02]` | 2 | Account API | Values; 400 with message |
| `CardPartPaymentAcceptanceTests.Statements_ShowFiguresAndOpenRow` | 2 | Seeded payments | Fields; open row with nulls |
| `CardPartPaymentAcceptanceTests.TrackingOffWithPayments_Returns400_AllowedOnceRemoved` `[AC -20]` | 2–3 | Tracking off | 400; then 200 |
| `CardPartPaymentAcceptanceTests.ThreePaymentsInAMonth_AreSeparateTransfers` `[AC -03]` | 3 | POST × 3 | Three transfers from the bank |
| `CardPartPaymentAcceptanceTests.DeletingAPayment_RestoresEveryFigure` `[AC -16]` | 3 | POST then DELETE | Statements and offers equal the before values |
| `CardPartPaymentAcceptanceTests.ZeroOrFuturePayment_Returns400_NothingSaved` `[AC -17]` | 3 | Validation | 400; no transfer |
| `CardPartPaymentAcceptanceTests.LoweringAnOfferBelowPaid_Returns400` `[AC -09]` | 3 | PUT expense | 400 with message |
| `CardPartPaymentAcceptanceTests.TrackedCard_HasNoPayAndIsNotPayable`; `UntrackedCard_PaysAsBefore` `[AC -18, -19]` | 3 | No Pay | 400; not in payable list; untracked unchanged |
| `CardPartPaymentAcceptanceTests.EditingAChargeOnAClosedStatement_Recalculates` `[AC -22]` | 3 | PUT expense | Saved; figures change |
| `CardPartPaymentAcceptanceTests.TypedMinimum_SavesAndClears` `[AC -14]`; `PercentageChange_LeavesTypedMinimums` `[AC -15]` | 5 | Minimum API | Source and values |
| `AccountTransferServiceTests.AddCardPayment_ReturnsTheAllocation`; `UpdateCardPayment_…`; `DeleteCardPayment_OfAStatementPayment_IsNotFound` | 3 | Service | Lines; 404 |
| `ExpenseServiceTests.Update_ZeroPercentChargeBelowPaid_Throws` | 3 | Floor | Message |
| `CardStatementServiceTests.MarkPaid_TrackedCard_Throws`; `Unmark_PreTrackingStatementWithoutPotWithdrawals_StillWorks` | 3 | No Pay | Message; unmarked |
| `CardStatementServiceTests.Unmark_TrackedCardWithPotWithdrawals_Throws`; `Unsettle_TrackedCard_Throws` | After 6 | Pot withdrawals | Message; nothing saved |
| `AccountFormDialog`: `[AC -01]` minimum line with tracking on, £5.00 prefilled, percentage empty with "Unknown"; `[AC -02]` 0 and 100.01 show the message, empty accepted; switch returns to on with recorded payments; request carries both values | 4 | Form | Names, messages, payload |
| `TrackedStatementsTable`: ten columns, numbers right-aligned, "Estimated" with tooltip and "From statement", Paid late / Overdue / Open with text and icon, dashes on the open row, no "Pay" `[AC -18]`; `CardStatementsTab`: untracked cards keep today's table and "Pay" `[AC -19]` | 4 | Columns | Text present / absent |
| `StatementMinimumPaymentForm` / hook: save £7.50, clear, out-of-range message, toasts `[AC -14]` | 5 | Panel | Request; messages |
| `RecordCardPaymentForm` / hook: defaults (today, remaining required, banks in the card's currency); "Enter an amount greater than 0."; hint before the closing date with an offer owed and not after; toast text from the result lines, credit sentence; edit load; delete; "The payment couldn't be saved. Try again." | 6 | Form | Fields, text, requests |

Cross-feature criteria: the tracking setting shows "Record payment" and the minimum rule (stage 6 and 4 tests); the F01
closing day gives closing dates (`CardPaymentOrderTests` with closing day 5); an F02 offer is owed through the order
(`-04`); the F01 due days and a typed due date give the due date (`CardPaymentOrderTests.Status_*` with both sources).
The F05 and F04 cross-feature boxes stay unticked until those features ship.

`-NN` above abbreviates `P74-F03-part-payments-NN`; every trait and test title uses the full id.

**Definition of Done checks:** backend stages run `dotnet test` and, for stages 2, 3, 5 and 6, the contract regeneration
of CLAUDE.md; web stages run `npm run lint`, `npm test` and `npm run build`, the `docs/ui/review-checklist.md` items for
every touched view, and a browser check on `data/dev/data-cashflow.json` (never the live file). Strict no-comments policy
in all code, no `///` on new code.
