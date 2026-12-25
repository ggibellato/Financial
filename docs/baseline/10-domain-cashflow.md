# Domain: CashFlow Bounded Context

See legend in [README.md](README.md). Covers business capabilities implemented in `Financial.CashFlow.Domain`/`.Application`/`.Infrastructure`. No cross-references to the Investment context exist anywhere in this code (verified). It started from the user's personal `Despesas.xlsx` workbook.

## Accounts

**Purpose:** Every place that holds or owes money is an `Account`, built from a template (P60).

**Entity:** `Account` (Id, Name, Template, Currency, IsActive, and the settings its template allows: opening balance, round-up, cashback, their destinations, savings terms, pots, category, statement schedule, 0% offer rule, minimum payment rule, pending charges, other participant).

| Template | Holds | Currency |
|---|---|---|
| `Bank` | Real bank accounts | GBP |
| `CreditCard` | Cards with monthly statements | GBP |
| `Pots` | Savings split into named pots (Reserva) | GBP |
| `Settlement` | A running debt between the user and one other person (Mãe, Samuel) | BRL and/or GBP |
| `Savings` | Money that earns interest | GBP |

**Rules:**
- A template maps to a fixed set of capabilities (`AccountTemplates`), and rules ask for a capability, not for a template — **CONFIRMED** (`AccountTemplateReadRuleTests`).
- Balance = opening balance + the contribution of every record dated from the opening date to the chosen date — **CONFIRMED** (`AccountBalanceRuleTests`). Balances are always derived, never stored.
- Names are required, unique and at most 60 characters. An opening balance cannot be negative — **CONFIRMED**.
- Template and currency are locked once the account has records. An account with records cannot be deleted, only deactivated — **CONFIRMED**.
- An inactive account cannot be chosen for new records — **CONFIRMED** (`ActiveAccountRuleTests`).

