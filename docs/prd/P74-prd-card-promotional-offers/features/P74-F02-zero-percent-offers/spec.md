# Spec: 0% Offers on Card Charges

**Complexity:** medium

## 1. Technical Overview

**What:** A credit card can turn on "Track 0% offers and part payments" with its 0% offer rule (minimum purchase,
offer length in months). On a tracked card, a charge of at least the minimum purchase can carry a 0% offer end date,
prefilled with the charge date plus the offer length. A 0% charge stays on its purchase statement for totals, category
totals and the card's total owed, but is left out of that statement's amount to pay and status. It never counts as paid
through its statement, and the card's transaction grid tags it "0% until 4 Feb 2027".

**Why:** PayPal Credit gives purchases of £99.00 or more 4 months interest-free. Today the user splits or moves those
charges to the offer's end month to keep the statement's amount to pay right. F03's part payments and payment order
build on the tracking setting and the offer charges.

**Scope:**
- Included: everything in §4, in three PRs; untracked cards and charges without an offer keep today's behaviour exactly.
- Excluded: part payments, minimum payment and the payment order (F03); balance breakdown and warnings (F04); refund
  applications (F05); the F01 API follow-ups (non-nullable due-date window, `AccountDetailDTO` closing day), which get
  their own PR; a data migration (none needed, §6); any automatic change to existing records.

**PRD traceability:** Consumes (F01 closing day) → §3 "Default end date" and the expense form's statement picker;
Provides (tracking setting, offer charges) → §3, §5 (`AccountDTO`, `ExpenseDTO`) and §6; Capabilities → §3 and §4;
Experience → §4 stages 2 and 3; Error Handling → §5; Section 9 `P74-F02-zero-percent-offers-01` to `-11` → §7. The
cross-feature criteria that name F02 are tested by F03, which consumes it.

**Decisions taken with the user (2026-12-13, PRD review #1631):** refund applications move to F05; on a tracked card a
0% charge is left out of its statement's amount to pay and status but still counts in the statement's total, category
totals and the card's total owed; no new rule for moving a charge to an earlier statement (editing already allows any
unpaid month); pot-withdrawal charges are never 0% offers; "the offer amount can't go below what's been paid" is F03's;
three stages (domain, JSON and ledger; account settings API and form; offer on a charge).

**Decisions taken with the user (2026-12-13, spec interview):**
1. A 0% charge never counts as paid through its statement: it stays unpaid and editable in the grid, with its "0% until"
   tag. While its purchase statement is paid, removing the offer, moving the charge to another statement and deleting it
   are refused.
2. Stage 3 stays one PR with 9 code files (one over the limit, approved).

## 2. Architecture Impact

Additive, inside the CashFlow bounded context. A new `ZeroPercentOfferRule` value object on `Account` holds the
tracking rule; `Expense` gains `OfferEndDate` with its rules; `CardStatementLedger` and `CardChargeFilter` leave 0%
charges out of a statement's amount to pay and its paid state. No new project, endpoint or dependency.

```mermaid
graph TD
    S1["Stage 1: ZeroPercentOfferRule, Account, AccountJsonConverter, Expense, CashFlowTypeInfoResolver, CardStatementLedger, CardChargeFilter"] --> S2["Stage 2: account DTOs, AccountAdminService, AccountQueryService, account form"]
    S1 --> S3["Stage 3: expense DTOs, ExpenseService, expense form, grid tag"]
    S2 --> S3
```

