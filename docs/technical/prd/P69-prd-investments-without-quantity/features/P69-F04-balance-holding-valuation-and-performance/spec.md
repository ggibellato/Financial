# Spec: Balance Holding Valuation and Performance

**Complexity:** medium. It touches Domain, Application, the API contract and Web. There is no new endpoint and no data file change; two existing response schemas change (nullable unit fields, two new nullable figures). Most of the valuation already exists from F01, F02 and F03; F04 connects the remaining invested amount to every total, closes a fully withdrawn holding at 0, and gives the Summary tab and the holdings grids their balance layout. It ships as four PRs in three stages, each within the PR size rule: (1) invested, closed value and totals in every aggregate, (2) "Not applicable" unit cells and the balance status in the holdings grids, (3) the Summary figures on the contract, (4) the balance Summary tab.

**Builds on (built and merged).** The code on `main` wins over any spec text; where a built member differs from what is described here, follow the code and record the difference in the PR's docs commit.
- **F01** (`../P69-F01-balance-tracked-holding-option/spec.md`): `Asset.ValuationRules`, `ValuationRules.For` / `PerUnit` / `PositionTotal` / `ForBalanceHoldings`, `Asset.IsTrackedByBalance`, `AssetDetailsDTO.IsTrackedByBalance`, `SelectedNode.isTrackedByBalance`, web `utils/trackingMode.ts`.
- **F03** (`../P69-F03-balance-entries/spec.md`, **§13 binding**): `ValuationRules.ValueOn` / `ValueNow` / `StatusOn` (35-day rule), `BalanceFlowCalculator.NetBetween`, `Asset.BalanceFlows`, `HoldingValuationCalculator.Calculate(Asset, DateOnly)`, `MonthStartValueCalculator.Calculate` reading `ValueOn`, `PortfolioAssetSummaryItemDTO.IsTrackedByBalance`, web `staleMeaning` / `daysBetween` in `utils/priceStatus.ts`.
- **F02** (`../P69-F02-deposits-and-withdrawals/spec.md`, **§13 binding**): `Deposit` / `Withdrawal` types, `Transaction.Amount`, `Asset.RemainingInvested` (running total in `Transactions.InvestedAmount`), `Asset.PositionType` from it, withdrawal `RealisedGain` records (`CostBasisMethod.ProportionalCost`, `GainLoss` net of IR), `TransactionDTO.RealisedGain` (gross), open-position filters on `PositionType` in `PortfolioAssetSummaryService` and `DataQualityReportService`.

## 1. Technical Overview

**What:** A balance-tracked holding is valued and reported like a share holding. Its current value is F03's balance on the valuation date (already built), its invested amount is F02's remaining invested amount (new: today every aggregate reads quantity × average price, which is 0 for a balance holding), its unrealised gain, result % and XIRR follow from those two, its realised gain is shown gross with the net figure alongside, and its quantity, average price and current price are carried as null and shown as "Not applicable". A fully withdrawn holding is valued at 0 like a fully sold share holding. Every aggregate that reads the shared valuation (portfolio and broker summaries, broker Holdings and ARCA, dashboard, allocation and broker breakdowns, data-quality checks) then includes balance holdings correctly with no balance branch of its own.

**Why (what is missing on `main`):**
- `OpenPositionCostCalculator.CostOfUnitsHeld(asset)` and `HoldingValuationCalculator.Calculate` compute invested as `Quantity × AveragePrice`. A balance holding has quantity 0, so its invested is 0, its unrealised gain equals its whole value, its result % is unavailable, and every invested total and invested share leaves it out. `AssetTotals.For` and `AssetAmountBases.For` feed that same 0 into `SummaryService`, `PortfolioDashboardService`, `BrokerBreakdownService`, `PortfolioAssetSummaryBuilder` (and through it `BrokerHoldingsBuilder` and ARCA), and `DataQualityReportService` reports the holding as "open holding missing cost basis".
- `ValuationRules.PositionTotal.ValueNow` returns the latest entry plus the flows after it, so a holding closed by a full withdrawal whose balance before differs from the entry-plus-flows figure shows a non-zero (possibly negative) value.
- `AssetTotalsCalculator` counts a withdrawal at `NetCash` (amount − IR), while the PRD's Total withdrawn is the gross amount.
- `PortfolioAssetSummaryBuilder` takes the first investment date from Buys only, so a balance holding has none.
- The web shows quantity 0 and average price 0, hides the Summary tab's Current section (`useAssetSummary.showCurrentSection` requires quantity and average price ≠ 0), fetches a "current price" per portfolio row that is really the latest balance, and shows the balance status badge on a price cell F04 makes "Not applicable".

**Scope:**

*Included (PRD F04 Capabilities and Experience, Cross-Feature bullets CF-04 to CF-06)*
- Invested = remaining invested in the one cost-of-holding rule, so every aggregate reads it (PR 1).
- `ValuationRules.IsClosed` and a closed balance holding valued at 0 (PR 1).
- Total withdrawn = sum of gross withdrawal amounts in `AssetTotalsCalculator` (PR 1).
- First investment date from the first Buy or Deposit (PR 1).
- `PortfolioAssetSummaryItemDTO.CurrentQuantity` and `.AveragePrice` nullable, null for balance holdings; portfolio and broker Holdings grids, and the month-start cell, render balance rows (PR 2).
- `ValuationRules.NetFlowsAfter`, `HoldingValuation.NetFlowsSincePrice`, `Asset.RealisedGainGross`, `AssetDetailsDTO.RealisedGainGross` and `.NetFlowsSinceBalance` (PR 3).
- `AssetDetailsDTO.Quantity` and `.AveragePrice` nullable; the balance Summary tab layout, note and states; the admin Assets grid's quantity cell; one shared "Not applicable, tracked by balance" label (PR 4).
- OpenAPI snapshot and generated web types regenerated in PR 2, PR 3 and PR 4.

*Consumes*
- F01: `IsTrackedByBalance` / `ForBalanceHoldings`, the asset's valuation method.
- F02: `RemainingInvested`, `PositionType`, deposits and withdrawals (`NetCash` for XIRR, `Amount`, `Withheld`), withdrawal realised-gain records.
- F03: `ValueOn` / `ValueNow` (balance on a date), `StatusOn` (35-day status), month-start through `ValueOn`.

*Already built, not re-specified (tests only where an F04 criterion needs its own)*
- Current value = balance on the valuation date (`ValueNow`), status Current/Stale (`StatusOn`), "No balance recorded" as `MarketStatus.Unavailable` with null value (`HoldingValuationCalculator` no-price branch for `ForBalanceHoldings`).
- Month-start value = balance on the 1st, subtracting flows when the nearest entry is after the 1st (F03 PR 1, F02 end-to-end test).
- XIRR from `AssetCashFlowBuilder` over `NetCash` (deposit −(amount + fees), withdrawal amount − IR) plus the market value at the valuation date; "XIRR with credits" equals it because a balance holding has no credits.
- Stale badge text "Balance as of DD/MM/YYYY (N days ago)" (F03 PR 4).
- Each holding valued once per request: every aggregate calls `HoldingValuationService.GetValuation` once per asset per request and reuses the result for its totals; F04 adds no second call.
- Reporting-currency conversion (`ConvertedSummaryBuilder`, `PortfolioDashboardConvertedBuilder`) over transaction `NetCash` and the market value, unchanged.

