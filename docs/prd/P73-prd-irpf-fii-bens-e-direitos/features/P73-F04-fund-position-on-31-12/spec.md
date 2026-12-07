# Spec: Fund Position on 31/12

**Complexity:** simple

## 1. Technical Overview

**What:** For a fund CNPJ, a broker and a tax year, the quantity, average cost and situation value of the fund on 31/12
of that year and of the year before, combined over every asset with that CNPJ at that broker (active and historic
records), plus the tickers that were combined. A Domain rule does the replay; an Application service finds the assets
and returns the two positions.

**Why:** F05 writes `CUSTO MEDIO: R$ {AVERAGE COST} TOTAL DE COTAS: {QUANTITY}` and F06 shows the two "Situação em
31/12" values. They must match the past declarations, which leave fees out and use the average cost.

**Scope:**
- Included: everything in §4, in one PR.
- Excluded: the text (F05) and the dialog (F06); any endpoint (F05 adds one); fees in the cost and corporate-action
  adjustments (PRD §7); the RBFM11 split mismatch (PRD §7).

**PRD traceability:** Provides → §5; Capabilities → §3 and §4; Section 9 `P73-F04-fund-position-on-31-12-01` to `-06`
→ §7. `P73-CF-cross-feature-03` is F05's to test.

**Decisions taken with the user (2026-12-07, PR #1574):** fees left out; always the average cost whatever the broker's
cost-basis method; average and value 0,00 at quantity 0; the active and historic records of a broker count as one
broker by name; combined assets are those with a transaction on or before 31/12 of the year; a Domain rule plus an
Application service, no endpoint, one PR shipped on its own before F05; tests use fixtures, never the data file.

## 2. Architecture Impact

Additive, inside the Investment bounded context. No new project, endpoint, configuration key, package or data change.

```mermaid
graph TD
    R["IInvestmentRepository (active + historic brokers)"] --> S["Application FundPositionService"]
    S --> C["Domain FundPositionCalculator"]
    S --> F05["F05 text builder (later)"]
```

**Interim behaviour:** the service is registered and resolvable; nothing calls it until F05.

## 3. Technical Decisions

| Decision | Choice | Alternative | Why |
|---|---|---|---|
| Where the replay lives | `Domain/Rules/FundPositionCalculator`: a stateless rule over a set of transactions and a date, with its own Domain test class | A method on `Asset` or `Transactions` | It spans several assets, and `docs/rules/implementation.md` allows a rule when it is a stateless algorithm with its own tests |
| Not the existing replay | A separate replay, not `AverageCostReplay` / `Transactions.AveragePrice` | Reuse them | Those include fees and keep the last average after a full sale; F04 leaves fees out and resets to 0 (PRD §6) |
| Cost of an increase | `UnitPrice × Quantity` of every transaction whose type increases the quantity (`Buy`, `TransferIn`); fees never added | Include fees | User decision; matches the declarations (BTCI11 3.744,90) |
| Quantity | Sum of `TransactionTypeEffects.SignedQuantity` of the combined transactions dated on or before 31/12, in `TransactionReplayOrder` (date, increases before decreases on the same day) | Sum per asset | One rule for every quantity-changing type (`Sell`, `Redemption`, `TransferOut`); the same order the app uses everywhere |
| Decreases | Reduce the quantity and keep the average cost | Recompute the average | Average cost is unchanged by a sale |
| Quantity 0 | Average cost and situation value are 0; the next increase starts a new average from its own cost. A sale larger than the holding (bad data) also resets to 0 instead of going negative | Keep the last average | User decision; PRD §6 |
| Types with no quantity effect | `Fee`, `CapitalCall`, `ReturnOfCapital`, `Deposit`, `Withdrawal` are ignored | Adjust the cost for `ReturnOfCapital` | Same as the existing average-cost replay; FII amortisation adjustments are not asked for |
| Rounding | `AverageCost` is returned unrounded; `SituationValue` = `Math.Round(Quantity × AverageCost, 2, MidpointRounding.AwayFromZero)`; F05 formats the average to 2 decimals | Round the average first | The value then matches `quantity × unit prices` to the cent; rounding the average first can drift a cent on mixed prices |
| Cost-basis method | Ignored: always the average cost | Follow `Broker.CostBasisMethod` | User decision; IRPF uses the average cost |
| One broker | Every broker record, active and historic, whose name equals the given name ignoring case (`StringComparison.OrdinalIgnoreCase`, as the twin rule of F02), read through the scoped `GetBrokerList(Active)` and `GetBrokerList(Historic)` | Only the given scope | User decision; BTCI11, HGLG11 and HGLG11-2 sit in the historic XPI |
| Which assets | Every asset of those brokers' portfolios whose `Cnpj` equals the normalised fund CNPJ | Match by ticker | The CNPJ is what F03 and the declaration use; HGLG11-2 has its own ticker |
| Combined assets | The tickers of the matching assets with at least one transaction dated on or before 31/12 of the tax year, ordered ordinally | Every matching asset | User decision; HGLG11-2 (first bought 2026) is not combined for 2025 |
| Service shape | `IFundPositionService.GetPosition(string fundCnpj, string brokerName, int taxYear)`, synchronous like the other read services; returns `FundPositionDTO` | Async | The repository's reads are synchronous; F05 can call it from an async method |
| Input | `fundCnpj` through `CnpjRules.Normalize` (mask accepted, check digits checked); null or blank throws `ArgumentException`; `brokerName` blank throws `ArgumentException` | Accept anything | F05 passes stored, valid values; a wrong call is a bug and shows as a failed span |
| No matching asset | All zeros and an empty combined list | Throw | F05 only asks for a fund the user holds; zeros are the honest answer for an unknown pair |
| Observability | `StartServiceSpan("Investment", nameof(FundPositionService), "GetPosition", "FundPosition")`, `MarkSuccess` / `MarkFailed` and rethrow, as every Application service | — | `docs/rules/implementation.md` §Public service methods |

## 4. Component Overview

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Investment.Domain/Rules/FundPositionCalculator.cs` | New | Replay on a date | `FundPosition On(IEnumerable<Transaction> transactions, DateOnly date)`; record `FundPosition(decimal Quantity, decimal AverageCost, decimal SituationValue)` with `FundPosition.Empty` |
| `Financial.Investment.Application/Interfaces/IFundPositionService.cs` | New | Port for F05 | `FundPositionDTO GetPosition(string fundCnpj, string brokerName, int taxYear)` |
| `Financial.Investment.Application/DTOs/FundPositionDTO.cs` | New | Result | Records `FundPositionDTO(FundPositionOnDateDTO YearEnd, FundPositionOnDateDTO PreviousYearEnd, IReadOnlyList<string> CombinedAssets)` and `FundPositionOnDateDTO(DateOnly Date, decimal Quantity, decimal AverageCost, decimal SituationValue)` |
| `Financial.Investment.Application/Services/FundPositionService.cs` | New | Service | Finds the brokers by name in both scopes, the matching assets, their transactions; calls the calculator for 31/12 of the year and of the previous year; builds the combined list; span and log as §3 |
| `Financial.Investment.Application/DependencyInjection/InvestmentApplicationServiceCollectionExtensions.cs` | Modified | Registration | `IFundPositionService` → `FundPositionService`, singleton |
| `Financial.Investment.Domain/Entities/Transaction.cs` | Modified | Transaction | `IsOnOrBefore(DateOnly)`: the one cut-off check used by the replay and by the combined-assets rule |

Tests: `Tests/Financial.Investment.Domain.Tests/Rules/FundPositionCalculatorTests.cs`,
`Tests/Financial.Investment.Application.Tests/Services/FundPositionServiceTests.cs`,
`Tests/Financial.Api.Tests/Acceptance/FundPositionAcceptanceTests.cs` (which also proves the registration: it resolves
the service from the host's container; the Application layer has no DI test class). Six code files, three test files.

## 5. API Contracts

No endpoint and no OpenAPI change: the DTO is internal to the Investment context until F05 exposes its own response.

**Example** (`GetPosition("09.552.812/0001-14", "XPI", 2025)` for BTCI11, bought 06/03/2024 as 365 × 10,26 with
R$ 1,11 of fees):

```json
{
  "yearEnd": { "date": "2025-12-31", "quantity": 365, "averageCost": 10.26, "situationValue": 3744.90 },
  "previousYearEnd": { "date": "2024-12-31", "quantity": 365, "averageCost": 10.26, "situationValue": 3744.90 },
  "combinedAssets": ["BTCI11"]
}
```

| Case | Result |
|---|---|
| Fund sold in full during the year | `yearEnd` quantity, average and value 0; `previousYearEnd` as held |
| No asset with that CNPJ at that broker | Both positions zero; `combinedAssets` empty |
| Invalid fund CNPJ or blank broker | `ArgumentException`, span failed |

## 6. Data Model

No change. Reads `Asset.Cnpj`, `Asset.Ticker` and the asset's transactions (`Date`, `Type`, `Quantity`, `UnitPrice`)
from both broker scopes of `data-investment.json`.

## 7. Testing Strategy

| Test File | Type | Target |
|---|---|---|
| `Tests/Financial.Investment.Domain.Tests/Rules/FundPositionCalculatorTests.cs` | Unit | Replay rules |
| `Tests/Financial.Investment.Application.Tests/Services/FundPositionServiceTests.cs` | Unit (`StubInvestmentRepository`, `RecordingTelemetryTracer`) | Asset selection, combining, both dates, failure span |
| `Tests/Financial.Api.Tests/Acceptance/FundPositionAcceptanceTests.cs` | Integration (AC, host) | Criteria `-01` to `-06`: assets and transactions created through the API on the seeded test data (active and historic XPI), the service resolved from the host's container |

| Test Function | Description | Assertions |
|---|---|---|
| `FundPositionCalculatorTests.On_PurchaseWithFees_LeavesTheFeesOut` | 365 × 10,26 + 1,11 fees | Quantity 365, average 10,26, value 3.744,90 |
| `FundPositionCalculatorTests.On_TwoPurchases_WeightsTheAverage` | 10 × 100 and 30 × 120 | Average 115, value 4.600,00 |
| `FundPositionCalculatorTests.On_PartialSale_KeepsTheAverage` | Buy 10 × 100, sell 4 | Quantity 6, average 100, value 600,00 |
| `FundPositionCalculatorTests.On_FullSale_ReturnsZeros` | Buy then sell all before the date | All zero |
| `FundPositionCalculatorTests.On_BuyAfterAFullSale_StartsANewAverage` | Buy 10 × 100, sell 10, buy 5 × 80 | Average 80 |
| `FundPositionCalculatorTests.On_SaleLargerThanTheHolding_ResetsAndALaterPurchaseStartsAfresh` | Buy 10, sell 12, then buy 5 × 80 | Empty after the oversell; 5 at 80 after the rebuy |
| `FundPositionCalculatorTests.On_TransactionsAfterTheDate_AreIgnored` | Buy before, sell after 31/12 | Holds the pre-date position |
| `FundPositionCalculatorTests.On_SameDayBuyAndSell_AppliesTheBuyFirst` | Sell listed before buy on one day | Average from the buy; quantity net |
| `FundPositionCalculatorTests.On_OtherDecreases_ReduceTheQuantityAndKeepTheAverage` (theory) | `TransferOut`, `Redemption` | Quantity reduced, average kept |
| `FundPositionCalculatorTests.On_TypesWithoutQuantity_ChangeNothing` (theory) | `Fee`, `ReturnOfCapital` | Nothing changes |
| `FundPositionCalculatorTests.On_TransferIn_CountsAsAPurchaseAtItsUnitPrice` | Buy 10 × 100, transfer in 10 × 80 | Average 90 |
| `FundPositionCalculatorTests.On_ValueAtHalfACent_RoundsAwayFromZero` | Average with more than 2 decimals | Value rounded half away from zero |
| `FundPositionServiceTests.GetPosition_ActiveAndHistoricRecordsOfOneBroker_Combine` | Same CNPJ in active and historic `xpi` / `XPI`, purchases in two years | Summed quantity, weighted average, both tickers; the year end and the previous year end |
| `FundPositionServiceTests.GetPosition_AssetWithNoTransactionUpToTheYearEnd_IsNotCombined` | Second asset first bought next year | Combined list has the first only |
| `FundPositionServiceTests.GetPosition_OtherBrokerOrOtherCnpj_IsLeftOut` | Same CNPJ at another broker; other CNPJ at the broker | Not counted |
| `FundPositionServiceTests.GetPosition_FifoBroker_StillUsesTheAverageCost` | Broker set to FIFO | Average cost |
| `FundPositionServiceTests.GetPosition_NoMatchingAsset_ReturnsZeros` | Unknown CNPJ | Zeros, empty list |
| `FundPositionServiceTests.GetPosition_InvalidInput_ThrowsAndFailsTheSpan` (theory) | Bad CNPJ, blank broker | `ArgumentException`; `ShouldHaveFailedSpan<ArgumentException>("Investment.FundPositionService.GetPosition")` |
| `FundPositionAcceptanceTests.Btci11_2025` `[Trait AC -01]` | BTCI11 bought 06/03/2024 365 × 10,26 + 1,11 | 365, 10,26, 3.744,90 |
| `FundPositionAcceptanceTests.Hglg11_2025` `[Trait AC -02]` | HGLG11 13 × 163,89 in 2024; HGLG11-2 bought 2026 | 13, 163,89; combined `HGLG11` only |
| `FundPositionAcceptanceTests.FundSoldDuringTheYear` `[Trait AC -03]` | Bought 2024, sold all 2025 | 2025 zeros; 2024 non-zero |
| `FundPositionAcceptanceTests.SameCnpjAtTwoBrokers` `[Trait AC -04]` | One asset at XPI, one at another BRL broker | Two separate positions |
| `FundPositionAcceptanceTests.ActiveAndHistoricAtOneBroker` `[Trait AC -05]` | One asset archived into the historic XPI, one in the active XPI, both held on 31/12 | One position: summed quantity, weighted average, both tickers |
| `FundPositionAcceptanceTests.FeesAndFifoBroker` `[Trait AC -06]` | Purchase with fees at a broker set to FIFO | Average of the unit price |

`-NN` abbreviates `P73-F04-fund-position-on-31-12-NN`; every tag uses the full ID.

**Definition of Done checks:** `dotnet build`, `dotnet test` (non-Live) with coverage. No web, contract or data-file
change, so no browser check. The PRD's F04 boxes are ticked in this PR, in their own commit; `P73-CF-cross-feature-03`
stays open for F05.
