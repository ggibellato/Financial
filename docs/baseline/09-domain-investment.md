# Domain: Investment Bounded Context

See legend in [README.md](README.md). Covers business capabilities implemented in `Financial.Investment.Domain`/`.Application`/`.Infrastructure`. No cross-references to the CashFlow context exist anywhere in this code (verified).

## Broker / Portfolio / Asset Hierarchy

**Purpose:** Containment model for holdings — `Broker` (e.g. Trading212, XPI) → `Portfolio`s → `Asset`s.

**Entities:**
- `Investments` — aggregate root: separate `ActiveBrokers` and `HistoricBrokers` collections, reporting currency.
- `Broker` — Name, Currency, CostBasisMethod, IncludeInTithe, optional legal name and CNPJ, Portfolios.
- `Portfolio` — Name, optional `ArcaBucket`, Assets.
- `Asset` — Name, ISIN, Exchange, Ticker, Country, LocalTypeCode, Class, ValuationMethod, IncomePolicy, optional Segment, PickSource and CNPJ; owns its Transactions, Credits, PriceSnapshots, RealisedGains and TaxClassifications.

**Rules:**
- Asset classification derives from `(CountryCode, LocalTypeCode)` — **CONFIRMED** (`context.md`; test `AssetTests.Create_FiveArgOverload_ResolvesAssetClassFromCountryAndLocalTypeCode`).
- Active and Historic are two independent top-level collections — **CONFIRMED** (P10 §4). Only a fully closed asset can be archived from Active to Historic. Archiving creates the broker's Historic record when it does not exist yet.
- Position state (`Long`/`Flat`/`Short`) is derived from `Quantity`, or from the money still invested for a holding tracked by balance — **CONFIRMED**.
- Assets can move between portfolios of the same broker, unless the destination already has an asset with that name — **OBSERVED**.
- A broker with portfolios cannot be deleted, and neither can a portfolio with assets — **OBSERVED**.
- A broker's legal name and CNPJ apply only to BRL brokers, "Include in tithe" only to GBP brokers — **OBSERVED**. See [10-domain-cashflow.md](10-domain-cashflow.md) §Tithe.

**Application services:** `NavigationService`, `BrokerService`, `PortfolioService`, `AssetAdminService`, `AssetMoveService`.

**API:** `NavigationController`, `BrokersController`, `PortfoliosController`, `AssetsController`.

**Web:** `InvestmentTree.tsx`, `InvestmentTreePage.tsx`, `ActiveInvestmentsPage.tsx`, `HistoricInvestmentsPage.tsx`, and the admin pages `BrokersPage.tsx`, `PortfoliosPage.tsx`, `AssetsPage.tsx`.

**Tests:** `InvestmentsTests`, `BrokerTests`, `PortfolioTests`, `AssetTests` (Domain); `NavigationServiceTests`, `BrokerServiceTests`, `PortfolioServiceTests`, `AssetAdminServiceTests`, `AssetMoveServiceTests` (Application).

---

## Tracking Mode: Quantity or Balance

**Purpose:** Some holdings have units and a price; others show only a total, such as a pension plan (P69).

**Rules — CONFIRMED** (`context.md`, `ValuationRules`):
- The mode derives from the asset's `ValuationMethod`: `ProviderValue` and `Manual` are tracked by balance, everything else by quantity.
- The mode is locked once the holding has a transaction, credit or saved price.
- A balance holding takes only Deposits and Withdrawals. Purchases, sales and credits are refused, and a quantity holding refuses Deposits and Withdrawals.
- A balance holding's value on a date is its latest balance entry on or before that date, plus the money moved in or out since. No price is fetched for it, and its value is Stale after 35 days.
- A withdrawal removes cost in proportion to the balance before it, and needs a deposit on or before its date.

**Application services:** `HoldingValuationService`; `BalanceHoldingMigrationService` is used only by `Tools/InvestmentBalanceHoldingMigration`.

**Web:** `BalanceTransactionsTab.tsx`, `BalanceTransactionForm.tsx`, `PriceHistoryTab.tsx`.