*Excluded*
- Converting Inco and Grão (F05). No holding in the live data is balance-tracked until then, so PR 1 to PR 3 change no value shown today.
- Estimated tax on open positions, net-of-tax current value (PRD Out of Scope).
- A per-mode chart legend or accessible chart summary on Balance history (left by F03 §13 item 11).

## 2. Before you design (docs/rules/design.md)

1. **Where it belongs:** the Investment bounded context. How much is still invested in a holding is a Domain rule (`OpenPositionCostCalculator`, already a `Rules/` calculator with its own test class, now reading `Asset.RemainingInvested`). Whether a holding is closed and what it is worth then is a valuation rule chosen by the asset's method (`ValuationRules`, F01/F03). Total bought / total sold classification is `AssetTotalsCalculator`. The gross realised gain is a fact about the asset's records and withdrawals (`Asset.RealisedGainGross`). Application only maps these to DTOs; the web only renders them, keyed off the server's `isTrackedByBalance`.
2. **Layers touched, in direction:** PR 1 Domain → Application. PR 2 Application → API contract → Web. PR 3 Domain → Application → API contract. PR 4 Application → API contract → Web. Infrastructure is untouched (no stored field changes).
3. **What keeps Domain free of Infrastructure:** nothing new crosses a boundary. Domain gains members on `ValuationRules`, `HoldingValuation`, `OpenPositionCostCalculator`, `AssetTotalsCalculator` and `Asset`, none with I/O. Application reads assets through `IInvestmentRepository` (declared in Application) as today.
4. **SOLID:** Single responsibility: invested has one rule (`OpenPositionCostCalculator.CostOfUnitsHeld(asset)`), every aggregate keeps reading it. Open/closed: balance behaviour is added as `ValuationRules` members (`IsClosed`, `NetFlowsAfter`) overridden by `PositionTotal`, not as `if (IsTrackedByBalance)` in `SummaryService`, `PortfolioDashboardService`, `BrokerHoldingsBuilder` or `AllocationBreakdownBuilder`. Liskov: `HoldingValuationCalculator` treats `PerUnit` and `PositionTotal` alike; `PerUnit.IsClosed` is exactly today's quantity-0 rule and `PerUnit.NetFlowsAfter` is null.

## 3. Architecture Impact

```mermaid
graph TD
    A["Asset.RemainingInvested (F02)"] --> B["OpenPositionCostCalculator.CostOfUnitsHeld(asset)"]
    B --> C["HoldingValuationCalculator.Calculate"]
    B --> D["AssetTotals.For / AssetAmountBases.For"]
    E["ValuationRules (IsClosed, ValueNow, NetFlowsAfter, StatusOn)"] --> C
    C --> F["HoldingValuationService.GetValuation (+ XIRR)"]
    D --> G["SummaryService, PortfolioDashboardService, BrokerBreakdownService, DataQualityReportService"]
    F --> G
    F --> H["PortfolioAssetSummaryBuilder"]
    D --> H
    H --> I["BrokerHoldingsBuilder (groups, ARCA, month-start)"]
    J["AssetTotalsCalculator (gross Total withdrawn)"] --> D
    K["Asset.RealisedGainGross"] --> L["NavigationService.GetAssetDetails"]
    F --> L
    L --> M["AssetDetailsDTO (nullable units, realisedGainGross, netFlowsSinceBalance)"]
    H --> N["PortfolioAssetSummaryItemDTO (nullable units)"]
    M --> O["useAssetSummary / AssetSummaryTab (balance layout)"]
    N --> P["usePortfolioAssetSummary / PortfolioHoldingsTab"]
    I --> Q["BrokerHoldingsTab / MonthStartValue"]
```