**Reference storage pattern — CONFIRMED, project-wide standard:** entities refer to each other by GUID in the JSON file, resolved to object references on load. An unknown GUID makes the load fail. (P26's description of `IncomeSource` as a bare string is stale.)

**Application services:** `AccountAdminService`, `AccountQueryService`, `AccountGroupSummaryService`. **API:** `AccountsController`, `AccountGroupsController`. **Web:** `AccountsPage.tsx` (month overview with the tabs Accounts, Summary, Income, Tithe and All transactions), `AccountScreenPage.tsx` (one account), `AdminAccountsPage.tsx`.

**Note:** a "Bank" account here is unrelated to a "Broker" in the Investment context, even when both carry the same institution's name.

---

## Round-Up and Cashback

**Purpose:** Model banks that round card payments up to the next whole pound (P13) or pay cashback on spending (P65).

**Rules:**
- Suggested round-up = `ceil(Value) − Value` — **CONFIRMED** (P13 AC: "£9.40 → suggests £0.60").
- A round-up is allowed only on a positive expense paid directly from a bank with round-up on, from £0.00 to £0.99 — **CONFIRMED** (P13 §6 F02).
- It is not recalculated when the value is edited — **CONFIRMED** (P13 §6 F02, provisional TfL charges).
- The bank's balance goes down by the value plus the round-up — **CONFIRMED** (P13 §9).
- Cashback is suggested as rate × value and can be changed or cleared. It does not change the bank's balance and is not income — **CONFIRMED** (P65).
- Each can have a destination: none, a Savings account, or invested automatically. Round-ups go only to a "round-up only" Savings account; cashback only to one that is not — **CONFIRMED** (P66). The destination's balance is derived from the bank's expenses.

There is no connection to any bank; everything is typed in or suggested (**CONFIRMED**, P13 §7).

**Web:** `roundUp.ts`, `cashback.ts`, `moneyDestination.ts`.

---

## Transfers, Balance Adjustments, Pay In and Pay Out

**Entities:** `Transfer` (Date, SourceAccount, DestinationAccount, Amount, Note), `BalanceAdjustment` (Date, Account, TargetBalance, Delta, Note), `ExternalPayment` (Direction, Date, Account, Amount, Description).

**Rules:**
- A plain transfer runs between two different accounts that can send and receive transfers: Bank and Savings. The amount is above zero and the date is not in the future — **CONFIRMED** (`TransferTests`).
- Card payments and card credit refunds are also stored as `Transfer`, and can be changed only through their own operations — **OBSERVED**.
- A balance adjustment stores a target balance of zero or more; the server computes the `Delta`, which can be negative — **CONFIRMED**.
- Pay in and Pay out record money from or to somewhere outside the app. They change the balance but are neither income nor expense — **CONFIRMED** (P67).

**Known gap, accepted by the product owner:** a transfer does not check that the source has enough balance, unlike pot withdrawals.

**Application services:** `AccountTransferService`, `BalanceAdjustmentService`, `ExternalPaymentService`. **API:** `AccountTransfersController`, `BalanceAdjustmentsController`, `ExternalPaymentsController`. **Web:** `TransferForm.tsx`, `BalanceAdjustmentForm.tsx`, `ExternalPaymentForm.tsx`.

---

## Credit Cards and Statements

**Purpose:** A card charge does not reduce any bank balance until the card is paid. The card account shows what is owed.

**Entities:** the card is an `Account`; `CardStatement` (card, Year, Month, IsPaid, PaymentTransferId, SettledOn, DueDate, MinimumPayment).

**Rules:**
- A new expense has exactly one of a paying account or a card — **CONFIRMED** (P12).
- A charge belongs to a statement by card and `InvoiceDate` month, not by a stored link — **CONFIRMED**. The month comes from the charge's date, using the card's closing day when it has one, and can be chosen. An unpaid charge can move to a later unpaid statement.
- Marking a statement paid creates one transfer from the chosen bank to the card for the amount to pay. The charges themselves do not change — **CONFIRMED**. Unmarking deletes that transfer. Statements paid before this model are reversed by unsettling their charges.
- Marking a paid statement again, or unmarking an unpaid one, returns a conflict (409) — **CONFIRMED** (`CardStatementServiceTests`).
- On a paid statement only a charge's description, category and counts-as-tithe can change — **CONFIRMED** (`context.md`).
- Credit left on a card carries to the next statements, and can be refunded to a bank — **OBSERVED** (`CardStatementLedger`).
- A due date is typed on the statement, or calculated from the card's closing day and due days — **CONFIRMED** (P74).

**Cards that track 0% offers and part payments (P74):**
- Payments are recorded with date and amount instead of marking a statement paid. `CardPaymentOrder` works out what each payment covers.
- A charge can carry an offer end date, subject to the card's minimum purchase.
- The card shows each statement's status, the minimum payment, a breakdown of the balance and warnings. A refund can be applied to chosen charges or statements.

**Pending charges (P76):** a card can track charges not yet checked with the provider. A pending charge counts in every total; the card also shows the figures without the pending charges.

**Application services:** `CardStatementService`, `CardBreakdownService`, `CardRefundService`, `StatementDueDateService`, `StatementMinimumPaymentService`. **API:** `CardStatementsController`, `StatementDueDatesController`, `StatementMinimumPaymentsController`, card routes in `AccountsController` and `AccountTransfersController`. **Web:** `CardStatementsTab.tsx`, `PayCardStatementForm.tsx`, `RecordCardPaymentForm.tsx`, `CardBreakdownPanel.tsx`, `RefundApplicationPanel.tsx`.

**Calendar:** card due dates can sync to Google Calendar; see [08-integrations.md](08-integrations.md).

---

## Expense Tracking

**Entity:** `Expense` (Date, Description, Value, Category, PaymentSourceAccount or CreditCard, ChargeDate/InvoiceDate for cards, RoundUpAmount, CashbackAmount, CountsAsTithe, OperationId, ReportingMonth, OfferEndDate, IsPending, RefundTargets). Payment status, round-up suggestion, `IsInvestment` and `ReportingDate` are derived, not stored.

**Rules:**
- The value cannot be zero; a negative value is a refund or reimbursement — **CONFIRMED**.
- Totals by month use `ReportingDate`: a card charge counts in its statement month, whether paid or not — **CONFIRMED**.
- A new or changed category must be active, and so must all its parents — **CONFIRMED** (P30-F02, P75).
- `CountsAsTithe` is true by default and can be turned off per expense — **CONFIRMED** (P33-F02).
- An expense created by a pot operation can be changed only through that operation — **OBSERVED**.

**Application service:** `ExpenseService`. **API:** `ExpensesController`. **Web:** `ExpenseForm.tsx`, `useExpenseForm.ts`.

---

## Income & Income Sources

**Entities:** `Income` (Date, IncomeSource, GrossValue [nullable], NetValue, Account [nullable], Description [nullable, max 200 chars], PotsAccount [nullable]), `IncomeSource` (Name, IsActive, Group, PotsAccount [nullable]).

**Rules:**
- The account is optional. An income without one changes no balance but counts in the month's income and the tithe base — **CONFIRMED** (P33-F01).
- `NetValue ≥ 0` — **CONFIRMED**.
- The API still accepts an inactive income source — **CONFIRMED** (P26-F02).
- Groups are Salary, DividendoJuros and NonReportable. A DividendoJuros income paid into a Savings account is that account's interest — **CONFIRMED** (P64).
- When the source is linked to a Pots account, an income can be split into its pots. The amount split is the net value **minus the 10% tithe**, for any income source — **CONFIRMED** (`PotDeposit`, P36). The bank the income landed in funds the deposit.
- Income sources have full CRUD; one used by an income cannot be deleted — **CONFIRMED** (P39).

**Application services:** `IncomeService`, `IncomeSourceService`. **API:** `IncomesController`, `IncomeSourcesController`. **Web:** `IncomeForm.tsx`, `IncomeTab.tsx`, `IncomeSourcesPage.tsx`.

---

## Savings Accounts

**Purpose (P64):** Money that earns interest.

**Rules — CONFIRMED** (`context.md`, `SavingsTermsTests`):
- Terms: interest paid monthly or daily, tax-free or not, and a rate history where each rate has a start date.
- Interest is typed in as an income; the app does not calculate it.
- A Savings account can pay expenses (P70) but not recurring bills or card statements.
- A "round-up only" account takes no transfers in and no income other than its interest.

**Web:** `SavingsTermsFields.tsx`, `SavingsTermsSummary.tsx`.

---

## Recurring Bills ("Mensais")

**Purpose:** Recurring monthly bills (UK + Brazil), mirroring the spreadsheet's "Mensais" tab.

**Entity:** `RecurringBill` (DueDay [1–31], Description, Value, Area, Note, NitNumber, MinimumWageValue, Status: Unset/Scheduled/Paid, LastPaidCategoryId).

**Rules:**
- A UK bill can be marked paid together with an expense. A Brazilian bill records no expense — **CONFIRMED** (P41).
- `LastPaidCategoryId` keeps the category of the last expense that paid the bill, to pre-select it next time.
- A bill created in the app starts without `NitNumber` and `MinimumWageValue`; they can be filled in when editing it, and the spreadsheet import sets them — **CONFIRMED**.
- `ResetAllToUnsetAsync` — **CONFIRMED purpose:** run by the user once a month, at the start of the month, to reset all bills.

**Payments due:** `PaymentsDueService` lists unset bills and unpaid cards that fall due soon, for the banner at the top of the app (P42). When it fails, it returns an empty list instead of an error.

**Application services:** `MensaisService`, `PaymentsDueService`. **API:** `MensaisController`, `PaymentsDueController`. **Web:** `MensaisPage.tsx`, `RecurringBillsPage.tsx`, `PaymentDueBanner.tsx`.

---

## Categories

**Entity:** `Category` (Name, Active, IsInvestment, IsTithe, Parent [nullable]). Categories form a tree of any depth (P75).

**Rules:**
- Categories have full CRUD (P39). Names are unique among siblings and cannot contain `›`.
- `IsInvestment` and `IsTithe` belong to the top-level category and apply to everything below it. A move that would change them is refused — **CONFIRMED** (`CategoryTests`).
- A parent's total includes its sub-levels; its own expenses are its "(direct)" amount — **CONFIRMED** (`CategoryRollUpTests`).
- Deleting a sub-level in use moves its expenses and sub-categories to its parent, once the user agrees. A top-level category in use, or the category of a Pots account, cannot be deleted — **CONFIRMED** (`context.md`).
- An inactive category stays on existing records but is refused for new ones — **CONFIRMED** (P30-F02).

**"Viagem" naming — CONFIRMED, not a mistake:** the name comes from the spreadsheet and works as a general house/treats category, not only travel.

**Application service:** `CategoryService`. **API:** `CategoriesController`. **Web:** `CategoriesPage.tsx`, `CategoryCombobox.tsx`, `categoryTree.ts`.

---

## Tithe

**Purpose:** Computes 10% of the month's income and how much of it has been paid. Computed on every read; only the user's choices are stored.

**Ownership — CONFIRMED CashFlow-only.**

**Rules:**
- Income base = the net value of **every** income of the month, whatever its source or account, plus the month's investment income — **CONFIRMED** (P33-F01, P77).
- Investment income = the net amount of GBP credits of brokers marked "Include in tithe". It arrives through the port `IInvestmentIncomeReader`. Credits up to the "ignored through" month in the tithe settings are left out — **CONFIRMED** (P77).
- Tithe paid = expenses in a tithe category with `CountsAsTithe`, by `ReportingDate` — **CONFIRMED** (P33-F02).
- Balance = tithe − paid + carry-in. The carry-in is the previous month's balance when it is still owed; a credit is not carried — **CONFIRMED** (P40). It is included by default and can be excluded per month. Only that choice and the first month of the feature are stored.

**Application service:** `TitheService`, `TitheRule` (Domain). **API:** `TitheController`. **Web:** `TitheTab.tsx`, `TitheSettingsPage.tsx`.

---

## Pots

**Purpose:** Split savings into named pots, each with its own balance. The "Reserva" is a Pots account.

**Entities:** `Pot` (Name, IsActive, SplitPercentage), owned by its account; `PotTransaction` (Pot, Amount [signed], Date, Description, Income [nullable], OperationId [nullable]).

**Rules:**
- The percentages of the active pots must total exactly 100% — **CONFIRMED** (`AccountTests`). Pots can be added, renamed and deactivated, not deleted.
- A deposit goes to one pot or is split across the active pots. Shares are rounded to cents, and the largest share takes the difference so the parts add up — **CONFIRMED** (`PotSplitAllocatorTests`).
- A deposit can name the banks it came from (up to 5 lines that add up to it). Each line becomes an expense in the Pots account's category that does not count as tithe.
- A withdrawal can be paid from a bank, by credit card, or have no payment. From a bank it writes two expenses: the money taken from the investment (negative, in the Pots account's category) and the spend. By card it writes the charge; the money is taken from the investment when that statement is paid or settled — **CONFIRMED** (P57, P62).
- A withdrawal larger than the pot's balance needs explicit confirmation (`OverdraftConfirmationRequiredException`, 409) — **CONFIRMED**.
- A deposit that came from an income is changed only by editing the income — **CONFIRMED**.
- Older pot movements without an operation are still editable one by one. Deleting one line of an older manual split deletes the whole split (same date and description) — **OBSERVED**.

**Application services:** `PotsService`, `ReserveService` (older single movements). **API:** `PotsController`, `ReserveController`. **Web:** `PotsTab.tsx`, `ManagePotsDialog.tsx`, `PotDepositForm.tsx`, `PotWithdrawalForm.tsx`.

---

## Settlement Accounts (the ledger with the user's mother)

**Purpose:** Track an informal running debt with one other person. "Mãe" uses BRL and GBP; "Samuel" uses one currency.

**Entity:** `SettlementTransaction` (Account, Date, Description, Note, PaidBy [You/Other], Currency, Amount, ConvertedValue [nullable]).

**Rules:**
- The amount is above zero; `PaidBy` says who paid — **CONFIRMED**.
- With two currencies, the value in the other currency is converted at the rate of the entry's date. When no rate is found it stays empty and the response carries a warning — **CONFIRMED** (`SettlementServiceTests`). See [08-integrations.md](08-integrations.md).
- An account with two currencies refuses future dates. One with a single currency accepts them, for planned amounts — **CONFIRMED** (P63).
- "Settle" records the entry that brings the balance to zero. It is refused when there is nothing to settle — **OBSERVED**.

**Sign convention — CONFIRMED:** a **negative** balance is a debt from the user to the other person; a **positive** balance is a debt from the other person to the user.

**Application service:** `SettlementService`. **API:** `SettlementController`. **Web:** `SettlementEntryForm.tsx`, `settlementBalance.ts`.

---

## CashFlow "Quick-Access" Investment Snapshots

**Purpose — CONFIRMED.** Monthly values of named quick-access funds, such as emergency funds. They are deliberately separate from the Investment context's long-term holdings.

**Entities:** `InvestmentAccount` (Name, IsActive, IsLiability, Source, and the linked account when the source needs one), `InvestmentSnapshot` (Account, Year, Month, Value).

**Rules:**
- Reading a month creates a zero snapshot for every account in scope that has none — **CONFIRMED intentional**.
- For a **past** year, an account is in scope when it has at least one snapshot that year, active or not. For the current or a later year, every active account is — **CONFIRMED** (`YearScopedInvestmentAccountResolverTests`).
- `IsLiability` accounts count as negative in the net position of the Annual Summary — **OBSERVED**.
- A value can be suggested from a card's statement, or from a Pots or Savings account's balance at the end of the previous month. The user accepts it — **CONFIRMED** (P44, P64).
- An account with a non-zero snapshot cannot be deleted — **CONFIRMED**.

**Application services:** `InvestmentSnapshotService`, `InvestmentAccountService`. **API:** `InvestmentSnapshotsController`, `InvestmentAccountsController`. **Web:** `InvestmentSnapshotsPage.tsx`, `SuggestedValuesPanel.tsx`, `InvestmentAccountsPage.tsx`.

---

## Month Overview

**CONFIRMED — there is no "month" entity and no single month endpoint.** The Accounts page puts the month together from the account, transaction, category-total, income and tithe endpoints. "Month result" (income minus category totals) is calculated in the web app (`monthResult.ts`).

---

## Annual Summary

**Purpose:** Yearly view of category totals, income, investment net position and averages over the years.

**Value object:** `MonthlySeries` — twelve monthly values with `Sum()`, `Average()`, `DiffsFrom()` and `Add()`.

**Rules:**
- Computed on the server — **CONFIRMED** (P19).
- `Resultado = salaryAfterTaxes − totalDespesas + investimentoCategoryValue`. The investment category is added back because it is already inside total expenses, and money moved into an investment is not consumption — **CONFIRMED** (`AnnualResultCalculatorTests`).
- Totals include the current month; averages leave out the current and later months — **CONFIRMED**.
- Investment averages and sums are not rounded — **OBSERVED**.
- 2017 uses 11 months for averages — **CONFIRMED, not a bug**: the user moved to the UK that year, and GBP tracking starts in February 2017.

**Application services:** `CategorySummaryService`, `IncomeSummaryService`, `InvestmentAnnualResultService`, `HistoricAverageService`. **API:** `AnnualSummaryController`. **Web:** `AnnualSummaryPage.tsx`, `useAnnualSummary.ts`.

## Naming note (see also [09-domain-investment.md](09-domain-investment.md))

"Investment account" and "investment snapshot" here mean only this quick-access-funds concept, not the Investment bounded context's holdings and prices.
