# CashFlow Rules

*(observed)* = what the code does, never recorded as a decision (see [README.md](README.md)). The context started from the workbook `Despesas.xlsx`.

## Accounts

Every place that holds or owes money is an `Account`, built from a template (P60). The template gives a fixed set of capabilities (`AccountTemplates`), and rules ask for a capability, never for a template (`AccountTemplateReadRuleTests`).

| Template | Holds | Currency |
|---|---|---|
| `Bank` | Real bank accounts | GBP |
| `CreditCard` | Cards with monthly statements | GBP |
| `Pots` | Savings split into named pots ("Reserva") | GBP |
| `Settlement` | A running debt with one other person ("Mãe", "Samuel") | BRL and/or GBP |
| `Savings` | Money that earns interest | GBP |

- **Balance** = opening balance + every record dated from the opening date to the chosen date (`AccountBalanceRuleTests`). Always derived, never stored.
- Names are required, unique and at most 60 characters. An opening balance cannot be negative.
- Template and currency are locked once the account has records. An account with records cannot be deleted, only deactivated, and an inactive one cannot be chosen for new records. An account linked to an asset line, investment account or income source counts as having records.
- In the data file, records refer to each other by GUID, resolved on load. An unknown GUID makes the load fail. This is the project-wide standard.

**Accounts page** — the CashFlow start page: a month picker and five tabs, kept in the address (`?month=yyyy-MM&tab=…`). Only the open tab loads.

| Tab | Shows |
|---|---|
| Accounts | Every account with its balance at the end of the month, grouped by template in alphabetical order. A totals row per currency: banks total balance and cashback; cards the month's open statements, the net owed and both pot amounts. A card also shows its statement ("Paid" once paid), its next statement, and how much of the next statement and of the total owed comes from pot withdrawals paid by card |
| Summary | Category totals (each opens to its "(direct)" amount and sub-levels), income by source, and the "Month result": income minus category totals, read as Surplus, Deficit or Balanced |
| Income | Every income of the month, with Source and Bank filters and a net total |
| Tithe | The month's sum (income, investment income, base, tithe, paid, carry-in and balance, owed or in credit), with a checkbox to include the previous month's balance; the carry-in names its month or reads "Not included". Beside it, the same figures for every month of that year with a totals row; choosing a month opens it |
| All transactions | Every transaction, filtered by Type, Category (a tree; ticking a category ticks its sub-levels, "(direct)" is its own expenses) and Description (any part, ignoring case). The Category column shows the full path. An income without a bank shows "No bank" and has its own "Total (no bank)" line |

There is no "month" entity and no single month endpoint: the page is put together from several, and the month result is calculated in the web app (`monthResult.ts`).

**Account screen** — where all entry for one account happens: expenses, card charges and refunds, incomes, transfers, adjustments, paying and unmarking statements, due dates, pot deposits and withdrawals, settlement entries. Accounts themselves are created and edited in Admin → Accounts. A card's header shows the month's statement and the total owed, each with its part from pot withdrawals (the statement's only while it is unpaid). The Transactions tab shows one month, with the same Type, Category and Description filters. The All transactions tab shows every month, newest first, with the same filters and no month picker: the server filters and sends 50 rows at a time as the user scrolls (`POST accounts/{id}/transactions/search`; the position is the last row's date, id and type, so a record saved between two batches moves no other row). It is a POST because a list of ticked categories can outgrow a query string. The header and new forms use the current month there. The account picker follows the Accounts tab's order.

*Code:* `AccountAdminService`, `AccountQueryService`, `AccountGroupSummaryService`; `AccountsController`, `AccountGroupsController`; `AccountsPage.tsx`, `AccountScreenPage.tsx`, `AdminAccountsPage.tsx`.

## Round-up and cashback

Everything is typed in or suggested: there is no connection to any bank.

**Round-up** (P13) — some banks round card payments up to the next whole pound.

