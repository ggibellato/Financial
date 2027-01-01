# Investment Rules

*(observed)* = what the code does, never recorded as a decision (see [README.md](README.md)). "Investment accounts" and "investment snapshots" are not here: they belong to [CashFlow](10-domain-cashflow.md).

## Brokers, portfolios and assets

`Investments` is the root, with separate **Active** and **Historic** broker collections and the reporting currency. A `Broker` has `Portfolio`s, a portfolio has `Asset`s, and an asset owns its transactions, credits, saved prices, realised gains and tax classifications.

- Active and Historic are independent (P10). Only a fully closed asset can be archived to Historic; the broker's Historic record is created when missing.
- An asset can move to another portfolio of the same broker, unless one with its name is there *(observed)*. Assets are never deleted.
- A broker with portfolios, or a portfolio with assets, cannot be deleted *(observed)*.
- The position state (`Long`, `Flat`, `Short`) is derived from the quantity, or from the money still invested for a balance holding.
- Legal name and CNPJ apply only to BRL brokers, "Include in tithe" only to GBP brokers *(observed)*. "Include in tithe" is kept the same on a broker's Active and Historic records.

*Code:* `NavigationService`, `BrokerService`, `PortfolioService`, `AssetAdminService`, `AssetMoveService`; `NavigationController`, `BrokersController`, `PortfoliosController`, `AssetsController`; `InvestmentTreePage.tsx`, `BrokersPage.tsx`, `PortfoliosPage.tsx`, `AssetsPage.tsx`.

## Asset classes

The class comes from `CountryCode` (BR, US, UK) + `LocalTypeCode` (`GlobalAssetClassMappingTests`):

| Class | Local types |
|---|---|
| Equity | BR Acoes; US/UK Stock |
| RealEstate | BR FII; US/UK REIT |
| ETF | BR/US/UK ETF |
| Fund | BR Fund, Fundo; US/UK Fund |
| Bond | BR/US/UK Bond; BR TesouroDireto; US T-Bill; UK ConventionalGilt |
| PrivateCredit | BR CreditoImobiliario |
| Cash | US/UK Cash |
| Pension | BR Pensao; US/UK Pension |
| Other | No mapping |
| Cryptocurrency | No mapping: set directly on the asset. Crypto is held in its own broker (Coinbase) and priced in the broker's currency |
| Unknown | Any unmapped or blank type; never an error. Upper and lower case do not matter *(observed)* |

ISA is a UK tax wrapper (a type of account), not an asset class. Adding a class must not need large architectural changes.

## Tracking by quantity or by balance (P69)

Some holdings have units and a price; others, such as a pension plan, have only a total. The mode comes from the asset's `ValuationMethod` and is the only authority for how a saved price is read: `ProviderValue` and `Manual` mean **Balance**, everything else **Quantity**. It is chosen in the asset form and locked once the holding has a transaction, credit or saved price, so its history is never read differently.

**A balance holding:**

- Takes only **Deposits** (date, amount, fees) and **Withdrawals** (date, gross amount, tax withheld, balance just before). Purchases, sales and credits are refused. A quantity holding refuses deposits and withdrawals.
- Records its value as dated **balance entries** (date, balance, optional note): its saved prices, with source "Provider valuation", in the "Balance history" tab. No price is ever fetched.
- **Value on a date** = the latest entry on or before it + the money moved in or out since. It is Stale when that entry is more than 35 days old, and is shown as "Balance as of DD/MM/YYYY (N days ago)".
- **Withdrawal (proportional cost):** cost removed = money invested before × amount ÷ balance before, rounded to cents. Gain = amount − cost removed; net of tax, also minus the tax withheld.
- A withdrawal needs a deposit on or before its date. A full withdrawal closes the position. Adding or changing an earlier deposit or withdrawal recalculates the later withdrawals.
- The withdrawal form fills in the balance before from the balance on its date, names the entry used, and shows the cost removed and the gain before saving.

**In reports it counts like any other holding:**