Stages run in order 1 → 2 → 3. After stage 1, tracking and offers can be set only by editing the data file (acceptance
tests seed them); stage 2 makes tracking editable; stage 3 lets the user mark a charge as an offer and shows the tag.

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Where the rule lives | `Domain/ValueObjects/ZeroPercentOfferRule.cs`: `MinimumPurchase` (decimal 0.00–100,000.00, at most 2 decimals) and `LengthMonths` (int 1–120), created by `ZeroPercentOfferRule.Create(minimumPurchase, lengthMonths)`, which throws `ArgumentException` with the PRD messages; `Allows(value)` (value ≥ minimum) and `DefaultEndDate(purchaseDate)` (`purchaseDate.AddMonths(LengthMonths)`) | Loose fields on `Account` | Same shape as F01's `StatementSchedule`; the rule owns its validation and the default end date |
| Tracking switch | `Account.ZeroPercentOffers` (`ZeroPercentOfferRule?`); tracking is on when it is set (`Account.TracksZeroPercentOffers`). `Account.SetZeroPercentOffers(rule?)`, guarded by `EnsureHasStatements` with its own message "Only credit cards can track 0% offers."; clearing with null is allowed on any template. `ApplyCapabilityDefaults` clears it when the template changes | A stored bool plus a rule | The rule exists only while tracking is on, so a separate flag could disagree with it (derive, don't store) |
| Persistence of the rule | `AccountRecord` gains `ZeroPercentOffers` (`ZeroPercentOfferRuleRecord(decimal MinimumPurchase, int LengthMonths)`, `JsonIgnore(WhenWritingNull)`); read applies it through `SetZeroPercentOffers` | A version 6 step | Same as `StatementSchedule`; older files load untracked; version stays 5 |
| Offer on a charge | `Expense.OfferEndDate` (`DateOnly?`) and `Expense.SetOfferEndDate(DateOnly?)`. Null clears. Setting a date checks, in order: a negative value → "A refund can't have an offer end date."; not an unpaid card charge, or a pot-withdrawal charge (`IsPotWithdrawalCharge`) → "Only a card charge can have a 0% offer."; the card not tracking → "This card doesn't track 0% offers."; a value below `MinimumPurchase` (only when the charge had no offer before) → "0% offers on this card need a purchase of at least £99.00." (minimum formatted `F2`, invariant culture); end date on or before `ChargeDate` → "The offer must end after the purchase date." | Validation in `ExpenseService` | Every caller gets the same rules; the PRD's minimum is checked when the offer is marked, so lowering the card's minimum later never breaks existing offers |
| Offer kept on edit | `UpdateDetails` re-checks a kept offer after applying the new fields: card changed to an untracked card → the not-tracking message; value changed and now below the card's minimum, or negative → the minimum or refund message; date changed to on or after the end date → the end-date message | Drop the offer silently | PRD: the charge isn't saved until the value is raised or the offer is removed |
| Persistence of the offer | `Expense.OfferEndDate` is written by the reflection resolver like the other `Expense` fields; `CashFlowTypeInfoResolver.PropertiesOmittedWhenNull` gains it | A custom converter | Same as `ReportingMonth` and `CashbackAmount` |
| Amount to pay | `CardStatementLedger.MonthRow` leaves charges with an `OfferEndDate` out of `counted`; `Total` keeps them | A tracked-card flag in the ledger | An offer exists only on a tracked card (tracking can't be turned off with offers), so the charge itself is enough. Every consumer of `AmountToPay` and `Status` ("Pay statement", the payment-due banner, calendar sync, `OutstandingTotal`) follows without change |
| Paid through the statement | `CardChargeFilter.IsPaid` and `IsPaidThroughStatement` are false for a charge with an `OfferEndDate`; `IsOnPaidStatement` is unchanged | Keep today's rule | User decision 1: the grid row stays editable and shows the charge as unpaid; it is still owed (it stays in `TotalOwed`, which is balance-based) |
| Paid-statement locks for a 0% charge | `ExpenseService.EnsurePaidStatementLocksHold` (stage 3): for a charge with an offer on a paid statement, date, value, end date, description, category and tithe can change; removing the offer, changing the card, or a change that moves its statement → the existing "This charge's statement is paid; unmark it first." Adding an offer to a charge already on a paid statement is refused with the same message (stage 3, user-confirmed 2026-12-13: it would lower that statement's amount to pay). Delete and `MoveToStatement` keep refusing through `IsOnPaidStatement` | Lock it fully | User decision 1: removing the offer or moving the charge would change a paid statement's figures |
| Pot withdrawals | No change to the pot withdrawal form or `PotWithdrawal`; `SetOfferEndDate` refuses a pot-withdrawal charge, and `ExpenseService` already refuses editing linked charges | An offer option in the pot form | PRD: funded from the pot and settled separately. Changed after F03: a tracked card can't pay a pot withdrawal (F03 spec, "Fix after stage 6: due dates and pot withdrawals"). Replaced by F06 (2026-12-17): it can, see the F06 spec |
| Account contract | `AccountCreateDTO` and `AccountUpdateDTO` gain `bool TracksZeroPercentOffers`, `decimal? ZeroPercentOfferMinimumPurchase`, `int? ZeroPercentOfferMonths`; `AccountDTO` gains the same three plus `bool HasZeroPercentOfferCharges`. With tracking off the two values are ignored and the rule is cleared; with tracking on both are required (missing → the range message) | A separate settings endpoint | One request per account form save, as F01 |
| Turning tracking off | `AccountAdminService.UpdateAsync` refuses when the card has a charge with an `OfferEndDate`: "This card has 0% offers or part payments. Remove them before turning tracking off." The rule is built before `ApplyAndSaveAsync`, so an invalid value saves nothing | A domain check on `Account` | `Account` doesn't see its charges; the service has the repository |
| Switch returns to on | The form reads `AccountDTO.HasZeroPercentOfferCharges`: turning the switch off on such a card puts it back on and shows the message under it, without a request | Map the server's 400 message back to the switch | PRD "the switch returns to on"; no string matching on server messages; the server still enforces it |
| Form defaults | Turning the switch on with empty values fills 99.00 and 4; the values entered stay while the switch is toggled in the same form session | Server-side defaults | PRD: defaults when tracking is first turned on; the API stays explicit |
| Expense contract | `ExpenseCreateDTO` and `ExpenseUpdateDTO` gain `DateOnly? OfferEndDate`; `ExpenseDTO` gains `DateOnly? OfferEndDate`. On update a null removes the offer | A separate offer endpoint | The expense form saves everything in one request; the grid reads `AccountTransactionDTO.Expense`, so `AccountTransactionDTO` doesn't change |
| Update order | `ExpenseService.UpdateExpenseAsync` removes the offer before `UpdateDetails` when the request has none, and sets it after `UpdateDetails` when it has one. A kept offer's new end date is also applied before `UpdateDetails` when it already falls after the current charge date (stage 3), so moving the charge date past the old end date together with a new end date saves | One combined domain call | Lowering the value and unticking the offer in one save must succeed |
| Card terms in the expense form | `LockedCard` gains `zeroPercentOffers` (`{ minimumPurchase, months } \| null`), filled in `useAccountActionForms` from the screen's `AccountDto`, like F01's `statementClosingDay` | Fetch the card in the form | The expense form adds charges from the card's screen only (F01 user decision) |
| Checkbox visibility | Shown for a charge (not a refund) on a tracked locked card when the value is at least the minimum, or when it is already ticked; below the minimum and unticked, the hint "0% offers start at £99.00 on this card." shows instead | Hide it as soon as the value drops | A ticked box that disappears when the value is lowered could not be unticked; it stays with the minimum message so the user can fix either |
| End date default | Ticking fills the charge date plus the card's length; it follows later charge-date edits until the user edits the end date (pinned like `invoiceMonthPinned`) | Fill once | Matches how the statement month follows the date |
| Form messages | Ticked with no end date → "Offer end date is required." (stage 3, like "Date is required."); end date on or before the charge date → the §5 end-date message; a ticked box under the minimum → the §5 minimum message, shown live under the checkbox |  | The server rules, checked before the request |
| Save failure text | For a charge on the card's screen, the fallback becomes "The charge couldn't be saved. Try again." (was "Failed to create/update expense.") | Keep the old text | PRD F02 Error Handling |
| Grid tag | `AccountTransactionsGrid`'s description cell shows a Fluent `Badge` (outline, informative) "0% until 4 Feb 2027" (`formatDayMonthYearUtc`) after the text when `row.expense?.offerEndDate` is set | A separate column | PRD: tag next to the description, text not colour alone |
| Criteria ids | `P74-F02-zero-percent-offers-NN`, added to the PRD's Section 9 in their own docs commit with this spec | Ids from the literal kebab of "0% Offers on Card Charges" (`0-offers-on-card-charges`) | Readable, like F01's |

## 4. Component Overview

**Stage 1 — Domain, JSON and ledger** (branch `feat/p74-f02-zero-percent-offers-domain`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Domain/ValueObjects/ZeroPercentOfferRule.cs` | New | Rule value object | `Create` with validation and messages; `Allows`; `DefaultEndDate` |
| `Financial.CashFlow.Domain/Entities/Account.cs` | Modified | Tracking switch | `ZeroPercentOffers`, `TracksZeroPercentOffers`, `SetZeroPercentOffers`, message, clear in `ApplyCapabilityDefaults` |
| `Financial.CashFlow.Infrastructure/Persistence/AccountJsonConverter.cs` | Modified | Persistence | `ZeroPercentOfferRuleRecord`, written only when set, applied on read |
| `Financial.CashFlow.Domain/Entities/Transactions/Expense.cs` | Modified | Offer on a charge | `OfferEndDate`, `SetOfferEndDate`, messages, re-check in `UpdateDetails` |
| `Financial.CashFlow.Infrastructure/Persistence/CashFlowTypeInfoResolver.cs` | Modified | Persistence | `OfferEndDate` omitted when null |
| `Financial.CashFlow.Domain/Rules/CardStatementLedger.cs` | Modified | Amount to pay | 0% charges out of `counted` |
| `Financial.CashFlow.Domain/Rules/CardChargeFilter.cs` | Modified | Paid state | `IsPaid`, `IsPaidThroughStatement` false for 0% charges |

Tests: `ZeroPercentOfferRuleTests` (new), `AccountTests`, `ExpenseTests`, `AccountJsonConverterTests`,
`CashFlowTypeInfoResolverTests`, `CardStatementLedgerTests`, `CardChargeFilterTests`, new
`Tests/Financial.Api.Tests/Acceptance/CardZeroPercentOfferAcceptanceTests.cs`. Seven code files.

**Stage 2 — Account settings API and account form** (branch `feat/p74-f02-offer-settings-form`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Application/DTOs/AccountCreateDTO.cs` | Modified | Create request | `TracksZeroPercentOffers`, `ZeroPercentOfferMinimumPurchase`, `ZeroPercentOfferMonths` |
| `Financial.CashFlow.Application/DTOs/AccountUpdateDTO.cs` | Modified | Update request | Same |
| `Financial.CashFlow.Application/DTOs/AccountDTO.cs` | Modified | Read model | Same, plus `HasZeroPercentOfferCharges` |
| `Financial.CashFlow.Application/Services/AccountAdminService.cs` | Modified | Create/update | Reject values on templates without `HasStatements`; build the rule before saving; refuse turning tracking off with 0% charges; set it |
| `Financial.CashFlow.Application/Services/AccountQueryService.cs` | Modified | Read mapping | Map the rule and `HasZeroPercentOfferCharges` in `ToAccountDto` (passed in like `hasRecords`) |
| `Financial.Web/src/components/AccountFormDialog.tsx` | Modified | Account form | Switch "Track 0% offers and part payments" in the Statement section; with it on, "0% offers: purchases of at least [amount], for [n] months" (the amount is a `NumberField` showing the card's currency, the length a whole-number input; accessible names "Purchases of at least (GBP), minimum purchase for a 0% offer", starting with the visible words for WCAG 2.5.3, and "0% offer length in months"; both messages under the sentence); defaults 99.00 and 4; validation messages; switch returns to on with the message when the card has 0% charges; dirty tracking; `toRequest` |
| `Financial.Web/src/hooks/useAdminAccounts.ts` | Modified | Deactivate | `toUpdateRequest` carries the three values |
| `Financial.Web/src/pages/AdminAccountsPage.tsx` | Modified | Create mapping | Sends the three values |
| `Financial.Web/src/components/NumberField.tsx` | Modified | Shared money input | `showsInvalidNumberMessage` option, so an inline sentence renders the field's messages itself |
| `Tests/Financial.Api.Tests/Contract/openapi-v1.snapshot.json`, `Financial.Web/src/api/generated/openapi.ts` | Regenerated | Contract | Three schemas gain the fields |

Tests: `AccountAdminServiceTests`, `AccountQueryServiceTests`, the stage 1 acceptance class (criteria `-01`, `-02`),
`AccountFormDialog.test.tsx`, `NumberField.test.tsx`, `useAdminAccounts.test.ts`, `AdminAccountsPage.test.tsx`, and web
fixtures typed with `AccountDto`. Nine code files (user-approved overage for `NumberField`, 2026-12-13), two generated.

**Stage 3 — Offer on a charge** (branch `feat/p74-f02-offer-on-charge`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Application/DTOs/ExpenseCreateDTO.cs` | Modified | Create request | `OfferEndDate` |
| `Financial.CashFlow.Application/DTOs/ExpenseUpdateDTO.cs` | Modified | Update request | `OfferEndDate` (null removes) |
| `Financial.CashFlow.Application/DTOs/ExpenseDTO.cs` | Modified | Read model | `OfferEndDate` |
| `Financial.CashFlow.Application/Services/ExpenseService.cs` | Modified | Create/update | Set the offer on create; update order; paid-statement locks for 0% charges (§3); map `OfferEndDate` |
| `Financial.Web/src/hooks/formSettings.ts` | Modified | Locked card | `LockedCard.zeroPercentOffers` |
| `Financial.Web/src/hooks/useAccountActionForms.ts` | Modified | Account screen forms | Fills the locked card's offer terms from the screen's `AccountDto` |
| `Financial.Web/src/hooks/useExpenseForm.ts` | Modified | Expense form state | Offer ticked, end date, pinned end date; defaults; validation; request; edit load; dirty tracking; save fallback text |
| `Financial.Web/src/components/ExpenseForm.tsx` | Modified | Expense form | "0% offer" checkbox under the statement picker, "Offer ends on" date field, minimum hint, messages |
| `Financial.Web/src/components/AccountTransactionsGrid.tsx` | Modified | Card grid | "0% until …" badge in the description cell |
| `Financial.Web/src/pages/AccountScreenPage.tsx` | Modified | Expense form call site | Passes the hook's `offer` to `ExpenseForm` (one prop; user-approved 10th code file, 2026-12-13) |
| contract snapshot and `openapi.ts` | Regenerated | Contract | Three expense schemas gain `offerEndDate` |

Tests: `ExpenseServiceTests`, the stage 1 acceptance class (criteria `-05`, `-06`, `-09`, `-11`),
`useExpenseForm.test.ts`, `ExpenseForm.test.tsx`, `useAccountActionForms.test.ts`, `AccountTransactionsGrid.test.tsx`,
`PotWithdrawalForm.test.tsx` (criterion `-10`), `AccountModelBankMigrationAcceptanceTests` (the pinned expense wire shape
gains `offerEndDate`), and web fixtures typed with `ExpenseDto`. Ten code files (user-approved overage, 2026-12-13: nine
planned plus `AccountScreenPage.tsx`, whose only change passes the offer to the form), two generated. The PRD's
F02 boxes are ticked here, in their own commit.

## 5. API Contracts

No endpoint is added.

**Account requests and read model** (`POST /api/v1/financial/accounts`, `PUT /api/v1/financial/accounts/{id}`,
`GET /api/v1/financial/accounts`): `AccountCreateDTO`, `AccountUpdateDTO` and `AccountDTO` gain:

| Field | Type | Validation | Description |
|---|---|---|---|
| `tracksZeroPercentOffers` | `bool` | Only on credit cards | Default false |
| `zeroPercentOfferMinimumPurchase` | `decimal?` | 0.00–100,000.00, at most 2 decimals; required when tracking | Ignored and cleared when not tracking |
| `zeroPercentOfferMonths` | `int?` | 1–120; required when tracking | Ignored and cleared when not tracking |
| `hasZeroPercentOfferCharges` | `bool` | Read only (`AccountDTO`) | The card has a charge with an offer end date |

```json
{ "name": "Paypal Credit", "template": "CreditCard", "currency": "GBP", "isActive": true,
  "statementClosingDay": 5, "paymentDueDays": 25,
  "tracksZeroPercentOffers": true, "zeroPercentOfferMinimumPurchase": 99.00, "zeroPercentOfferMonths": 4 }
```

**Expenses** (`POST /api/v1/financial/expenses`, `PUT /api/v1/financial/expenses/{id}`, and every response carrying
`ExpenseDTO`, including the card grid's `AccountTransactionDTO.expense`): `ExpenseCreateDTO`, `ExpenseUpdateDTO` and
`ExpenseDTO` gain `offerEndDate` (`date?`).

```json
{ "date": "2026-10-04", "description": "Robert Dyas", "value": 102.94, "categoryId": "…",
  "creditCardId": "…", "invoiceDate": "2026-10-01", "offerEndDate": "2027-02-04" }
```

| Case | Status | Detail |
|---|---|---|
| Minimum purchase negative, above 100,000.00 or with more than 2 decimals, or missing with tracking on | 400 | "Enter an amount from 0.00 to 100,000.00 with up to 2 decimal places." Nothing saved |
| Offer length outside 1–120, or missing with tracking on | 400 | "Enter a number of months from 1 to 120." |
| Tracking on a non-card template | 400 | "Only credit cards can track 0% offers." |
| Tracking turned off with 0% charges | 400 | "This card has 0% offers or part payments. Remove them before turning tracking off." |
| End date on or before the charge date | 400 | "The offer must end after the purchase date." |
| Value below the card's minimum | 400 | "0% offers on this card need a purchase of at least £99.00." |
| End date on a refund | 400 | "A refund can't have an offer end date." |
| End date on a card that doesn't track offers | 400 | "This card doesn't track 0% offers." |
| End date on a bank expense or a settled charge | 400 | "Only a card charge can have a 0% offer." |
| Removing the offer, changing the card or moving the statement of a 0% charge on a paid statement | 400 | "This charge's statement is paid; unmark it first." |

## 6. Data Model

**CashFlow data file (`data-cashflow.json`)**:

| Key | Type | Rule |
|---|---|---|
| `Accounts[].ZeroPercentOffers.MinimumPurchase` | decimal 0.00–100,000.00 | Only on accounts with `HasStatements`; key present means tracking is on |
| `Accounts[].ZeroPercentOffers.LengthMonths` | int 1–120 | Always with `MinimumPurchase` |
| `Expenses[].OfferEndDate` | date, omitted when null | Only on unpaid charges of a tracked card, after `ChargeDate` |

Both are omitted when not set. No migration; the data version stays 5. Existing files load with no card tracking and
no offers; nothing existing changes. The PayPal records the PRD names are fixed by hand after release (§4 stage 3's
edit flow).

## 7. Testing Strategy

| Test File | Type | Stage | Target |
|---|---|---|---|
| `Tests/Financial.CashFlow.Domain.Tests/ValueObjects/ZeroPercentOfferRuleTests.cs` | Unit | 1 | Validation, `Allows`, default end date |
| `Tests/Financial.CashFlow.Domain.Tests/Entities/AccountTests.cs` | Unit | 1 | Set, capability guard, template change clears |
| `Tests/Financial.CashFlow.Domain.Tests/Entities/ExpenseTests.cs` | Unit | 1 | `SetOfferEndDate` rules, re-check in `UpdateDetails` |
| `Tests/Financial.CashFlow.Infrastructure.Tests/Persistence/AccountJsonConverterTests.cs`, `CashFlowTypeInfoResolverTests.cs` | Unit | 1 | Round trip, omitted when null, old file |
| `Tests/Financial.CashFlow.Domain.Tests/Rules/CardStatementLedgerTests.cs`, `CardChargeFilterTests.cs` | Unit | 1 | Amount to pay, paid state |
| `Tests/Financial.Api.Tests/Acceptance/CardZeroPercentOfferAcceptanceTests.cs` | Integration (AC) | 1–3 | `-01`, `-02`, `-04` to `-06`, `-09` to `-11` |
| `AccountAdminServiceTests`, `AccountQueryServiceTests` | Unit | 2 | Validation before save, tracking off refused, mapping |
| `AccountFormDialog.test.tsx`, `useAdminAccounts.test.ts`, `AdminAccountsPage.test.tsx` | Unit (Vitest) | 2 | Switch, defaults, validation, requests (`-01`, `-02`) |
| `ExpenseServiceTests` | Unit | 3 | Create and update with an offer, update order, paid-statement locks |
| `useExpenseForm.test.ts`, `ExpenseForm.test.tsx`, `useAccountActionForms.test.ts`, `AccountTransactionsGrid.test.tsx`, `PotWithdrawalForm.test.tsx` | Unit (Vitest) | 3 | Checkbox, defaults, validation, request, tag, pot form (`-03`, `-06` to `-08`, `-10`) |

| Test Function | Stage | Description | Assertions |
|---|---|---|---|
| `ZeroPercentOfferRuleTests.Create_OutOfRange_Throws` (theory: minimum −0.01, 100,000.01, 99.001; length 0, 121) | 1 | Validation | `ArgumentException` with the §5 message |
| `ZeroPercentOfferRuleTests.DefaultEndDate_AddsTheLength` (theory: 4 Oct 2026 + 4 → 4 Feb 2027; + 6 → 4 Apr 2027; 31 Oct + 4 → 28 Feb 2027) | 1 | Default | Date |
| `ZeroPercentOfferRuleTests.Allows_AtTheMinimum` (theory: 98.99 false, 99.00 true) | 1 | Minimum | Bool |
| `AccountTests.SetZeroPercentOffers_OnANonCardTemplate_Throws`; `…_TemplateChangeAwayFromCard_ClearsIt` | 1 | Guard | Throws; null after change |
| `ExpenseTests.SetOfferEndDate_OnATrackedCard_SetsIt` | 1 | £102.94 dated 4 Oct, end 4 Feb 2027 | Stored |
| `ExpenseTests.SetOfferEndDate_Rejected` (theory: refund; bank expense; pot-withdrawal charge; untracked card; £98.99 with minimum £99.00; end on and before the charge date) | 1 | Rules | §5 message for each |
| `ExpenseTests.SetOfferEndDate_YearsAfterTheChargeDate_IsAccepted` `[AC -05]` | 1 | End 4 Oct 2031 | Stored |
| `ExpenseTests.UpdateDetails_KeptOffer_ValueLoweredBelowTheMinimum_Throws`; `…_DateOnOrAfterTheEndDate_Throws`; `…_CardChangedToAnUntrackedCard_Throws` | 1 | Re-check | Messages |
| `ExpenseTests.UpdateDetails_KeptOffer_MinimumRaisedOnTheCardAfterwards_StillSaves` | 1 | Card minimum raised to £150.00, description edited | Saved, offer kept |
| `AccountJsonConverterTests.ZeroPercentOffers_RoundTrips_AndIsOmittedWhenNull`; `CashFlowTypeInfoResolverTests.Expense_OfferEndDate_RoundTrips_AndIsOmittedWhenNull` | 1 | Persistence | Same values back; no key when null |
| `CardStatementLedgerTests.MonthRow_ZeroPercentCharge_IsInTheTotalButNotTheAmountToPay` | 1 | £102.94 offer + £20.00 charge | Total £122.94, amount to pay £20.00, Unpaid |
| `CardStatementLedgerTests.MonthRow_OnlyAZeroPercentCharge_HasNothingDue` | 1 | £102.94 offer alone | Amount to pay £0.00, NothingDue |
| `CardStatementLedgerTests.MonthRow_PaidStatement_CarriesNoCreditForTheZeroPercentCharge` | 1 | Paid by a £20.00 transfer | Credit carried £0.00 |
| `CardChargeFilterTests.IsPaid_ZeroPercentChargeOnAPaidStatement_IsFalse`; `IsPaidThroughStatement_…_IsFalse`; `IsOnPaidStatement_…_IsTrue` | 1 | Paid state | Bools |
| `CardZeroPercentOfferAcceptanceTests.SeededOffer_CountsInTotalsButNotInTheAmountToPay` `[AC -04]` | 1 | Seed tracked card and £102.94 offer on October 2026 | October category totals £102.94; card total owed includes £102.94; October statement amount to pay £0.00 |
| `CardZeroPercentOfferAcceptanceTests.PotWithdrawalByTrackedCard_IsSavedOnItsStatementWithNoOffer` `[AC P74-F06 -01]` | 1 (changed after F03, replaced by F06) | Seed tracked card; POST pot withdrawal paid by it | 201; the charge is on the chosen statement with no offer |
| `CardZeroPercentOfferAcceptanceTests.FileWithoutOffers_LoadsUnchangedAtVersion5` | 1 | Test data file | No tracking, no offers; version 5 on save; statement amounts to pay unchanged |
| `CardZeroPercentOfferAcceptanceTests.SaveCard_WithTracking_ReturnsTheRule` `[AC -01]` | 2 | PUT tracking with 99.00 and 4, then GET | Same values |
| `CardZeroPercentOfferAcceptanceTests.SaveCard_OfferLengthOutOfRange_Returns400` `[AC -01]` | 2 | Length 0, 121 | 400 with the message; GET unchanged |
| `CardZeroPercentOfferAcceptanceTests.TurnTrackingOff_WithAnOffer_Returns400` `[AC -02]` | 2 | Seed offer; PUT tracking false | 400 with the message; still tracking |
| `AccountAdminServiceTests.Update_InvalidRule_SavesNothing`; `Update_TrackingOffWithOffers_SavesNothing`; `Update_TrackingOff_ClearsTheRule` | 2 | Service | Repository not saved; rule null |
| `AccountQueryServiceTests.ToAccountDto_MapsTheRuleAndHasZeroPercentOfferCharges` | 2 | Mapping | Values; flag |
| `AccountFormDialog`: `[AC -01]` turning the switch on shows the rule prefilled with 99.00 and 4; length 0 and 121 show the message and block saving; `[AC -02]` turning it off on a card with 0% charges puts it back on with the message; hidden for a bank template; submits the three values | 2 | Render and submit | Accessible names, messages, payload |
| `useAdminAccounts`: deactivating keeps the rule; `AdminAccountsPage`: create sends it | 2 | Requests | Values carried |
| `ExpenseServiceTests.Add_WithOfferEndDate_SavesIt`; `Update_LowerValueAndRemoveOffer_Saves`; `Update_ZeroPercentChargeOnAPaidStatement_ChangesTheEndDate`; `Update_ZeroPercentChargeOnAPaidStatement_RemovingTheOffer_Throws` | 3 | Service | Saved; saved; saved; paid-statement message |
| `CardZeroPercentOfferAcceptanceTests.EndDateOnOrBeforeTheChargeDate_Returns400_YearsAfter_IsAccepted` `[AC -05]` | 3 | POST charges | 400 with the message; 200 |
| `CardZeroPercentOfferAcceptanceTests.BelowTheMinimum_Returns400_AndCountsInTheAmountToPay` `[AC -06]` | 3 | £98.99 with an end date; £98.99 without; £99.00 with | 400; amount to pay includes £98.99; 200 with offer |
| `CardZeroPercentOfferAcceptanceTests.ChargeMovedToItsPurchaseStatementAndTicked_AddsNothingToItsAmountToPay` `[AC -09]` | 3 | Seed £102.94 on February 2027; PUT invoice October 2026 and end date | Saved with end date; October amount to pay unchanged by it |
| `CardZeroPercentOfferAcceptanceTests.RemovingTheOffer_PutsTheFullAmountBackIntoTheAmountToPay` `[AC -11]` | 3 | PUT without `offerEndDate` | Amount to pay rises by £102.94 |
| `useExpenseForm` / `ExpenseForm`: `[AC -03]` ticking on a charge dated 4 Oct 2026 with length 4 fills 4 Feb 2027; `[AC -07]` length 6 fills 4 Apr 2027; the end date follows a date edit until edited by hand; `[AC -06]` £98.99 hides the checkbox and shows "0% offers start at £99.00 on this card.", £99.00 shows it; a ticked box stays with the minimum message when the value is lowered; end date on the charge date shows the end-date message; `[AC -08]` no checkbox for an untracked card or a refund; the request carries `offerEndDate`, null when unticked; an edited 0% charge opens ticked with its end date; save failure shows "The charge couldn't be saved. Try again." | 3 | Form | Fields, messages, payload |
| `useAccountActionForms`: the locked card carries the card's offer terms | 3 | Locked card | `zeroPercentOffers` |
| `AccountTransactionsGrid`: a 0% charge shows "0% until 4 Feb 2027" next to its description; a charge without an offer shows no tag | 3 | Tag | Text present / absent |
| `PotWithdrawalForm`: `[AC -10]` a withdrawal paid by a tracked card shows no "0% offer" option | 3 | Pot form (unchanged code) | No checkbox |

`-NN` above abbreviates `P74-F02-zero-percent-offers-NN`; every trait and test title uses the full id.

**Definition of Done checks:** backend stages run `dotnet test` and, for stages 2 and 3, the contract regeneration of
CLAUDE.md; web stages run `npm run lint`, `npm test` and `npm run build`, the `docs/ui/review-checklist.md` items for
every touched view, and a browser check on `data/dev/data-cashflow.json` (never the live file). Strict no-comments
policy in all code.
