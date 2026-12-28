# Technical Spec: P78-F05 Suggested Values from Investment Brokers

Complexity: medium (a second kind of link on an existing entity, one query in Investment, one port and adapter, one new read endpoint, changes to one dialog), over all layers and both contexts.

## 1. Technical Overview

**What:** An asset line can point to portfolios of an Investment broker instead of a CashFlow account. While a record is filled in, the page shows what those portfolios were worth on the record's date.

**Why:** The app already holds the transactions and prices; today the user opens each broker's site and copies the total.

**Included:** the rule for what an asset was worth on a past date; the Investment query; the CashFlow port and its adapter; the link in the file, the API and the line dialog; the broker suggestions and their reasons; tests; docs.

**Excluded:** fetching prices. Uninvested money at a broker, which the app doesn't have. Any change to F04's record page, which shows broker suggestions as it is. Any matching of brokers by a line's name.

**Consumes:** F02's records (date), F04's link and suggestion shape. **Provides:** nothing to a later feature.

**Decisions taken with the user (2026-12-28):** the user ticks portfolios of one broker, with no separate link to the whole broker; nothing held gives a reason, never 0; old prices are used and their date is shown when more than 7 days old; no separate message for unreadable Investment data; one PR with no file limit.

## 2. Architecture Impact

Both contexts, the API host and the web app. No new package, no configuration, no data migration.

```mermaid
graph TD
    A["AssetLineFormDialog"] --> B["AssetLinesController"]
    C["AssetRecordForm (unchanged)"] --> D["AssetRecordsController"]
    B --> E["AssetLineService"]
    D --> F["AssetSuggestionService"]
    E --> G["AssetLine.SourceBroker (CashFlow.Domain)"]
    E --> H["IBrokerHoldingsReader (CashFlow.Application)"]
    F --> H
    I["BrokerHoldingsReader (Financial.Api adapter)"] -. implements .-> H
    I --> J["IBrokerHoldingsQueryService (Investment.Application)"]
    J --> K["ValuationRules, Asset (Investment.Domain)"]
```

## 3. Technical Decisions

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|----------|----------------|----------------------|-----------|
| The link | `AssetLine.SourceBroker`, a value object with the broker's name and its portfolio names | Ids | Brokers and portfolios have no id. After a rename the user links the line again; the line says why |
| One source | `AssetLine` refuses an account and a broker together, and a broker link without portfolios | Two services checking it | The rule holds however the line is created |
| Broker checks | `AssetLineService` checks through the port only what is new in the link: broker, portfolio, currency | Check the whole link on every save | A line whose broker was renamed can still be renamed, noted or deactivated |
| Currency | Only a broker's records in the line's currency count, in the list, the checks and the value | The Active record's currency for both | A broker's Active and Historic records can have different currencies, and adding them up would be wrong |
| Held on a date | New `ValuationRules.IsHeldOn(asset, date)`: units not zero, or for a balance asset money still invested on that date | `ValueOn` alone | `ValueOn` can leave a remainder when a withdrawal differs from the last balance entry |
| A balance asset without transactions | Held once it has a balance entry | Not held | Broker totals already count it |
| A price in another currency | Counts as no price | Convert it | Every stored price is in the broker's currency today; conversion is out of scope |
| Historic portfolios | Listed too, with "(historic)" when the name exists only there | Active only | They matter for a past date, when an asset closed since then was still held |
| "4 of 5 portfolios" | Counts only portfolios that held something on the date | Count every portfolio | An empty or old portfolio doesn't raise a false alarm |
| Where reasons are written | In `AssetSuggestionService`; the port returns facts | Text from Investment | The wording stays with F04's |
| The broker list | `GET asset-lines/brokers`, through the same port | The web joins `/brokers` and `/portfolios` | One rule decides both what is offered and what is accepted |

## 4. Component Overview

