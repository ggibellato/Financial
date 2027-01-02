# Broker-Level View Improvements

> **Partly replaced (noted 2027-01-02).** P10 split Active and Historic, so the broker transactions leave out closed positions unless the Historic scope is asked for. The charts moved to the Allocation tab (P68). The text below is kept as it was written.

## 1. Executive Summary

Broker-Level View Improvements extends the Financial application's Broker Summary and Transactions views, in both the WPF desktop application and the React web application, with corrected totals, visual portfolio/asset breakdowns, and a monthly investment trend chart. Today, selecting a Broker node shows only three aggregate totals (Total Bought, Total Sold, Total Credits) in the web app, but in WPF it incorrectly falls back to the individual-asset layout, displaying a cluttered set of zeroed, meaningless fields (Quantity, ISIN, Country, Current Value section, and more). Neither platform currently shows a net "Total Invested" figure, nor any visual breakdown of how a broker's capital is distributed across its portfolios and assets.

This feature set fixes the WPF layout bug, adds a Total Invested total (Total Bought − Total Sold) at both Broker and Portfolio levels, and introduces pie chart visualizations on the Broker Summary screen: one chart showing each active portfolio's share of the broker's total invested capital, and one additional chart per portfolio showing its own assets' share within that portfolio. The "Encerradas" (closed) portfolio and any fully-sold asset (zero quantity) are excluded from all of these totals and charts, since they no longer represent live capital allocation.

Separately, the Transactions tab — currently available only for individual assets — is extended to Broker and Portfolio levels and gains a new monthly investment chart (Bought − Sold per calendar month), rendered as bars by default with an optional line view, filterable by six time periods (This Month, Last 3 Months, Last 6 Months, Last 12 Months, YTD, All Time). This same expanded period-filter set is also applied to the existing Credits tab chart for consistency across the two features.

Finally, the existing Credits tab chart — which today only offers a Stacked/Grouped bar view — gains the same Bar/Line display toggle as the new Transactions chart, at all three node levels (Broker, Portfolio, Asset) and in both UIs. The two toggles are independent: switching to Line while Grouped is selected plots a single line for the combined total, while switching to Line while Stacked is selected plots one line per credit type, matching the per-type breakdown the Stacked bars already show.

---

## 2. Problem and Opportunity

### The Problem

**Misleading WPF Broker-level display**
- Selecting a Broker node in WPF reuses the individual-asset layout, showing Quantity (0.00000000), Average Price (0.00), ISIN, Country, Local Type, Asset Class, a Current Value section with a Refresh button, and a Status field — none of which have any meaning at the broker level
- The three real aggregate totals (Total Bought, Total Sold, Total Credits) are visually buried among this irrelevant clutter, making the Broker Summary screen harder to read than the Portfolio Summary screen, which was already fixed for this exact problem in a prior feature

**No net investment figure**
- Total Bought and Total Sold are shown side by side, but the user must mentally subtract them to know how much capital is actually still deployed; there is no single "Total Invested" number at either Broker or Portfolio level

**No visual breakdown of capital allocation**
- Reviewing how capital is distributed across portfolios, or across assets within a portfolio, requires manually reading and comparing individual numbers in a table; there is no chart that shows relative weight at a glance
- Historical/closed activity (the Encerradas portfolio, fully-sold assets) has no way to be excluded from view when the user only cares about live capital allocation

**No visibility into investment pace over time**
- The Transactions tab shows only a flat list of individual Buy/Sell rows for a single asset; there is no way to see how much net capital was deployed per month, whether spending is accelerating or slowing, or to view this at the Broker or Portfolio level at all (the tab does not support those node types today)

**Inconsistent chart flexibility between Credits and Transactions**
- The Credits tab chart only offers a Stacked/Grouped bar view; once the new Transactions chart ships with a Bar/Line toggle, the two charts would offer inconsistent visualization options for what is conceptually the same kind of monthly trend data, with no way to view Credits as a line

### The Opportunity

Each problem maps to a concrete deliverable:
- Misleading WPF display → F06 replaces the individual-asset fallback with a dedicated Broker totals-only layout, mirroring the fix already applied to the Portfolio level
- No net investment figure → F01 introduces a Total Invested total, surfaced in both UIs by F05 (Web) and F06 (WPF)
- No visual breakdown → F02 computes an Encerradas-and-inactive-asset-excluded breakdown of portfolios and assets by Total Invested; F07 (Web) and F08 (WPF) render it as pie charts on the Broker Summary screen
- No investment-pace visibility → F03 provides aggregated transaction data for Broker and Portfolio scopes; F09 (Web) and F10 (WPF) render the monthly Bought-minus-Sold chart with period filtering, extending the Transactions tab beyond its current Asset-only scope; F04 extends the period-filter options (adding YTD) consistently across both the Credits and Transactions charts
- Inconsistent chart flexibility → F11 (Web) and F12 (WPF) add the same Bar/Line toggle to the existing Credits chart, independent from its Stacked/Grouped grouping, at all three node levels

---

## 3. Target Audience

### Primary Users

**Personal Investor**
- Manages a multi-broker portfolio spanning UK (GBP) and Brazil (BRL) markets with assets across equities, real estate funds, ETFs, and fixed income
- Maintains a "Encerradas" portfolio to archive positions that have been fully exited, and wants broker-level views to reflect only live, active capital allocation by default
- Uses both the WPF desktop application and the React web application interchangeably and expects consistent totals, charts, and behavior across both interfaces
- Wants to understand, at a glance, how much of their capital sits in each portfolio and each asset, and how their monthly investment pace has trended over time

---

## 4. Objectives

**Correct the WPF Broker-level display** to show only relevant aggregate information
- Metric: Selecting a Broker node in WPF shows zero asset-specific fields (Quantity, ISIN, Country, Local Type, Asset Class, Current Value section, Status); only the four totals are visible

**Provide an accurate, consistent net investment figure** at both Broker and Portfolio levels
- Metric: Total Invested (`Total Bought − Total Sold`) is displayed alongside the existing three totals in 100% of Broker and Portfolio selections, in both UIs, and always equals `Total Bought − Total Sold` for that scope

**Exclude closed/inactive capital from broker-level totals and charts**
- Metric: Total Bought, Total Sold, Total Credits, and Total Invested at the Broker level never include transactions or credits belonging to the Encerradas portfolio or to any asset with zero quantity, verified by automated tests

**Deliver an at-a-glance visual breakdown of capital allocation**
- Metric: Selecting a Broker node renders one portfolio-breakdown pie chart and one asset-breakdown pie chart per eligible portfolio within 3 seconds, in both UIs

**Surface monthly investment pace with flexible time filtering**
- Metric: The Transactions tab renders a monthly Bought-minus-Sold chart for Asset, Portfolio, and Broker selections, supporting 6 period filters and a Bar/Line display toggle, in both UIs

**Bring the same display flexibility to the Credits chart**
- Metric: The Credits chart supports an independent Bar/Line display toggle alongside its existing Stacked/Grouped grouping, for Asset, Portfolio, and Broker selections, in both UIs