- Suggested = `ceil(value) − value` (£9.40 → £0.60). Allowed only on a positive expense paid directly from a bank with round-up on, from £0.00 to £0.99.
- It is not recalculated when the value is edited (provisional TfL charges).
- The bank goes down by the value plus the round-up.
- A pot withdrawal paid from such a bank has a "Round-up" field too, filled from the amount until the user types in it; it can be changed, set to 0 or cleared. It is stored only on the bank's spend record, so the pot and the money taken from the investment stay at the main amount. Editing an older withdrawal adds none unless its amount or bank changes. Withdrawals paid by card, or without payment, take none.

**Cashback** (P65) — a bank can have cashback with one current rate.

- Suggested as rate × value on each expense; it can be changed or cleared when a purchase does not qualify.
- It is a reward, not income: it does not change the bank's balance and does not count in income, the month result or the tithe. It shows on the expense and as a monthly total per bank.

**Destinations** (P66) — a bank says where each goes: None (the default: round-up leaves the bank untracked, cashback is only recorded), a Savings account, or Invested automatically (the money leaves cash flow). Round-ups go only to a "Round-up only" Savings account; cashback only to one that is not. The destination's balance is derived from the bank's expenses, with nothing extra recorded.

*Code:* `roundUp.ts`, `cashback.ts`, `moneyDestination.ts`.

## Transfers, adjustments, Pay in and Pay out

- **Transfer** — between two different Bank or Savings accounts, amount above zero, date not in the future (`TransferTests`). It does not check that the source has enough money (gap accepted by the product owner).
- Card payments and card credit refunds are also stored as `Transfer`, but change only through their own operations *(observed)*.
- **Balance adjustment** — stores a target balance of zero or more; the server works out the difference, which can be negative.
- **Pay in / Pay out** (P67) — money from or to somewhere outside the app, on a Bank or Savings account, with date, description and amount. It changes the balance but is neither income nor expense, so it does not count in totals, the month result or the tithe. A Round-up only account offers Pay out only.

*Code:* `AccountTransferService`, `BalanceAdjustmentService`, `ExternalPaymentService`, each with its controller and form.

## Credit cards and statements

A card charge does not touch any bank until the card is paid; the card account shows what is owed.

- A new expense has exactly one of a paying account or a card (P12).
- A charge belongs to a statement by card and `InvoiceDate` month, not by a stored link. The month is suggested from the charge's date (using the card's closing day when it has one) and can be chosen. An unpaid charge can move to a later unpaid statement.
- **Marking paid** creates one transfer from the chosen bank for the amount to pay; the charges do not change. **Unmarking** deletes it. Statements paid before this model are reversed by unsettling their charges. Marking a paid statement, or unmarking an unpaid one, returns 409.
- On a **paid statement** a charge or refund can change only its description, category and counts-as-tithe. Its other fields, deleting it and moving it wait until the statement is unmarked.
- Credit left on a card carries to the next statements and can be refunded to a bank *(observed)*.
- The due date is typed on the statement, or calculated from the card's closing day and due days (P74). It can sync to [Google Calendar](../google-setup.md#google-calendar).

**0% offers and part payments (P74)** — for a card that tracks them:

- Payments are recorded with date and amount instead of marking a statement paid. `CardPaymentOrder` works out what each covers.
- A charge can carry an offer end date, subject to the card's minimum purchase.
- The card shows each statement's status, the minimum payment, a breakdown of the balance and warnings. A refund can be applied to chosen charges or statements.

**Pending charges (P76)** — a switch per card, off by default and independent of 0% offers. It lets a charge be "Pending" until the user has checked it with the provider.

- A pending charge counts in every total as before. It has a "Pending" tag, and is confirmed from its form or with "Confirm" on its row, also on a paid statement.
- The card header adds an "Excluding pending" line under the statement and under "Total owed": the same figures as if the pending charges were deleted. A paid or settled statement has no such line, and only "Total owed" can read "Credit".
- Bank expenses and refunds cannot be pending. A pot withdrawal paid by such a card can be: this marks only the card charge, and the mark cannot change once the withdrawal is paid.
- A confirmed charge on a paid statement cannot go back to pending. The switch cannot be turned off while the card has pending charges.

