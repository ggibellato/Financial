# Spec: Workbook Grouped by Asset (API)

**Complexity:** simple

## 1. Technical Overview

**What:** `GET /api/v1/financial/tax-workbook` gains an `assets` list. Each item groups the workbook's entries that belong to one asset, carries the asset's identity (name, ticker, broker, portfolio, active or historic scope), six totals, and its entries in date order. The existing `entries`, `categoryTotals` and `calculationStatus` fields are unchanged.

**Why:** `TaxWorkbookEntryDTO` has no asset identity, so neither the web page nor the CSV can say which asset an event belongs to, and the page cannot be grouped. Totals are worked out in Application, next to the category totals, so the per-asset and per-category figures use one summing rule and the web layer stays free of business logic.

**Scope:**

*Included:*
- New `TaxWorkbookAssetDTO` and the `Assets` property on `TaxWorkbookDTO`
- Grouping, totals and ordering in `TaxWorkbookService.GetWorkbook`
- Regenerated OpenAPI snapshot and `Financial.Web/src/api/generated/openapi.ts`
- Unit and API acceptance tests

*Input contracts (Consumes):* none beyond the existing `IInvestmentRepository.GetInvestments()`.

*Output contract (Provides, consumed by F02):* `TaxWorkbookDTO.Assets` as described in §5.

*Excluded:*
- Any web change other than the regenerated `openapi.ts` and `assets: []` in the three web test fixtures that build a `TaxWorkbookDto` (the new field is required, so `tsc -b` rejects them otherwise). F02 adds the `TaxWorkbookAssetDto` alias in `types.ts` when it first uses it
- Removing the flat `Entries` list (F02)
- Removing `CalculationStatus`, `TaxRuleLabel` or the `TaxRule` entity (P51 clean-up, out of scope for P72)
- Domain and data file changes

## 2. Architecture Impact

| Layer | File | Change |
|---|---|---|
| Application | `Financial.Investment.Application/DTOs/TaxWorkbookAssetDTO.cs` | New |
| Application | `Financial.Investment.Application/DTOs/TaxWorkbookDTO.cs` | `Assets` property |
| Application | `Financial.Investment.Application/Services/TaxWorkbookService.cs` | Builds the asset groups |
| Presentation | `Tests/Financial.Api.Tests/Contract/openapi-v1.snapshot.json` | Regenerated |
| Web (generated) | `Financial.Web/src/api/generated/openapi.ts` | Regenerated |

`TaxWorkbookController`, `ITaxWorkbookService` and Domain are unchanged.

```mermaid
graph TD
    A["GET /tax-workbook"] --> B[TaxWorkbookController]
    B --> C["ITaxWorkbookService.GetWorkbook"]
    C --> D["IInvestmentRepository.GetInvestments"]
    C --> E["Entries (flat, unchanged)"]
    C --> F["CategoryTotals (unchanged)"]
    C --> G["Assets (new): group per Broker/Portfolio/Asset with scope"]
```

## 3. Technical Decisions

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|---|---|---|---|
| Where grouping lives | Inside `TaxWorkbookService.GetWorkbook`, in the same broker → portfolio → asset walk that already collects entries (a private `AssetLocation` record carries broker, portfolio, asset and scope); one private method builds an asset group | A separate builder class (like `BrokerBreakdownBuilder`), or a public `Investments` traversal shared with the Domain backfill rules | One more method in the service; the shared traversal touches Domain and three backfill rules, so it is a follow-up, not this PR |
| What identifies a group | The `Asset` instance reached through its `Broker` and `Portfolio` (one group per walked asset), labelled by `Asset.Name`, `Asset.Ticker`, `Broker.Name`, `Portfolio.Name`, plus `Scope` (`InvestmentScope`, string-serialised like `DataQualityReportDTOs`) | Grouping by ticker or name; names without scope | None: the same ticker at two brokers is two `Asset` instances. Scope is needed because XPI, FreeTrade and Trading 212 exist as both active and historic brokers in the user's data |
| Derived values | Not sent: event count and distinct categories come from `Entries` on the client | `EventCount` and `EventCategories` fields | The client does a `length` and a distinct; the contract has no field that can disagree with `Entries`, and no `string[]` stand-in for the enum (no list-of-enum converter exists) |
| How totals are summed | Reuse the existing `SumOrNull` over the group's entries | A second summing helper | None; both totals share one rule, so the cross-feature criterion holds by construction |
| Group ordering | `AssetName`, then `BrokerName`, then `PortfolioName`, each `StringComparer.CurrentCultureIgnoreCase` | Ordinal ordering | Follows `BrokerBreakdownBuilder` and `NavigationMapper`; display order then matches the Investment tree |
| Entry ordering inside a group | `Date`, then `EventCategory` enum order | Source record order | The flat `Entries` order stays as it is today (walk order) |
| Entries duplicated in `Entries` and `Assets[].Entries` during F01 | Accept: the same entry objects appear in both lists until F02 removes the flat list | Breaking change now, with the web change in the same PR | Larger payload for one release; keeps F01 inside the PR size limit and `main` deployable |
| Telemetry | No new span; grouping runs inside the existing `GetWorkbook` span | A child span for grouping | Pure in-memory work over the same data, nothing worth a span |
| DTO layout | No blank lines between properties, `required` on non-null members, `JsonStringEnumConverter` on the enum list, no XML-doc comments | Copying the blank-line layout of the existing tax DTOs | New file follows the dominant DTO convention; existing tax DTOs are left untouched |