**Investment**

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `src/Financial.Investment.Domain/Rules/ValuationRules.cs` | Modified | `IsHeldOn` for both kinds of asset |
| `src/Financial.Investment.Domain/Rules/ValueOnDateCalculator.cs` | New | The value of assets on a date, the oldest price used, and the assets without one |
| `src/Financial.Investment.Application/DTOs/BrokerHoldingsOnDateDTOs.cs` | New | Brokers with currency and portfolios; the value on a date with what is needed for the reasons |
| `src/Financial.Investment.Application/Interfaces/IBrokerHoldingsQueryService.cs`, `Services/BrokerHoldingsQueryService.cs` | New | The two queries, over Active and Historic records; saves nothing |
| `src/Financial.Investment.Application/DependencyInjection/InvestmentApplicationServiceCollectionExtensions.cs` | Modified | Registration |

**CashFlow**

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `src/Financial.CashFlow.Domain/ValueObjects/BrokerPortfolios.cs` | New | Broker name and at least one portfolio name, no repeats |
| `src/Financial.CashFlow.Domain/Entities/AssetLine.cs`, `CashFlowData.cs` | Modified | `SourceBroker`; one source per line |
| `src/Financial.CashFlow.Application/Interfaces/IBrokerHoldingsReader.cs`, `Models/InvestmentBroker.cs`, `Models/BrokerHoldings.cs`, `Models/BrokerLinkStatus.cs` | New | The port, its models, and whether a link is still valid |
| `src/Financial.CashFlow.Application/DTOs/AssetLineDTO.cs`, `AssetLineCreateDTO.cs`, `AssetLineUpdateDTO.cs` | Modified | `sourceBroker`, optional |
| `src/Financial.CashFlow.Application/DTOs/AssetLineBrokerDTO.cs`, `AssetLineBrokerPortfolioDTO.cs`, `AssetLineSourceBrokerDTO.cs` | New | The list for the dialog; the link |
| `src/Financial.CashFlow.Application/Services/AssetLineService.cs`, `Interfaces/IAssetLineService.cs` | Modified | Set and clear the link, check what is new in it, list the brokers |
| `src/Financial.CashFlow.Application/Validation/SourceBrokerResolver.cs` | New | Checks only what is new in a link |
| `src/Financial.CashFlow.Application/Services/AssetSuggestionService.cs` | Modified | A suggestion or a reason for each broker line |
| `src/Financial.CashFlow.Application/Services/AssetSuggestionText.cs` | New | The texts of the suggestions and reasons |
| `src/Financial.CashFlow.Application/Interfaces/ICashFlowRepository.cs`, `src/Financial.CashFlow.Infrastructure/Repositories/CashFlowJsonRepository.cs` | Modified | The optional broker on update |
| `src/Financial.CashFlow.Infrastructure/Persistence/CashFlowTypeInfoResolver.cs` | Modified | Reads and writes the link, left out when there is none |

**API** (`src/Financial.Api/`): `Adapters/BrokerHoldingsReader.cs`, new, translation only; `Program.cs` and `Controllers/AssetLinesController.cs`, modified.

**Web** (`src/Financial.Web/src/`)

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `api/financialApiClient.ts`, `api/types.ts` | Modified | One call and its types |
| `utils/assetLineSources.ts` | Modified | The accounts and brokers a line in a currency can link to, with what no longer exists |
| `hooks/useAssetLines.ts` | Modified | Loads the brokers with the lines and accounts |
| `hooks/useAssetLineSource.ts` | New | What is chosen, what is ticked, and the link to save |
| `components/AssetSourceFields.tsx` | New | "Suggest value from" with its two groups, and the portfolio checkboxes |
| `components/CheckboxGroupField.tsx` | New | A labelled group of checkboxes with a hint and an error, taken from the currencies of the account dialog |
| `components/AccountFormDialog.tsx` | Modified | Uses it |
| `components/AssetLineFormDialog.tsx`, `pages/AssetLinesPage.tsx` | Modified | Use it; Deactivate keeps the link |

