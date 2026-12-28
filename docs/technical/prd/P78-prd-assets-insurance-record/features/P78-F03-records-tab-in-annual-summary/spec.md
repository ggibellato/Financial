# Technical Spec: P78-F03 Records Tab in Annual Summary

Complexity: medium (one Domain rule, one read endpoint, one tab with its own data), over Domain, Application, API and web.

## 1. Technical Overview

**What:** A fourth tab in Annual summary, "Assets and insurance". It shows the asset records from the selected year back side by side: the value of each line, the total of each totalled section, and the change against the previous record.

**Why:** It is the view that the spreadsheet gives today. Totals exist per record since F02; nothing compares one record with another.

**Included:** the change rule; a read endpoint by year; the tab with its own loading, error and empty states; tests; docs.

**Excluded:** changing records (the tab is read-only; F02's page does it), charts, a total across sections, currency conversion.

**Consumes:** F01's lines (name, section, currency, note, order, active or not) and F02's records (date, value or no value per line, total per totalled section). **Provides:** nothing to another feature; the user checks the imported records of F06 on it.

**Decisions taken with the user (2026-12-28):** the tab follows the page's Year, that year included, as Historic summary average does; it loads its own data, only once opened, so a failure on either side doesn't hide the other; the oldest record has no Change column; one PR for the whole feature, over the 8 code file limit.

## 2. Architecture Impact

CashFlow, the Annual summary controller and page. No Investment change, no storage change, no new package, no configuration.

```mermaid
graph TD
    A["AnnualSummaryPage.tsx"] --> B["AssetRecordsTab.tsx"]
    B --> C["useAssetRecordComparison.ts"]
    C --> D["financialApiClient.ts"]
    D --> E["AnnualSummaryController"]
    E --> F["AssetRecordComparisonService"]
    F --> G["AssetFigures, AssetRecordLines, AssetSectionTotals (Domain)"]
    F --> H["ICashFlowRepository"]
```

## 3. Technical Decisions

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|----------|----------------|----------------------|-----------|
| Change rule | One Domain rule turns a row's amounts, newest first, into figures: each amount with its change against the next older one | A percentage function, with the service choosing the pairs | Which record is "previous" is part of the rule, and lines and totals get it from one place |
| Unit and rounding | A percentage rounded to one decimal, away from zero | The raw fraction, rounded on the page | The PRD fixes one decimal; the page only formats it. The field is named `changePercent` |
| Where it runs | A new service, `AssetRecordComparisonService` | A method on `AssetRecordService` | That service manages records; this one is a yearly report, like its siblings on the same controller. F04 changes the other service at the same time |
| Shape of the answer | Rows with one figure per record, in the order of the record list | Records with their lines inside | The table is drawn by row, as with the monthly values of the other tabs |
| Two empty states | `hasLaterRecords` tells whether a record exists after the year | A second request to `asset-records` | One request, and the filter stays on the server |
| Loading | The tab component owns the request and is on the page only while it is open | A request in `useAnnualSummary` | Each opening loads again, so a record saved in between shows |

## 4. Component Overview

| File Path | New/Modified | Key Responsibilities |
|-----------|--------------|---------------------|
| `src/Financial.CashFlow.Domain/Rules/AssetFigures.cs` | New | Amounts, newest first, to figures: amount and change |
| `src/Financial.CashFlow.Application/DTOs/AssetRecordComparisonDTO.cs`, `AssetComparisonLineDTO.cs`, `AssetComparisonTotalDTO.cs`, `AssetFigureDTO.cs` | New | Wire shapes in section 5 |
| `src/Financial.CashFlow.Application/Interfaces/IAssetRecordComparisonService.cs`, `Services/AssetRecordComparisonService.cs` | New | The year filter, the lines to show (`AssetRecordLines.Of` with the shown records), the totals (`AssetSectionTotals`), with the standard span and log shape |
| `src/Financial.CashFlow.Application/DependencyInjection/CashFlowApplicationServiceCollectionExtensions.cs` | Modified | Registration |
| `src/Financial.Api/Controllers/AnnualSummaryController.cs` | Modified | The endpoint |
| `src/Financial.Web/src/api/financialApiClient.ts`, `api/types.ts` | Modified | One call and its types |
| `src/Financial.Web/src/hooks/useAssetRecordComparison.ts` | New | Loads the comparison for a year, on `useAsyncResource` |
| `src/Financial.Web/src/components/AssetRecordsTab.tsx`, `AssetRecordsTab.css` | New | The states and the table |
| `src/Financial.Web/src/pages/AnnualSummaryPage.tsx` | Modified | The fourth tab, outside the shared loading and error of the other three |

**Other files:** `stryker.components.config.json` (the tab), a comparison builder in `src/test/assetRecord.ts`, the OpenAPI snapshot and `openapi.ts` (generated), `docs/baseline/06-api.md` and `10-domain-cashflow.md`.

### Tab behaviour

- **Columns:** the line's name, whose header "Line" only a screen reader hears, then for each record its amount and its change under one centred date ("1 Jan 2027"), then "Note" when any line has one. The oldest record has only its amount. A vertical bar separates the records. No header shows "Change", but a screen reader hears "1 Jan 2027, amount and change"; on a phone card the label does ("Change, 1 Jan 2027").
- **Sections:** each is a table of its own, with its title above it, its own header row and clear space before the next one. The columns line up across the tables. A section without lines is left out.
- **Rows:** the section's lines in order, and "Total Brazil" or "Total United Kingdom" at the end.
- **Currency:** in the title, "Brazil (BRL)". Life insurance has two currencies, so its lines carry theirs: "Cover (GBP)".
- **Line name:** cut to one line with a tooltip; an inactive line is marked "(inactive)", as on the record form; the currency and that mark follow the name and are never cut.
- **Note:** in the last column, on one line and never cut, so the user scrolls sideways to read it. A phone card wraps it.
- **Values:** money with two decimals, changes with one and a percent sign, right-aligned. A fall has a minus sign and no colour. No value is a dash read as "No value", a section without values "No values". A change that shows as 0.0%, and one that can't be worked out, is left empty to keep the table clear; screen readers hear "No change" or "Change not available", and a phone card leaves it out.
- **Scrolling:** the tables scroll together in one area, which can take the focus so the arrow keys work. The titles and the name column stay in view sideways, and a table's header while its rows are. Under 600px each row is a card.

| State | Behaviour |
|-------|-----------|
| Loading, load error | `LoadingState`, then `ErrorState` with Try again, in the tab's panel. The Year box and the other tabs keep working |
| No record at all | "No records yet. Add one in Assets and insurance.", with the link |
| Every record is later than the year | "There are no records up to this year." |

There is no form, so validation, saving and unsaved changes don't apply. The rows have a fixed order, like the lines of a record, so the headers don't sort.

## 5. API Contracts

`GET /api/v1/financial/annual-summary/{year}/asset-records`: 200 with the comparison. It saves nothing. No other error than the shared ones.

```json
{
  "records": [
    { "id": "770e8400-e29b-41d4-a716-446655440002", "date": "2027-01-01" },
    { "id": "770e8400-e29b-41d4-a716-446655440001", "date": "2026-07-01" }
  ],
  "lines": [
    {
      "assetLineId": "660e8400-e29b-41d4-a716-446655440001", "name": "Chip", "section": "UnitedKingdom", "currency": "GBP", "note": "Two ISA accounts", "isActive": true,
      "figures": [ { "amount": 110.00, "changePercent": 10.0 }, { "amount": 100.00, "changePercent": null } ]
    }
  ],
  "totals": [
    { "section": "Brazil", "currency": "BRL", "figures": [ { "amount": null, "changePercent": null }, { "amount": null, "changePercent": null } ] },
    { "section": "UnitedKingdom", "currency": "GBP", "figures": [ { "amount": 110.00, "changePercent": 10.0 }, { "amount": 100.00, "changePercent": null } ] }
  ],
  "hasLaterRecords": false
}
```

- `records` is newest first; the figures of every line and total follow the same order.
- `lines` has the active lines and the lines with a value in a returned record, by section and then in their order.
- `changePercent` = (amount ÷ previous amount − 1) × 100, one decimal. It is null for the oldest record, when either amount is missing, and when the previous one is zero or negative. A fall to zero is −100.
- With no record up to the year, `records` and `totals` are empty.

## 6. Data Model

No change. Totals and changes are computed on each request and never stored.

## 7. Testing Strategy

Criteria are the PRD's `P78-F03-records-tab-in-annual-summary-NN`.

| Test file | Level | Tests | Criteria |
|---|---|---|---|
| `Financial.CashFlow.Domain.Tests/Rules/AssetFiguresTests.cs` | Unit | Rise and fall; compared with the next older one only; oldest has none; missing, zero and negative previous; missing amount; fall to zero and below; rounding | 04, 05 |
| `Financial.CashFlow.Application.Tests/Services/AssetRecordComparisonServiceTests.cs` | Unit | Year included, later ones left out, newest first; lines by section, inactive ones only with a value in a shown record; every line field; totals without Life insurance; later records flagged; nothing saved; span and log on success and failure | 01 to 05 |
| `Financial.Api.Tests/AnnualSummaryEndpointsTests.cs` | Integration | Saved records come back as columns with totals and changes; a year before them; no records; the data file holds no percentage or total | 01, 03 to 06, CF-02 |
| `Financial.Api.Tests` contract test | Integration | The regenerated OpenAPI snapshot | |
| `src/api/__tests__/financialApiClient.test.ts` | Web | Path of the call | |
| `src/hooks/__tests__/useAssetRecordComparison.test.ts` | Web | Loads for the year, again for another year, error and retry | 08 |
| `src/components/__tests__/AssetRecordsTab.test.tsx` | Web | Headers, sections, order, currencies, totals, changes, minus sign, alignment, dashes with their names, inactive mark, note from the keyboard, every state | 01 to 05, 07, 08 |
| `src/pages/__tests__/AnnualSummaryPage.test.tsx` | Web | The tab is last; no request before it is opened; shown when the other tabs' data fails; follows the Year box | 01, 08 |

**Not a named test:** the UI review checklist on the tab at desktop and phone widths, light and dark, and one run of the local app on a copy of the data: a record saved on the Assets and insurance page appears on the tab (CF-02).

**Cross-feature criteria** that name F03: CF-02 is proved here. CF-05 is a recorded check, not a named test: the real workbook imported into a copy of the data, and the tab compared with its total rows.

## Assumptions to review

- A line that is active but has no value in the shown records still has a row, all dashes, as the PRD says.
- A rise has no plus sign.