*Code:* `CardStatementService`, `CardBreakdownService`, `CardRefundService`, `CardStatementLedger`, `StatementDueDateService`, `StatementMinimumPaymentService`; `CardStatementsController`, `StatementDueDatesController`, `StatementMinimumPaymentsController`, card routes in `AccountsController` and `AccountTransfersController`; `CardStatementsTab.tsx`, `PayCardStatementForm.tsx`, `RecordCardPaymentForm.tsx`, `CardBreakdownPanel.tsx`, `RefundApplicationPanel.tsx`.

## Expenses

- The value cannot be zero; a negative value is a refund.
- Monthly totals use `ReportingDate`: a card charge counts in its statement month, paid or not.
- A new or changed category must be active, and so must all its parents (P30, P75).
- Payment status, round-up suggestion, `IsInvestment` and `ReportingDate` are derived, not stored.
- `CountsAsTithe` is on by default and can be turned off per expense (P33).
- An expense created by a pot operation changes only through that operation *(observed)*.

*Code:* `ExpenseService`; `ExpensesController`; `ExpenseForm.tsx`.

## Income and income sources

- The bank is optional. An income with "No bank" changes no balance and cannot be split into pots, but counts in the month's income, result and tithe (P33).
- The net value is zero or more; the gross value and the description (at most 200 characters) are optional.
- The API still accepts an inactive income source (P26).
- Sources belong to a group: Salary, DividendoJuros or NonReportable. A DividendoJuros income paid into a Savings account is that account's interest (P64).
- When the source is linked to a Pots account, an income can be split into its pots. The amount split is the net value **minus the 10% tithe**, for any source (P36), paid by the bank the income went to.
- A source used by an income cannot be deleted (P39).

*Code:* `IncomeService`, `IncomeSourceService`, `PotDeposit`; `IncomesController`, `IncomeSourcesController`; `IncomeForm.tsx`, `IncomeTab.tsx`, `IncomeSourcesPage.tsx`.

## Savings accounts (P64)

- Terms: interest paid monthly on a day from 1 to 31, or daily; tax-free or not; and a rate history. The current rate is the latest one in effect today; a future one shows as upcoming.
- Interest is typed in as an income and counts in the month's income and tithe like any other. The app does not calculate it.
- It can pay expenses (P70), and takes transfers, balance adjustments and income. It cannot pay recurring bills or card statements, and has no round-up.
- **Round-up only** accounts are the only kind that can receive round-ups. They refuse transfers in and any income except their interest, and cannot receive cashback.

*Code:* `SavingsTermsFields.tsx`, `SavingsTermsSummary.tsx`.

## Recurring bills ("Mensais")

The monthly checklist of UK and Brazilian bills, from the workbook's "Mensais" tab. Each has a due day (1–31), description, value, area, note and a status: Unset, Scheduled or Paid. The list is ordered by due day and then description until a column header is clicked.

- A UK bill can be marked paid together with an expense; a Brazilian bill records no expense (P41). The last category used is offered next time.
- `NitNumber` and `MinimumWageValue` are empty on a bill created in the app; they can be filled in when editing it, and the import sets them.
- **Reset all** is run by the user once, at the start of each month.
- **Payments due** (P42) lists unset bills and unpaid cards due soon, for the banner at the top of the app. If it fails, it returns an empty list, not an error.

*Code:* `MensaisService`, `PaymentsDueService`; `MensaisController`, `PaymentsDueController`; `MensaisPage.tsx`, `RecurringBillsPage.tsx`, `PaymentDueBanner.tsx`.

## Categories

A tree of any depth (P75). Names are unique among siblings and cannot contain `›`.