**Tests:** `ValuationRulesTests`, `BalanceHoldingTransactionsTests`, `BalanceFlowTransactionTests`, `ProportionalCostCalculatorTests`.

---

## Transaction Recording

**Purpose:** Records what happened to a holding; derives quantity, average cost and realised gain.

**Entities:** `Transaction` (Id, Date, Type, Quantity, UnitPrice, Fees, Withheld, Currency, optional FX rate snapshot; Amount and BalanceBefore for balance holdings) and `Transactions` (owned collection with the running figures).

**Types:** Buy, Sell, Fee, Redemption, TransferIn, TransferOut, CapitalCall, ReturnOfCapital, Deposit, Withdrawal. `TransactionTypeEffects` declares each type's effect on quantity and cash.

**Rules:**
- `AveragePrice` is a weighted average, fees included, updated by types that add quantity — **CONFIRMED** (test `TransactionsTests.Add_Buy_UpdatesAveragePriceAndQuantity`). Selling does not change it.
- Transactions are replayed **by date**. On the same date, additions come before reductions — **CONFIRMED** (`TransactionReplayOrderTests`).
- A sale larger than the quantity held on its date is refused. So is an edit or deletion that would leave a later sale uncovered — **CONFIRMED** (`SaleCoverageRuleTests`). Holdings already in the data that break this rule appear in the data-quality report.
- Quantity and unit price must be greater than zero for types that move quantity — **OBSERVED**.
- A new transaction in a currency other than the reporting currency stores the exchange rate of its date, when one is found — **OBSERVED**.
- A Brazilian fund priced by CVM can have the quotas of its purchases recalculated from the official quota value, only while it has no sales or income — **OBSERVED**.

**Application services:** `TransactionService` (`ITransactionService`/`ITransactionQueryService`), `FundQuotaRecalculationService`.

**API:** `TransactionsController`.

**Web:** `TransactionsTab.tsx`, `LotAllocationPicker.tsx`, `QuotaRecalculationDialog.tsx`, `useTransactions.ts`.

**Tests:** `TransactionTests`, `TransactionsTests`, `TransactionTypeEffectsTests`, `SaleCoverageRuleTests` (Domain); `TransactionServiceMutationTests`, `TransactionServiceQueryTests` (Application); `FundQuotaRecalculationServiceTests` (Infrastructure tests).

---

## Realised Gains and Tax

**Purpose:** Keep a record of each realised gain and prepare figures for the Brazilian and UK tax returns (P50, P51, P72, P73).

**Entities:** `RealisedGain` (with the lots consumed, proceeds, cost, tax year) and `TaxClassification` (jurisdiction, tax year, category and amounts of one gain or credit).

**Rules:**
- The cost basis method is set per broker: `AverageCost` (default), `FIFO` or `SpecificId`. `ProportionalCost` applies to balance holdings and cannot be selected — **OBSERVED**.
- Records are never edited. A change regenerates the affected records and marks the old ones as superseded — **OBSERVED**.
- Changing a broker's method regenerates all its assets, or none when one fails — **OBSERVED**.
- Jurisdiction follows the currency: BRL is Brazil, any other currency is the UK. The Brazilian tax year is the calendar year; the UK tax year starts on 6 April — **CONFIRMED** (`TaxYearCalculatorTests`).
- Each credit type maps to one tax category: dividend, interest (JCP and coupon) or securities lending income.
- The "Bens e Direitos" text is available only for Brazilian real-estate funds (FIIs), and uses the CVM files for the fund's name and administrator — **CONFIRMED** (P73).
- The app calculates no tax due — **OBSERVED**.

**Application services:** `TaxWorkbookService`, `BensEDireitosService`, `FundPositionService`.

**API:** `TaxWorkbookController`, `AssetsController` (open lots), `BrokersController` (cost basis method).

**Web:** `TaxPage.tsx`, `BensEDireitosDialog.tsx`, `RealisedGainsTab.tsx`.