**Other files:** `StubCashFlowRepository`, a new `StubBrokerHoldingsReader`, `src/test/assetLine.ts`, `stryker.components.config.json`, the OpenAPI snapshot and `openapi.ts` (generated), `docs/baseline/06-api.md`, `09-domain-investment.md` and `10-domain-cashflow.md`.

### Line dialog

- "Suggest value from" stays where it is: "None", then the groups "Accounts" and "Brokers". A group with nothing in it is left out, and the field is hidden when both are.
- Choosing a broker shows "Portfolios" below it, a labelled group of checkboxes, all ticked. The portfolios follow the broker's order, Active first.
- With none ticked, saving shows "Choose at least one portfolio." on the group.
- A linked broker that no longer exists, or isn't in the currency any more, stays selected, marked "(no longer exists)" or "(not in BRL)". A linked portfolio that no longer exists stays ticked, marked "(no longer exists)"; once unticked and saved, it is gone.
- Changing the line's currency drops a broker that isn't in it, as for an account.

### Record page

Nothing changes in its components. A suggestion reads "Suggested: **R$ 12,345.67** — XPI holdings (4 of 5 portfolios) on 1 Jan 2027, oldest price 17 Dec 2026".

| State | Behaviour |
|-------|-----------|
| Loading, failed request, date changed, saving | As F04 |
| Brokers can't be loaded in Asset lines | The page's load error with Try again, as for the accounts, so a save can't lose a link |

## 5. API Contracts

Base path `/api/v1/financial`.

`AssetLineDTO`, `AssetLineCreateDTO` and `AssetLineUpdateDTO` gain `sourceBroker`, or null. An update without it removes the link.

```json
{ "name": "XP Investimento", "section": "Brazil", "currency": "BRL", "isActive": true, "sourceAccountId": null, "sourceBroker": { "name": "XPI", "portfolios": ["FII", "Acoes"] } }
```

| Method and path | Success | Errors |
|---|---|---|
| `GET asset-lines/brokers` | 200, one entry per broker name and currency | None of its own |
| `GET asset-records/suggestions?date=2027-01-01` | 200, now with broker lines; same shape | 400 for a missing or invalid date |

```json
[
  { "name": "XPI", "currency": "BRL", "portfolios": [ { "name": "FII", "isHistoric": false }, { "name": "Fundo", "isHistoric": true } ] }
]
```

**Reasons** (shown after "No suggestion: ")

| Case, in this order | Reason |
|---|---|
| No broker with that name | XPI no longer exists. |
| No record of it in the line's currency | XPI isn't in BRL. |
| A chosen portfolio is missing | XPI's portfolio Renda Fixa no longer exists. |
| The chosen portfolios held nothing | XPI held nothing on 1 Jan 2027. |
| The same, while other portfolios did | XPI's chosen portfolios held nothing on 1 Jan 2027. |
| One held asset without a price | no price for KLBN4 on or before 1 Jan 2027. |
| Several | no price for KLBN4 and 2 others on or before 1 Jan 2027. |

**Error messages** (all 400)

| Case | Message |
|------|---------|
| Unknown broker, when new in the link | Broker 'X' is not recognized. |
| Unknown portfolio, when new in the link | XPI has no portfolio 'X'. |
| Another currency, when the broker or the currency changed | XPI isn't in GBP. |
| No portfolio | Choose at least one portfolio. |
| Account and broker together | A line can have only one source. |

## 6. Data Model

An asset line in the CashFlow data file gains an optional key, written only when the line is linked to a broker:

```json
{ "Id": "660e8400-e29b-41d4-a716-446655440001", "Name": "XP Investimento", "Section": "Brazil", "Currency": "BRL", "IsActive": true, "SourceBroker": { "Name": "XPI", "Portfolios": ["FII", "Acoes"] } }
```

- The names are not checked when the file loads, because the Investment file is a separate one.
- A file without the key loads as before. No data-file version change. The Investment file doesn't change.
- **Going back to an older version:** it ignores the key when it loads and drops it on its next save.