- Invested = deposits and fees − the cost withdrawals removed. Current value = today's balance (0 once fully withdrawn). Unrealised gain, result % and XIRR follow from these.
- Total withdrawn uses gross amounts. The Summary tab shows the gain gross and net of tax; portfolio, broker and dashboard totals use the net gain, as for share sales.
- Quantity, average price and current price read "Not applicable" (in grids "—", read out as "Not applicable, tracked by balance"). The current value notes the deposits or withdrawals made since the latest entry.
- With deposits but no balance entry it shows "No balance recorded" and is left out of value totals. Otherwise it counts in every portfolio, broker, dashboard, month-start and ARCA total.

*Code:* `ValuationRules`, `ProportionalCostCalculator`, `HoldingValuationService`; `BalanceTransactionsTab.tsx`, `BalanceTransactionForm.tsx`, `PriceHistoryTab.tsx`. `BalanceHoldingMigrationService` is used only by its [tool](12-deployment.md#investmentbalanceholdingmigration).

## Transactions

Types: Buy, Sell, Fee, Redemption, TransferIn, TransferOut, CapitalCall, ReturnOfCapital, Deposit, Withdrawal. `TransactionTypeEffects` says how each changes quantity and cash.

- The average price is weighted, with fees, and changes only with types that add quantity. Selling does not change it.
- Transactions are replayed **by date**; on the same date, additions come before reductions (`TransactionReplayOrderTests`).
- A sale larger than the quantity held on its date is refused, and so is an edit or deletion that would leave a later sale uncovered (`SaleCoverageRuleTests`). Old data that breaks this appears in the data-quality report.
- Quantity and unit price must be above zero for types that move quantity *(observed)*.
- A new transaction in another currency than the reporting one stores the exchange rate of its date, when found *(observed)*.
- A Brazilian fund priced by CVM can have the quotas of its purchases recalculated from the official value, only while it has no sales or income *(observed)*.

*Code:* `TransactionService`, `FundQuotaRecalculationService`; `TransactionsController`; `TransactionsTab.tsx`, `LotAllocationPicker.tsx`, `QuotaRecalculationDialog.tsx`.

## Realised gains and tax (P50, P51, P72, P73)

- The cost basis method is set per broker: `AverageCost` (default), `FIFO` or `SpecificId`. `ProportionalCost` is only for balance holdings and cannot be chosen *(observed)*.
- Records are never edited: a change writes new ones and marks the old ones as superseded *(observed)*. Changing a broker's method regenerates all its assets, or none when one fails *(observed)*.
- BRL is taxed in Brazil, any other currency in the UK. The Brazilian tax year is the calendar year; the UK one starts on 6 April (`TaxYearCalculatorTests`).
- Each credit type maps to one tax category: dividend, interest (JCP and coupon) or securities lending income.
- There is a tax workbook per country and tax year. The "Bens e Direitos" text is only for Brazilian real-estate funds (FIIs) and takes the fund's name and administrator from the CVM files (P73).
- The app does not calculate tax due *(observed)*.

*Code:* `TaxWorkbookService`, `BensEDireitosService`, `FundPositionService`; `TaxWorkbookController`; `TaxPage.tsx`, `BensEDireitosDialog.tsx`, `RealisedGainsTab.tsx`.

## Credits (income entered by hand)

Types: `Dividend`, `SecuritiesLendingIncome`, `JCP`, `Coupon`.

- Net amount = value − withheld − intermediation fee. The value cannot be zero *(observed)*.
- `Asset.RealisedGainLoss` = gain from shares + the gross value of all credits; the figure without credits is kept apart *(observed)*.
- A dividend is attributed to the shares it was earned on (`SharesForDividend`), or to the whole position on its date *(observed)*.
- Like a transaction, a new credit in another currency than the reporting one stores the exchange rate of its date, when found *(observed)*.

*Code:* `CreditService`, `DividendAttributionCalculator`; `CreditsController`; `CreditsTab.tsx`.

## Asset prices

Sources and fallbacks are in [08-integrations.md](08-integrations.md).

- Looking up a current price saves it in the asset's history. A price entered by hand for today wins, and nothing is fetched *(observed)*.
- When the lookup fails, the latest saved price is used *(observed)*.
- Only prices entered by hand can be deleted.
- A price is Stale when it is older than the previous weekday *(observed)*.
- "Read assets current values" reads the price of every active asset that has a source, with a progress indicator; the others take a typed price. Nothing is saved until the user reviews the prices and saves. They are read one by one and saved together *(observed)*.

*Code:* `AssetPriceLookupService`, `AssetPriceHistoryService`, `PriceCheckService`, `AssetPriceService`; `AssetPricesController`, `PriceCheckController`; `PriceHistoryTab.tsx`, `CurrentValuesPage.tsx`.

### Value of a broker on a date (P78)

What chosen portfolios of a broker were worth on a date, over its Active and Historic records in one currency. CashFlow asks for it to suggest the value of an asset line.

- Only what was held on that date counts: units not zero, or for a balance holding money still invested. A balance holding without transactions counts once it has a balance entry.
- Each asset is valued at its latest saved price on or before the date. No price is fetched.
- With a price missing, or saved in another currency, there is no value and the asset is named.

*Code:* `ValuationRules.IsHeldOn`, `ValueOnDateCalculator`, `BrokerHoldingsQueryService`.

## Dividend check

Shows a ticker's dividend history, its maximum buy price and the discount against the live price. The tickers offered come from `Watchlist:Items`.

- Average dividend = the last 5 years that had dividends, without the current year (P01).
- Maximum buy price = average dividend ÷ **6%**. The 6% is a rule the product owner applies on purpose, not a placeholder.
- With no average, the maximum price and the discount are empty, not zero *(observed)*.

*Code:* `DividendService`, `DividendValuationRules`; `DividendsController`, `WatchlistController`; `DividendCheckPage.tsx`.

## Performance

Standard formulas *(observed)*:

- **XIRR** uses a 365-day year. It is empty with fewer than two cash flows, with all flows on one date, or when no rate exists. It is computed only on the server and returned with the summary, holdings and dashboard, with no endpoint of its own.
- **Result %**, with and without credits, is over the cost of the units held (open position) or over the total bought (closed). With no cost it is empty.

*Code:* `XirrCalculator`, `XirrCalculationService`, `PositionResultCalculator`, `AssetCashFlowBuilder`, `PortfolioXirrBuilder`.

## Summaries, dashboard and data quality

- The result with credits exists because the plain result understates assets that pay income (P02).
- "Upcoming income" projects the next payment from the average gap in months between credits, with thresholds ≤1.5, ≤3.5 and ≤5.0 (business decision).
- A portfolio can have an ARCA bucket: Shares, Real estate, Cash, Pension or Reserve fund. The reserve fund does not count toward ARCA (P68).
- A broker's Allocation tab holds the ARCA table, for a broker that uses ARCA, and the allocation charts. The charts are sized by current value, or by value invested when the user switches them. For a broker that uses ARCA, each bucket has its own chart tab, which its row in the ARCA table opens. Historic brokers have only the value invested.
- Portfolio, broker and dashboard totals can also be shown converted to one reporting currency (default GBP), which can be switched off (P49). The dashboard can use another currency or show only brokers of one currency.
- The allocation breakdown, totals included, covers only the open holdings that have a market value, converted at today's rate.
- The data-quality report lists, among others, sales larger than purchases, open holdings without a price or cost, stale values, unrecognised tax categories and unclassified holdings *(observed)*.

*Code:* `SummaryService`, `PortfolioAssetSummaryService`, `BrokerBreakdownService`, `PortfolioDashboardService`, `AllocationBreakdownService`, `UpcomingIncomeService`, `CreditFrequencyAnalyzer`, `DataQualityReportService`, `ReportingCurrencySettingService`, each with its controller; `DashboardPage.tsx`, `BrokerAllocation.tsx`, `ArcaPanel.tsx`, `BrokerBreakdownCharts.tsx`, `ReportingCurrencyPage.tsx`.