**Tests:** `RealisedGainCalculatorTests`, `RealisedGainRegeneratorTests`, `OpenLotTrackerTests`, `TaxClassificationCalculatorTests` (Domain); `TaxWorkbookServiceTests`, `BensEDireitosServiceTests` (Application).

---

## Credits (income, entered by hand)

**Purpose:** Records income that is not a trade.

**Entity:** `Credit` (Id, Date, Type, Value, Withheld, IntermediationFee, Currency, optional FX rate snapshot and SharesForDividend). Types: `Dividend`, `SecuritiesLendingIncome`, `JCP`, `Coupon`.

**Rules:**
- Net amount = value − withheld − intermediation fee — **CONFIRMED** (`CreditTests`).
- `Asset.RealisedGainLoss` = realised gain from shares + the gross value of all credits. The figure without credits is kept separately — **OBSERVED**.
- A dividend is attributed to the shares it was earned on (`SharesForDividend`), or to the whole position held on its date — **OBSERVED**.
- Value must not be zero — **OBSERVED**.

**Application services:** `CreditService` (`ICreditService`/`ICreditQueryService`), `CreditTypeParser`.

**API:** `CreditsController`.

**Web:** `CreditsTab.tsx`, `useCredits.ts`.

**Tests:** `CreditTests`, `DividendAttributionCalculatorTests`, `CreditServiceTests`, `CreditTypeParserTests`.

---

## Asset Prices

**Purpose:** Find the current price of each holding and keep a price history. Sources, dispatch and fallbacks are in [08-integrations.md](08-integrations.md).

**Entity:** `AssetPriceSnapshot` (Date, Price, Currency, Source, SourceReference, ValuationMethod, RetrievedAt).

**Rules:**
- A current-price lookup saves the price it fetched in the asset's history. A price entered by hand for today wins: nothing is fetched — **OBSERVED**.
- When the lookup fails, the latest saved price is used instead, if there is one — **OBSERVED**.
- Only prices entered by hand can be deleted — **CONFIRMED (business decision)**.
- A price is Stale when it is older than the previous weekday — **OBSERVED**.
- "Read assets current values" reads prices one by one without saving, then saves the reviewed ones in one save — **OBSERVED**.

**Application services:** `AssetPriceLookupService`, `AssetPriceHistoryService`, `PriceCheckService`; `AssetPriceService` in Infrastructure.

**API:** `AssetPricesController`, `PriceCheckController`.

**Web:** `PriceHistoryTab.tsx`, `usePriceHistory.ts`, `CurrentValuesPage.tsx`, `PriceCheckGrid.tsx`.

**Tests:** `AssetPriceLookupServiceTests`, `AssetPriceHistoryServiceTests`, `PriceCheckServiceTests`, `FallbackFinanceServiceTests` and one test class per fetcher; `Financial.WebPageParser.Tests` for the scrapers. Tests against the real sites are marked `Live` and run nightly.

---

## Dividend Check

**Purpose:** Show the dividend history of a ticker and a maximum buy price from its past yield.

**Rules:**
- Average of the yearly totals of the last 5 years that had dividends, without the current year — **CONFIRMED** (P01: "Average Dividend: last 5 years").
- `RequiredYield = 6%`, the denominator of `PriceMaxBuy = averageDividend / RequiredYield` — **CONFIRMED (business decision)**: a rule the product owner learned and applies deliberately, not a placeholder.
- With no average dividend, the maximum price and the discount are empty, not zero — **OBSERVED**.

**Application services:** `DividendService`, `DividendValuationRules` (Domain).

**API:** `DividendsController`, `WatchlistController` (tickers from `Watchlist:Items`).

**Web:** `DividendCheckPage.tsx`, `TickerCombobox.tsx`.

**Tests:** `DividendServiceTests`, `DividendValuationRulesTests`.

---

## Performance Analytics

**Purpose:** Money-weighted return and simple results.

**Rules (standard financial formulas — OBSERVED, not project-specific policy):**
- `XirrCalculator` brackets the rate and then bisects it, with a 365-day year. It returns `null` with fewer than 2 cash flows, when all flows are on one date, or when no rate exists.
- XIRR is computed only on the server, and returned inside the summary, holdings and dashboard responses. There is no separate endpoint.
- `PositionResultCalculator` gives the result percentage with and without credits: over the cost of the units held for an open position, over the total bought for a closed one. With no cost, the result is empty.