## 7. Testing Strategy

Criteria are the PRD's `P78-F05-suggested-values-from-investment-brokers-NN`.

| Test file | Level | Tests | Criteria |
|---|---|---|---|
| `Financial.Investment.Domain.Tests/Rules/ValuationRulesTests.cs` | Unit | `IsHeldOn`: before the purchase, on the day, after a full sale; balance asset before the deposit, after a full withdrawal that differs from the last entry, with an entry and no transactions | 02 |
| `Financial.Investment.Domain.Tests/Rules/ValueOnDateCalculatorTests.cs` | Unit | The sum and the oldest price date; no assets; assets without a price, one in another currency included | 02, 03, 09 |
| `Financial.Investment.Application.Tests/Services/BrokerHoldingsQueryServiceTests.cs` | Unit | Only the chosen portfolios; Active and Historic together; units and balance assets; later transactions and prices left out; an asset without a price; oldest price; portfolios that held something; records in another currency left out; nothing saved; failed span | 01, 02, 03, 07, 08, 09 |
| `Financial.CashFlow.Domain.Tests/ValueObjects/BrokerPortfoliosTests.cs`, `Entities/AssetLineTests.cs` | Unit | No portfolio refused; repeats dropped; account and broker together refused; a refused update changes nothing | 01 |
| `Financial.CashFlow.Application.Tests/Services/AssetLineServiceTests.cs` | Unit | Link created, returned, changed and removed; each refusal; a line with a missing broker or portfolio renamed and deactivated with its link kept; the broker list | 01, 06 |
| `Financial.CashFlow.Application.Tests/Services/AssetSuggestionServiceTests.cs` | Unit | Value rounded to cents; the text with and without portfolios left out and old price, 7 and 8 days; every reason in section 5; account lines unchanged | 02, 03, 06 to 09 |
| `Financial.CashFlow.Infrastructure.Tests/Persistence/CashFlowDataConverterTests.cs` | Unit | The link loads and saves; no key without one | 01 |
| `Financial.Api.Tests/AssetSuggestionsEndpointsTests.cs` | Integration | Through the real adapter: the value on the record's date, following a changed date; portfolio renamed; both files unchanged by the request | 02, 06, CF-04 |
| `Financial.Api.Tests/AssetLinesEndpointsTests.cs` | Integration | The broker list; a line linked and read back | 01 |
| `Financial.Api.Tests/ProgramWiringTests.cs`, `Financial.Architecture.Tests/BoundedContextIsolationTests.cs` | Integration, Unit | The adapter is the one in `Financial.Api`; the contexts stay apart | 05 |
| `Financial.Api.Tests` contract test | Integration | The regenerated OpenAPI snapshot | |
| `src/utils/__tests__/assetLineSources.test.ts` | Web | What is offered per currency; missing broker and portfolio kept | 01, 06 |
| `src/hooks/__tests__/useAssetLines.test.ts` | Web | Brokers loaded with the lines; a failure is the page's load error | 01 |
| `src/hooks/__tests__/useAssetLineSource.test.ts` | Web | Starts from the saved link; the order of the portfolios; all ticked on choosing again | 01 |
| `src/components/__tests__/AssetLineFormDialog.test.tsx` | Web | Both groups; shown for BRL; all ticked on choosing; none ticked refused; markers; currency change drops the broker | 01, 06 |
| `src/pages/__tests__/AssetLinesPage.test.tsx` | Web | Deactivate keeps the broker link | 06 |
| `src/pages/__tests__/AssetRecordsPage.test.tsx` | Web | A broker suggestion in the same place, with the same "Use"; a reason; a failed request blocks neither typing nor saving | 04, 06, CF-04 |

**Not a named test:** the UI review checklist on the line dialog and the record form, at desktop and mobile widths; one run of the local app on a copy of the data, on ports 5205 and 5195, comparing a broker's suggestion for today with its total on the Investments pages.