---

## 5. User Stories

### F01. Aggregated Totals Enhancement — Application Layer

- As the system, I want to compute Total Invested as Total Bought minus Total Sold at both Broker and Portfolio scope so that both frontends can display it without duplicating the subtraction logic
- As the system, I want Broker-level totals to exclude the Encerradas portfolio so that closed/archived capital never inflates the live broker view
- As the system, I want Broker and Portfolio totals to continue excluding assets with zero quantity so that fully-exited positions do not distort current totals

### F02. Broker Portfolio & Asset Breakdown Service — Application Layer

- As the system, I want to compute each eligible portfolio's share of a broker's Total Invested so that the web and WPF frontends can render a portfolio breakdown pie chart without recomputing aggregation logic
- As the system, I want to compute each eligible asset's share of its portfolio's Total Invested so that both frontends can render a per-portfolio asset breakdown pie chart
- As the system, I want to exclude the Encerradas portfolio and non-positive Total Invested slices from the breakdown so that both frontends receive only chart-ready, meaningful data

### F03. Broker & Portfolio Transactions Aggregation Service — Application Layer

- As the system, I want to return the combined list of Buy/Sell transactions for every asset under a given broker so that frontends can compute a broker-level monthly investment chart
- As the system, I want to return the combined list of Buy/Sell transactions for every asset under a given portfolio so that frontends can compute a portfolio-level monthly investment chart

### F04. Chart Period Filter — YTD Extension

- As a user, I want a "Year to Date" period option on the Credits tab chart so that I can see this calendar year's activity without manually approximating it with "Last 12 Months"
- As a user, I want the Transactions tab's new monthly chart to offer the same period options as the Credits tab (This Month, Last 3 Months, Last 6 Months, Last 12 Months, YTD, All Time) so that I have a consistent filtering experience across both charts

### F05. Broker & Portfolio Totals Display — Web Frontend

- As a user, I want to see a Total Invested figure alongside Total Bought, Total Sold, and Total Credits when I select a Broker or Portfolio node so that I know my net deployed capital without doing mental math
- As a user, I want Total Invested to be colour-coded (green when non-negative, red when negative) so that I can tell at a glance whether a scope has net positive or net negative deployed capital

### F06. Broker & Portfolio Totals Display — WPF

- As a user, I want selecting a Broker node in WPF to show only the four aggregate totals, with no leftover asset-specific fields, so that the screen is as clean as the Portfolio-level view
- As a user, I want to see Total Invested alongside Total Bought, Total Sold, and Total Credits for both Broker and Portfolio selections in WPF so that the desktop app matches the web app's information

### F07. Broker Breakdown Pie Charts — Web Frontend

- As a user, I want to see a pie chart showing each of my active portfolios' share of my broker's total invested capital so that I can quickly see where my money is concentrated
- As a user, I want to see a separate pie chart for each portfolio showing its assets' relative weight so that I can review composition without opening each portfolio individually
- As a user, I want to hover a pie slice to see its exact name, value, and percentage so that I can get precise figures without leaving the broker screen
- As a user, I want the Encerradas portfolio and any fully-exited position to be excluded from these charts so that closed capital doesn't distort my view of active allocation

### F08. Broker Breakdown Pie Charts — WPF

- As a user, I want the same portfolio and per-portfolio asset breakdown pie charts available in WPF as in the web app so that both interfaces show consistent visual information
- As a user, I want to hover a pie slice in WPF to see its name, value, and percentage so that I have the same detail available as in the web app

### F09. Transactions Monthly Investment Chart — Web Frontend

- As a user, I want to see a chart of my net monthly investment (Bought minus Sold) so that I can see whether my investment pace is increasing or decreasing over time
- As a user, I want to select a Broker or Portfolio node and still see a Transactions view (previously unavailable) showing this monthly chart so that I'm not limited to reviewing investment pace one asset at a time
- As a user, I want to filter the chart by This Month, Last 3 Months, Last 6 Months, Last 12 Months, YTD, or All Time so that I can focus on the timeframe I care about
- As a user, I want to switch the chart between bar and line display, with bars shown by default, so that I can pick the visual style I find clearest

### F10. Transactions Monthly Investment Chart — WPF

- As a user, I want the same monthly investment chart, period filters, and Bar/Line toggle available in WPF as in the web app so that both interfaces offer the same investment-pace insight
- As a user, I want selecting a Broker or Portfolio node in WPF to show this chart instead of the current "transactions only available for individual assets" message so that the desktop app matches the web app's capability

### F11. Credits Chart Bar/Line Toggle — Web Frontend

- As a user, I want to switch the Credits chart between bar and line display, mirroring the Transactions chart's toggle, so that I can pick the visual style I find clearest
- As a user, I want the Stacked/Grouped grouping to keep working when I switch to Line view, so that I don't lose the breakdown I'm used to
- As a user, I want a single line showing my combined total when Grouped is selected, and one line per credit type when Stacked is selected, so that the line view respects the same grouping choice as the bar view
- As a user, I want my Bar/Line choice to persist per Broker, Portfolio, or Asset selection, consistent with how the Stacked/Grouped choice already persists

### F12. Credits Chart Bar/Line Toggle — WPF

- As a user, I want the same Bar/Line toggle and behavior available in WPF as in the web app so that both interfaces offer the same Credits chart flexibility

---

## 6. Functionalities

### F01. Aggregated Totals Enhancement — Application Layer

**Provides:**
- Total Invested figure and Encerradas/inactive-asset-excluded Total Bought, Total Sold, and Total Credits, for both Broker and Portfolio scope (used by F05, F06)

