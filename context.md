# Financial Project

## Purpose

This document provides the context and requirements for my personal Financial Project.

The application is now made up of **two independent domains**, each with its own data store and no cross-domain references (see `docs/prd/P11-prd-cashflow-tracking/cashflow-context.md`):

* **Investment** — consolidates investment transactions across multiple brokers and portfolios.
* **CashFlow** — tracks household income, expenses, bank balances, and a personal savings ledger. See the dedicated [CashFlow Domain](#cashflow-domain) section below.

The Investment domain must allow users to:

* Record asset purchase transactions.
* Record asset sale transactions.
* Register dividends and other forms of investment income.
* Manage brokers, portfolios, and assets. Brokers and portfolios can be created, edited and, once empty, deleted; assets can be created, edited, moved to another portfolio of the same broker and, once closed, archived to Historic, but not deleted.

The CashFlow domain must allow users to:

* Keep every money place as an account built from a template: Bank, Credit card, Pots, Settlement and Savings.
* Record monthly expenses.
* Record incomes.
* Split savings into the pots of a Pots account (Reserva), each with its own running balance.
* Control borrowed money between myself and my mother (an informal personal loan between us) on a Settlement account.
* Record investments of quick access; these are not the same investments controlled by the Investment domain — they are more like reserve funds.
* Record and control credit card expenses.
* Track recurring bills.
* Calculate the monthly tithe (10% of net income), computed on demand rather than stored.

---

# Project Overview 

## Investment Domain

The current portfolio spans two countries:

* United Kingdom
* Brazil

As a result, the system must support:

* Multiple currencies (each broker has a currency; portfolio, broker and dashboard totals can also be shown converted to one reporting currency, which can be switched off).
* Different tax regulations.
* Annual tax reporting for both jurisdictions: a tax workbook per jurisdiction and tax year and, for Brazil only, the IRPF "Bens e Direitos" text of each FII.
* Investment performance tracking.
* Portfolio analytics.

Supported asset classes (`GlobalAssetClass` enum) include:

* Equity (BR: Acoes; US/UK: Stock)
* RealEstate (BR: FII; US/UK: REIT)
* ETF
* Fund (BR: Fund; US/UK: Fund)
* Bond (BR: Bond, TesouroDireto; US: T-Bill; UK: ConventionalGilt, Bond)
* Cash
* Pension
* PrivateCredit (BR: CreditoImobiliario)
* Cryptocurrency
* Other
* Unknown (fallback when no mapping is found)

Assets are classified using a two-level system: `CountryCode` (BR, US, UK) combined with a `LocalTypeCode` string (e.g., `Acoes`, `FII`, `TesouroDireto`, `ConventionalGilt`, `CreditoImobiliario`) maps to a `GlobalAssetClass`. Cryptocurrencies (e.g. Bitcoin) are held in a dedicated broker (Coinbase); there is no `LocalTypeCode` mapping row for them yet, so the `Cryptocurrency` class is set directly on the asset instead of being derived from the mapping table.

Every holding is tracked either by **Quantity and price** (units times a price) or by **Balance** (the broker shows only the position's total, as for a pension plan). The mode is derived from the asset's valuation method (`ProviderValue` and `Manual` are Balance) and is the only authority for how a saved price is read. It is chosen in the asset form and locked once the holding has any transaction, credit or saved price, so its history is never reinterpreted.

A Balance holding records its value as dated **balance entries** (the asset's "Balance history" tab: date, balance, optional note), which are its saved prices with source "Provider valuation". Its value on any date is the latest entry on or before that date plus the money moved in or out since. No price is ever fetched for it, and its value is **Stale** once the latest entry is more than 35 days old (35 days is still Current), shown as "Balance as of DD/MM/YYYY (N days ago)".

Money moves in and out of a Balance holding only as **Deposits** (date, amount, fees) and **Withdrawals** (date, gross amount, IR withheld, and the balance just before it); Buys, Sells and credits are refused, and a Quantity holding refuses Deposits and Withdrawals. A withdrawal realises a gain under **proportional cost**: the cost removed is the money invested before it × amount ÷ balance before, rounded to cents, and the realised gain is the amount minus that cost (net of IR is that minus the IR withheld). Every withdrawal needs a deposit on or before it, a full withdrawal closes the position, and a backdated or edited deposit or withdrawal recalculates every later withdrawal. The withdrawal form pre-fills the balance before from the balance on its date, naming the entry it starts from, and shows the cost removed and the gain before saving.

A Balance holding is valued and reported like a share holding. Its invested amount is the money still invested (deposits and their fees, less the cost each withdrawal removed), its current value is its balance today, and the unrealised gain, result % and XIRR follow from those two; a fully withdrawn holding is worth 0. Total withdrawn counts withdrawals at their gross amount. The Summary tab shows the realised gain gross and net of IR, while portfolio, broker and dashboard realised totals stay net of IR, as for share sales. Quantity, average price and current price read "Not applicable" (in grids, "—" read out as "Not applicable, tracked by balance"), and the current value notes the deposits or withdrawals made since the latest balance entry. A holding with deposits and no balance entry shows "No balance recorded" and is left out of value totals; otherwise Balance holdings count in every portfolio, broker, dashboard, month-start and ARCA total.

Note: ISA is a UK tax wrapper (account type), not an asset class. ISA accounts at FreeTrade or Trading 212 hold assets of the classes above.

The solution must be extensible so that new asset classes can be added in the future without significant architectural changes.

---

## CashFlow Domain

A second, fully independent domain that tracks household finances — income, expenses, bank/card balances, savings pots, recurring bills, and a household ledger with my mother — separate from investment tracking. It was migrated from a personal Excel workbook (`Despesas.xlsx`) and has no cross-domain references to the Investment side — see `docs/prd/P11-prd-cashflow-tracking/cashflow-context.md`. See [Implemented Features (CashFlow Domain)](#implemented-features-cashflow-domain) below for the full feature breakdown.

Core entities: `Account` (built from a template — `Bank`, `CreditCard`, `Pots`, `Settlement` or `Savings` — whose capabilities decide what it can hold), `Expense`, `Income`, `Transfer`, `BalanceAdjustment`, `ExternalPayment`, `CardStatement`, `PotTransaction`, `SettlementTransaction`, `RecurringBill`, `InvestmentSnapshot`.

Storage mirrors the Investment domain's pattern but is entirely separate: a dedicated `data-cashflow.json` file, with its own independent LocalJson/GoogleDriveJson repository selection and its own configuration keys.

Import tooling: `Tools/CashFlowSpreadsheetImport` (Excel via ClosedXML) reads `Despesas.xlsx` and populates `data-cashflow.json`. It consolidates what were previously five separate migration tools into one command.

---

# Technical Requirements

## Storage

This is currently a personal project. A traditional database is not required at this stage.

Persistence uses JSON files. Two storage backends are implemented and selectable via configuration:

* **LocalJson** — reads/writes a JSON file on the local filesystem (default).
* **GoogleDriveJson** — reads/writes a JSON file stored in Google Drive via the Google Drive API.

**The Investment and CashFlow domains each select their storage backend independently**, with their own nested configuration element and their own JSON file — never floating at the config root:

* Investment: `Investment:Repository:Provider` (`InvestmentRepositorySettingsOptions.ConfigurationKeys`, a shared `JsonRepositoryConfigurationKeys` from `Financial.Shared.Abstractions`) → `data-investment.json`.
* CashFlow: `CashFlow:Repository:Provider` (`CashFlowRepositorySettingsOptions.ConfigurationKeys`) → `data-cashflow.json`.

Exchange rates are kept in a third file, `data-fx-rates.json`, selected the same way with `FxRates:Repository:Provider`.

The persistence layer is abstracted behind a repository interface per domain so that storage implementations can be replaced with minimal impact on the rest of the application.

All data is loaded into memory during application startup. Each write operation saves the full dataset via the repository, with no manual save step. `LocalJson` writes the file at once. `GoogleDriveJson` answers first and uploads in the background, grouping the changes made within 10 seconds (`DebouncedJsonStorage`); changes still waiting when the app stops are uploaded during shutdown (`ShutdownFlushHostedService`).

---

## Implemented Features (Investment Domain)

The following features are currently built and available in the React web app. (For CashFlow domain features, see [Implemented Features (CashFlow Domain)](#implemented-features-cashflow-domain) below.)

* **Portfolio Navigator** — hierarchical tree (Broker → Portfolio → Asset) with per-asset detail tabs: summary (average price, quantity, current value), transactions (buy/sell CRUD), and credits (dividend/rent CRUD).
* **Dividend Check** — enter a ticker to fetch 5-year average dividend history from Dados de Mercado, compute the maximum buy price at a 6% required yield target, and display the current discount against the live price. Supports a configured watchlist of tickers as a quick-select combobox.
* **Bulk Price Fetch** — reads the current price of every active asset that has an automatic source, with a progress indicator; the others take a price typed by hand. Prices are recorded only when the user reviews and saves them.
* **Watchlist** — static list of tickers defined in `appsettings.json` (`Watchlist:Items`), used by the Dividend Check page.
* **Price and dividend sources** — each source is tried in order until one answers. Listed assets and cryptocurrencies: Google Finance, then Yahoo Finance. Bonds: Status Invest, then Tesouro Transparente, then Redentia. Funds with a CVM CNPJ: the quota files published by CVM. Dividend history: Dados de Mercado. No API key is required, but the sources read by scraping (`WebPageParser` project) depend on the structure of their pages.
* **Google Sheets import tool** — a separate WPF utility (`Tools/ImportGoogleSpreadSheets`) for one-time import of portfolio data from Google Sheets. Not part of the main app runtime.

---

## Implemented Features (CashFlow Domain)

The following features are built as React pages.

* **Accounts** — the CashFlow landing page, with a month picker and five tabs, the month and tab kept in the address (`?month=yyyy-MM&tab=…`): **Accounts** (every account grouped by template, the groups in alphabetical order of template, each with its title on the left and its grid on the right, showing its balance at the end of the chosen month; credit cards also show the chosen month's statement, "Paid" once paid, the next statement, and how much of the next statement and of the total owed comes from Pot withdrawals paid by card (money already saved in a pot, counted until its statement is paid); each group's totals sit in a row per currency under their own columns, with banks totalling balance and cashback and cards the month's open statements, the net owed and both Pot amounts), **Summary** (category totals per top-level category, each expanding to its "(direct)" amount and its sub-levels, income by source with Total incoming, and below it a "Month result" card laying out the sum: total incoming minus category totals, shown as Surplus, Deficit or Balanced), **Income** (every income of the month with Source and Bank filters and a Total net footer; New income, edit and delete, where the Bank can be "No bank"), **Tithe** (a card laying out the month's sum: income, investment income, income base, tithe, tithe paid, carry-in with its source month (or "Not included") and the balance, owed or in credit, with the checkbox that includes the previous month's balance below it; and beside it a table of every month of that year with the same figures and a totals row, where choosing a month opens it; investment income is the net GBP credits of brokers marked "Include in tithe", 0.00 before the configured start month) and **All transactions** (every transaction of the month, filtered by Type, Category and Description, where Description matches any part of the text ignoring case; the Category column shows the full path ("Gleison › Clothes") and its filter is a tree, where ticking a category ticks its sub-levels and a "(direct)" line stands for the category's own expenses; an income with no bank shows as "No bank" with its own "Total (no bank)" footer line). An income with no bank moves no balance but counts in the month's income totals, the Result and the tithe base; it can't be split into pots. Only the open tab loads. Each account opens its account screen, where a card's header shows the chosen month's statement and the total owed, each with the part from Pot withdrawals paid by card (the statement's only while it is unpaid), whose transactions have the same Type, Category and Description filters and whose account picker groups accounts in the Accounts tab's order (by template, then by name), and where all entry happens for that account: expenses, card charges and refunds, incomes, transfers, balance adjustments, card statements (pay, unmark, due date), pot deposits and withdrawals, and settlement entries. A charge or refund on a paid card statement can still be edited, but only its description, category and counts-as-tithe; its other fields, deleting it and moving it to a later statement wait until the statement is unmarked paid. Admin → Accounts creates and edits accounts.
* **Categories** — Admin → CashFlow → Categories lists the category tree, each category with its sub-levels at any depth. A category with nothing in it is deleted after a plain confirmation. Deleting a sub-level in use moves its expenses (also those on paid card statements), its own sub-categories and the category remembered by a recurring bill to its parent, in the same save, so the parent's totals don't change; the dialog first says how many expenses and sub-categories move. It is refused when a moved sub-category has the same name as another one under the parent, when the category belongs to a Pots account, and for a top-level category with expenses or sub-categories.
* **Round-up on a bank-paid pot withdrawal** — when a pot withdrawal is paid from a bank with round-up enabled, the Withdraw form shows a "Round-up" field after Amount, filled from the amount (up to the next whole unit) exactly like a direct bank expense, until the user types in it; it can be changed, set to 0 or cleared (no round-up). The round-up is stored on the bank spend record only, so the pot and the money taken from it stay at the main amount and the bank goes down by the round-up. Editing a withdrawal can change it; opening an older one without a round-up adds none unless the amount or bank changes. Card-paid and no-payment withdrawals take no round-up.
* **Pot withdrawals by credit card** — a pot withdrawal can be paid by card instead of a bank: the pot goes down on the expense date and a linked card charge in the chosen category lands on the statement month the user picks (default: the expense date's month; never a paid or earlier statement), counting there for category totals and tithe. The withdrawal from the investment stays "Pending" until that statement is paid: marking it paid from a bank also writes, in the same save, a −X expense in the Pots account's category on that bank, dated the payment day but counted in the statement month, and the withdrawal reads "Done"; unmarking the statement paid removes it. Both Pay forms name what paying takes from each pot ("Also takes £120.00 from Reserva (Investimento) on Barclays."), and the Unmark dialog says how many investment withdrawals it removes. Once the statement is paid only the description and category can change, and the withdrawal can't be deleted until the statement is unmarked paid. The Pots account's Withdraw form offers "Paid with: None / Bank / Credit card" (card and a statement among the expense month and the next three months, leaving out paid statements), and a card account's "Withdraw from pots" opens the same form with the card locked; a card that tracks 0% offers and part payments works the same way, but its statements are never marked paid, so the first payment after which the statement owes nothing writes the −X expense, on that payment's bank and date, and changing or deleting payments, charges, refunds, withdrawals or the card's settings corrects or removes it in the same save; editing a card-paid withdrawal shows its investment withdrawal status, and once the statement is paid the form locks every field but description and category. A statement that card credit fully covers ("Nothing due") can't be paid, so its card Statements tab row offers "Settle pot withdrawals" instead: the user picks a bank and a date, and the same −X records are written without any card payment, leaving the card's credit and amount to pay untouched. The row then reads "Settled — pot withdrawals only" and counts as paid for new charges and the locks above; "Unmark settled" removes the −X records.
* **Track pending charges** — a per-card switch in the Admin account dialog's Statement section, off by default and independent of 0% offer tracking. With it on, a card charge can be ticked "Pending" until it is checked with the card provider (P76). A pending charge shows a "Pending" tag in the card's transactions and in the month's "All transactions", and is confirmed from its form or with "Confirm" on its row, also when its statement is paid. Bank expenses and refunds can't be pending; a pot withdrawal paid by such a card can tick "Card charge is pending" on the Withdraw form, which marks only its card charge (the pot and the investment withdrawal are unchanged, and a paid withdrawal can't change it), and a confirmed charge on a paid statement can't go back to pending. Pending changes no existing figure: the charge counts in every total as before. The card's header adds an "Excluding pending" line under the statement's amount and under "Total owed": the same figures worked out as if the pending charges were deleted. A paid or settled statement has no such line, and only "Total owed" can read "Credit". The switch can't be turned off while the card has pending charges.
* **Mensais** — the monthly recurring-bill checklist, listed by due day and then description until a column header is clicked; editing a bill can change its due day (1 to 31), value and status.
* **Recurring Bills** — CRUD management of fixed recurring monthly bills.
* **Investment Snapshots** — monthly snapshot of quick-access accounts (savings, ISAs, Trading 212 brokerage balance, etc.) for net-worth tracking; lighter-weight than the Investment domain's full transaction-level tracking.
* **Annual Summary** — yearly rollups including gross-vs-net/after-tax salary comparisons (`SalaryAfterTaxes`/`TaxDifference`) and server-side Category Totals averages scoped to the correct months. A category in the Category totals tab expands to its "(direct)" amount and the sub-levels used that year; the Historic summary average tab expands the same way, listing each sub-level used in any year shown, and both tabs share which categories are expanded.
* **Settlement accounts** — the household ledger with my mother is the "Mãe" Settlement account (BRL and GBP): each entry records who paid, its currency, the amount and, when a rate was found, the value converted to the other currency; Settle zeroes both totals. A Settlement account with one currency (Samuel) also takes entries and Settle dated after today, for planned amounts; they count in the account's current balance and the Settle amount as soon as they are saved (the header then reads "Balance (includes planned)" and each one shows a "Planned" badge), while month balances count them from their date. An account with two currencies (Mãe) refuses future dates, because no exchange rate exists yet for the converted value. The old Reserva, Controle Mãe, Admin Banks and Admin Credit cards pages are gone; their addresses redirect to the account screen or Admin → Accounts.
* **Savings accounts** — a `Savings` account (GBP) holds money that earns interest. Its terms are how often interest is paid (monthly on a day from 1 to 31, or daily), whether it is tax-free, and a rate history where each rate has the date it takes effect; the current rate is the latest one in effect today and a future one shows as upcoming. It has an opening balance, takes transfers in and out and balance adjustments, and receives income, but has no categories, bills or round-up. Interest is entered by hand as an income: an income from a Dividendo/Juros source paid into a Savings account is interest, counted in the month's income and tithe base like any income. An Investment Snapshot account can take its suggestion from a Savings account's balance at the end of the previous month.
* **Bank cashback** — a Bank account can have cashback switched on with one current rate. Each expense paid from it gets a Cashback amount, filled from rate × value, which can be changed or cleared when a purchase isn't eligible. Cashback shows on each expense and as a monthly total per bank on the Accounts tab. It is a reward on spending, not income: it doesn't count in income, the Result or the tithe base, and it doesn't change the bank's balance.
* **Round-up and cashback destinations** — a Bank account says where its round-ups go and where its cashback goes: None (the default; round-up leaves the bank untracked and cashback is only recorded), a Savings account, or Invested automatically (the money leaves cash flow). A destination's balance is derived from the bank's expenses, with nothing extra recorded. A Savings account can be **Round-up only**: it is the only kind that can be a round-up destination, it refuses transfers in and any income other than its interest, and it can't be a cashback destination.
* **Pay in and Pay out** — money in from, or out to, somewhere outside the app's accounts (for example cashback the bank pays out, or money given to someone), recorded on a Bank or Savings account with a date, description and amount. It changes the account's balance but is neither income nor an expense, so it doesn't count in income, category totals, the Result or the tithe base. A Round-up only account offers Pay out only.
* **Tithe calculation** — computes 10% of a month's net income on demand (not persisted), read fresh whenever income or tithe-tagged expenses change. The income base also includes the net amount (value minus withheld tax and fees) of every GBP credit recorded in the Investment area for a broker marked "Include in tithe", in the month of the credit's date, Active and Historic records alike, except credits dated in or before the stored "Ignore investment income through" month (empty, every month counts; a legacy setting for dividend records from before the feature existed). CashFlow reads them through its own port (`IInvestmentIncomeReader`), implemented by an adapter in `Financial.Api`, so nothing is copied between the data files and editing or deleting a credit changes the next tithe read. The tithe API returns `income` (CashFlow incomes) and `investmentIncome` beside `incomeBase`, their sum. "Include in tithe" is a broker setting edited in the broker dialog, offered for GBP brokers only and kept the same on a broker's Active and Historic records.

---

## User Interfaces

The project has a single front end.

### React Application

A web application built using React. Covers **both the Investment and CashFlow domains**.

Because the React application requires server-side communication, the solution must include an API layer.

Business logic must never reside in the UI project.

---

## Architecture

The architecture should follow Domain-Driven Design (DDD) principles while remaining pragmatic and avoiding unnecessary complexity.

The solution is split into **two independent bounded contexts**, each with its own Domain/Application/Infrastructure projects:

* `Financial.Investment.{Domain,Application,Infrastructure}` — concepts: Broker, Portfolio, Asset, Transaction, Credit.
* `Financial.CashFlow.{Domain,Application,Infrastructure}` — concepts: Account (and its template), Expense, Income, Transfer, BalanceAdjustment, ExternalPayment, CardStatement, PotTransaction, SettlementTransaction, RecurringBill, InvestmentSnapshot.

`Financial.Shared.Infrastructure` holds cross-cutting infrastructure used by both contexts (e.g. `GoogleDriveJsonStorage`).

The primary architectural goal is separation of responsibilities, enabling the system to be:

* Easy to maintain
* Easy to test
* Easy to extend
* Easy to evolve

Each bounded context follows a clean architecture approach, with clear boundaries between:

* Domain
* Application
* Infrastructure
* Presentation

Dependencies should always point inward toward the domain. The Investment and CashFlow contexts must not reference each other.

---

## Observability

The running app is measured by the four golden signals (latency, traffic, errors, saturation). This section describes what exists today; the stack is described in `observability/README.md` and the app's settings in `README.md` §Observability.

The app exports OpenTelemetry traces, a few metrics of its own and its log lines. The stack in `observability/` turns them into dashboards and alerts:

| Part | What it does | Configuration |
| --- | --- | --- |
| App (`Integrations/Observability`) | Sends a trace per API request, and for the load of the data files at start-up; sends memory, CPU and the age of the oldest unsaved change; sends its log lines with the trace ID of their request, and also writes them to daily files | `Observability:*` and `LogFiles:Directory` settings |
| OpenTelemetry Collector | Passes traces to Jaeger and Tempo except the automatic `health` and `sync-status` calls, derives request counts and durations by route, checks the health of the deployed install every 15 seconds | `observability/otel-collector.yaml` |
| Prometheus | Stores the metrics for 90 days | `observability/prometheus.yml` |
| Jaeger | Shows single traces; keeps them on disk for 7 days | `observability/jaeger.yaml` |
| Tempo | Stores the same traces as Jaeger for 7 days, read in Grafana; both run until one is chosen | `observability/tempo.yaml` |
| Loki | Stores the log lines for 7 days, without the routine lines of `health` and `sync-status` | `observability/loki.yaml` |
| Grafana | Shows the "Golden signals" and "SLOs" dashboards, searches the logs, links a log line and its trace in both directions and runs the alerts | `observability/grafana/` |

| Signal | Measured today |
| --- | --- |
| Latency | Yes, per route |
| Traffic | Yes, per route |
| Errors | Yes, by status code |
| Saturation | Yes, memory and CPU of the app |

* One stack serves every environment. The label `deployment.environment.name` separates `production` (the deployed install) from `development` (the compose test container).
* The starting service level objectives, over 28 days and for `production` only:
  * Availability: 99.9% of health checks succeed while the machine is awake.
  * Errors: 99.5% of API requests are not 5xx. A 4xx does not count against it.
  * Latency: 95% of reads under 300 ms and 99% under 1 s; 95% of saves under 3 s.
* A save answers before the file reaches Google Drive, so failed saves are measured apart from requests: the share of saves that reached it, and how long the oldest change has been waiting.
* Five alerts watch `production`: the app is down, the app is failing, half of the downtime budget is spent, changes are not being saved, and memory is too high. They are shown only inside Grafana; nothing is sent.
* The app never depends on the stack: with the stack down it starts and works normally.

---

## Code Quality

The project must adhere to the following principles:

* SOLID principles
* Clean Code practices
* Separation of concerns
* Dependency Injection
* High unit test coverage

All business rules should be testable without requiring a UI, database, or external services.

Unit tests should focus on domain and application behavior rather than implementation details.

---

## Guidance for AI Coding Agents

When generating code for this project:

* Prioritize maintainability over premature optimization.
* Prefer simple solutions over complex abstractions.
* Avoid overengineering.
* Follow established C# and .NET conventions.
* Keep the domain model independent of infrastructure concerns.
* Design interfaces around business needs rather than technical implementation details.
* Keep the Investment and CashFlow domains isolated — no cross-domain references; each persists to its own JSON file.
* Remove unused dependencies and unnecessary abstractions.
* Generate unit tests for all business-critical functionality.
