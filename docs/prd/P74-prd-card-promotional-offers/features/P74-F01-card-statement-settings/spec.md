# Spec: Card Statement Settings

**Complexity:** medium

## 1. Technical Overview

**What:** Any credit card gets two optional settings: "Statement closes on day" (1–28) and "Payment due days after
closing" (1–60, only with a closing day). The closing day decides which statement a charge goes on. The due days give
every statement a due date, worked out live, that a typed due date overrides for its own statement. With due days
set, the card's due date is the oldest closed, unpaid statement's (else the next to close). The payment-due banner,
calendar sync and the expense form's default statement all use that date. With a closing day, a due date may fall up
to 60 days after closing, even in the next month.

**Why:** PayPal Credit closes on the 5th and is due 25 days later; the app's calendar-month statements put charges on
the wrong statement and need every due date typed. F03 and F04 build their statement balances and warnings on these
closing and due dates.

**Scope:**
- Included: everything in §4, in four PRs; cards without the settings keep today's behaviour exactly.
- Excluded: the tracking switch and 0% offer rule (F02); the minimum payment rule (F03); moving existing charges when
  a closing day is set; storing calculated due dates; a data migration (none needed, §6).

**PRD traceability:** Provides → §5 (`AccountDTO`, `AccountStatementDTO`) and §3; Capabilities → §3 and §4;
Experience → §4 stages 2 and 4; Error Handling → §5; Section 9 `P74-F01-card-statement-settings-01` to `-14` → §7.
The cross-feature criteria that name F01 are tested by F03 and F04, which consume it.

**Decisions taken with the user (2026-12-12):** F01 holds only the closing day and due days; no data version change;
due dates calculated live and never stored, a typed date wins; the card's due date with due days set is the oldest
closed unpaid statement's, else the next to close; with a closing day a due date may be from the day after closing to
60 days later; four stages (domain; settings API and form; due dates backend; web statements and expense form); on a
card with due days, typing a due date affects only its own statement.

## 2. Architecture Impact

Additive, inside the CashFlow bounded context. A new `StatementSchedule` value object on `Account` holds both
settings and the date rules; `Expense` uses it for the statement month; `CardDueDate` uses it for due dates and the
card's due date. No new project, endpoint or dependency.

```mermaid
graph TD
    S1["Stage 1: StatementSchedule, Account, AccountJsonConverter, Expense"] --> S2["Stage 2: account DTOs, AccountAdminService, AccountQueryService, account form"]
    S1 --> S3["Stage 3: CardDueDate, StatementDueDateService, AccountStatementDTO, card due date callers"]
    S2 --> S4["Stage 4: CardStatementsTab, StatementDueDateForm, expense form default"]
    S3 --> S4
```