**Capabilities:**
- `AggregatedSummaryDTO` gains a new property `TotalInvested` (decimal), computed as `TotalBought − TotalSold`, at both Broker and Portfolio scope
- `SummaryQueryService.GetBrokerSummary` is modified to exclude all assets belonging to the portfolio whose name matches the existing `IsEncerradas` check (case-insensitive, trimmed match against "Encerradas"), in addition to the existing exclusion of assets where `Active` is `false` (`Quantity == 0`)
- `SummaryQueryService.GetPortfolioSummary` continues to exclude only inactive assets (`Active == false`); no portfolio-level exclusion applies here since a single portfolio selection is never the Encerradas portfolio's siblings — if the selected portfolio IS Encerradas itself, its own totals are still computed and displayed unfiltered (Encerradas exclusion only applies when aggregating a broker's set of portfolios, not when Encerradas is the direct selection)
- `TotalInvested` can be negative (e.g., partial sells exceeding the remaining position's cost basis); no clamping is applied at this layer — display-layer colour coding is handled by F05/F06
- Returns `TotalInvested = 0` when both `TotalBought` and `TotalSold` are 0 (no transactions in scope)

**Experience:**
- No new endpoint; existing `GET /summary/broker/{brokerName}` and `GET /summary/portfolio/{brokerName}/{portfolioName}` responses gain the `totalInvested` field
- Endpoint response time is unaffected (same in-memory aggregation, no new I/O)

**Error Handling:**
- If a broker has zero eligible portfolios after Encerradas exclusion (e.g., a broker that only ever had a single, now-fully-closed portfolio), `GetBrokerSummary` returns all totals as 0 rather than throwing
- Existing HTTP 400 behaviour for a null/whitespace `brokerName` or `portfolioName` is unchanged

---

### F02. Broker Portfolio & Asset Breakdown Service — Application Layer

**Consumes:**
- F01: the same active-asset and Encerradas-exclusion rules

**Provides:**
- Broker breakdown: eligible portfolios with their Total Invested value, and each eligible portfolio's eligible assets with their own Total Invested value (used by F07, F08)

**Capabilities:**
- New endpoint `GET /summary/broker/{brokerName}/breakdown` returning a `BrokerBreakdownDTO`: a list of `PortfolioBreakdownItemDTO { PortfolioName, TotalInvested, Assets: List<AssetBreakdownItemDTO { AssetName, TotalInvested }> }`
- The Encerradas portfolio is always excluded from the returned list
- Within each remaining portfolio, only assets with `Active == true` (`Quantity > 0`) and individual `TotalInvested > 0` are included in that portfolio's `Assets` list
- A portfolio's `TotalInvested` in the response equals the sum of its included assets' `TotalInvested` (i.e., the sum of only the positive-slice assets, not the portfolio's raw net which could include a negative-invested asset) — this keeps a portfolio's top-level slice size consistent with the sum of its own asset breakdown slices
- A portfolio is included in the response only if it has at least one included asset (i.e., its computed `TotalInvested > 0`); portfolios with no qualifying assets are omitted entirely, not returned with an empty `Assets` list
- Portfolios and assets within each portfolio are returned sorted alphabetically by name
- Returns an empty list (`[]`) when the broker has no eligible portfolios (valid response, not an error)
- Returns HTTP 400 when `brokerName` is null or whitespace

**Experience:**
- Endpoint responds within 200 ms (in-memory aggregation, no external calls)
- Percentage calculation (slice ÷ sum of sibling slices in the same chart) is left to the frontend, consistent with how `PortfolioWeight` is computed client-side elsewhere; the endpoint returns raw `TotalInvested` values only

---

### F03. Broker & Portfolio Transactions Aggregation Service — Application Layer

**Provides:**
- Combined Buy/Sell transaction list (asset name, date, transaction type, total price) for a broker or portfolio scope (used by F09, F10)

**Capabilities:**
- New endpoint `GET /transactions/broker/{brokerName}` returning a flat, date-ascending list of `TransactionSummaryItemDTO { AssetName, Date, Type ("Buy"|"Sell"), TotalPrice }` covering every transaction of every asset under the given broker, across all of its portfolios (including Encerradas — no exclusion is applied here, since this is raw historical transaction history, not a live-capital total)
- New endpoint `GET /transactions/portfolio/{brokerName}/{portfolioName}` returning the same shape, scoped to a single portfolio's assets
- No date-range filtering is applied server-side; the full history is returned in one call and period filtering (F04) happens client-side, consistent with the existing Credits tab pattern where the full credit history is fetched once
- Returns an empty list (`[]`) when the scope has no transactions (valid response, not an error)
- Returns HTTP 400 when `brokerName` (or `brokerName`/`portfolioName`) is null or whitespace

**Experience:**
- Endpoint responds within 300 ms for typical personal-portfolio transaction volumes (in-memory aggregation, no external calls)

---

### F04. Chart Period Filter — YTD Extension

**Provides:**
- Period filter option set and date-range computation rules: This Month, Last 3 Months, Last 6 Months, Last 12 Months, YTD, All Time (used by F09, F10)

**Capabilities:**
- The existing Credits tab period filter (web `FILTER_OPTIONS`, WPF `CreditsFilter` enum) is extended from 5 to 6 options; the existing "Last Year" option is relabelled "Last 12 Months" with unchanged date-range behaviour, the existing "All" option is relabelled "All Time" with unchanged behaviour, and a new "YTD" option is added
- Date-range rules: **This Month** = 1st day of the current calendar month through today; **Last 3 Months** / **Last 6 Months** / **Last 12 Months** = rolling window of that many months ending today (inclusive); **YTD** = January 1st of the current year through today; **All Time** = entire available history, no lower bound
- The same six-option set and date-range rules are reused, not reimplemented, by the new Transactions monthly chart (F09, F10) — both charts share one canonical definition per platform (a shared TypeScript type/util on web, a shared enum/helper on WPF)
- Existing Credits chart behaviour (Stacked/Grouped toggle, chart type, colours) is otherwise unchanged by this feature

**Experience:**
- Changing the period filter re-renders the affected chart(s) immediately using already-fetched data; no new network request is triggered by a filter change (data for the full history is already in memory)

---

### F05. Broker & Portfolio Totals Display — Web Frontend

**Consumes:**
- F01: Total Invested (Broker and Portfolio scope)

**Capabilities:**
- `AggregatedSummaryTab` (rendered for Broker node selection) adds a fourth total, **Total Invested**, after the existing Total Bought, Total Sold, and Total Credits, in that fixed order
- The totals section reused inside `PortfolioSummaryTab` (rendered for Portfolio node selection) receives the same fourth total, in the same position
- `Total Invested` is formatted N2 with the scope's currency symbol, consistent with the other three totals
- `Total Invested` is styled green when `≥ 0` and red when `< 0`, using the same colour classes already applied to `% Profit` elsewhere in the app
- No other change to `AggregatedSummaryTab` or `PortfolioSummaryTab`'s existing loading/error behaviour

**Experience:**
- `Total Invested` appears at the same time as the other three totals, since all four come from the same API response; there is no separate loading state for it

---

### F06. Broker & Portfolio Totals Display — WPF

**Consumes:**
- F01: Total Invested (Broker and Portfolio scope)

**Capabilities:**
- New `BrokerSummaryTemplate` `DataTemplate` in `NavigationView.xaml`, selected via a new `IsBrokerView` boolean on `AssetDetailsViewModel`, shown when a Broker node is selected; it contains ONLY four colour-coded total labels: Total Bought (green), Total Sold (red), Total Credits (blue), Total Invested (green when `≥ 0`, red when `< 0`) — no DataGrid, no asset-specific fields of any kind
- `AssetDetailsViewModel`'s existing broker-loading path (currently `LoadBrokerCredits` → `LoadAggregateCredits`, which calls `ClearAssetContext()` and leaves the `AssetSummaryTemplate` active) is replaced with a new `LoadBrokerSummary` method that sets `IsBrokerView = true`, `IsPortfolioView = false`, and populates the four totals directly, without touching or referencing any asset-specific field
- The existing `PortfolioSummaryTemplate` (Portfolio node selection) is extended with a fourth total label, **Total Invested**, alongside its existing Total Bought/Sold/Credits totals, using the same colour rule as above
- Selecting an Asset node continues to set `IsBrokerView = false` and `IsPortfolioView = false`, showing the unchanged `AssetSummaryTemplate`
- The Credits tab and Transactions tab behaviour for Broker node selection is unchanged by this feature (addressed separately by F04/F08/F10)

**Experience:**
1. User selects a Broker node
2. `NavigationView.xaml` switches to `BrokerSummaryTemplate` via `DataTrigger` on `IsBrokerView = True`
3. The four totals populate synchronously from `IPortfolioAssetSummaryQueryService`/`ISummaryQueryService`'s existing broker summary call, now including `TotalInvested`
4. Selecting a different node (Portfolio, Asset, or clearing selection) resets `IsBrokerView` to `false`

---

### F07. Broker Breakdown Pie Charts — Web Frontend

**Consumes:**
- F02: eligible portfolios with Total Invested, and each eligible portfolio's eligible assets with Total Invested

**Capabilities:**
- New `BrokerBreakdownCharts` component renders below the four totals in `AggregatedSummaryTab`, only for Broker node selection (since 2027-01-01 on the broker's Allocation tab, see P68)
- Renders one `recharts` `PieChart` titled "Portfolio Breakdown": one slice per eligible portfolio, sized by `TotalInvested`, percentage computed as `portfolio.TotalInvested / sum(all eligible portfolios' TotalInvested) × 100`
- Renders one additional `recharts` `PieChart` per eligible portfolio, titled with the portfolio's name: one slice per eligible asset in that portfolio, sized by `TotalInvested`, percentage computed as `asset.TotalInvested / sum(that portfolio's eligible assets' TotalInvested) × 100`
- Each pie uses a categorical colour palette (a fixed set of distinct hues, repeating if the slice count exceeds the palette size); the same palette instance is not required to assign identical colours to the same portfolio/asset across separate pies
- Hovering a slice shows a tooltip with the portfolio/asset name, its `TotalInvested` value formatted N2 with currency, and its percentage formatted with one decimal place (e.g. `23.4%`)
- Slices are not clickable; no navigation occurs on click or hover
- When F02 returns an empty list (zero eligible portfolios), the component renders a text empty-state ("No active portfolios to display") instead of an empty chart area
- Selecting a Portfolio or Asset node does not render this component (no per-node pie chart outside the Broker screen)

**Experience:**
1. User selects a Broker node; the four totals render immediately from the existing summary call
2. `BrokerBreakdownCharts` independently fetches from `GET /summary/broker/{brokerName}/breakdown`, showing a loading indicator in its own section while the totals above remain interactive
3. On success, the "Portfolio Breakdown" pie renders first, followed by one pie per eligible portfolio, in the same alphabetical order returned by F02
4. On failure, the breakdown section shows an `ErrorState` with a Retry button; the totals section above is unaffected

---

### F08. Broker Breakdown Pie Charts — WPF

**Consumes:**
- F02: eligible portfolios with Total Invested, and each eligible portfolio's eligible assets with Total Invested

**Capabilities:**
- `BrokerSummaryTemplate` (introduced in F06) is extended with an `ItemsControl` bound to a new `PortfolioBreakdownPieViewModel` collection on `AssetDetailsViewModel`, plus one top-level `OverallBreakdownPieViewModel`
- Each pie is rendered using `OxyPlot.Wpf`'s `PieSeries`, one `PieSlice` per portfolio (top pie) or per asset (per-portfolio pie), with the same sizing and percentage rules as F07
- Hovering a slice shows OxyPlot's built-in tracker (`TrackerFormatString`) displaying name, `TotalInvested` value (N2, currency), and percentage (one decimal place)
- No slice click behaviour is wired; the DataGrid pattern of read-only, non-interactive rows used elsewhere in the app is followed here for consistency
- When the breakdown service returns zero eligible portfolios, a `TextBlock` empty-state message is shown in place of the pie charts

**Experience:**
1. User selects a Broker node; `BrokerSummaryTemplate` shows the four totals immediately
2. `IPortfolioAssetSummaryQueryService` (or a new dedicated breakdown service interface) is called asynchronously; while pending, the breakdown area shows a loading indicator
3. On success, the overall pie and each portfolio's asset pie render in alphabetical order
4. On failure, the breakdown area shows an inline error message; the four totals remain visible and unaffected

---

### F09. Transactions Monthly Investment Chart — Web Frontend

**Consumes:**
- F03: combined transaction list for Broker/Portfolio scope
- F04: period filter option set and date-range rules

**Capabilities:**
- `TransactionsTab` is extended to handle Broker and Portfolio node selection: instead of the current "Transactions are only available for individual assets" placeholder, it fetches from `GET /transactions/broker/{brokerName}` or `GET /transactions/portfolio/{brokerName}/{portfolioName}` (F03) and renders ONLY the new monthly investment chart — no combined transaction table at these two levels
- For Asset node selection, the existing transaction table is retained unchanged, and the same monthly investment chart is added above it, computed client-side from the asset's already-loaded transaction list (no new fetch for this case)
- Monthly aggregation: transactions are grouped by calendar month; each month's plotted value = `sum(Buy.TotalPrice) − sum(Sell.TotalPrice)` for that month; months within the selected period range with zero transactions still appear on the chart with a value of 0, so the timeline has no gaps
- Chart is rendered with `recharts`, reusing the `BarChart`/`LineChart` components already used by `CreditsTab`; X-axis = month label (`MMM yyyy`), Y-axis = net invested amount (currency, N2 on hover)
- A Bar/Line toggle control (mirroring `CreditsTab`'s existing Stacked/Grouped toggle button styling) switches the chart type; default on load is Bar
- The six period-filter buttons from F04 (This Month, Last 3 Months, Last 6 Months, Last 12 Months, YTD, All Time) filter which months are plotted; default selected period on load is **Last 12 Months**
- Months with a negative net value (Sold > Bought that month) render as bars/points extending below the zero axis, using a single neutral series colour (no green/red sign colouring, since the bar's position below/above zero already conveys sign)

**Experience:**
1. User selects a Broker, Portfolio, or Asset node
2. For Broker/Portfolio: `TransactionsTab` shows a loading indicator, then renders the chart with filter buttons and Bar/Line toggle above it (no table)
3. For Asset: the existing table loads as today, with the new chart and its controls appearing above the table
4. Changing the period filter or the Bar/Line toggle re-renders the chart instantly from already-fetched data, no new network call
5. If the F03 fetch fails (Broker/Portfolio scope), an `ErrorState` with Retry is shown in place of the chart

---

### F10. Transactions Monthly Investment Chart — WPF

**Consumes:**
- F03: combined transaction list for Broker/Portfolio scope
- F04: period filter option set and date-range rules

**Capabilities:**
- `AssetDetailsViewModel` gains `LoadBrokerTransactions` and `LoadPortfolioTransactions` methods, invoked by `MainNavigationViewModelBase` on Broker/Portfolio node selection, replacing the current placeholder text shown in the Transactions tab for those node types
- A new `TransactionsChartBuilder` (mirroring the existing `CreditsChartBuilder`) builds an `OxyPlot.PlotModel` from the monthly-aggregated net-invested series, using the same grouping and zero-fill rules as F09
- A `ChartTypeModes` collection (Bar/Line) mirrors the existing `CreditsTypeModes` (Stacked/Grouped) binding pattern; default selection is Bar
- The `CreditsFilters` binding pattern (F04) is reused for the Transactions chart's own period selection, independent from the Credits tab's currently-selected period
- For Asset node selection, the existing `Transactions` collection and DataGrid remain unchanged, with the same chart added above it, built from the already-loaded `Transactions` collection

**Experience:**
1. User selects a Broker, Portfolio, or Asset node
2. For Broker/Portfolio: the Transactions tab shows the chart, period filter buttons, and Bar/Line toggle, with no DataGrid
3. For Asset: the existing DataGrid remains, with the chart and its controls above it
4. Changing period or chart type updates the `PlotModel` synchronously from in-memory data
5. Selecting a different node rebuilds the chart for the new scope

---

### F11. Credits Chart Bar/Line Toggle — Web Frontend

**Capabilities:**
- `CreditsTab`'s chart gains a second, independent toggle control — chart display mode (`Bar`/`Line`) — alongside the existing Stacked/Grouped grouping toggle; the two toggles are orthogonal and both remain available regardless of the other's selection
- Toggle rows are labelled "View: Bar / Line" (new, matching the label already used by the Transactions chart's own Bar/Line toggle) and "Group: Stacked / Grouped" (the existing toggle, relabelled from "View:" to "Group:" to avoid ambiguity with the new row)
- **Bar + Grouped** and **Bar + Stacked**: existing bar rendering, completely unchanged visually and behaviourally
- **Line + Grouped**: renders a single `recharts` `Line` series plotting the combined total (sum across all credit types) for each month
- **Line + Stacked**: renders one `recharts` `Line` series per credit type (e.g. Dividend, Rent), each showing that type's own monthly value; lines are drawn independently, not cumulatively stacked on top of one another; the series set is computed dynamically from the same per-type breakdown the Stacked bars already use, so it automatically supports any number of credit types, not just the two that exist today
- Default chart display mode is Bar, preserving current behaviour for existing users; default grouping remains Stacked, unchanged from today
- The chart display mode selection persists per node selection (Broker/Portfolio/Asset), using the same per-node persistence mechanism already used for the Stacked/Grouped selection, but stored independently so the two choices don't overwrite each other
- Applies at all three node levels (Broker, Portfolio, Asset), since all three already render the same shared chart component today
- Line series reuse the same colours already assigned to each credit type for the Bar view, for visual consistency when toggling between the two chart types

**Experience:**
1. User selects a Broker, Portfolio, or Asset node and opens the Credits tab, as today
2. Two independent toggle rows appear above the chart: "View: Bar / Line" and "Group: Stacked / Grouped"
3. Changing either toggle re-renders the chart instantly from already-fetched data; no new network request is triggered
4. Switching to Line while Grouped is selected shows one line for the combined total; switching to Line while Stacked is selected shows one line per credit type
5. Switching back to Bar restores the exact pre-existing Stacked/Grouped bar rendering
6. The chosen chart display mode is remembered when navigating away and back to the same node; a different node defaults to Bar until changed

---

### F12. Credits Chart Bar/Line Toggle — WPF

**Capabilities:**
- Mirrors F11 exactly on the WPF desktop app: a new `ChartTypeModes`-equivalent collection (Bar/Line) is added to `AssetDetailsViewModel` alongside the existing `CreditsTypeModes` (Stacked/Grouped) collection, bound as a second, independent toggle row in the Credits tab's XAML template
- `CreditsChartBuilder` gains Line-rendering support using `OxyPlot.Series.LineSeries`, mirroring the existing `RectangleBarSeries` construction: one `LineSeries` for the combined total when Grouped, one `LineSeries` per credit type when Stacked (not cumulative), reusing the same per-type colour assignment as the existing bar series
- The existing `CreditsViewState` (per-node persisted Filter + Mode) is extended with the new chart display mode dimension, so all three selections (period filter, Stacked/Grouped, Bar/Line) persist together per node, exactly mirroring the existing per-node persistence mechanism
- Default chart display mode is Bar; default grouping remains Stacked, both unchanged from today
- Applies at all three node levels (Broker, Portfolio, Asset), reusing the same shared `CreditsPlotModel` binding and `DataTemplate`s already used for all three today

**Experience:**
1. User selects a Broker, Portfolio, or Asset node and views the Credits tab, as today
2. Two independent toggle button rows are shown: the existing Stacked/Grouped row and the new Bar/Line row
3. Changing either selection rebuilds the `PlotModel` synchronously from already-loaded credit data; no new fetch occurs
4. Line + Grouped shows one line for the total; Line + Stacked shows one line per credit type
5. Selecting a different node restores that node's own persisted chart display mode (or the Bar default, if never set)

---

## 7. Out of Scope

**Pie charts outside the Broker screen**
- No dedicated pie chart is added to a Portfolio's own Summary tab or an Asset's Summary tab; the per-portfolio asset breakdown pie (F07/F08) is shown only on the Broker screen, alongside all its sibling portfolios' pies

**Combined transaction table at Broker/Portfolio level**
- Broker and Portfolio Transactions views show only the monthly chart; a full list of every underlying transaction across assets is not included in this release

**Encerradas exclusion configurability**
- The "Encerradas" portfolio name remains a fixed constant, consistent with existing code; there is no settings UI to rename it or to mark other portfolios as excluded

**Chart export or sharing**
- Pie charts and the monthly investment chart cannot be exported as an image, PDF, or CSV in this release

**Slice or bar click navigation**
- Clicking a pie slice or a chart bar/point does not navigate to the corresponding portfolio/asset/month; all new charts are read-only visualizations, consistent with the existing per-asset table's read-only rows

**Currency conversion across charts**
- All totals and charts display amounts in the broker/portfolio's native currency as stored in transactions; no cross-currency aggregation or conversion is introduced

**Real-time or live-updating charts**
- Charts reflect data as of the moment they were fetched; there is no polling, websocket, or auto-refresh behaviour

**Cumulative stacked lines for the Credits chart**
- When Stacked + Line is selected (F11/F12), each credit type's line plots its own independent monthly value; lines are not drawn as a cumulative stacked area, since that would be harder to read than the existing Stacked bar view

**Manual data refresh controls**
- None of the new charts include a manual Refresh button; they load automatically on node selection, consistent with how Total Invested and the breakdown data are fetched

---

## 8. Dependency Graph

| # | Feature | Priority | Dependencies |
|---|---------|----------|--------------|
| F01 | Aggregated Totals Enhancement — Application Layer | 1 | None |
| F02 | Broker Portfolio & Asset Breakdown Service — Application Layer | 2 | None |
| F03 | Broker & Portfolio Transactions Aggregation Service — Application Layer | 2 | None |
| F04 | Chart Period Filter — YTD Extension | 2 | None |
| F05 | Broker & Portfolio Totals Display — Web Frontend | 1 | F01 |
| F06 | Broker & Portfolio Totals Display — WPF | 1 | F01 |
| F07 | Broker Breakdown Pie Charts — Web Frontend | 2 | F02 |
| F08 | Broker Breakdown Pie Charts — WPF | 2 | F02 |
| F09 | Transactions Monthly Investment Chart — Web Frontend | 2 | F03, F04 |
| F10 | Transactions Monthly Investment Chart — WPF | 2 | F03, F04 |
| F11 | Credits Chart Bar/Line Toggle — Web Frontend | 2 | None |
| F12 | Credits Chart Bar/Line Toggle — WPF | 2 | None |

### Execution Waves
Features within the same wave can be built in parallel. A wave starts only after every feature in earlier waves is complete.

- **Wave 1**: F01, F02, F03, F04, F11, F12
- **Wave 2**: F05, F06, F07, F08, F09, F10

### Priority levels
- **1** = Essential — product does not work without it
- **2** = Important — significant value addition
- **3** = Desirable — incremental improvement

```mermaid
graph TD
  F01[Totals Enhancement] --> F05[Web Totals Display]
  F01 --> F06[WPF Totals Display]
  F02[Breakdown Service] --> F07[Web Pie Charts]
  F02 --> F08[WPF Pie Charts]
  F03[Transactions Aggregation] --> F09[Web Monthly Chart]
  F03 --> F10[WPF Monthly Chart]
  F04[Period Filter YTD] --> F09
  F04 --> F10
  F11[Web Credits Bar/Line]
  F12[WPF Credits Bar/Line]
```

---

## 9. Acceptance Criteria

### F01. Aggregated Totals Enhancement — Application Layer
- [x] `GET /summary/broker/{brokerName}` response includes `totalInvested`, equal to `totalBought − totalSold`
- [x] `GET /summary/portfolio/{brokerName}/{portfolioName}` response includes `totalInvested`, equal to `totalBought − totalSold`
- [x] Broker-level totals exclude all transactions and credits from assets in the Encerradas portfolio
- [x] Broker-level and Portfolio-level totals continue to exclude assets with `Quantity == 0` — restored
      in #561, scoped to `InvestmentScope.Active` only (see the Verification note below; Historic scope
      must include every asset, since `Quantity == 0` is the defining property of a historic position)
- [x] Selecting the Encerradas portfolio directly still returns its own unfiltered totals
- [x] A broker with zero eligible portfolios after exclusion returns all totals as 0, not an error
- [x] Existing HTTP 400 behaviour for missing/whitespace names is unchanged

### F02. Broker Portfolio & Asset Breakdown Service — Application Layer
- [x] `GET /summary/broker/{brokerName}/breakdown` returns HTTP 200 with a list of portfolios, each with `portfolioName`, `totalInvested`, and an `assets` array
- [x] The Encerradas portfolio never appears in the response
- [x] Assets with `Quantity == 0` or `totalInvested <= 0` never appear in a portfolio's `assets` array
- [x] A portfolio's `totalInvested` equals the sum of its included assets' `totalInvested`
- [x] A portfolio with zero qualifying assets is omitted entirely from the response
- [x] Portfolios and assets are sorted alphabetically by name
- [x] Returns `[]` with HTTP 200 when the broker has no eligible portfolios
- [x] Returns HTTP 400 when `brokerName` is null or whitespace

### F03. Broker & Portfolio Transactions Aggregation Service — Application Layer
- [ ] `GET /transactions/broker/{brokerName}` returns every transaction (Buy and Sell) for every asset under the broker, across all portfolios including Encerradas
- [x] `GET /transactions/portfolio/{brokerName}/{portfolioName}` returns every transaction for every asset under that portfolio only
- [x] Both endpoints return results sorted ascending by date
- [x] Returns `[]` with HTTP 200 when the scope has no transactions
- [x] Returns HTTP 400 when required route parameters are null or whitespace

### F04. Chart Period Filter — YTD Extension
- [x] Credits tab (web and WPF) offers exactly 6 period options: This Month, Last 3 Months, Last 6 Months, Last 12 Months, YTD, All Time
- [x] Selecting YTD filters to transactions/credits dated January 1st of the current year through today
- [x] The relabelled "Last 12 Months" and "All Time" options produce identical date ranges to the previous "Last Year" and "All" options
- [x] Changing the period filter does not trigger a new network request (filtering happens on already-fetched data)

### F05. Broker & Portfolio Totals Display — Web Frontend
- [x] Selecting a Broker node shows 4 totals in order: Total Bought, Total Sold, Total Credits, Total Invested
- [x] Selecting a Portfolio node shows the same 4 totals in the same order
- [x] Total Invested is styled green when `>= 0` and red when `< 0`
- [x] Total Invested value matches `totalBought − totalSold` from the API response exactly

### F06. Broker & Portfolio Totals Display — WPF
- [x] Selecting a Broker node in WPF shows only 4 colour-coded totals (Total Bought, Total Sold, Total Credits, Total Invested) and no Quantity, Average Price, ISIN, Country, Local Type, Asset Class, Current Value section, or Status fields
- [x] Selecting a Portfolio node in WPF shows the existing per-asset DataGrid plus 4 totals including Total Invested
- [x] Selecting an Asset node in WPF is unaffected (regression check): all asset-specific fields still render as before
- [x] Total Invested is styled green when `>= 0` and red when `< 0`

### F07. Broker Breakdown Pie Charts — Web Frontend
- [x] Selecting a Broker node renders a "Portfolio Breakdown" pie chart below the 4 totals, with one slice per eligible portfolio
- [x] One additional pie chart renders per eligible portfolio, showing that portfolio's eligible assets
- [x] Hovering a slice shows its name, Total Invested value, and percentage
- [x] The Encerradas portfolio and any asset with `totalInvested <= 0` never appear as a slice
- [x] Selecting a Portfolio or Asset node does not render this component (regression check)
- [x] Zero eligible portfolios renders an empty-state message instead of an empty chart
- [x] A failed breakdown fetch shows an `ErrorState` with Retry; the 4 totals above remain visible and functional

### F08. Broker Breakdown Pie Charts — WPF
- [x] Selecting a Broker node in WPF renders the overall portfolio breakdown pie and one pie per eligible portfolio
- [x] Hovering a slice in WPF shows its name, value, and percentage via OxyPlot's tracker
- [x] Zero eligible portfolios shows an empty-state message
- [x] A failed breakdown fetch shows an inline error; the 4 totals remain visible

### F09. Transactions Monthly Investment Chart — Web Frontend
- [x] Selecting a Broker or Portfolio node in the Transactions tab shows the monthly chart instead of the previous placeholder message, with no transaction table
- [x] Selecting an Asset node shows the existing transaction table plus the new chart above it
- [x] Each month's plotted value equals `sum(Buy.totalPrice) − sum(Sell.totalPrice)` for that month
- [x] Months with no transactions within the selected period still appear on the chart with a value of 0
- [x] The chart defaults to Bar display; toggling to Line re-renders the same data as a line
- [x] The 6 period filter buttons correctly narrow the plotted months; default period on load is Last 12 Months
- [x] A failed Broker/Portfolio transaction fetch shows an `ErrorState` with Retry

### F10. Transactions Monthly Investment Chart — WPF
- [x] Selecting a Broker or Portfolio node in WPF's Transactions tab shows the monthly chart with no DataGrid
- [x] Selecting an Asset node shows the existing DataGrid plus the new chart above it
- [x] Chart values and zero-fill behaviour match the web frontend's computation for the same underlying data
- [x] Bar is the default chart type; toggling to Line updates the `PlotModel` accordingly
- [x] All 6 period filters are available and correctly filter the plotted months

### F11. Credits Chart Bar/Line Toggle — Web Frontend
- [x] The Credits chart offers a Bar/Line toggle independent from the existing Stacked/Grouped toggle, at Broker, Portfolio, and Asset levels
- [x] Default chart display mode is Bar; existing Stacked/Grouped bar rendering is visually unchanged when Bar is selected
- [x] Selecting Line with Grouped selected renders a single line representing the combined total across all credit types per month
- [x] Selecting Line with Stacked selected renders one line per credit type, not cumulative, matching the number of types present in the data
- [x] Changing either toggle does not trigger a new network request
- [x] The Bar/Line selection persists per node selection (Broker/Portfolio/Asset), independent from the Stacked/Grouped selection's own persistence

### F12. Credits Chart Bar/Line Toggle — WPF
- [x] The Credits chart offers a Bar/Line toggle independent from the existing Stacked/Grouped toggle, at Broker, Portfolio, and Asset levels
- [x] Default chart display mode is Bar; existing Stacked/Grouped bar rendering is visually unchanged when Bar is selected
- [x] Selecting Line with Grouped selected renders a single line representing the combined total across all credit types per month
- [x] Selecting Line with Stacked selected renders one line per credit type, not cumulative, matching the number of types present in the data
- [x] Chart values in Line mode match the Bar mode's underlying data exactly
- [x] The Bar/Line selection persists per node selection (Broker/Portfolio/Asset), independent from the Stacked/Grouped selection's own persistence

### Cross-Feature Integration
- [x] `totalInvested` computed by F01 for Broker scope is displayed without transformation in F05's and F06's fourth total
- [x] `totalInvested` computed by F01 for Portfolio scope is displayed without transformation in F05's and F06's fourth total for Portfolio selection
- [x] Portfolio and asset `totalInvested` values from F02's breakdown endpoint are used without transformation to size and label slices in F07 and F08
- [x] The Encerradas exclusion and non-positive-slice omission rules defined in F02 are reflected exactly in what F07 and F08 render (no additional or missing slices)
- [x] The transaction list returned by F03 for a Broker or Portfolio scope is used without transformation by F09 and F10 to compute each month's net-invested value
- [x] The period options and date-range rules defined by F04 are applied identically by F09 and F10 when filtering the monthly chart, and continue to be applied identically by the existing Credits chart

---

#### Verification note — 2026-08-21

Back-verified against `main` @ `eeea9043` during the `docs/completed/app-known-issues-backlog.md` §3
documentation-hygiene pass. 71 of the 73 criteria are confirmed. The two exceptions, and the three
criteria whose *mechanism* changed even though their outcome held, are called out below — this PRD
predates the Active/Historic `InvestmentScope` model, and that model absorbed several of its rules.

**The mechanism shift, stated once**
P04 filtered the Encerradas portfolio inside the Application services, by name. That filter is gone:
closed portfolios are now separated at **import** time — `AssetMetadataResolver.IsClosedPortfolio`
(`Integrations/GoogleFinancialSupport/AssetMetadataResolver.cs:46`) routes them through
`GoogleGenerator.cs:76` into `AddHistoricBroker`, and
`Financial.Investment.Infrastructure/Repositories/InvestmentJsonRepository.cs:79-80` resolves
`ActiveBrokers` or `HistoricBrokers` per scope. The services now deliberately filter nothing, which
their test names say out loud:
`SummaryServiceTests.GetBrokerSummary_IncludesEveryPortfolioRegardlessOfName` `:117` and
`BrokerBreakdownServiceTests.GetBrokerBreakdown_DoesNotFilterByPortfolioName_ScopePurityComesFromRepository`
`:199`. The word "Encerradas" no longer appears anywhere in `Financial.Investment.*`.

**F01 — aggregated totals** (`Financial.Investment.Application/Services/SummaryService.cs`)
`Aggregate` (`:91-107`) returns `TotalInvested = totalBought - totalSold`, asserted at
`SummaryServiceTests.cs:136` (broker) and `:243` (portfolio), with the negative case at `:149`;
end to end at `Tests/Financial.Api.Tests/SummaryEndpointsTests.cs:55,70`.
Encerradas exclusion holds under the new mechanism above, and selecting a closed portfolio directly
still returns its own totals — now via `?scope=historic`, covered by `SummaryEndpointsTests.cs:124`
(`GetPortfolioSummary_ScopeHistoric_ReturnsHistoricOnly`) and `:111`. A broker with nothing eligible
returns an all-zero DTO rather than an error (`SummaryService.cs:34,42,68`, tests `:103,165,262`).
*On the HTTP 400 criterion:* nothing regressed, so it is ticked, but the current behaviour is worth
recording because it is **asymmetric**. `/summary/broker/{brokerName}` and
`/summary/portfolio/{...}` return **200 with zeros** for a whitespace name
(`SummaryController.cs:36-40,50-57` add no guard), while `/summary/portfolio/{...}/assets` and
`/summary/broker/{brokerName}/breakdown` return **400** (`:72-73`, `:88-89`). Two endpoint families on
one controller answer the same bad input differently.

**F02 — breakdown** (`Services/BrokerBreakdownService.cs`, `Services/BrokerBreakdownBuilder.cs`)
The builder filters assets to `TotalInvested > 0`, drops portfolios with no qualifying assets, and
sorts both levels with `StringComparer.CurrentCultureIgnoreCase`; the portfolio total is the sum of
its included assets. Every criterion has a test in `BrokerBreakdownServiceTests.cs`: shape `:34`,
non-positive exclusion `:53`, zero-quantity exclusion `:160`, sorting `:68,248`, portfolio omission
`:218`, empty result `:88,236`. The 400 is `SummaryController.cs:88-89`, asserted at
`SummaryEndpointsTests.cs:103`.

**F03 — transactions aggregation** — `TransactionService.cs:129` and its portfolio twin, ordered by
`OrderBy(item => item.Date)` (`:187`), returning `[]` and 400 as specified
(`TransactionEndpointsTests.cs:174,187,195,207,215`).

**F04 — period filter** — six options in the same order on both sides:
`Financial.Web/src/utils/periodFilter.ts:11-18` and
`Financial.App/Helpers/PeriodFilterHelper.cs:17-24`. YTD resolves to 1 January of the reference year
in both (`periodFilter.ts:33`, `PeriodFilterHelper.cs:38`). Asserted at
`Financial.Web/src/utils/periodFilter.test.ts` and
`Tests/Financial.Presentation.Tests/Helpers/PeriodFilterHelperTests.cs:11-70`, including
`Options_HasExactlySixOptionsInOrder` and the January edge case at `:53`. Filtering is client-side on
already-fetched data — `buildMonthlyNetInvested` (`hooks/useTransactions.ts:43`) and
`TransactionsMonthlyAggregator` both take the fetched list as input, and
`AssetDetailsViewModelTransactionsChartTests.cs:134`
(`LoadAssetDetails_BuildsTransactionsPlotModel_FromAlreadyLoadedTransactions_NoNewFetch`) pins it.

**F05 / F06 — totals display** — Web renders the four in order with
`signClass(summary.totalInvested, …)` driving green/red and no transformation of the API value
(`components/AggregatedSummaryTab.tsx:30-51`), asserted at
`components/__tests__/AggregatedSummaryTab.test.tsx:75-121`. WPF shows the same four with
`SignedValueToBrushConverter` on Total Invested (`Components/NavigationView.xaml:502-532`), with
`AssetDetailsViewModelBrokerSummaryTests.cs:38,48,70` covering the totals and
`LoadBrokerSummary_ClearsAssetSpecificFields`, and `:112,130,140` covering the view-mode regressions.

**F07 / F08 — pie charts** — Web: `components/BrokerBreakdownCharts.tsx`, tooltip carrying name,
`formatN2(value)` and `formatPercent1` (`:40-46`), empty state "No active portfolios to display"
(`:111`), `ErrorState` with retry (`:103`). Tests `__tests__/BrokerBreakdownCharts.test.tsx:97-155`
cover every criterion, and `AggregatedSummaryTab.test.tsx:147,153` covers rendering for a broker node
only. WPF: `ViewModels/Investment/BrokerBreakdownChartBuilder.cs` uses
`TrackerFormatString = "{1}\n{2:N2}\n{3:P1}"` — name, value, percentage — and the **same palette as
the web**; the empty state is the identical string at `Components/NavigationView.xaml:471` and the
inline error at `:464`. Tests: `AssetDetailsViewModelBrokerSummaryTests.cs:150-268`.

**F09 / F10 — monthly investment chart** — the two implementations are deliberate mirrors:
`buildMonthlyNetInvested` (`hooks/useTransactions.ts:43-74`) and
`ViewModels/Investment/TransactionsMonthlyAggregator.cs` both net `Buy - Sell` per month and zero-fill
every month in range, with matching test pairs
(`hooks/useTransactions.test.ts:433,443` / `TransactionsMonthlyAggregatorTests.cs:13,32,48,64,77`).
Bar is the default in both (`ChartTypeMode.Bar` is ordinal 0; `renders_bar_line_toggle_defaulting_to_bar`
at `components/__tests__/TransactionsTab.test.tsx:148`), and the Line branch is covered at
`TransactionsChartBuilderTests.cs:25`. Node-dependent layout: `TransactionsTab.test.tsx:123,130` and
`AssetDetailsViewModelTransactionsChartTests.cs:149,157`. Error states: `TransactionsTab.test.tsx:166`
and `AssetDetailsViewModelTransactionsChartTests.cs:81`.

**F11 / F12 — credits Bar/Line toggle** — independent of Stacked/Grouped on both sides. Web:
`components/CreditsTab.tsx:195-249` renders one `<Line dataKey="total">` when Grouped and one `<Line>`
per credit type when Stacked, each on its own `dataKey` (so not cumulative); toggle at `:313-320`.
Tests `components/__tests__/CreditsTab.test.tsx:269,275,282,295,301` and
`hooks/useCredits.test.ts:222,482,491` (default Bar, per-node persistence, independent of the
filter/mode persistence). WPF: `CreditsChartBuilderTests.cs:21,33,47`
(`Build_LineMode_Grouped_ProducesSingleSeriesOnTotal`,
`Build_LineMode_Stacked_ProducesOneSeriesPerCreditType`) and
`AssetDetailsViewModelCreditsChartTests.cs:25,33,49,60` — default Bar, per-node persistence, no
interference with the type mode, and a rebuild off the same `CreditsMonthTypeTotals` input, which is
what makes Line and Bar values identical by construction.

**Cross-feature** — all six hold and are covered above: both front ends render the service's
`totalInvested` and the breakdown's slice values without transformation; the exclusion rules live
entirely server-side so the two UIs cannot add or drop a slice; and F09/F10 consume F03's
`TransactionSummaryItemDTO` list directly with F04's shared period definitions.

**Left unticked — superseded by the Active/Historic scope model**
1. *"`GET /transactions/broker/{brokerName}` returns every transaction … across all portfolios
   **including Encerradas**."* The PRD is explicit that no exclusion applies here, "since this is raw
   historical transaction history, not a live-capital total". The scope model overrode that:
   `TransactionEndpointsTests.GetTransactionsByBroker_DefaultScope_ExcludesHistoricAssetTransactions`
   `:223` and `GetTransactionsByPortfolio_DefaultScope_DoesNotReturnHistoricOnlyPortfolio` `:258`.
   Closed-portfolio transactions are now reachable only through `?scope=historic` (`:234,246`). The
   endpoint is consistent with the rest of the API; the criterion simply describes the older contract
   and should be rewritten against scope rather than ticked.

**Resolved in #561 — 2026-08-22.** *"Broker-level and Portfolio-level totals continue to exclude assets with
`Quantity == 0`"* was left unticked above because `SummaryService.Aggregate` summed every asset with no
quantity filter. Decision made (2026-08-22): restore the filter, but scoped to `InvestmentScope.Active`
only — Historic scope must never apply it, since `Quantity == 0` is what makes a position historic in
the first place, and filtering it there would zero out every Historic total.
`Aggregate(IEnumerable<Asset> assets, InvestmentScope scope)` now takes the scope explicitly and applies
`.Where(a => a.Quantity != 0)` only when `scope == InvestmentScope.Active`. The two tests cited above
were renamed and their expected values updated to assert the exclusion for Active scope
(`GetBrokerSummary_ActiveScope_ExcludesZeroQuantityAssetTotals`,
`GetPortfolioSummary_ActiveScope_ExcludesZeroQuantityAssetTotals`); two new tests
(`…HistoricScope_IncludesZeroQuantityAssetTotals`) assert the opposite for Historic scope, and were
mutation-checked against a naive unconditional filter to confirm they'd catch the regression before this
decision was implemented correctly.