**Application services:** `XirrCalculationService`, `HoldingValuationService`, `AssetCashFlowBuilder`, `PortfolioXirrBuilder`.

**Tests:** `XirrCalculatorTests`, `PositionResultCalculatorTests`, `XirrCalculationServiceTests`, `PortfolioXirrBuilderTests`.

---

## Summaries, Dashboard and Data Quality

**Purpose:** Totals at asset, portfolio and broker level, and an overview of everything.

**Rules:**
- The result with credits exists because the plain result understates income-producing assets — **CONFIRMED** (P02).
- `CreditFrequencyAnalyzer.DetectFrequencyPerYear` infers how often an asset pays from the average gap in months between credits, with thresholds ≤1.5/≤3.5/≤5.0 — **CONFIRMED (business decision)**. "Upcoming income" uses it to project the next payment.
- Portfolios can be given an ARCA bucket (Shares, Real estate, Cash, Pension, Reserve fund). The reserve fund does not count toward ARCA — **CONFIRMED** (P68).
- Totals can also be shown in one reporting currency (default GBP), converted with exchange rates — **CONFIRMED** (P49). The dashboard can be shown in another currency or limited to brokers of one currency.
- The data-quality report lists sales larger than purchases, open holdings without a price or a cost, stale values, unrecognised tax categories and unclassified holdings, among others — **OBSERVED**.

**Application services:** `SummaryService`, `PortfolioAssetSummaryService`, `BrokerBreakdownService`, `PortfolioDashboardService`, `AllocationBreakdownService`, `UpcomingIncomeService`, `DataQualityReportService`, `ReportingCurrencySettingService`.

**API:** `SummaryController`, `DashboardController`, `AllocationBreakdownController`, `UpcomingIncomeController`, `DataQualityReportController`, `ReportingCurrencyController`.

**Web:** `DashboardPage.tsx`, `AssetSummaryTab.tsx`, `PortfolioSummaryTab.tsx`, `PortfolioHoldingsTab.tsx`, `BrokerHoldingsTab.tsx`, `BrokerBreakdownCharts.tsx`, `ArcaPanel.tsx`, `ReportingCurrencyPage.tsx`.

**Tests:** `SummaryServiceTests`, `PortfolioAssetSummaryServiceTests`, `BrokerHoldingsTests`, `BrokerHoldingsArcaTests`, `PortfolioDashboardServiceTests`, `DataQualityReportServiceTests`, `UpcomingIncomeServiceTests`, `CreditFrequencyAnalyzerTests`.

---

## Cryptocurrency Handling

**Purpose:** A `GlobalAssetClass` of its own, priced by the broker's currency rather than by exchange.

**Rule — CONFIRMED** (`context.md`): crypto is held in a dedicated broker (Coinbase). No `LocalTypeCode` mapping row exists for it; the class is set directly on the asset.

**Tests:** `CryptocurrencyAssetPriceFetcherTests`, `GoogleFinanceCryptocurrencyUrlTests`.

---

## Country/Local-Type → GlobalAssetClass Mapping

**Purpose:** Turn per-country local asset types into one shared set of classes.

**Rule — CONFIRMED** (`context.md`, `GlobalAssetClassMappingTests`): e.g. BR Acoes→Equity, BR FII→RealEstate, BR TesouroDireto→Bond, UK ConventionalGilt→Bond, BR CreditoImobiliario→PrivateCredit.

An unmapped or blank `LocalTypeCode` resolves to `Unknown`, not to an error. Matching ignores case — **OBSERVED**.

## Naming note (see also [10-domain-cashflow.md](10-domain-cashflow.md))

"Investment account" and "investment snapshot" in the API and UI do **not** refer to this bounded context. They belong to CashFlow's quick-access funds (e.g. emergency funds), separate from the long-term holdings modelled here.