- `IsInvestment` and `IsTithe` belong to the top-level category and apply to everything below. A move that would change them is refused (`CategoryTests`).
- A parent's total includes its sub-levels; its own expenses are its "(direct)" amount.
- **Deleting:** an empty category needs only a confirmation. A sub-level in use moves its expenses (also those on paid statements), its sub-categories and the category remembered by a bill to its parent, in the same save; the dialog first says how many. It is refused when the parent already has a sub-category with that name, for the category of a Pots account, and for a top-level category in use.
- An inactive category stays on its records but is refused for new ones (P30).
- "Viagem" is not a mistake: it is a general house/treats category, not only travel.

*Code:* `CategoryService`; `CategoriesController`; `CategoriesPage.tsx`, `CategoryCombobox.tsx`, `categoryTree.ts`.

## Tithe

10% of the month's income and how much of it is paid. Belongs only to CashFlow. Computed on every read: only the user's choices are stored.

- **Income base** = the net value of **every** income of the month, whatever its source or account, + investment income (P33, P77).
- **Investment income** = the net amount (value − withheld − fees) of GBP credits of brokers marked "Include in tithe", Active and Historic, in the month of the credit's date. Months up to the stored "Ignore investment income through" month are left out; when it is empty, every month counts. It exists for dividend records from before the feature. It is read through `IInvestmentIncomeReader`, so editing or deleting a credit changes the next read. The API returns `income`, `investmentIncome` and their sum, `incomeBase`.
- **Tithe paid** = expenses in a tithe category with `CountsAsTithe`, by `ReportingDate`.
- **Balance** = tithe − paid + carry-in. The carry-in is the previous month's balance when still owed; a credit is not carried (P40). It is included by default and can be excluded per month. Only that choice and the first month of the feature are stored.

*Code:* `TitheService`, `TitheRule`; `TitheController`; `TitheTab.tsx`, `TitheSettingsPage.tsx`.

## Pots

A Pots account splits savings into named pots, each with its own balance.

