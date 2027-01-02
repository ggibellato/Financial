# PRDs

These rules also apply to the [Spec Kit specs](../specs/README.md).

**A finished PRD or spec is frozen**, its feature specs, plans, tasks and contracts included. It says what was asked for and why, at that time. It does not say how the app works today: the code, its tests and [docs/baseline](../../baseline/README.md) do.

- **New:** add its row to the index, with the status "Being built". Until it is complete it is the plan: keep it in step with the code.
- **Complete:** the last pull request sets its row to Complete. From then on its text does not change, and a later change goes in `docs/baseline/`.
- **Replaced, in full or in part:** the same pull request adds one dated note under its title, saying what replaced it, and updates its row.
- **Never move, rename or delete one.** Tests, scripts, skills and other documents refer to them by number and path.

| Status | Meaning |
|---|---|
| Being built | The plan for current work |
| Complete | Built. What it asked for was not replaced, though details may differ |
| Partly replaced | Built, then changed in the parts its note names |
| Replaced | Built, then replaced in full |
| Withdrawn | Built, then removed from the app |

To look up one PRD, search this file for its number, for example `[P39]`. Statuses were set on 2027-01-02.

**In all of them:** anything about the WPF desktop app (`Financial.App`) is history. It was removed on 2026-10-16 ([ADR-002](../adr/ADR-002-remove-wpf-front-end.md)).

**P46, P47 and P48** were written as Spec Kit specs: [003, 004 and 005](../specs/README.md).