Stages run in order 1 → 2 → 3 → 4. Stage 1 can be set only by editing the data file (acceptance tests seed it);
stage 2 makes it editable; stage 3 makes due days do something; stage 4 shows it in the web.

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Where the settings live | `Domain/ValueObjects/StatementSchedule.cs`: `ClosingDay` (int 1–28) and `DueDays` (int? 1–60), created by `StatementSchedule.Create(closingDay, dueDays)` which throws `ArgumentException` with the PRD messages. `Account.StatementSchedule` (null when not set or when the template lacks `HasStatements`) and `Account.SetStatementSchedule(StatementSchedule?)` guarded by `EnsureHasStatements` ("Only credit cards have a statement closing day."), like `SetCashback`; clearing with null is allowed on any template. `ApplyCapabilityDefaults` clears it when the template changes | Two loose int fields on `Account` | One object keeps "due days need a closing day" impossible to break, and owns the date rules below |
| Date rules | `StatementSchedule.StatementMonthOf(date)` (first of month; day ≤ N → that month, else next), `ClosingDate(year, month)` (day N), `CalculatedDueDate(year, month)` (closing + DueDays, or null), `DueDateWindow(year, month)` (closing + 1 to closing + 60) | Rules in `CardDueDate` and `Expense` separately | One place; `Expense`, `CardDueDate` and stage 3's DTO all read it |
| Statement on create | `Expense.Create` defaults `InvoiceDate` to `creditCard.StatementMonthOf(date)` (the closing day's statement, or the calendar month without one); a requested invoice date still wins | Default in `ExpenseService` | Every caller of `Expense.Create` (imports, round-ups, the API) gets the same rule |
| Statement of a pot withdrawal paid by card | `PotWithdrawalValidator` defaults the statement month to `card.StatementSchedule?.StatementMonthOf(date) ?? FirstOfMonth(date)` when the request names none; a requested month still wins (stage 3; the web default in `statementMonthOptions` / `usePotWithdrawalForm` is stage 4) | Leave the calendar month | User decision 2026-12-12: a pot withdrawal on a card follows the closing day like `Expense.Create`; `PotWithdrawal` passes the month to `Expense.Create` explicitly, so the domain default never applies |
| Statement on edit | `InvoiceDateAfterUpdate`: when neither the charge date nor the card changes, keep `InvoiceDate`. When either changes and the stored month followed the old date (equal to the old date's calendar month or to the old card's current schedule month), use the new card's schedule month for the new date; otherwise keep the pinned month. The old closing day is not stored, so after a closing-day change a charge that followed the previous one counts as pinned | Re-derive on every save | PRD: setting or changing a closing day never moves an existing charge; only a date edit does |
| Persistence | `AccountRecord` gains `StatementSchedule` (`StatementScheduleRecord(int ClosingDay, int? DueDays)`, `JsonIgnore(WhenWritingNull)`); read applies it through `SetStatementSchedule` | A version 6 step | Same as `Cashback` and `SettledOn` after V5; older files load with no schedule; version stays 5 |
| Request contract | `AccountCreateDTO` and `AccountUpdateDTO` gain `int? StatementClosingDay` and `int? PaymentDueDays`; `AccountDTO` gains the same two (read). Null clears. Values sent for a template without `HasStatements` are rejected: "Only credit cards have a statement closing day." | A separate settings endpoint | The account form saves everything in one request; the web builders are updated in the same stage |
| Calculated due dates | Never stored. `CardDueDate.ResolveFor(card, year, month, storedStatement)` returns the typed date (source `FromStatement`), else the schedule's calculated date (`Calculated`), else null | Write calculated dates onto statements | User decision; changing the setting needs no rewrite |
| Card due date | `CardDueDate.For(card, expenses, statements, transfers, today)` (builds the ledger itself, only when due days are set) returns `CardDueDateEntry(StatementMonth, DueDate)?`. With due days: the oldest ledger month whose closing date ≤ today and status `Unpaid`; else the statement `StatementMonthOf(today)`. Without due days: today's rule (latest typed date) with its statement month | Keep returning a bare `DateOnly?` | With a due date in the following month, callers that looked up the ledger by the due date's month (`PaymentsDueService`, calendar sync) would read the wrong statement; they now use the entry's `StatementMonth` |
| Due-date window | `CardDueDate.EnsureDueDateAllowed(card, ledgerMonth, date)`: with a schedule, closing + 1 to closing + 60, message "The due date must be between 21 November 2026 and 19 January 2027." (`d MMMM yyyy`, invariant culture); without, today's same-month rule and message | Window only for cards with due days | User decision: any card with a closing day |
| Typing a due date | `CardDueDate.SetOn`: with due days set, sets only that statement; without, clears the later statements' typed dates as today | Same clearing everywhere | User decision; with due days each statement has its own date |
| First open statement month | With a closing day: the month after the latest paid or settled statement, else null. Without: today's rule | Keep today's rule | Today's rule is built on the latest due date's month, which a next-month due date or a calculated date would shift |
| Statement DTO | `AccountStatementDTO.DueDate` is the resolved date; new `DueDateSource` (`"Calculated"`, `"FromStatement"` or null), `DueDateEarliest` and `DueDateLatest` (the window, for the editor) | Web works out the window itself | One rule; the web shows what the API decides |
| Web default statement | `computeDefaultInvoiceMonth(date, firstOpenStatementMonth, closingDay)`; `useExpenseForm` takes the closing day from the locked card (`LockedCard.statementClosingDay`, filled from the screen's `AccountDto`, as `AccountDetailDTO` has no closing day); a pot withdrawal takes it from the picked card's `AccountDto` | A closing-day lookup for an unlocked card in the expense form | User decision 2026-12-13: the expense form has no card picker (charges are added from the card's screen), so PRD criterion `-12`'s picker is the pot withdrawal's card select |
| Editing a calculated due date | The editor opens with the calculated date and its hint says "Calculated from the card's closing day and due days. Saving it keeps this date for this statement." before the window; Clear is offered only for a typed date | Save as a no-op when unchanged | UI review: saving makes the date typed, so the form says so |

## 4. Component Overview

**Stage 1 — Domain** (branch `feat/p74-f01-statement-schedule-domain`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Domain/ValueObjects/StatementSchedule.cs` | New | Settings value object | `Create` with validation and messages; `StatementMonthOf`, `ClosingDate`, `CalculatedDueDate`, `DueDateWindow` |
| `Financial.CashFlow.Domain/Entities/Account.cs` | Modified | Card settings | `StatementSchedule`, `SetStatementSchedule`, `EnsureHasStatements`, clear in `ApplyCapabilityDefaults` |
| `Financial.CashFlow.Infrastructure/Persistence/AccountJsonConverter.cs` | Modified | Persistence | `StatementScheduleRecord`, written only when set, applied on read |
| `Financial.CashFlow.Domain/Entities/Transactions/Expense.cs` | Modified | Statement assignment | Default in `Create`; date-change rule in `InvoiceDateAfterUpdate` |

Tests: `StatementScheduleTests` (new), `AccountTests`, `ExpenseTests`, `AccountJsonConverterTests`, new
`Tests/Financial.Api.Tests/Acceptance/CardStatementScheduleAcceptanceTests.cs`. Four code files.

**Stage 2 — Settings API and account form** (branch `feat/p74-f01-statement-settings-form`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Application/DTOs/AccountCreateDTO.cs` | Modified | Create request | `StatementClosingDay`, `PaymentDueDays` |
| `Financial.CashFlow.Application/DTOs/AccountUpdateDTO.cs` | Modified | Update request | Same |
| `Financial.CashFlow.Application/DTOs/AccountDTO.cs` | Modified | Read model | Same |
| `Financial.CashFlow.Application/Services/AccountAdminService.cs` | Modified | Create/update | Reject values on templates without `HasStatements`; build `StatementSchedule` before `ApplyAndSaveAsync` so an invalid value saves nothing; set it |
| `Financial.CashFlow.Application/Services/AccountQueryService.cs` | Modified | Read mapping | Map both in `ToAccountDto` |
| `Financial.Web/src/components/AccountFormDialog.tsx` | Modified | Account form | "Statement" section for `HasStatements` templates: closing day (placeholder "Last day of the month", helper "Leave empty for the last day of the month. Charges after this day go on the next statement."), then "Payment due days after closing" (helper "Leave empty to type each statement's due date.") once a closing day is entered, both whole-number text inputs; fallback save error "The account couldn't be saved. Try again."; validation messages; dirty tracking; `toRequest` |
| `Financial.Web/src/hooks/useAdminAccounts.ts` | Modified | Deactivate | `toUpdateRequest` carries both values |
| `Financial.Web/src/pages/AdminAccountsPage.tsx` | Modified | Create mapping | Sends both values |
| `Tests/Financial.Api.Tests/Contract/openapi-v1.snapshot.json`, `Financial.Web/src/api/generated/openapi.ts` | Regenerated | Contract | Three schemas gain the two fields |

Tests: `AccountAdminServiceTests`, `AccountQueryServiceTests`, the stage 1 acceptance class (criteria `-01`, `-05`,
`-08`), `AccountFormDialog.test.tsx`, `useAdminAccounts.test.ts`, `AdminAccountsPage.test.tsx`, and web fixtures typed
with `AccountDto`. Eight code files, two generated.

**Stage 3 — Due dates** (branch `feat/p74-f01-calculated-due-dates`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.CashFlow.Domain/Rules/CardDueDate.cs` | Modified | Due-date rules | `ResolveFor`, `CardDueDateEntry`, new `For`, `DueDateWindow(card, year, month)` (the schedule's window, else the statement's month), window in `EnsureDueDateAllowed`, `SetOn` per §3, `FirstOpenStatementMonth` per §3 |
| `Financial.CashFlow.Application/Services/StatementDueDateService.cs` | Modified | Due-date editing | Pass the card to the window check |
| `Financial.CashFlow.Application/DTOs/AccountStatementDTO.cs` | Modified | Statement row | `DueDateSource`, `DueDateEarliest`, `DueDateLatest` |
| `Financial.CashFlow.Application/Services/AccountQueryService.cs` | Modified | Statement rows, card due date | Resolved due date, source and window per row; `AccountDTO.DueDate` from the entry |
| `Financial.CashFlow.Application/Services/CreditCardAccounts.cs` | Modified | Card due date helper | `GetCardDueDate(card, today)` returns the entry, using the ledger |
| `Financial.CashFlow.Application/Services/PaymentsDueService.cs` | Modified | Banner | Ledger month from the entry's statement month |
| `Financial.CashFlow.Application/Services/CreditCardCalendarSyncService.cs` | Modified | Calendar | Statement month from the entry for the amount due and the "invoice synced" check |
| `Financial.CashFlow.Application/Validation/PotWithdrawalValidator.cs` | Modified | Pot withdrawal by card | Default statement month from the card's closing day (§3) |
| contract snapshot and `openapi.ts` | Regenerated | Contract | `AccountStatementDTO` gains three fields |

Tests: `CardDueDateTests`, `StatementDueDateServiceTests`, `AccountQueryServiceTests`, `PaymentsDueServiceTests`,
`CreditCardCalendarSyncServiceTests`, `PotsServiceTests`, `DataFileMigratorTests` (new `For` signature), the web
statement fixtures typed with `AccountStatementDto` (the three new fields, the same change in each), new
`Tests/Financial.Api.Tests/Acceptance/CardCalculatedDueDateAcceptanceTests.cs`. Eight code files, two generated.

**Stage 4 — Web statements and expense form** (branch `feat/p74-f01-statement-settings-web`)

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Web/src/components/CardStatementsTab.tsx` | Modified | Statements list | "Calculated" / "From statement" text beside the due date |
| `Financial.Web/src/components/StatementDueDateForm.tsx` | Modified | Due-date editor | `min`/`max` and hint from `dueDateEarliest`/`dueDateLatest` |
| `Financial.Web/src/hooks/useStatementDueDateForm.ts` | Modified | Editor validation | Window check with the API's message |
| `Financial.Web/src/utils/expenseDefaults.ts` | Modified | Default statement | Closing day argument |
| `Financial.Web/src/hooks/useExpenseForm.ts` | Modified | Expense form | Closing day of the locked card; an edited charge on its date's calendar or schedule month follows its date |
| `Financial.Web/src/hooks/formSettings.ts` | Modified | Locked card | `LockedCard.statementClosingDay` |
| `Financial.Web/src/hooks/useAccountActionForms.ts` | Modified | Account screen forms | Fills the locked card's closing day from the screen's `AccountDto` |
| `Financial.Web/src/utils/statementMonths.ts` | Modified | Statement month rule | `statementMonthOf(date, closingDay)`; `statementMonthOptions` starts at the statement the date falls on |
| `Financial.Web/src/hooks/useStatementMonthOptions.ts` | Modified | Statement options | Passes the card's closing day to `statementMonthOptions` |
| `Financial.Web/src/hooks/usePotWithdrawalForm.ts` | Modified | Pot withdrawal by card | Closing day of the picked card from its `AccountDto`, so the default statement follows it (user decision 2026-12-12, matching stage 3's `PotWithdrawalValidator`) |

Tests: `CardStatementsTab.test.tsx`, `useStatementDueDateForm.test.ts`, `useExpenseForm.test.ts`,
`useStatementMonthOptions.test.ts`, `usePotWithdrawalForm.test.ts`. Ten code files (user-approved overage, 2026-12-13) and
`AccountScreenPage.css` for the badge spacing. The PRD's F01 boxes are ticked
here, in their own commit.

## 5. API Contracts

No endpoint is added.

**Account requests and read model** (`POST /api/v1/financial/accounts`, `PUT /api/v1/financial/accounts/{id}`,
`GET /api/v1/financial/accounts`): `AccountCreateDTO`, `AccountUpdateDTO` and `AccountDTO` gain:

| Field | Type | Validation | Description |
|---|---|---|---|
| `statementClosingDay` | `int?` | 1–28 | Null: calendar-month statements |
| `paymentDueDays` | `int?` | 1–60, only with a closing day | Null: due dates typed by hand |

```json
{ "name": "Paypal Credit", "template": "CreditCard", "currency": "GBP", "isActive": true,
  "statementClosingDay": 5, "paymentDueDays": 25 }
```

**Statement rows** (`GET /api/v1/financial/accounts/{id}`, statements): `AccountStatementDTO` gains:

| Field | Type | Description |
|---|---|---|
| `dueDate` | `date?` | Resolved: typed, else calculated, else null |
| `dueDateSource` | `string?` | `"FromStatement"`, `"Calculated"` or null |
| `dueDateEarliest` | `date?` | Window start (day after closing, or first of the month) |
| `dueDateLatest` | `date?` | Window end (closing + 60, or last of the month) |

```json
{ "year": 2026, "month": 12, "dueDate": "2026-12-30", "dueDateSource": "Calculated",
  "dueDateEarliest": "2026-12-06", "dueDateLatest": "2027-02-03" }
```

| Case | Status | Detail |
|---|---|---|
| Closing day outside 1–28 | 400 | "Enter a day from 1 to 28." Nothing saved |
| Due days outside 1–60 | 400 | "Enter a number of days from 1 to 60." |
| Due days without a closing day | 400 | "Set the statement closing day before the due days." |
| Either value on a non-card template | 400 | "Only credit cards have a statement closing day." |
| Typed due date outside the window (`PUT …/statements/{y}/{m}/due-date`) | 400 | "The due date must be between 21 November 2026 and 19 January 2027." or the existing "The due date must be in November 2026." |

## 6. Data Model

**CashFlow data file (`data-cashflow.json`)**, per account in `Accounts[]`:

| Key | Type | Rule |
|---|---|---|
| `StatementSchedule.ClosingDay` | int 1–28 | Only on accounts with `HasStatements` |
| `StatementSchedule.DueDays` | int 1–60, omitted when null | Only with `ClosingDay` |

`StatementSchedule` is omitted when not set. No migration; the data version stays 5. Calculated due dates are never
written; a typed due date stays in `CardStatements[].DueDate` as today.

## 7. Testing Strategy

| Test File | Type | Stage | Target |
|---|---|---|---|
| `Tests/Financial.CashFlow.Domain.Tests/ValueObjects/StatementScheduleTests.cs` | Unit | 1 | Validation, statement month, closing, calculated date, window |
| `Tests/Financial.CashFlow.Domain.Tests/Entities/AccountTests.cs` | Unit | 1 | Set, capability guard, template change clears |
| `Tests/Financial.CashFlow.Domain.Tests/Entities/ExpenseTests.cs` | Unit | 1 | Create default, edit rules |
| `Tests/Financial.CashFlow.Infrastructure.Tests/.../AccountJsonConverterTests.cs` | Unit | 1 | Round trip, omitted when null, old file |
| `Tests/Financial.Api.Tests/Acceptance/CardStatementScheduleAcceptanceTests.cs` | Integration (AC) | 1–2 | `-01` to `-05`, `-08`, `-13` |
| `AccountAdminServiceTests`, `AccountQueryServiceTests` | Unit | 2 | Validation before save, mapping |
| `AccountFormDialog.test.tsx`, `useAdminAccounts.test.ts`, `AdminAccountsPage.test.tsx` | Unit (Vitest) | 2 | Fields, validation, requests |
| `Tests/Financial.CashFlow.Domain.Tests/Rules/CardDueDateTests.cs` | Unit | 3 | Resolve, card due date, window, `SetOn`, first open month |
| `StatementDueDateServiceTests`, `PaymentsDueServiceTests`, `CreditCardCalendarSyncServiceTests` | Unit | 3 | Window through the service; entry's statement month |
| `PotsServiceTests` | Unit | 3 | Pot withdrawal by card defaults its statement by the closing day |
| `Tests/Financial.Api.Tests/Acceptance/CardCalculatedDueDateAcceptanceTests.cs` | Integration (AC) | 3 | `-06`, `-07`, `-09` to `-11`, `-14` |
| `CardStatementsTab.test.tsx`, `useStatementDueDateForm.test.ts`, `useExpenseForm.test.ts`, `useStatementMonthOptions.test.ts`, `usePotWithdrawalForm.test.ts` | Unit (Vitest) | 4 | Marker, window, default statement (`-06`, `-07`, `-09`, `-12`) |

| Test Function | Stage | Description | Assertions |
|---|---|---|---|
| `StatementScheduleTests.Create_OutOfRange_Throws` (theory: day 0, 29; due 0, 61; due without day) | 1 | Validation | `ArgumentException` with the §5 message |
| `StatementScheduleTests.StatementMonthOf_ClosingDay5` (theory: 5 Nov → Nov, 6 Nov → Dec, 31 Dec → Jan next year) | 1 | Assignment | First of the right month |
| `StatementScheduleTests.CalculatedDueDate_25Days` | 1 | 5 Nov + 25, 5 Dec + 25 | 30 Nov, 30 Dec |
| `StatementScheduleTests.DueDateWindow_ClosingDay20` | 1 | Nov statement | 21 Nov to 19 Jan |
| `AccountTests.SetStatementSchedule_OnANonCardTemplate_Throws`; `…_TemplateChangeAwayFromCard_ClearsIt` | 1 | Guard | Throws; null after change |
| `ExpenseTests.Create_OnACardWithClosingDay5_DefaultsToTheNextStatementAfterDay5` | 1 | 8 Nov | Invoice December |
| `ExpenseTests.UpdateDetails_DateUnchanged_KeepsTheStatementAfterAClosingDayIsSet` | 1 | Charge 8 Nov on November, schedule added, value edited | Still November |
| `ExpenseTests.UpdateDetails_DateChanged_FollowsTheScheduleMonth`; `…_PinnedMonth_KeepsIt` | 1 | Date edit | December; pinned month kept |
| `AccountJsonConverterTests.StatementSchedule_RoundTrips_AndIsOmittedWhenNull` | 1 | Persistence | Same values back; no key when null |
| `CardStatementScheduleAcceptanceTests.SeededClosingDay5_ChargesFollowTheClosingDay` `[AC -02]` `[AC -03]` | 1 | Seed schedule; POST charges 8 Nov and 5 Nov on it, 8 Nov on a card without | Dec, Nov; Nov |
| `CardStatementScheduleAcceptanceTests.ExistingCharges_StayOnTheirStatement` `[AC -04]` | 1 | Seed charge, then schedule, then edit its value | Statement unchanged |
| `CardStatementScheduleAcceptanceTests.FileWithoutSchedules_LoadsUnchangedAtVersion5` `[AC -13]` | 1 | Test data file | No schedule on any card; version 5 on save; statement totals unchanged |
| `CardStatementScheduleAcceptanceTests.SaveCard_WithClosingDayAndDueDays_ReturnsThem` `[AC -01]` | 2 | PUT then GET | 5 and 25 |
| `CardStatementScheduleAcceptanceTests.SaveCard_OutOfRange_Returns400` `[AC -05]` `[AC -08]` | 2 | Day 0, 29; due 0, 61; due without day | 400 with the message; GET unchanged |
| `AccountAdminServiceTests.Update_InvalidSchedule_SavesNothing` | 2 | Validate first | Repository not saved |
| `AccountFormDialog`: `[AC -01]` shows the Statement section for a credit card and submits both values; `[AC -05]` / `[AC -08]` show the messages and block saving; `[AC -08]` hides due days until a closing day is entered; hidden for a bank template | 2 | Render and submit | Accessible names, messages, payload |
| `useAdminAccounts`: deactivating keeps both values | 2 | `toUpdateRequest` | Request carries 5 and 25 |
| `CardDueDateTests.ResolveFor_TypedDate_WinsOverTheCalculatedOne`; `ResolveFor_NoTypedDate_IsTheClosingDatePlusTheDueDays`; `ResolveFor_NoTypedDateAndNoDueDays_IsNull` (theory: no schedule, closing day only) | 3 | Sources | Typed 29 Nov `FromStatement`; 30 Nov `Calculated`; null |
| `CardDueDateTests.For_WithDueDays_IsTheOldestClosedUnpaidStatementElseTheNextToClose`; `For_WithDueDays_StatementNotYetClosed_IsTheNextToClose`; `For_WithDueDays_TypedDateOfTheChosenStatementWins` | 3 | November closed unpaid on 12 Nov, then paid; closing 20 before it closes; typed 28 Nov | 30 Nov (Nov), then 30 Dec (Dec); 15 Dec (Nov); 28 Nov (Nov) |
| `CardDueDateTests.For_WithoutDueDays_ReturnsTheLatestTypedDateWithItsStatementMonth` | 3 | Today's behaviour | Latest typed date with its statement month; the existing tests' results unchanged |
| `CardDueDateTests.DueDateWindow_WithoutAClosingDay_IsTheStatementsMonth`; `DueDateWindow_WithAClosingDay_IsTheDayAfterClosingToSixtyDaysLater` | 3 | February without a schedule; November with closing day 20 | 1–28 Feb; 21 Nov to 19 Jan |
| `CardDueDateTests.EnsureDueDateAllowed_CardWithClosingDay20_AcceptsOnlyTheWindow` (theory) | 3 | 10 Dec, 21 Nov, 19 Jan ok; 20 Nov, 20 Jan rejected | Window message |
| `CardDueDateTests.SetOn_WithDueDays_SetsOnlyThatStatement`; `SetOn_WithAClosingDay_RefusesADateOutsideTheWindow`; without due days the existing `SetOn_DateInTheStatementsMonth_SetsItClearsTheCardsLaterDatesAndLeavesEarlierOnes` | 3 | Typing | Others unchanged; refused with the window message; later cleared |
| `CardDueDateTests.FirstOpenStatementMonth_WithClosingDay_IsTheMonthAfterTheLatestPaidOrSettled`; `FirstOpenStatementMonth_WithClosingDayAndNothingPaid_IsNull` | 3 | Rule | Month after; null |
| `PaymentsDueServiceTests.GetPaymentsDue_CardDueNextMonth_ReadsItsOwnStatement` | 3 | Closing 20, due days 28, May charge, clock 15 Jun | Banner 17 Jun from May's statement |
| `CreditCardCalendarSyncServiceTests.ResyncAsync_CardDueNextMonth_UsesItsStatementsAmountDue`; `TriggerSyncIfInvoiceSynced_CardDueNextMonth_ComparesWithTheDueDatesStatementMonth` | 3 | Closing 20, due days 25, clock 7 Sep | Event 14 Sep with August's amount; a September charge does not sync |
| `PotsServiceTests.WithdrawAsync_ByCardWithClosingDay3_DefaultsToTheNextStatementAfterDay3` | 3 | Withdrawal 4 Oct by a card closing on the 3rd, no month requested (the class clock is 5 Oct) | Charge invoice November |
| `CardCalculatedDueDateAcceptanceTests.Statements_ShowCalculatedDueDates` `[AC -06]` | 3 | Closing 5, due 25 | Nov 30 Nov, Dec 30 Dec, `Calculated` |
| `CardCalculatedDueDateAcceptanceTests.TypedDueDate_WinsAndSurvivesSettingChange` `[AC -07]` `[AC -14]` | 3 | Type 29 Dec; due days → 20; clear | `FromStatement`; 29 Dec kept; other statements unchanged; cleared → calculated |
| `CardCalculatedDueDateAcceptanceTests.ClosingDay20_DueDateWindow` `[AC -09]` | 3 | PUT due dates | 10 Dec 200; 20 Nov and 20 Jan 400 |
| `CardCalculatedDueDateAcceptanceTests.PaymentsDue_FollowTheOldestClosedUnpaidStatement`; `…_OldestClosedStatementPaid_FollowTheNextToClose` `[AC -10]` | 3 | Clock 27 Nov (the banner shows dates up to 5 days ahead); Nov unpaid, or seeded paid | Banner, account due date and calendar event 30 Nov (£40); once paid, account due date and event 30 Dec (£15), no banner |
| `CardCalculatedDueDateAcceptanceTests.CardWithoutDueDays_KeepsTodaysBehaviour` `[AC -11]` | 3 | No schedule | Same-month rule; latest typed date |
| `CardStatementsTab`: `[AC -06]` shows "Calculated"; `[AC -07]` shows "From statement" | 4 | Rows | Text present |
| `CardStatementsTab` / `useStatementDueDateForm`: `[AC -09]` limits and validates the window | 4 | Editor | `min`/`max`; message |
| `useExpenseForm`: on the card's screen with closing day 5, a charge dated 8 Nov defaults to December; editing the date follows it unless pinned | 4 | Default | `2026-12` |
| `usePotWithdrawalForm`: `[AC -12]` a withdrawal on a card picked in the form with closing day 5 dated 8 Nov defaults to December; 5 Nov and a card without a closing day stay on November; `useStatementMonthOptions` starts its options there | 4 | Default | `2026-12`; `2026-11` |

`-NN` above abbreviates `P74-F01-card-statement-settings-NN`; every trait and test title uses the full id.

**Definition of Done checks:** backend stages run `dotnet test` and, for stages 2 and 3, the contract regeneration of
CLAUDE.md; web stages run `npm run lint`, `npm test` and `npm run build`, the `docs/ui/review-checklist.md` items for
every touched view, and a browser check on `data/dev/data-cashflow.json` (never the live file).