- The percentages of the active pots must total exactly 100% (`AccountTests`). Pots can be added, renamed and deactivated, not deleted.
- **Deposit** — to one pot, or split across the active ones. Shares are rounded to cents and the largest takes the difference (`PotSplitAllocatorTests`). A deposit can name the banks it came from, up to 5 lines that add up to it; each becomes an expense in the Pots account's category that does not count as tithe.
- A deposit that came from an income changes only by editing the income.
- **Withdrawal** — paid from a bank, by credit card, or with no payment. A withdrawal larger than the pot's balance needs confirmation (409).
  - *From a bank:* two expenses, the money taken from the investment (negative, in the Pots account's category) and the spend.
  - *By card:* see below.
- Older movements without an operation are still edited one by one. Deleting one line of an older manual split deletes the whole split: the lines with the same date and description *(observed)*.

### Withdrawals paid by card (P62, P74)

- The pot goes down on the expense date, and a linked charge goes to the statement the user picks, where it counts for category totals and tithe. The default is the statement month of the expense date (using the closing day when the card has one); the form also offers the next three. Paid or earlier statements are refused.
- **Paying the card writes only the card payment** *(user, 2026-12-29)*: the bank goes down by what was paid, no money is taken from the pot and none is added to the bank. This is the same for every card, with or without 0% offers.
- **"from Pots"** on a card is a reminder of how much of what is owed was spent from the pots. A charge leaves it when its statement is paid or has nothing due. On a card with 0% offers, a later purchase on the same statement does not bring back what a payment already covered. It never means that money moved.
- **Entries from before 2026-12-29:** paying a statement used to write the withdrawal as a −X expense in the Pots account's category on the paying bank. Those entries stay. They are deleted when their payment is unmarked, or when no card payment covers their statement any more. The Unmark dialog says how many it removes.
- **A statement fully covered by card credit** ("Nothing due") cannot be paid and needs no action. One settled before 2026-12-29 reads "Settled — pot withdrawals only" and counts as paid for new charges and locks, until "Unmark settled".
- Once the statement is paid or settled, or a payment covers it on a card with 0% offers, only the description and category of the withdrawal can change and it cannot be deleted, until that is undone.
- It can be entered from the Pots account (Withdraw → Paid with: Credit card) or from the card ("Withdraw from pots", with the card locked).

*Code:* `PotsService`, `ReserveService` (older movements); `PotsController`, `ReserveController`; `PotsTab.tsx`, `ManagePotsDialog.tsx`, `PotDepositForm.tsx`, `PotWithdrawalForm.tsx`.

## Settlement accounts

An informal running debt with one other person: "Mãe" (the user's mother, BRL and GBP) and "Samuel" (one currency).

- **Sign:** a **negative** balance is owed by the user; a **positive** one is owed to the user.
- Each entry has an amount above zero, its currency and who paid.
- With two currencies, the value in the other currency uses the rate of the entry's date. When no rate is found it stays empty and the response carries a warning.
- An account with two currencies refuses future dates, because no rate exists yet. One with a single currency accepts them for planned amounts (P63): they count at once in the current balance ("Balance (includes planned)", with a "Planned" badge) and in the Settle amount, but in month balances only from their date.
- **Settle** records the entry that brings the balance to zero, in both currencies. It is refused when there is nothing to settle *(observed)*.

*Code:* `SettlementService`; `SettlementController`; `SettlementEntryForm.tsx`, `settlementBalance.ts`.

## Investment snapshots (quick-access funds)

Monthly values of named quick-access funds, such as savings, ISAs or an emergency fund, for net worth. Separate on purpose from the Investment context's holdings.

- Reading a month saves nothing: an account in scope with no snapshot shows zero. Its snapshot is created when a value is first saved, for that account only.
- In a **past** year an account is in scope when it has a snapshot that year or a non-zero one the December before, active or not. In the current or a later year, every active account is (`YearScopedInvestmentAccountResolverTests`).
- `IsLiability` accounts count as negative in the net position *(observed)*. A snapshot value may be negative.
- A value can be suggested from a card's total owed, or a Pots or Savings account's balance, at the end of the previous month. The user accepts it (P44, P64).
- The card's figure covers every statement and 0% offer, less payments, not only the month's statement; a card in credit gives a negative value. A card with no charge by that date has no suggestion. Statements settled before card payments became transfers count as already paid, so a month from before then can read too low.
- An account with a non-zero snapshot cannot be deleted.

*Code:* `InvestmentSnapshotService`, `InvestmentAccountService`, each with its controller; `InvestmentSnapshotsPage.tsx`, `SuggestedValuesPanel.tsx`, `InvestmentAccountsPage.tsx`.

## Asset lines (P78)

The lines of the assets and insurance record: what is owned and which life insurance exists.

- Every line belongs to one of three fixed sections, which sets its currency: Brazil is BRL, United Kingdom is GBP, Life insurance is BRL or GBP. Any other pair is refused.
- A name is unique within its section, whatever the case; the same name may be used in another section. Name up to 100 characters, note up to 500.
- The order is the order of the stored list; there is no position field. A new line goes last. A move swaps the line with its nearest neighbour in the same section, and a move past the edge changes and saves nothing.
- A line that changes section goes last in the new one.
- A line with a value in any record can't be deleted, and its section and currency can't change. It can be renamed, moved and deactivated.
- A line can be linked to one bank, Savings or Pots account in its currency, whose balance is then suggested in a record. Cards and Settlement accounts can't be linked, and an inactive account only stays where it already was. The user links by hand; nothing is matched by name.
- Instead of an account, a line can be linked to one or more portfolios of one Investment broker in its currency (`BrokerPortfolios`), by name. A name covers the broker's Active and Historic records. A portfolio created later isn't included until it is ticked. A line has at most one source.
- Brokers live in the other data file, so nothing stops one from being renamed or deleted. The line then keeps its link and says why it has no suggestion. Only what is new in a link is checked on save.
- The currency can change together with the link, never on its own while the source isn't in the new currency.
- The data file has an `AssetLines` list only when there is at least one line. A linked line has a `SourceAccountId` or a `SourceBroker`.

*Code:* `AssetLine`, `AssetSections`, `AssetLineOrder`, `AssetLineService`, `SourceBrokerResolver`, `BrokerLinkStatus`, `AssetLinesController`; `AssetLinesPage.tsx`, `AssetLineFormDialog.tsx`, `AssetSourceFields.tsx`, `useAssetLineSource.ts`.

## Asset records (P78)

A dated picture of the assets and insurance: one date for all sections, and a value per line. Separate from Investment snapshots.

- A record stores only the lines that have a value. A line that isn't there has no value, which is not the same as zero.
- It needs at least one value and has at most one value per line. A value has at most two decimal places and may be negative.
- At most one record per date. Any date is allowed, past or future.
- A value points to its line and doesn't copy it: a renamed or moved line shows that way in old records too. Only the values are frozen.
- A new record shows the active lines, starting with their values in the newest record. Nothing is stored until it is saved. A saved one also shows its inactive lines that have a value. An inactive line's value can be changed or cleared, but it can't get a new one.
- Brazil and United Kingdom have a total, the sum of their values, computed and never stored. A section without values has no total. Life insurance has none.
- A linked line gets a suggestion: its account's balance at the end of the record's date (`AccountBalanceRule`). Before the account's balance start date there is none, and the page says why. Investment snapshots are never read.
- A line linked to a broker gets the value of its portfolios on the record's date, as [Investment works it out](09-domain-investment.md#value-of-a-broker-on-a-date-p78). The text names the oldest price used when it is more than 7 days before that date, and says "4 of 5 portfolios" when an unticked one also held something. There is none, with the reason, when the broker or a portfolio no longer exists, the broker isn't in the line's currency, nothing was held, or an asset has no price.
- A suggestion is only shown. It becomes a value when the user takes it and saves. "Use all suggestions" fills empty lines and, in a new record, lines that still have their starting value.
- Saving a changed record asks whether to update it or add the values as a new record, without the inactive lines.
- The data file has an `AssetRecords` list only when there is at least one record.
- The records of the old spreadsheet are added once by the `import-assets` command ([12-deployment.md](12-deployment.md#cashflowspreadsheetimport)).

*Code:* `AssetRecord`, `AssetValue`, `AssetRecordLines`, `AssetSectionTotals`, `AssetRecordService`, `AssetSuggestionService`, `AssetSuggestionText`, `IBrokerHoldingsReader`, `AssetRecordsController`; `AssetRecordsPage.tsx`, `AssetRecordForm.tsx`, `AssetAmountField.tsx`, `AssetSuggestionsBar.tsx`, `useAssetRecords.ts`, `useAssetSuggestions.ts`.

## Reports

The Reports page. The code, its address (`/cashflow/annual-summary`) and the API keep its first name, annual summary.

Yearly category totals, income (gross, net, after tax), investment net position and averages over the years, computed on the server (P19).

- `Resultado = salaryAfterTaxes − totalDespesas + investimentoCategoryValue`. The investment category is added back because it is inside total expenses, and money moved into an investment is not consumption (`AnnualResultCalculatorTests`).
- Totals include the current month; averages leave out the current and later months.
- Investment averages and sums are not rounded *(observed)*.
- **2017 uses 11 months for averages, on purpose:** the user moved to the UK that year and GBP tracking starts in February.
- In the Category totals tab a category opens to its "(direct)" amount and the sub-levels used that year; in the Historic summary average tab, to the sub-levels used in any year shown. Both tabs share which categories are open.
- The Assets and insurance tab (P78) shows the asset records from the selected year back, that year included, newest first. It loads its own data when it is opened.
  - The change of a line or a section total is its amount ÷ the amount in the next older record − 1, as a percentage with one decimal, computed and never stored.
  - There is no change for the oldest record, when either amount is missing, or when the older one is zero or negative.
  - An inactive line shows only when it has a value in a shown record.

*Code:* `CategorySummaryService`, `IncomeSummaryService`, `InvestmentAnnualResultService`, `HistoricAverageService`, `AssetRecordComparisonService`, `AssetFigures`; `AnnualSummaryController`; `AnnualSummaryPage.tsx`, `AssetRecordsTab.tsx`.