| PRD | Title | Status | How it works today | Replaced by |
|---|---|---|---|---|
| [P01](P01-prd-web-frontend-parity/prd-web-frontend-parity.md) | Financial Web Front End — WPF Parity | Complete | [Web pages](../../baseline/05-web-frontend.md#pages) |  |
| [P02](P02-prd-portfolio-asset-summary/prd-portfolio-asset-summary.md) | Portfolio Summary — Per-Asset Breakdown | Complete | [Summaries, dashboard and data quality](../../baseline/09-domain-investment.md#summaries-dashboard-and-data-quality) |  |
| [P03](P03-prd-portfolio-credits-analysis/prd-portfolio-credits-analysis.md) | Portfolio Credits Analysis Enhancement | Complete | [Summaries, dashboard and data quality](../../baseline/09-domain-investment.md#summaries-dashboard-and-data-quality) |  |
| [P04](P04-prd-broker-level-view-improvements/prd-broker-level-view-improvements.md) | Broker-Level View Improvements | Partly replaced | [Summaries, dashboard and data quality](../../baseline/09-domain-investment.md#summaries-dashboard-and-data-quality) | P10, P68 |
| [P05](P05-prd-wpf-datagrid-visual-consistency/prd-wpf-datagrid-visual-consistency.md) | WPF DataGrid Visual Consistency | Withdrawn | [ADR-002](../adr/ADR-002-remove-wpf-front-end.md) | ADR-002, P59 |
| [P06](P06-prd-web-datagrid-visual-consistency/prd-web-datagrid-visual-consistency.md) | Web DataGrid Visual Consistency | Partly replaced | [Styling and tests](../../baseline/05-web-frontend.md#styling-and-tests) | P38 |
| [P07](P07-prd-cryptocurrency-asset-type/prd-cryptocurrency-asset-type.md) | Cryptocurrency Asset Type | Partly replaced | [Asset prices](../../baseline/09-domain-investment.md#asset-prices) | Change of 2026-12-24 |
| [P08](P08-prd-asset-snapshot-fetch-strategy/prd-asset-snapshot-fetch-strategy.md) | Asset Snapshot Fetch Strategy | Partly replaced | [Price fetch dispatch](../../baseline/08-integrations.md#price-fetch-dispatch) | P09 and later price source changes |
| [P09](P09-prd-br-bond-finance-service-integration/prd-br-bond-finance-service-integration.md) | BR Bond Finance Service Integration | Partly replaced | [Price fetch dispatch](../../baseline/08-integrations.md#price-fetch-dispatch) | Later price source changes |
| [P10](P10-prd-historic-investments/prd-historic-investments.md) | Historic Investments Separation | Complete | [Brokers, portfolios and assets](../../baseline/09-domain-investment.md#brokers-portfolios-and-assets) |  |
| [P11](P11-prd-cashflow-tracking/prd-cashflow-tracking.md) | CashFlow Tracking | Partly replaced | [Accounts](../../baseline/10-domain-cashflow.md#accounts) | P28, P29, P30, P60, P61 |
| [P12](P12-prd-expense-credit-card-settlement/prd-expense-credit-card-settlement.md) | Expense Payment State Model | Partly replaced | [Credit cards and statements](../../baseline/10-domain-cashflow.md#credit-cards-and-statements), [Expenses](../../baseline/10-domain-cashflow.md#expenses) | P60 |
| [P13](P13-prd-bank-round-up/prd-bank-round-up.md) | Bank Round-Up Tracking | Partly replaced | [Round-up and cashback](../../baseline/10-domain-cashflow.md#round-up-and-cashback) | P60, P66 |
| [P14](P14-prd-monthly-income-bank-balance/prd-monthly-income-bank-balance.md) | Monthly Income Tracking and Real Bank Balance | Partly replaced | [Income and income sources](../../baseline/10-domain-cashflow.md#income-and-income-sources), [Tithe](../../baseline/10-domain-cashflow.md#tithe), [Accounts](../../baseline/10-domain-cashflow.md#accounts) | P33, P40, P60, P61, P77 |
| [P15](P15-prd-monthly-tab-subtab-redesign/prd-monthly-tab-subtab-redesign.md) | Monthly Tab Sub-Tab Redesign | Replaced | [Accounts](../../baseline/10-domain-cashflow.md#accounts) | P60, P61 |
| [P16](P16-prd-annual-summary-subtab-redesign/prd-annual-summary-subtab-redesign.md) | Annual Summary Tab Sub-Tab Redesign | Partly replaced | [Reports](../../baseline/10-domain-cashflow.md#reports) | P18 |
| [P17](P17-prd-annual-summary-historical-averages-subtab/prd-annual-summary-historical-averages-subtab.md) | Annual Summary Historical Averages Sub-Tab | Complete | [Reports](../../baseline/10-domain-cashflow.md#reports) |  |
| [P18](P18-prd-investment-account-lifecycle/prd-investment-account-lifecycle.md) | Investment Account Lifecycle | Complete | [Investment snapshots](../../baseline/10-domain-cashflow.md#investment-snapshots-quick-access-funds) |  |
| [P19](P19-prd-annual-summary-category-totals-server-computation/prd-annual-summary-category-totals-server-computation.md) | Annual Summary Category Totals & Investment Annual Result Server-Side Computation | Complete | [Reports](../../baseline/10-domain-cashflow.md#reports) |  |
| [P20](P20-prd-bank-transfers-and-balance-reconciliation/prd-bank-transfers-and-balance-reconciliation.md) | Bank Transfers and Balance Reconciliation | Partly replaced | [Transfers, adjustments, Pay in and Pay out](../../baseline/10-domain-cashflow.md#transfers-adjustments-pay-in-and-pay-out) | P60 |
| [P21](P21-prd-wpf-cashflow-parity/prd-wpf-cashflow-parity.md) | WPF CashFlow Parity | Withdrawn | [ADR-002](../adr/ADR-002-remove-wpf-front-end.md) | ADR-002, P59 |
| [P22](P22-prd-bank-operations-tab-redesign/prd-bank-operations-tab-redesign.md) | Bank Operations Tab Redesign | Replaced | [Transfers, adjustments, Pay in and Pay out](../../baseline/10-domain-cashflow.md#transfers-adjustments-pay-in-and-pay-out) | P60 |
| [P23](P23-prd-sidebar-navigation-redesign/prd-sidebar-navigation-redesign.md) | Sidebar Navigation Redesign | Complete | [Web pages](../../baseline/05-web-frontend.md#pages) |  |
| [P24](P24-prd-credit-card-tab/prd-credit-card-tab.md) | Credit Card Tab | Replaced | [Credit cards and statements](../../baseline/10-domain-cashflow.md#credit-cards-and-statements) | P60 |
| [P25](P25-prd-credit-card-invoice-dates/prd-credit-card-invoice-dates.md) | Credit Card Expense Invoice-Period Date Model | Partly replaced | [Credit cards and statements](../../baseline/10-domain-cashflow.md#credit-cards-and-statements) | P60 |
| [P26](P26-prd-income-source-entity/prd-income-source-entity.md) | Income Source Entity | Partly replaced | [Income and income sources](../../baseline/10-domain-cashflow.md#income-and-income-sources) | P27 |
| [P27](P27-prd-cashflow-entity-references/prd-cashflow-entity-references.md) | Cashflow Entity References | Partly replaced | [Accounts](../../baseline/10-domain-cashflow.md#accounts) | P60 |
| [P28](P28-prd-reserve-bucket-entity/prd-reserve-bucket-entity.md) | Reserve Bucket Entity | Replaced | [Pots](../../baseline/10-domain-cashflow.md#pots) | P60 |
| [P29](P29-prd-credit-card-entity/prd-credit-card-entity.md) | Credit Card Entity | Replaced | [Credit cards and statements](../../baseline/10-domain-cashflow.md#credit-cards-and-statements) | P60 |
| [P30](P30-prd-category-entity/prd-category-entity.md) | Category Entity | Partly replaced | [Categories](../../baseline/10-domain-cashflow.md#categories) | P75 |
| [P31](P31-prd-async-persistence/prd-async-persistence.md) | Asynchronous Debounced Persistence | Complete | [Saving](../../baseline/07-data-persistence.md#saving) |  |
| [P32](P32-prd-investment-price-history/prd-investment-price-history.md) | Asset Price History | Complete | [Asset prices](../../baseline/09-domain-investment.md#asset-prices) |  |
| [P33](P33-prd-cashflow-tithe-accuracy/prd-cashflow-tithe-accuracy.md) | CashFlow Tithe Accuracy | Complete | [Tithe](../../baseline/10-domain-cashflow.md#tithe), [Income and income sources](../../baseline/10-domain-cashflow.md#income-and-income-sources) |  |
| [P34](P34-prd-investment-return-and-price-recording-accuracy/prd-investment-return-and-price-recording-accuracy.md) | Investment Return and Price Recording Accuracy | Complete | [Performance](../../baseline/09-domain-investment.md#performance), [Asset prices](../../baseline/09-domain-investment.md#asset-prices) |  |
| [P35](P35-prd-shared-domain-structure-and-abstractions/prd-shared-domain-structure-and-abstractions.md) | Shared Domain Structure and Abstractions | Complete | [Layers and dependencies](../../baseline/02-architecture.md#layers-and-dependencies) |  |
| [P36](P36-prd-automated-income-reserve-split/prd-automated-income-reserve-split.md) | Automated Income Reserve Split | Partly replaced | [Income and income sources](../../baseline/10-domain-cashflow.md#income-and-income-sources), [Pots](../../baseline/10-domain-cashflow.md#pots) | P60 |
| [P37](P37-prd-data-grid-sorting-and-cashflow-filtering/prd-data-grid-sorting-and-cashflow-filtering.md) | Data Grid Sorting and CashFlow Column Filtering | Complete | [UI rules](../../ui/README.md) |  |
| [P38](P38-prd-ui-standards-compliance/prd-ui-standards-compliance.md) | UI Standards Compliance | Complete | [UI rules](../../ui/README.md) |  |
| [P39](P39-prd-admin-entity-crud/prd-admin-entity-crud.md) | Admin Entity CRUD | Partly replaced | [Web pages](../../baseline/05-web-frontend.md#pages) | P60, P75 |
| [P40](P40-prd-tithe-carry-forward/prd-tithe-carry-forward.md) | Tithe Carry-Forward | Partly replaced | [Tithe](../../baseline/10-domain-cashflow.md#tithe) | Change of 2026-10-01 |
| [P41](P41-prd-mensais-status-actions-and-uk-expense-automation/prd-mensais-status-actions-and-uk-expense-automation.md) | Mensais Status Actions & UK Expense Automation | Complete | [Recurring bills](../../baseline/10-domain-cashflow.md#recurring-bills-mensais) |  |
| [P42](P42-prd-payment-due-banner/prd-payment-due-banner.md) | Payment Due Banner | Complete | [Recurring bills](../../baseline/10-domain-cashflow.md#recurring-bills-mensais) |  |
| [P43](P43-prd-colour-mode-setting/prd-colour-mode-setting.md) | Colour Mode Setting | Complete | [Web pages](../../baseline/05-web-frontend.md#pages) |  |
| [P44](P44-prd-investment-snapshot-suggested-values/prd-investment-snapshot-suggested-values.md) | Investment Snapshot Suggested Values | Partly replaced | [Investment snapshots](../../baseline/10-domain-cashflow.md#investment-snapshots-quick-access-funds) | Change of 2027-01-01 |
| [P45](P45-prd-google-calendar-credit-card-due-dates/prd-google-calendar-credit-card-due-dates.md) | Google Calendar Integration for Credit-Card Due Dates | Partly replaced | [Google Calendar](../../baseline/08-integrations.md#google-calendar) | P60 |
| [P49](P49-prd-multi-currency-reporting-currency/prd-multi-currency-reporting-currency.md) | Multi-Currency and Reporting Currency | Complete | [Summaries, dashboard and data quality](../../baseline/09-domain-investment.md#summaries-dashboard-and-data-quality), [Exchange rates](../../baseline/08-integrations.md#exchange-rates) |  |
| [P50](P50-prd-disposals-and-cost-basis/prd-disposals-and-cost-basis.md) | Disposals and Cost Basis | Complete | [Realised gains and tax](../../baseline/09-domain-investment.md#realised-gains-and-tax-p50-p51-p72-p73) |  |
| [P51](P51-prd-tax-reporting-support/prd-tax-reporting-support.md) | Tax Reporting Support | Partly replaced | [Realised gains and tax](../../baseline/09-domain-investment.md#realised-gains-and-tax-p50-p51-p72-p73) | P51-F06, P72 |
| [P52](P52-prd-portfolio-dashboard-and-data-quality/prd-portfolio-dashboard-and-data-quality.md) | Portfolio Dashboard and Data Quality | Partly replaced | [Summaries, dashboard and data quality](../../baseline/09-domain-investment.md#summaries-dashboard-and-data-quality) | P51-F06 |
| [P53](P53-prd-corporate-actions/prd-corporate-actions.md) | Corporate Actions | Withdrawn | [Transactions](../../baseline/09-domain-investment.md#transactions) | P53-F07 |
| [P54](P54-prd-fx-rate-persistent-store/prd-fx-rate-persistent-store.md) | FX Rate Persistent Store | Complete | [Exchange rates](../../baseline/08-integrations.md#exchange-rates) |  |
| [P55](P55-prd-dashboard-currency-selector/prd-dashboard-currency-selector.md) | Dashboard Currency Selector and Broker-Currency Filter | Complete | [Summaries, dashboard and data quality](../../baseline/09-domain-investment.md#summaries-dashboard-and-data-quality) |  |
| [P56](P56-prd-realized-gain-loss-shares-only/prd-realized-gain-loss-shares-only.md) | Realized Gain/Loss — Shares Only | Complete | [Credits](../../baseline/09-domain-investment.md#credits-income-entered-by-hand) |  |
| [P57](P57-prd-reserve-withdrawal-via-bank/prd-reserve-withdrawal-via-bank.md) | Reserve Withdrawal via Bank | Replaced | [Pots](../../baseline/10-domain-cashflow.md#pots) | P60, P62 |
| [P58](P58-prd-test-quality-and-ci-gates/prd-test-quality-and-ci-gates.md) | Test Quality and CI Gates | Complete | [CI pipeline](../../ci-affected-pipeline.md) |  |
| [P59](P59-prd-remove-wpf-front-end/prd-remove-wpf-front-end.md) | Remove the WPF Front End | Complete | [ADR-002](../adr/ADR-002-remove-wpf-front-end.md) |  |
| [P60](P60-prd-cashflow-accounts-generalization/prd-cashflow-accounts-generalization.md) | CashFlow Accounts Generalization | Partly replaced | [Accounts](../../baseline/10-domain-cashflow.md#accounts) | P61 |
| [P61](P61-prd-accounts-overview-income-tithe/prd-accounts-overview-income-tithe.md) | Accounts Overview with Income and Tithe | Complete | [Accounts](../../baseline/10-domain-cashflow.md#accounts), [Income and income sources](../../baseline/10-domain-cashflow.md#income-and-income-sources), [Tithe](../../baseline/10-domain-cashflow.md#tithe) |  |
| [P62](P62-prd-pot-withdrawal-by-credit-card/prd-pot-withdrawal-by-credit-card.md) | Pot Withdrawal by Credit Card | Partly replaced | [Withdrawals paid by card](../../baseline/10-domain-cashflow.md#withdrawals-paid-by-card-p62-p74) | Change of 2026-12-29 |
| [P63](P63-prd-settlement-planned-entries/prd-settlement-planned-entries.md) | Planned Entries in Single-Currency Settlement Accounts | Complete | [Settlement accounts](../../baseline/10-domain-cashflow.md#settlement-accounts) |  |
| [P64](P64-prd-savings-accounts/prd-savings-accounts.md) | Savings Accounts | Partly replaced | [Savings accounts](../../baseline/10-domain-cashflow.md#savings-accounts-p64) | P70 |
| [P65](P65-prd-bank-cashback/prd-bank-cashback.md) | Bank Cashback | Complete | [Round-up and cashback](../../baseline/10-domain-cashflow.md#round-up-and-cashback) |  |
| [P66](P66-prd-roundup-destinations/prd-roundup-destinations.md) | Round-up Destinations | Complete | [Round-up and cashback](../../baseline/10-domain-cashflow.md#round-up-and-cashback) |  |
| [P67](P67-prd-pay-in-pay-out/prd-pay-in-pay-out.md) | Pay In and Pay Out | Complete | [Transfers, adjustments, Pay in and Pay out](../../baseline/10-domain-cashflow.md#transfers-adjustments-pay-in-and-pay-out) |  |
| [P68](P68-prd-broker-holdings-arca/prd-broker-holdings-arca.md) | Broker Holdings and ARCA | Complete | [Summaries, dashboard and data quality](../../baseline/09-domain-investment.md#summaries-dashboard-and-data-quality) |  |
| [P69](P69-prd-investments-without-quantity/prd-investments-without-quantity.md) | Investments Without a Quantity | Partly replaced | [Tracking by quantity or by balance](../../baseline/09-domain-investment.md#tracking-by-quantity-or-by-balance-p69) | P73 |
| [P70](P70-prd-savings-account-expenses/prd-savings-account-expenses.md) | Savings Account Expenses | Complete | [Savings accounts](../../baseline/10-domain-cashflow.md#savings-accounts-p64) |  |
| [P71](P71-prd-shared-default-dates/prd-shared-default-dates.md) | Shared Default Date and Month | Complete | [Web pages](../../baseline/05-web-frontend.md#pages) |  |
| [P72](P72-prd-tax-by-asset/prd-tax-by-asset.md) | Tax Page by Asset | Complete | [Realised gains and tax](../../baseline/09-domain-investment.md#realised-gains-and-tax-p50-p51-p72-p73) |  |
| [P73](P73-prd-irpf-fii-bens-e-direitos/prd-irpf-fii-bens-e-direitos.md) | IRPF Bens e Direitos Text for FIIs | Complete | [Realised gains and tax](../../baseline/09-domain-investment.md#realised-gains-and-tax-p50-p51-p72-p73) |  |
| [P74](P74-prd-card-promotional-offers/prd-card-promotional-offers.md) | Card Promotional Offers and Part Payments | Partly replaced | [Credit cards and statements](../../baseline/10-domain-cashflow.md#credit-cards-and-statements), [Withdrawals paid by card](../../baseline/10-domain-cashflow.md#withdrawals-paid-by-card-p62-p74) | Change of 2026-12-29 |
| [P75](P75-prd-category-sub-levels/prd-category-sub-levels.md) | Category Sub-Levels | Complete | [Categories](../../baseline/10-domain-cashflow.md#categories) |  |
| [P76](P76-prd-card-pending-charges/prd-card-pending-charges.md) | Card Pending Charges | Complete | [Credit cards and statements](../../baseline/10-domain-cashflow.md#credit-cards-and-statements) |  |
| [P77](P77-prd-investment-income-tithe/prd-investment-income-tithe.md) | Investment Income in the Tithe | Complete | [Tithe](../../baseline/10-domain-cashflow.md#tithe) |  |
| [P78](P78-prd-assets-insurance-record/prd-assets-insurance-record.md) | Assets and Insurance Record | Complete | [Asset lines](../../baseline/10-domain-cashflow.md#asset-lines-p78), [Asset records](../../baseline/10-domain-cashflow.md#asset-records-p78), [Reports](../../baseline/10-domain-cashflow.md#reports) |  |
| [P79](P79-prd-read-only-access/prd-read-only-access.md) | Read-Only Access | Complete | [Authentication](../../baseline/06-api.md#authentication) |  |