## 4. Technical Decisions

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|---|---|---|---|
| Where invested comes from | `OpenPositionCostCalculator.CostOfUnitsHeld(Asset)` returns `asset.RemainingInvested ?? CostOfUnitsHeld(asset.Quantity, asset.AveragePrice)`; `HoldingValuationCalculator.Calculate` uses that overload instead of the two-argument one | A `ValuationRules.Invested(asset)` member; or a balance branch in each aggregate | `RemainingInvested` already encodes the mode (null for quantity holdings), and both the valuation and `AssetTotals.For` already call this calculator, so one line reaches every aggregate. The DTO name `CostOfUnitsHeld` stays (PRD: "cost of what is still held") |
| Closed balance holding | `ValuationRules.IsClosed(Asset)`: PerUnit `asset.Quantity == 0` (today's no-price rule, unchanged); PositionTotal `asset.Transactions.Count > 0 && asset.RemainingInvested == 0`. `PositionTotal.ValueNow` returns 0 when closed; the calculator's no-price branch uses `IsClosed` instead of `Quantity == 0 && !ForBalanceHoldings` | Leave `ValueNow` as entry + flows | PRD F02: a full withdrawal looks like a fully sold holding; F04: current value omitted from XIRR when closed (a 0 terminal value is the same). A balance can never reach invested 0 with transactions except by a full withdrawal (deposits are > 0), and a holding with no transactions keeps "No balance recorded" |
| Total withdrawn | `AssetTotalsCalculator.CalculateTotals` counts a withdrawal (`CarriesAmount` with `CashEffect.In`) at its gross `Amount`; every other row keeps `ClassifyNetCash(type, NetCash)` | Keep `NetCash` (amount − IR) | PRD: "Total sold = sum of withdrawal amounts", and success metric 2 (invested − realised gross = deposits + fees − withdrawals) uses gross. `ClassifyNetCash` itself and the converted totals (`ConvertedAssetFlows`) are unchanged (Assumption 7) |
| "Has units" flag | Reuse `IsTrackedByBalance` on `AssetDetailsDTO` and `PortfolioAssetSummaryItemDTO` (from `ValuationRules.ForBalanceHoldings`); the unit fields become nullable and are null exactly when it is true | A new `HasUnits` DTO flag and policy member | One flag already on both DTOs, already read by the web for the stale badge and tab labels; a second flag would be its negation (F03 Assumption 10). **Conflict** with PRD wording, see §12 item 1 |
| Which unit fields are null | `AssetDetailsDTO.Quantity`, `.AveragePrice`; `PortfolioAssetSummaryItemDTO.CurrentQuantity`, `.AveragePrice` (`AverageSellPrice` is already null with no sells). Current price is not on these DTOs: the grids stop deriving or fetching it for balance rows | Keep 0 and let the web hide it | PRD: "carried as nullable"; a null can never be rendered as 0 by a consumer that forgets the flag |
| Gross realised gain | `Asset.RealisedGainGross` (`decimal?`, null for quantity holdings) = `RealisedGainLossSharesOnly` + Σ `Withheld` of the withdrawals; mapped to `AssetDetailsDTO.RealisedGainGross`. Net stays `RealisedGainLossSharesOnly` | Summing `transactions[].realisedGain` in the web | F02 §13 keeps arithmetic out of the web. Every withdrawal has exactly one active record, so adding back its IR gives the gross total that matches the per-row figure F02 shows |
| "plus R$X net deposits since" | `ValuationRules.NetFlowsAfter(Asset, AssetPriceSnapshot)`: PerUnit null; PositionTotal `NetBetween(asset.BalanceFlows, price.Date, DateOnly.MaxValue)`, also used by `PositionTotal.ValueNow`; `HoldingValuation.NetFlowsSincePrice` carries it; `AssetDetailsDTO.NetFlowsSinceBalance` | Web subtracts the latest entry from the market value | One definition shared by the value and the note, so they cannot disagree |
| Realised gains in aggregates | Portfolio, broker and dashboard realised totals keep summing `RealisedGain.GainLoss` (net of IR), as for share sales | Switch the aggregates to gross for withdrawals | Mixing gross withdrawals with net sales in one total would make the figure mean two things. **Conflict**, see §12 item 4 |
| Status "No balance recorded" | Existing `MarketStatus.Unavailable` with null market value; the web words it "No balance recorded" when `isTrackedByBalance` | A new enum value | Unavailable already excludes the holding from value totals and counts it in `UnvaluedHoldingCount`, exactly the PRD's "same treatment as a share holding with no price" |
| Summary price fetch | `useAssetSummary` does not call `getCurrentPrice` for a balance holding and shows no "Refresh price" button; the Current section reads `marketValue`, `priceAsOfDate` and `marketStatus` from the details | Keep the call (the server returns the latest entry without fetching) | Nothing is fetched for a balance holding (F03 AC -07), so the button would do nothing and the "Manual" badge on a balance would be noise |
| Grid status badge | For balance rows the S/U badge moves from the price cell (now "Not applicable") to the Current value cell, with `staleMeaning` / a balance "No balance recorded." meaning | Keep it on the price cell | The PRD requires both the "—" price cell and a visible status (AC -05, -10); the value cell is the figure the status qualifies |
| Shared label | `NOT_APPLICABLE_TRACKED_BY_BALANCE = 'Not applicable, tracked by balance'` in `utils/trackingMode.ts`, used by every grid cell and by F02's `RealisedGainsTab` (replacing its literal) | Literal per component | One accessible name, as the PRD asks ("every summary and grid renders that flag the same way") |

## 5. Component Overview

### Stage 1, PR 1: invested, closed value and totals in every aggregate

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Investment.Domain/Rules/OpenPositionCostCalculator.cs` | Modified | Invested | `CostOfUnitsHeld(Asset)` returns `RemainingInvested` when not null, else the unit cost; the two-argument overload unchanged |
| `Financial.Investment.Domain/Rules/ValuationRules.cs` | Modified | Closed rule | Abstract `IsClosed(Asset)` (PerUnit: quantity 0; PositionTotal: has transactions and remaining invested 0); `PositionTotal.ValueNow` returns 0 when `IsClosed` |
| `Financial.Investment.Domain/Rules/HoldingValuationCalculator.cs` | Modified | Uses both | `costOfUnitsHeld` from `OpenPositionCostCalculator.CostOfUnitsHeld(asset)`; the no-price branch tests `rules.IsClosed(asset)` |
| `Financial.Investment.Domain/Rules/AssetTotalsCalculator.cs` | Modified | Total withdrawn | A withdrawal row adds its `Amount` to total sold; other rows unchanged through `ClassifyNetCash` |
| `Financial.Investment.Application/Services/PortfolioAssetSummaryBuilder.cs` | Modified | First investment | First investment date = earliest Buy or Deposit |

5 non-test code files, plus the PRD §9 F04 AC ids `P69-F04-balance-holding-valuation-and-performance-01` … `-10` and `P69-CF-cross-feature-04` … `-06` (docs commit), and the acceptance helpers shared with F02 (see §11). No contract change. Every aggregate listed in §1 picks up the invested amount and the closed value through `HoldingValuationService` and `AssetTotals.For` with no edit. Deployable on its own: no live holding is balance-tracked before F05.

### Stage 2, PR 2: "Not applicable" units and balance status in the holdings grids

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Investment.Application/DTOs/PortfolioAssetSummaryItemDTO.cs` | Modified | Contract | `decimal? CurrentQuantity`, `decimal? AveragePrice` |
| `Financial.Investment.Application/Services/PortfolioAssetSummaryBuilder.cs` | Modified | Mapping | Null for both when `asset.IsTrackedByBalance` |
| `Financial.Web/src/utils/trackingMode.ts` | Modified | Label | `NOT_APPLICABLE_TRACKED_BY_BALANCE` |
| `Financial.Web/src/utils/priceStatus.ts` | Modified | Meanings | `NO_BALANCE_MEANING = 'No balance recorded.'`; `unavailableMeaning({ isTrackedByBalance })` returning it or `NO_PRICE_MEANING` |
| `Financial.Web/src/hooks/usePortfolioAssetSummary.ts` | Modified | Row prices | Skips `getCurrentPrice` for `isTrackedByBalance` rows (row state settled: not loading, no price, not failed, not manual); the refresh-after-fetch still runs once every fetched row settles |
| `Financial.Web/src/components/PortfolioHoldingsTab.tsx` | Modified | Grid | Balance rows: Quantity, Average price and Current price (or Sold price, historic) cells `<MissingValue label={NOT_APPLICABLE_TRACKED_BY_BALANCE} />`; S/U badge on the Current value cell with `staleMeaning` / `unavailableMeaning`; no "M" badge; sort accessors return null for these cells |
| `Financial.Web/src/components/BrokerHoldingsTab.tsx` | Modified | Grid | Balance rows: Quantity and Current price cells as above; `currentPrice` null for them; S/U badge on the Current value cell |
| `Financial.Web/src/components/MonthStartValue.tsx` | Modified | Month-start detail | Optional `isTrackedByBalance`; balance detail reads "Balance R$X saved DD/MM" (the value can differ from the entry by the flows between) |

8 non-test code files, plus the regenerated `Tests/Financial.Api.Tests/Contract/openapi-v1.snapshot.json` and `Financial.Web/src/api/generated/openapi.ts`, and every `PortfolioAssetSummaryItemDto` / `HoldingRowDto` web fixture `tsc -b` flags (`acceptance/reporting-currency-react.test.tsx`, `test-utils/cvmFund.ts`, grid tests). If the fixture edits push the PR past 15 files they are one repeated change (design.md exception).

### Stage 3, PR 3: Summary figures on the contract

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Investment.Domain/Rules/ValuationRules.cs` | Modified | Flows since the entry | Abstract `NetFlowsAfter(Asset, AssetPriceSnapshot)` → `decimal?`; `PositionTotal.ValueNow` = price + `NetFlowsAfter` (0 when closed) |
| `Financial.Investment.Domain/Rules/HoldingValuationCalculator.cs` | Modified | Carries it | `HoldingValuation.NetFlowsSincePrice` (`decimal?`, default null) set from `rules.NetFlowsAfter(asset, price)` when a price exists and the holding is not closed |
| `Financial.Investment.Domain/Entities/Asset.cs` | Modified | Gross gain | `decimal? RealisedGainGross` |
| `Financial.Investment.Application/DTOs/AssetDetailsDTO.cs` | Modified | Contract | `decimal? RealisedGainGross`, `decimal? NetFlowsSinceBalance` |
| `Financial.Investment.Application/Services/NavigationService.cs` | Modified | Mapping | Sets both from the asset and the valuation |

5 non-test code files, plus the regenerated snapshot and generated types and the `AssetDetailsDto` web fixtures `tsc -b` flags. Deployable: the fields are additive and unread until PR 4.

### Stage 3, PR 4: balance Summary tab

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Investment.Application/DTOs/AssetDetailsDTO.cs` | Modified | Contract | `decimal? Quantity`, `decimal? AveragePrice` |
| `Financial.Investment.Application/Services/NavigationService.cs` | Modified | Mapping | Null for both when `asset.IsTrackedByBalance` |
| `Financial.Web/src/utils/balanceSummary.ts` | New | Copy and note | Field labels for balance mode ("Tracked by", "Total deposited", "Total withdrawn", "Realised gain", "Realised net of IR", "Current value", "Balance as of", "Invested", "Unrealised gain"); `netFlowsNote(priceAsOfDate, netFlows, currency)` → "Balance of DD/MM/YYYY plus R$X net deposits since." / "… minus R$X net withdrawals since." / null when 0 or null |
| `Financial.Web/src/hooks/useAssetSummary.ts` | Modified | State | No price call and `canRefresh` false for a balance holding; `showCurrentSection` = active scope and (balance: `positionType !== 'Flat'`; quantity: today's rule with null-safe reads) |
| `Financial.Web/src/components/AssetSummaryTab.tsx` | Modified | Layout | Balance layout per §9; quantity layout reads the nullable fields through `orMissing` |
| `Financial.Web/src/pages/AssetsPage.tsx` | Modified | Admin grid | Quantity cell `<MissingValue label={NOT_APPLICABLE_TRACKED_BY_BALANCE} />` when `asset.isTrackedByBalance` (scope-of-compliance rule: same flag rendering in every grid) |
| `Financial.Web/src/components/RealisedGainsTab.tsx` | Modified | Shared label | Uses `NOT_APPLICABLE_TRACKED_BY_BALANCE` instead of its literal |

7 non-test code files, plus `Financial.Web/stryker.components.config.json` only if a new component is added (none planned), the regenerated snapshot and generated types, `context.md` (balance holding valuation), and the PRD §9 F04 and CF-04 … CF-06 ticks in their own last commit.

## 6. API Contracts

No new endpoint, no request change.

### `GET /api/v1/financial/summary/portfolio/{broker}/{portfolio}/assets` and `GET /api/v1/financial/summary/broker/{broker}/holdings` (PR 2)

`PortfolioAssetSummaryItemDTO` (the array items, and `groups[].holdings[].asset`):

| Field | Type | Description |
|---|---|---|
| `currentQuantity` | `number \| null` | Null for a balance-tracked holding (was always a number) |
| `averagePrice` | `number \| null` | Null for a balance-tracked holding |
| `totalInvested`, `costOfUnitsHeld` | `number` | Remaining invested for a balance holding (value change from PR 1, no shape change) |
| `isTrackedByBalance` | `boolean` | Existing (F03); the single "has units" flag |

```json
{
  "assetName": "Grão ARCA",
  "currentQuantity": null,
  "averagePrice": null,
  "averageSellPrice": null,
  "totalBought": 10000.00,
  "totalSold": 0,
  "totalInvested": 10000.00,
  "marketValue": 11500.00,
  "costOfUnitsHeld": 10000.00,
  "unrealisedGain": 1500.00,
  "resultPercent": 15.0,
  "priceAsOfDate": "2026-11-01",
  "marketStatus": "Current",
  "isTrackedByBalance": true
}
```

`HoldingRowDTO.lastMonthStart` / `thisMonthStart` keep their shape; for a balance holding `unitPrice` is the balance of the entry the value starts from (F03 Assumption 5).

### `GET /api/v1/financial/assets/{broker}/{portfolio}/{asset}` and every response returning `AssetDetailsDTO` (PR 3, PR 4)

| Field | Type | PR | Description |
|---|---|---|---|
| `realisedGainGross` | `number \| null` | 3 | Sum of withdrawals' gross realised gains; null for quantity holdings |
| `netFlowsSinceBalance` | `number \| null` | 3 | Deposits − withdrawals dated after the latest balance entry; null for quantity holdings, with no entry, or when closed |
| `quantity` | `number \| null` | 4 | Null for a balance-tracked holding |
| `averagePrice` | `number \| null` | 4 | Null for a balance-tracked holding |
| `costOfUnitsHeld` | `number` | 1 | Remaining invested (value change only) |
| `totalSold` | `number` | 1 | For a balance holding, the sum of gross withdrawal amounts (value change only) |

```json
{
  "name": "Grão ARCA",
  "isTrackedByBalance": true,
  "quantity": null,
  "averagePrice": null,
  "averageSellPrice": null,
  "positionType": "Long",
  "totalBought": 11000.00,
  "totalSold": 0,
  "totalCredits": 0,
  "realisedGainLoss": 0,
  "realisedGainLossSharesOnly": 0,
  "realisedGainGross": 0,
  "marketValue": 13000.00,
  "costOfUnitsHeld": 11000.00,
  "unrealisedGain": 2000.00,
  "resultPercent": 18.18,
  "resultWithCreditsPercent": 18.18,
  "priceAsOfDate": "2026-11-01",
  "netFlowsSinceBalance": 1000.00,
  "marketStatus": "Current",
  "priceOnlyReturn": 0.1734,
  "totalReturn": 0.1734
}
```

**Errors:** unchanged (400 invalid context, 404 unknown asset through the existing mappings).

### Contract regeneration

In PR 2, PR 3 and PR 4: `UPDATE_OPENAPI_SNAPSHOT=1 dotnet test Tests/Financial.Api.Tests --filter "FullyQualifiedName~OpenApiContractTests"`, then `cd Financial.Web && npm run generate-api-types`, then `npm run build` and fix every call site and fixture `tsc -b` names. Commit both generated files; never hand-merge them (rebase and regenerate if another wave-4 PR, such as F05's, lands first).

## 7. Data Model

No change. Remaining invested, gross realised gain and flows since the entry are derived on read from stored transactions, realised-gain records and price snapshots (memory: derive, don't store).

## 8. Rules in detail

- **Invested** = `CostOfUnitsHeld(asset)` = `RemainingInvested` for a balance holding (F02 running total: deposits + fees − proportional cost removed), quantity × average price otherwise. `AssetAmountBases` (Active) uses it as `InvestedAmount` and `IncomeYieldBasis`; Historic keeps `TotalBought`.
- **Closed:** PositionTotal `IsClosed` = at least one transaction and `RemainingInvested == 0`. Closed with an entry → value 0, unrealised 0, result % null, status from `StatusOn(entry date)` (same as a quantity-0 holding with a price). Closed with no entry → value 0, status Current (the existing quantity-0 branch). Not closed with no entry → value null, status Unavailable ("No balance recorded").
- **Current value** (open) = latest entry on or before today + `NetFlowsAfter` (F03, unchanged semantics; `NetFlowsAfter` is `NetBetween(flows, entry date, DateOnly.MaxValue)`).
- **Unrealised gain** = current value − invested; null when the value is null. **Result %** = unrealised ÷ invested × 100; null when invested is 0 (`PositionResultCalculator.ForOpenPosition`, unchanged). "With credits" equals it (credits 0).
- **XIRR** = existing `HoldingValuationService` over `AssetCashFlowBuilder` (each transaction's `NetCash`) plus the market value at the valuation date; computed only when the value is not null. Closed → terminal 0.
- **Totals:** Total bought = Σ deposits' amount + fees (−`NetCash`, unchanged). Total sold = Σ withdrawals' gross `Amount`. Total credits = 0.
- **Realised:** gross = `RealisedGainLossSharesOnly` + Σ withdrawals' `Withheld`; net = `RealisedGainLossSharesOnly` (= `RealisedGainLoss`, no credits).
- **First investment date** = earliest transaction of type Buy or Deposit.
- **Month-start** (built): F03's `ValueOn` on the 1st from P68's nearest entry within ±7 days.
- **Aggregates:** sums of market value (valued holdings only), invested, unrealised gain, invested and market shares, ARCA bucket totals and month-start totals all read the per-holding figures above; a holding with null value counts in `UnvaluedHoldingCount` and is left out of value totals. Reporting-currency conversion uses the existing rules.

## 9. Web behaviour (docs/rules/ui.md)

**User task:** see, for a pension plan or credit pool, what was put in, what it is worth now, and what it earned, on the same screens and in the same totals as shares, without a meaningless quantity or price.

**Financial context:** amounts in the holding's currency (`inCurrency` labels as today); the Detail panel header shows the asset and F01's "Balance" tag; the scope (active/historic) is the tree's.

### 9.1 Summary tab, balance holding (PR 4)

- **Identity group** (same grid, same position as today): "Tracked by" = "Balance"; "Quantity" = "Not applicable"; "Average price (BRL)" = "Not applicable"; then ISIN, CNPJ, Administrator CNPJ, Country, Tax jurisdiction, Local type, Asset class unchanged. "Not applicable" is visible text (AC -05), not a dash.
- **Totals group:** "Total deposited (BRL)" (`totalBought`), "Total withdrawn (BRL)" (`totalSold`). Total credits is not shown (always 0).
- **Realised group** (shown in both scopes for a balance holding; quantity holdings keep it historic-only): "Realised gain (BRL)" = `realisedGainGross`, "Realised net of IR (BRL)" = `realisedGainLossSharesOnly`, both signed with `signClass` plus the sign character; in historic scope also "XIRR" (`totalReturn`) and "Portfolio weight" as today.
- **Current group** (active scope, position not Flat): heading "Current", no "Refresh price" button. Fields in order: "Current price (BRL)" = "Not applicable"; "Current value (BRL)" = `marketValue` with, under it, the note from `netFlowsNote` when `netFlowsSinceBalance` ≠ 0 (secondary text, part of the field's `dd` so it is read with the value); "Balance as of" = `priceAsOfDate` (`formatShortDateUtc`) with the existing Stale badge (`staleMeaning`), or the text "No balance recorded" when `marketStatus === 'Unavailable'`; "Invested (BRL)" = `costOfUnitsHeld`; "Unrealised gain (BRL)" = `unrealisedGain`, signed; "Result %" = `resultPercent`, signed; "XIRR" = `priceOnlyReturn`, signed. With no balance: Current value, Unrealised gain, Result % and XIRR show `MissingValue` ("No balance recorded" for Current value, "Not available" for the rest).
- **States:** initial and loading → existing `LoadingState`; load error → existing `ErrorState` with Retry; empty (no transactions, no entry) → identity and totals at 0, no Current section (Flat), no Realised figures beyond 0; no balance recorded → as above; stale → badge; closed (Flat after a full withdrawal) → Realised group only, like a fully sold share holding. Validation, saving, success, disabled and unsaved changes do not apply: the tab has no input (the only control, Refresh price, is not shown for balance holdings).
- **Quantity holdings:** unchanged layout; the nullable fields go through `orMissing`.

### 9.2 Portfolio and broker Holdings grids (PR 2)

- Balance rows keep the same row layout. Quantity, Average price and Current price (Sold price on the historic portfolio grid) render `MissingValue` with the accessible label "Not applicable, tracked by balance" (visible "—").
- The status badge for a balance row sits on the Current value cell: "S" with meaning `staleMeaning(row)` ("Balance as of DD/MM/YYYY (N days ago)"), "U" with meaning "No balance recorded."; the value cell shows `MissingValue` "Not available" with no balance. No "M" badge for balance rows.
- No per-row price fetch for balance rows, so they never show the loading ellipsis; their value, profit and XIRR cells render as soon as the summary loads.
- Sorting: the three not-applicable columns sort balance rows as missing (last), through `useSortableRows`' null rule.
- Month-start cells: value from the server; the title and visually hidden detail read "Balance R$X saved DD/MM" for balance rows.
- Totals rows and the ARCA panel are unchanged in layout; their figures now include balance holdings' invested, value and profit.
- Loading, empty, error and partial-valuation states reuse the existing grid states.
- Admin Assets grid (PR 4): the Quantity cell of a balance holding shows the same "—" with the same label.

### 9.3 Accessibility and layout

- Every "—" is `MissingValue` with its label (never a bare dash); every sign is a "+"/"−" character as well as colour.
- No new interactive control; keyboard order is unchanged. The note under Current value is text inside the same `dd`.
- No new widths; the Summary grid and holdings grids keep their existing responsive rules (stacked at narrow width, horizontal scroll in their own wrapper) and 200% zoom behaviour; check at 320 px.

## 10. Error Handling

| Case | Behaviour |
|---|---|
| Balance holding with deposits and no balance entry | Value null, status Unavailable; Summary "No balance recorded"; grids "U" badge with "No balance recorded."; excluded from value totals, counted in `UnvaluedHoldingCount` and the data-quality "unpriced open holding" list |
| Fully withdrawn holding | Value 0, invested 0, result % unavailable; Flat, so dropped from broker Holdings (F02 filter) and its Summary shows the Realised group only |
| Withdrawal whose IR was entered | Realised gain gross includes the IR, net excludes it; Total withdrawn is gross |
| Asset details or summary load fails | Existing `ErrorState` with Retry; nothing balance-specific |
| Reporting-currency rate missing | Existing partial/unavailable converted figures, unchanged |

## 11. Testing Strategy

| Test File | Test Type | Target |
|---|---|---|
| `Tests/Financial.Investment.Domain.Tests/Domain/OpenPositionCostCalculatorTests.cs` (PR 1) | Unit | Remaining invested for balance holdings; unit cost otherwise |
| `Tests/Financial.Investment.Domain.Tests/Rules/ValuationRulesTests.cs` (PR 1, PR 3) | Unit | `IsClosed` both rules; closed `ValueNow` 0; `NetFlowsAfter` |
| `Tests/Financial.Investment.Domain.Tests/Domain/HoldingValuationCalculatorTests.cs` (PR 1, PR 3) | Unit | Invested, unrealised, closed branches, `NetFlowsSincePrice` |
| `Tests/Financial.Investment.Domain.Tests/Domain/AssetTotalsCalculatorTests.cs` (PR 1) | Unit | Gross withdrawal in total sold |
| `Tests/Financial.Investment.Domain.Tests/Domain/BalanceHoldingTransactionsTests.cs` (PR 3) | Unit | `RealisedGainGross` |
| `Tests/Financial.Investment.Application.Tests/Services/HoldingValuationServiceTests.cs` (PR 1) | Unit | XIRR literal for a balance holding |
| `Tests/Financial.Investment.Application.Tests/Services/PortfolioAssetSummaryServiceTests.cs` (PR 1, PR 2) | Unit | First investment date; null unit fields |
| `Tests/Financial.Investment.Application.Tests/Services/NavigationServiceTests.cs` (PR 3, PR 4) | Unit | New fields; null unit fields |
| `Tests/Financial.Api.Tests/Acceptance/BalanceHoldingValuationAcceptanceTests.cs` (new, PR 1–4) | Integration | PRD F04 and CF-04 … -06 through the host |
| `Tests/Financial.Api.Tests/Acceptance/BalanceHoldingRequests.cs` (new, PR 1) | Test helper | Create holding, add deposit/withdrawal, save balance, get details; moved out of `DepositsAndWithdrawalsAcceptanceTests`, which then uses it |
| `Financial.Web/src/utils/__tests__/priceStatus.test.ts` (PR 2) | Unit | `unavailableMeaning` |
| `Financial.Web/src/hooks/__tests__/usePortfolioAssetSummary.test.ts` (PR 2) | Unit | No price call for balance rows; refresh still runs |
| `Financial.Web/src/components/__tests__/PortfolioHoldingsTab.test.tsx`, `BrokerHoldingsTab.test.tsx` (PR 2; the month-start detail text is asserted through `BrokerHoldingsTab`, which renders `MonthStartValue`) | Unit | Labels, badge placement, detail text |
| `Financial.Web/src/utils/__tests__/balanceSummary.test.ts` (new, PR 4) | Unit | Note text per sign, null/0 |
| `Financial.Web/src/hooks/__tests__/useAssetSummary.test.ts` (PR 4) | Unit | No price call, `canRefresh`, `showCurrentSection` per mode |
| `Financial.Web/src/components/__tests__/AssetSummaryTab.test.tsx` (PR 4) | Unit | Balance layout and states |
| `Financial.Web/src/pages/__tests__/AssetsPage.test.tsx` (PR 4) | Unit | Admin quantity cell |

**Key functions**

| Test Function | Description | Assertions |
|---|---|---|
| `CostOfUnitsHeld_BalanceHolding_IsRemainingInvested` | Invested | Deposits 10,000 → 10,000 (not 0) |
| `CostOfUnitsHeld_QuantityHolding_IsQuantityTimesAveragePrice` | Regression | 10 × 8 = 80 |
| `PositionTotal_IsClosed_AfterFullWithdrawal_True_NoTransactions_False` | Closed rule | Both sides |
| `PerUnit_IsClosed_IsQuantityZero` | Regression | Today's rule |
| `PositionTotal_ValueNow_Closed_IsZero` | Closed value | Entry 12,000 on 01/11, full withdrawal of 13,050 on 05/11 → 0 (not −50) |
| `Calculate_BalanceHolding_InvestedAndUnrealisedFromRemainingInvested` | AC -02 | Deposits 10,000, entry 11,500 → cost 10,000, unrealised 1,500 |
| `Calculate_BalanceHoldingNoEntryWithDeposits_IsUnavailable` / `…_ClosedNoEntry_IsZeroCurrent` | Branches | Null/Unavailable; 0/Current |
| `CalculateTotals_Withdrawal_CountsGrossAmountAsSold` | Totals | Withdrawal 3,000 with IR 75 → sold 3,000; deposit 1,000 + 5 fees → bought 1,005 |
| `GetValuation_BalanceHolding_XirrFromDepositsWithdrawalsAndValue` | AC -04 | Deposit 10,000 on 10/11/2025, withdrawal 1,100 with IR 100 on 10/05/2026 (net +1,000), value 9,900 on 10/11/2026 → literal XIRR; `TotalReturn == PriceOnlyReturn` |
| `NetFlowsAfter_PositionTotal_SumsFlowsAfterTheEntry` / `PerUnit_IsNull` | Note source | 1,000; null |
| `RealisedGainGross_AddsBackIrWithheld` | Gross | 425 net + 75 IR → 500; null for a quantity holding |
| `Build_BalanceHolding_FirstInvestmentIsFirstDeposit_UnitFieldsNull` | Mapping | Date; nulls |
| `GetAssetDetails_BalanceHolding_MapsGrossGainNetFlowsAndNullUnits` | Mapping | Fields; quantity holding keeps numbers and nulls in the new fields |
| `netFlowsNote` cases | Web util | "plus R$1,000.00 net deposits since", "minus R$500.00 net withdrawals since", null for 0 |
| "does not fetch a price or offer Refresh price for a balance holding" | Hook/tab | `getCurrentPrice` mock not called; no button |
| "shows Not applicable for quantity, average price and current price" | Tab | Visible text ×3, "Tracked by: Balance" |
| "shows Total deposited, Total withdrawn, Realised gain and Realised net of IR" | Tab | Labels and literal values |
| "shows No balance recorded with the value fields missing" | Tab | Text; labelled `MissingValue` |
| "shows only the Realised group for a closed balance holding" | Tab | No Current heading |
| "renders — with Not applicable, tracked by balance in the quantity and price cells" | Grids | `getByRole('img', { name: … })` count per row |
| "puts the balance status badge on the current value cell" | Grids | Badge inside the Current value cell, meaning text |
| "does not request a current price for a balance row" | Hook | `getCurrentPrice` called only for the quantity row |

**Acceptance (AC ids added to PRD §9 F04 and Cross-Feature in PR 1's docs commit; `BalanceHoldingValuationAcceptanceTests` derives from `ApiEndpointTests` with `TestClock.At(2026-11-10 12:00 UTC)`; each test creates its holding over HTTP with `valuationMethod: "ProviderValue"` and works on the host's temp copy of the seeded test data, never live data)**

| Test | AC |
|---|---|
| `DepositAfterEntry_AddsToCurrentValue_AndReportsTheNetFlows` (entry 12,000 on 01/11, deposit 1,000 on 05/11 → `marketValue` 13,000, `netFlowsSinceBalance` 1,000; PR 3) + `AssetSummaryTab.test.tsx` "[AC …-01] shows plus R$1,000.00 net deposits since" (PR 4) | `P69-F04-balance-holding-valuation-and-performance-01` |
| `ReinvestedPayouts_AreUnrealisedGain_NotInvested` (deposits 10,000, entry 11,500 → `costOfUnitsHeld` 10,000, `unrealisedGain` 1,500; PR 1) | -02 |
| `UnrealisedAndResult_FollowValueAndInvested_ResultUnavailableWhenClosed` (open: 1,500 / 15 %; after a full withdrawal: invested 0, `resultPercent` null; PR 1) | -03 |
| `Xirr_UsesDepositsWithdrawalsNetOfIrAndValue_AndEqualsXirrWithCredits` (literal, `totalReturn == priceOnlyReturn`; PR 1) | -04 |
| `UnitFields_AreNullForABalanceHolding_InDetailsAndHoldings` (PR 2 for holdings, PR 4 for details) + `AssetSummaryTab.test.tsx` "[AC …-05] shows Not applicable" + `PortfolioHoldingsTab.test.tsx` / `BrokerHoldingsTab.test.tsx` "[AC …-05] renders — with the accessible label" | -05 |
| `DepositsWithoutBalance_AreUnavailable_AndLeftOutOfValueTotals` (status Unavailable; broker summary `unvaluedHoldingCount` 1 and `marketValue` excludes it; PR 1) + tab test "[AC …-06] shows No balance recorded" (PR 4) | -06 |
| `MonthStart_IsBalanceOnTheFirst_ExcludingADepositOnTheSecond` (entry 12,000 on 03/11, deposit 1,000 on 02/11 → `thisMonthStart.value` 11,000 in broker holdings; PR 1) | -07 |
| `Totals_IncludeBalanceHoldings_InPortfolioBrokerDashboardAndHoldings` (a share and a balance holding: portfolio summary, broker summary, dashboard and broker holdings totals equal the literal sums of value, invested and profit; dashboard with a display currency converts them at the stub rate; PR 1) | -08 |
| `ArcaBucket_CountsTheBalanceHoldingsCurrentValue` (portfolio set to a multi-market ARCA bucket through the portfolio update endpoint; bucket totals' `marketValue` and `invested` include it; PR 1) | -09 |
| `BalanceEntriesAcceptanceTests.BalanceAsset_Entry36DaysOld_IsStaleInDetailsAndHoldings` (existing, tag added in PR 1) + grid tests "[AC …-10] puts the balance status badge on the current value cell" (PR 2) | -10 |

**Cross-feature criteria**
- `P69-CF-cross-feature-04` "F02's figures appear unchanged on the Summary tab and in the totals": `F02Figures_AppearOnTheSummaryAndInTotals` (deposit 1,000 + 5 fees, withdrawal 3,000 with IR 75 and balance before 12,000 → `totalBought` 1,005, `totalSold` 3,000, `costOfUnitsHeld` = `RemainingInvested`, `realisedGainGross` = the withdrawal's `transactions[].realisedGain`, `realisedGainLossSharesOnly` = its record's `gainLoss`; broker summary `totalInvested` equals the same remaining invested; PR 3) + tab test "[AC P69-CF-cross-feature-04] shows the F02 figures" (PR 4).
- `P69-CF-cross-feature-05` "F03's balance on a date and status drive current value, month-start and market status through one valuation policy": `BalanceOnADate_DrivesValueMonthStartAndStatus` (one holding: details `marketValue` = entry + flows, holdings `thisMonthStart.value` = balance on the 1st, `marketStatus` Stale at 36 days in details and holdings; PR 1), plus the Domain tests above, all of which call `ValuationRules`.
- `P69-CF-cross-feature-06` "A holding marked Balance is valued by F04's rules in the portfolio, broker, dashboard and ARCA totals": tagged on `Totals_IncludeBalanceHoldings_InPortfolioBrokerDashboardAndHoldings` and `ArcaBucket_CountsTheBalanceHoldingsCurrentValue`.

**Browser pass (PR 2 and PR 4, `docs/rules/ui.md` completion requirement):** run the worktree's own API and SPA on a temp copy of the dev data (the dev API writes the real investment file; memory). Create a Balance holding with deposits, a balance entry and a withdrawal, a second one with deposits and no entry, and a third fully withdrawn; check the Summary tab (both scopes), the portfolio Holdings grid, the broker Holdings grid with ARCA, and the dashboard at normal width, narrow width, 320 px and 200% zoom, keyboard only and with a screen-reader name check on every "—". Then every item in `docs/ui/review-checklist.md` for `AssetSummaryTab`, `PortfolioHoldingsTab`, `BrokerHoldingsTab`, `MonthStartValue`, `AssetsPage` and `RealisedGainsTab`, and the `ui-reviewer` agent.

## 12. Assumptions and Decisions (Batch Mode, auto-accepted)

Each point was not settled by the PRD and was resolved by the Auto-Accept row "Technical decisions with a clear recommendation" unless noted. Items marked **Conflict** differed from the PRD's wording; the user accepted every recommendation on 2026-12-01 and the PRD was aligned to them.

1. **Conflict (PRD F04 Capabilities: "a single 'has units' flag from the valuation policy (F03)")**: no `HasUnits` flag is added. The existing `IsTrackedByBalance` (from `ValuationRules.ForBalanceHoldings`) on both DTOs is that flag, and the unit fields are null exactly when it is true. F03 Assumption 10 recommended this; adding `HasUnits` would be its negation on the same DTOs.
2. **Conflict (PRD F04 Experience "replaces 'Quantity' and 'Average price' with 'Tracked by: Balance'" vs AC -05 "show 'Not applicable' on the Summary tab")**: the Summary shows both, "Tracked by: Balance" as the first identity field and Quantity, Average price and Current price with the visible text "Not applicable", keeping every field where a share holding has it.
3. **Conflict (PRD F04 Experience lists XIRR in both the Realised and the Current group)**: XIRR is shown once per scope, in Current when active and in Realised when historic, as the quantity layout does. Showing it twice on one screen adds nothing.
4. **Conflict (PRD F04 Capabilities "Realised gain = sum of the withdrawals' realised gains (gross)" read together with "realised gain … added into portfolio, broker and dashboard totals")**: the holding's Summary shows gross and net, but aggregate realised totals keep summing `GainLoss` (net of IR), the meaning every share sale's record already has (F02 §12 item 3). Changing aggregates to gross would make one total mix gross withdrawals with net sales.
5. **Closed balance holding**: valued at 0 with invested 0, by the new `ValuationRules.IsClosed`; a holding with no transactions is not closed (it keeps "No balance recorded"). The PRD implies it (F02: same closed-position treatment; F04: current value omitted from XIRR when closed) but states no rule.
6. **"No balance recorded"** is the existing `MarketStatus.Unavailable`, worded on the web from `isTrackedByBalance`; no new status value.
7. **Total withdrawn is gross** (PRD) in `AssetTotalsCalculator`. The converted (reporting-currency) invested figure in `ConvertedSummaryBuilder` and `PortfolioDashboardConvertedBuilder` stays the converted sum of `NetCash` (bought − sold), the figure its own doc comment already describes as deliberately different from the cost basis.
8. **Total credits** is not shown on a balance holding's Summary (always 0; the PRD's Totals group lists only Total deposited and Total withdrawn). It stays on the DTO and in grids, where the column is shared by all rows.
9. **Realised group in active scope** for balance holdings (a partial withdrawal realises a gain while the holding is open); quantity holdings keep it historic-only.
10. **No price call and no "Refresh price"** on a balance holding's Summary, and no per-row price fetch in the portfolio grid: nothing is ever fetched for a balance holding (F03), and the call only returned the latest entry, which the grid then showed as a "current price" with a "Manual" badge.
11. **Badge placement**: the S/U status badge moves to the Current value cell for balance rows only; quantity rows keep it on the price cell.
12. **First investment date** counts Deposits as well as Buys (the grids' "First investment"/"First purchase" column and the holding-yield start date).
13. **Note wording when net flows are negative** (PRD gives only the positive form): "Balance of DD/MM/YYYY minus R$X net withdrawals since."; no note when the net is 0 or there is no entry.
14. **Month-start detail** for balance rows reads "Balance R$X saved DD/MM" (the month-start value may differ from the entry by the flows in between).
15. **Admin Assets grid** shows the same "Not applicable" cell for a balance holding's quantity (`docs/rules/ui.md` scope of compliance); F02's `RealisedGainsTab` literal moves to the shared constant.
16. **Acceptance helpers** move from `DepositsAndWithdrawalsAcceptanceTests` into `BalanceHoldingRequests` in PR 1, so the F02 and F04 classes share one copy (`docs/rules/implementation.md` §Tests: reuse beats re-creating).
17. **Valued once per request** already holds (every aggregate calls `GetValuation` once per asset and reuses it); no code or test is added for it.
18. **PR split** (Auto-Accept: project PR size rule): four PRs. PR 1 changes values only, with no contract change, and is deployable alone. PR 2 is the grids' vertical slice (contract + web). PR 3 is additive contract fields, unread until PR 4, so each stays within 8 non-test code files and keeps `main` deployable. Live data has no balance-tracked holding until F05, so PR 1 to PR 3 change nothing a user sees today.
19. **AC ids**: `P69-F04-balance-holding-valuation-and-performance-01` … `-10` in PRD bullet order, and `P69-CF-cross-feature-04` (F02 figures on the Summary), `-05` (one valuation policy), `-06` (Balance holding in every total), added in PR 1's docs commit; `-07` is left for F05's cross-feature bullet. The F04 and CF-04 … -06 boxes are ticked in PR 4's last commit.
20. **No comments or XML docs** in new code; the existing `///` on API controllers is untouched (no controller changes).

## 13. Build record (binding; supersedes earlier sections it contradicts)

1. **Built in PR 1** (invested, closed value and totals). Differences from §4, §5 and §11:
    - `ValuationRules.IsClosed` reads `Asset.PositionType == Flat` (PositionTotal also requires at least one transaction), so the valuation and the Active/Historic split share one definition of a closed position.
    - `TransactionTypeEffect.WithdrawsAmount` names the "amount-carrying inflow" test that `RealisesGain`, `ReducesPosition` and `AssetTotalsCalculator` share; Total sold reads the withdrawal's gross `Transaction.Amount`. That makes PR 1 six non-test code files, not five.
    - `BalanceHoldingRequests` holds create, add, post and get-details; saving a balance uses the existing `ApiEndpointTests.SavePriceAsync(date, price, assetName)`.
    - The totals and ARCA acceptance tests price the seeded share holding first, because an aggregate's market value is null while any holding in it is unpriced, and compare before and after deltas.
    - The reporting-currency check in `Totals_IncludeBalanceHoldings_…` asserts the dashboard's converted market value (stub rate 2); converted invested and Total sold keep the NetCash rules (Assumption 7).
    - Acceptance tests built in PR 1: -02, -03, -04, -06, -07, -08, -09, -10 (tag on the existing F03 test), CF-05 and CF-06. -01, -05 and CF-04 follow in PR 3 and PR 4 as planned.
2. **Built in PR 2** (grids). Differences from §5 and §9.2:
    - One shared `components/MarketStatusBadge.tsx` (S/U with `staleMeaning` / `unavailableMeaning`) replaces the inline badges in both grids; the Summary tab keeps its own wording until PR 4.
    - "No balance recorded." stays inside `unavailableMeaning`, not an exported constant. `staleMeaning` says "1 day ago" in the singular.
    - The portfolio grid's Current value total is starred with the broker grid's `incompleteTotalNotice` wording when a settled row has no value (a balance holding without an entry never resolves).
    - Balance rows read "No saved balance between …" and "No change: a month-start balance is missing" in the month columns.
    - `RealisedGainsTab` keeps its literal label until PR 4, which edits that file, so PR 2 stays at 9 non-test code files.
    - The usePortfolioAssetSummary hook skips the follow-up summary read when every row is balance-tracked (nothing was fetched).
    - Recorded for the UI clean-up list, not fixed here: badge and dash meanings are hover or screen-reader only for sighted keyboard and touch users; the portfolio grid has no empty state, no currency caption and an unannounced "Calculating…"; an empty first-investment cell; a valueless row's "% of group" reads "Only holding in the portfolio".
3. **Built in PR 3** (Summary figures on the contract). Differences from §4 and §5:
    - `PositionTotal.NetFlowsAfter` returns null for a closed holding itself, next to the closed `ValueNow` of 0, so `HoldingValuationCalculator` passes it through unchanged; `ValueNow` keeps reusing `ValueOn`.
    - `NavigationMapper`'s per-withdrawal gross gain and `Asset.RealisedGainGross` select withdrawals with the same `TransactionTypeEffect.WithdrawsAmount` rule, so the Summary total matches the per-row figure. That makes PR 3 six non-test code files.
    - The asset-details web fixtures gain the two null fields (one repeated change across 12 test files).
    - Acceptance tests built in PR 3: -01 (`DepositAfterEntry_AddsToCurrentValue_AndReportsTheNetFlows`, server side) and CF-04 (`F02Figures_AppearOnTheSummaryAndInTotals`); their Summary tab tests follow in PR 4.
4. **Built in PR 4** (balance Summary tab). Differences from §5 and §9.1:
    - The balance layout is `BalanceHoldingSummary` inside `AssetSummaryTab.tsx`, sharing `IdentityFields` and a small `SummarySection` (section, heading and optional action) with the quantity layout; the field labels stay inline, so `utils/balanceSummary.ts` holds only `netFlowsNote`.
    - `netFlowsNote` returns its parts so the amount is bold in the note ("Inline computed-value sentence bolding").
    - A zero realised gain, result or XIRR is shown without a sign and without colour; the Summary tab's sign classes treat 0 as neutral in both layouts.
    - The quantity layout's Unavailable badge uses `unavailableMeaning`; `RealisedGainsTab` uses `NOT_APPLICABLE_TRACKED_BY_BALANCE` (moved here from PR 2) and names a withdrawal's audit trail "withdrawal" rather than "sale".
    - Browser pass on a scratch copy of the data: open, no-entry, stale and fully withdrawn balance holdings checked on the Summary tab, plus 320 px; no price request for any balance holding; no CVM download.
    - Recorded for follow-up, not fixed here: the admin Assets delete dialog reads quantity, so a balance holding with money invested is offered for archive (the server refuses with "still has money invested"; needs the position on `AssetAdminDTO`); the quantity layout shows its gains unsigned while the balance layout signs them; "Realised net of IR" is BRL wording on a layout a non-BRL balance holding would also use; the Stale badge meaning is hover-only (UI clean-up list).