## 4. Component Overview

**Backend:**

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Investment.Application/DTOs/TaxWorkbookAssetDTO.cs` | New | One asset's slice of a tax-year workbook | Identity fields and `Scope`, six nullable totals, ordered `Entries` |
| `Financial.Investment.Application/DTOs/TaxWorkbookDTO.cs` | Modified | Workbook response | Adds `required IReadOnlyList<TaxWorkbookAssetDTO> Assets` |
| `Financial.Investment.Application/Services/TaxWorkbookService.cs` | Modified | Assembles the workbook | Collects matching entries per asset during the walk; builds one group per asset with at least one entry; orders groups and entries; leaves flat entries, category totals and status unchanged |
| `Tests/Financial.Api.Tests/Contract/openapi-v1.snapshot.json` | Regenerated | API contract pin | New `TaxWorkbookAssetDTO` schema; `assets` on `TaxWorkbookDTO` |
| `Financial.Web/src/api/generated/openapi.ts` | Regenerated | Web types | Mirrors the snapshot (`npm run generate-api-types`) |

**Tests:**

| File Path | New/Modified |
|---|---|
| `Tests/Financial.Investment.Application.Tests/Services/TaxWorkbookServiceTests.cs` | Modified |
| `Tests/Financial.Api.Tests/Acceptance/TaxYearWorkbookAcceptanceTests.cs` | Modified |
| `Financial.Web/src/hooks/__tests__/useTaxWorkbook.test.ts`, `src/pages/__tests__/TaxPage.test.tsx`, `src/utils/__tests__/taxWorkbookCsv.test.ts` | Modified (fixtures gain `assets: []`) |

Total: 3 non-test code files, 9 files including tests and the snapshot (generated `openapi.ts` not counted), 12 with this PRD, spec and plan. Within the PR size limit.

**Database:** none. The data file is unchanged; no migration.

## 5. API Contracts

**Endpoint: Get tax-year workbook** (existing, response extended)
- **Method:** GET
- **Path:** `/api/v1/financial/tax-workbook`
- **Authentication:** none (single-user, same as every endpoint)

**Request (query, unchanged):**

| Field | Type | Required | Validation | Description |
|---|---|---|---|---|
| `jurisdiction` | `string` | Yes | `BR` or `UK` | Jurisdiction |
| `taxYear` | `string` | Yes | non-empty | `2024` (BR) or `2024/25` (UK) |

**Response (200), new fields only:**

| Field | Type | Description |
|---|---|---|
| `assets` | `TaxWorkbookAssetDTO[]` | One per asset with at least one active classification for the jurisdiction and tax year; empty when there are none |
| `assets[].assetName` | `string` | `Asset.Name` |
| `assets[].ticker` | `string` | `Asset.Ticker` (may equal the name, or be empty) |
| `assets[].brokerName` | `string` | Owning broker's name |
| `assets[].portfolioName` | `string` | Owning portfolio's name |
| `assets[].scope` | `"Active" \| "Historic"` | Tree the holding sits in |
| `assets[].totalProceeds` | `number \| null` | Sum of non-null entry values; null if all null |
| `assets[].totalCostBasis` | `number \| null` | Same rule |
| `assets[].totalGainLoss` | `number \| null` | Same rule |
| `assets[].totalGrossAmount` | `number \| null` | Same rule |
| `assets[].totalWithheldAmount` | `number \| null` | Same rule |
| `assets[].totalNetAmount` | `number \| null` | Same rule |
| `assets[].entries` | `TaxWorkbookEntryDTO[]` | The group's entries, ordered by date, then category; same shape as the flat `entries` items |

**Response example (abridged):**
```json
{
  "jurisdiction": "BR",
  "taxYear": "2026",
  "entries": [ "…unchanged…" ],
  "categoryTotals": [ "…unchanged…" ],
  "calculationStatus": "Incomplete",
  "assets": [
    {
      "assetName": "Asset A",
      "ticker": "AAA",
      "brokerName": "XPI",
      "portfolioName": "Default",
      "scope": "Active",
      "totalProceeds": 1000.00,
      "totalCostBasis": 600.00,
      "totalGainLoss": 400.00,
      "totalGrossAmount": 150.00,
      "totalWithheldAmount": 15.00,
      "totalNetAmount": 135.00,
      "entries": [
        {
          "id": "8f0c…",
          "date": "2026-01-01T00:00:00",
          "eventCategory": "Dividend",
          "proceeds": null,
          "costBasis": null,
          "gainLoss": null,
          "grossAmount": 100.00,
          "withheldAmount": 10.00,
          "netAmount": 90.00,
          "calculationStatus": "Incomplete",
          "evidenceReference": "2b1e…",
          "taxRuleLabel": null
        }
      ]
    }
  ]
}
```

**Error codes (unchanged):**

| Condition | HTTP Status | Description |
|---|---|---|
| Unknown `jurisdiction` | 400 | `ArgumentException` mapped by the existing filter |
| Missing `taxYear` | 400 | `RequiredValueValidator` |

**Error handling notes:**
- A classification whose source record no longer exists keeps today's default date and is grouped under its asset like any other entry; no new failure path.
- An asset with classifications only in other jurisdictions or years, or only `Superseded` ones, produces no group.

## 6. Data Model

No persisted change. `TaxWorkbookAssetDTO` is a read model built from `Broker`, `Portfolio`, `Asset` and `TaxClassification` already loaded by the repository.

## 7. Testing Strategy

Test levels follow the `testing-guide-Financial` skill: service behaviour as `Unit` tests with `StubInvestmentRepository` and Domain builders (`Asset.Create`, `Broker.Create`, `AddCredit`, `RecordTransaction`); the HTTP contract as `Integration` acceptance tests on `ApiEndpointTests`, tagged with `[Trait("AC", …)]`. The contract snapshot is covered by the existing `OpenApiContractTests` after regeneration.

| Test File | Test Type | Target |
|---|---|---|
| `Tests/Financial.Investment.Application.Tests/Services/TaxWorkbookServiceTests.cs` | Unit | `TaxWorkbookService.GetWorkbook` grouping |
| `Tests/Financial.Api.Tests/Acceptance/TaxYearWorkbookAcceptanceTests.cs` | Integration | `GET /tax-workbook` response |
| `Tests/Financial.Api.Tests/OpenApiContractTests.cs` (existing, unchanged) | Integration | Snapshot matches |

**Unit tests (`TaxWorkbookServiceTests`):**

| Test Function | Description | Assertions |
|---|---|---|
| `GetWorkbook_GroupsEntriesByAsset_WithIdentity` | Two assets with credits in the year | Two groups; each carries its own asset name, ticker, broker name, portfolio name, `Active` scope and its entries |
| `GetWorkbook_AssetWithoutMatchingClassifications_HasNoGroup` | One asset with a credit in another year or jurisdiction, one with a superseded sale | No group for either |
| `GetWorkbook_AssetTotals_SumNonNullValues_AndAreNullWhenAllNull` | Dividends and a sale on one asset; dividends only on another | Six totals equal the sums; proceeds/cost/gain null on the dividend-only asset |
| `GetWorkbook_AssetGroups_OrderedByAssetBrokerPortfolio_IgnoringCase` | Names differing only in case and assets tied on name across brokers and portfolios | Expected order; ties broken by broker, then portfolio |
| `GetWorkbook_GroupEntries_OrderedByDateThenCategory` | Credits added out of date order, two on the same date with different categories | Entries in date order, same-date by enum order |
| `GetWorkbook_SameTickerAtTwoBrokers_ProducesTwoGroups` | One ticker held at two brokers | Two groups with different `BrokerName` |
| `GetWorkbook_HoldingAtAHistoricBroker_IsIncluded` (existing) | Extend | One group for the historic asset, scope `Historic` |
| `GetWorkbook_AssetTotals_MatchCategoryTotals` | Mixed events over several assets | For each of the six columns, the sum over groups equals the sum over category totals (cross-feature criterion) |
| `GetWorkbook_NoMatchingClassifications_ReturnsEmptyEntriesAndNullStatus` (existing) | Extend | `Assets` is empty |

Existing tests on flat `Entries`, `CategoryTotals` and aggregate status stay unchanged and must still pass (criterion 07).

**Acceptance tests (`TaxYearWorkbookAcceptanceTests`):**

| Test Function | AC traits | Assertions |
|---|---|---|
| `Workbook_GroupsRecordedCreditsUnderTheirAsset` | `P72-F01-workbook-grouped-by-asset-01`, `-02`, `-03`, `-04` | Two dividends posted out of date order on the seeded asset produce one group with that asset, ticker, broker, portfolio and `Active` scope, summed gross, null proceeds, entries in date order |
| `Workbook_TotalsMultipleEntriesOfTheSameCategory` (existing) | adds `P72-F01-workbook-grouped-by-asset-07` | The flat `entries` still list both dividends next to the unchanged category total |

Criteria `-05` (same ticker at two brokers) and `-06` (historic broker) are covered by the unit tests above; the acceptance seed has one broker, and adding a second only for these would duplicate the unit coverage.

**Cross-feature criterion `P72-CF-cross-feature-01`:** proven at Application level by `GetWorkbook_AssetTotals_MatchCategoryTotals`; F02 shows those figures unchanged.

**Mutation testing:** the ordering tie-breaks, case-insensitive comparison, the null-when-all-null rule and the "no group without entries" rule each have a dedicated test (the asset and portfolio comparers were checked by hand: switching either to ordinal fails a test), so the nightly Stryker run on Investment.Application has a killing test for each.
