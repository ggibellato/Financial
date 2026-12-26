# Tax Page by Asset

## 1. Executive Summary

Tax Page by Asset changes the Tax page from one row per event to one row per asset for the chosen jurisdiction and tax year. Each asset row shows that asset's totals for the year, and expanding it shows the asset's events. The category totals move to the top of the page, because those are the figures the user copies into the IRPF or the UK self-assessment.

Today the page lists every classified event (sales and income credits) for the tax year as its own row: 252 rows for BR 2024 and 351 rows for UK 2023/24 in the user's data. No row says which asset it belongs to, and the Evidence column shows an internal ID. The user cannot tell what the list is for, or whether it asks for any action. It is a read-only report and needs no action.

The change touches the Investment Application layer (the workbook gains per-asset groups), the API contract, and `Financial.Web` (the Tax page and its CSV export). No Domain or data file changes.

## 2. Problem and Opportunity

### The Problem

**The list is too long to read**
- One row per event: every monthly dividend of every asset is its own row. BR 2024 has 252 rows over 36 assets; UK 2023/24 has 351 rows over 76 assets.
- Finding how much one asset paid in 2024 means scanning the whole year and adding rows by hand.

**Rows don't say which asset they belong to**
- `TaxWorkbookEntryDTO` carries date, category, amounts and the source record's ID, but no asset name, ticker or broker.
- The CSV export has the same gap, so an accountant receiving it cannot tell the events apart either.

**The page reads as a to-do list**
- The Evidence column shows a GUID with no meaning to a person.
- Nothing on the page says it is a reference report. With hundreds of rows, it looks like work waiting to be done.

### The Opportunity

- **One row per asset:** the year collapses to as many rows as assets with tax events (about 36 instead of 252 for BR 2024), each with its totals for the year.
- **Detail on demand:** expanding an asset shows its events for the year, with the same columns as today.
- **Filing figures first:** the category totals sit at the top, where the user looks when filling in a declaration.
- **Clear purpose:** a one-line description says the page is a reference for filing, and the meaningless ID leaves the screen.

## 3. Target Audience

### Primary Users

**Investor filing two declarations (single user)**
- Files the Brazilian IRPF for calendar-year BR events and the UK self-assessment for April-to-April UK events
- Fills in the declarations elsewhere, or hands a CSV to an accountant
- Wants each asset's yearly income and gain/loss, then the detail when a figure looks wrong

## 4. Objectives

### Product Objectives
- **Group** the tax year's events by asset, with per-asset totals and an event count
- **Reveal** an asset's events in place, on demand
- **Lead** with the category totals
- **Identify** every event's asset on screen and in the CSV
- **Explain** that the page is a filing reference that needs no action

### Success Metrics

| Objective | Metric | Measurement |
|---|---|---|
| Group | BR 2024 in the user's data opens with 36 asset rows (one per asset with an event), not 252 event rows | Manual check on a copy of the data + Application tests |
| Group | Each asset row's totals equal the sum of its events' amounts, per column | Application tests |
| Reveal | Expanding an asset shows exactly its events for the year, ordered by date | Web tests |
| Identify | Every CSV row carries the asset name, ticker and broker | Web tests |
| Explain | The page states it is a filing reference, and no GUID is shown on screen | Web tests |

## 5. User Stories

### F01. Workbook Grouped by Asset (API)
- As the user, I want the workbook to group events by asset so that the page can show one row per asset
- As the user, I want each asset's yearly totals worked out by the backend so that the figures match the category totals exactly

### F02. Tax Page by Asset (Web)
- As the user, I want one row per asset with its totals for the year so that I can read the year at a glance
- As the user, I want to expand an asset to see its events so that I can check a figure without leaving the page
- As the user, I want the category totals at the top so that the figures I copy into a declaration are the first thing I see
- As the user, I want to open an asset's holding from its row so that I can look at the source transactions or credits
- As the user, I want the CSV to name each event's asset so that an accountant can read it without me

## 6. Functionalities

### F01. Workbook Grouped by Asset (API)

**Design notes:**
1. *Where it belongs:* Investment bounded context. Grouping and totalling classified events is a read-model concern of `TaxWorkbookService` (Application); the Domain already holds every input (`Asset`, its `TaxClassifications`, the owning `Portfolio` and `Broker`).
2. *Layers touched:* Application (DTOs, `TaxWorkbookService`) → Presentation (API contract only; the controller is unchanged). Two layers, inward direction only.
3. *Infrastructure isolation:* the service reads through `IInvestmentRepository`, declared in Application. No new interface is needed.
4. *SOLID:* Single Responsibility — the service keeps assembling the workbook, and the per-asset total uses the same `SumOrNull` helper as the category totals, so both are computed one way. Open/Closed for consumers — the change is additive in this feature, so the current Tax page keeps working until F02 switches to the new shape.

**Capabilities:**
- `TaxWorkbookDTO` gains `Assets`: one `TaxWorkbookAssetDTO` per asset that has at least one active classification for the requested `(Jurisdiction, TaxYear)`.
- `TaxWorkbookAssetDTO` carries:
  - `AssetName`, `Ticker`, `BrokerName`, `PortfolioName` (the last three identify the holding for navigation, as `PendingSelection` does today)
  - `Scope`: `Active` or `Historic`, the tree the holding sits in (broker names repeat across both trees in the user's data, so the names alone don't say which holding to open)
  - `TotalProceeds`, `TotalCostBasis`, `TotalGainLoss`, `TotalGrossAmount`, `TotalWithheldAmount`, `TotalNetAmount`, each the sum of its events' non-null values, or null when every event's value is null (same rule as `TaxCategoryTotalDTO`)
  - `Entries`: that asset's `TaxWorkbookEntryDTO`s, ordered by date, then by category
- `Assets` is ordered by asset name (case-insensitive), then broker name, then portfolio name. The same ticker held at two brokers is two groups.
- Assets in historic brokers are included, as they are today.
- The event count and the distinct categories are not sent: the web derives both from the group's `Entries`.
- The existing flat `Entries` list and `CategoryTotals` stay unchanged in this feature, so the current Tax page and CSV keep working.
- The OpenAPI snapshot and `Financial.Web/src/api/generated/openapi.ts` are regenerated in the same PR.

**Experience:**
- No UI change. `GET /api/v1/financial/tax-workbook?jurisdiction=BR&taxYear=2024` returns `assets` alongside `entries`.

**Error Handling:**
- Unchanged: an unknown jurisdiction or a missing tax year is a 400, as today.
- A classification whose source record no longer exists keeps today's behaviour (the entry's date falls back to the default), and it is grouped under its asset like any other entry.

### F02. Tax Page by Asset (Web)

**Consumes:**
- F01: `assets` on the workbook

**Capabilities:**
- **Description line** under the "Tax" heading: "Your sales and investment income for each tax year, for reference when filing. Nothing here needs action." (final wording in the spec, sentence case per the app's convention).
- **Category totals first:** the "Category totals" table moves above the assets table, unchanged in content, and keeps its `<tfoot>`-free layout (each row is a category, not a total of totals). No grand total across categories, because adding gains to income gives a figure no declaration asks for.
- **Assets table** ("Assets", with the count, e.g. "Assets (36)"), one row per `TaxWorkbookAssetDTO`:
  - Expand button (first cell), following `RealisedGainsTab`'s pattern: chevron icon, `aria-expanded`, `aria-controls`, accessible name "Show events for {asset}" / "Hide events for {asset}"
  - Asset (name, with ticker when it differs from the name), Broker, Categories (the distinct categories of its entries), Proceeds, Cost basis, Gain/loss, Gross, Withheld, Net (right-aligned, `formatN2`, `orMissing` for null), Events (number of entries, right-aligned)
  - "Open holding" row action (icon button with a tooltip, as every grid's row actions) that goes to the holding in the tree named by the group's `Scope`, using the existing pending-selection navigation (`findAssetInTree` / `readPendingSelection`)
- **Expanded asset:** its events appear directly under its row, indented, with Date, Category and the six amount columns, newest first like every record grid. They have no Evidence column and no expand button.
- **Expand all / Collapse all** buttons in the toolbar beside "Export CSV".
- All assets start collapsed. Changing the jurisdiction or tax year collapses everything.
- The flat events table and its Evidence column are removed from the page.
- **CSV export** stays one row per event and gains `Asset`, `Ticker` and `Broker` columns after `TaxYear`. Rows follow the on-screen asset order, each asset's events oldest first. `EvidenceReference` stays as the last column, for tracing a row back to its record. The file name is unchanged.
- The same PR removes the flat `Entries` list from `TaxWorkbookDTO` (and the snapshot and generated types), because nothing reads it any more.

**Experience:**
- The user opens Tax, picks BR and 2024: the description line, then the category totals (Capital gain, Dividend, Interest, …), then "Assets (36)" with one line per asset.
- Clicking the chevron on an asset shows its events for the year under it; clicking again hides them. "Expand all" opens all 36.
- "Open holding" on an active asset opens Active investments with that asset selected; on a sold-out asset it opens Historic investments.
- On a narrow screen the asset rows become stacked cards (the existing `DataTableCell` labels), and expanded events stack under their asset's card.

**States:**
- **Initial/loading:** unchanged (`LoadingState` for options, then for the workbook).
- **Empty:** unchanged texts for "no classified events yet" and "no classified events for {jurisdiction} {year}". Export, Expand all and Collapse all are disabled when there are no assets.
- **Server error:** unchanged (`ErrorState` with Retry).
- **Saving/unsaved changes:** not applicable, the page is read-only.

**Error Handling:**
- "Open holding" for an asset no longer found in either tree: follow the pending-selection navigation's existing not-found behaviour (the spec confirms what it is); no error on the Tax page.

## 7. Out of Scope

**Tax logic**
- Computing tax due, exemptions (such as the BRL 20,000 monthly sales exemption) or UK allowances.
- Generating a DARF, a self-assessment form or any filing artefact.

**P51 clean-up**
- Removing the backend `TaxRule` entity, its endpoints and `CalculationStatus` on `TaxClassification`. P51's simplification note plans these as their own PRs.
- Flagging `Unrecognized` events as needing review. They still appear under their category as today.

**Page features**
- Sorting or filtering the assets table, searching by asset, or remembering expanded rows across visits.
- Grouping by broker or by category instead of by asset.
- Showing several tax years side by side.

## 8. Dependency Graph

| # | Feature | Priority | Dependencies |
|---|---------|----------|--------------|
| F01 | Workbook Grouped by Asset (API) | 1 | None |
| F02 | Tax Page by Asset (Web) | 1 | F01 |

### Execution Waves
Features within the same wave can be built in parallel. A wave starts only after every feature in earlier waves is complete.

- **Wave 1**: F01
- **Wave 2**: F02

### Priority levels
- **1** = Essential — product does not work without it
- **2** = Important — significant value addition
- **3** = Desirable — incremental improvement

```mermaid
graph TD
  F01[Workbook grouped by asset] --> F02[Tax page by asset]
```

## 9. Acceptance Criteria

### F01. Workbook Grouped by Asset (API)
- [x] **P72-F01-workbook-grouped-by-asset-01** The workbook has one asset group per asset with at least one active classification for the requested jurisdiction and tax year, and none for other assets
- [x] **P72-F01-workbook-grouped-by-asset-02** Each group carries asset name, ticker, broker name, portfolio name and scope (active or historic)
- [x] **P72-F01-workbook-grouped-by-asset-03** Each group's six totals equal the sum of its entries' non-null values, and are null when every entry's value is null
- [x] **P72-F01-workbook-grouped-by-asset-04** Groups are ordered by asset name, then broker, then portfolio; entries within a group by date, then category
- [x] **P72-F01-workbook-grouped-by-asset-05** The same ticker held at two brokers produces two groups
- [x] **P72-F01-workbook-grouped-by-asset-06** Assets in historic brokers are included
- [x] **P72-F01-workbook-grouped-by-asset-07** The flat entries list and category totals are unchanged, and the OpenAPI snapshot and generated web types include the new shape (true when F01 shipped; the flat list was then removed by P72-F02-tax-page-by-asset-10)

### F02. Tax Page by Asset (Web)
- [x] **P72-F02-tax-page-by-asset-01** The page shows the description line stating it is a filing reference that needs no action
- [x] **P72-F02-tax-page-by-asset-02** The category totals table appears above the assets table
- [x] **P72-F02-tax-page-by-asset-03** The assets table has one row per asset group, with name, broker, categories, six totals and event count, and its heading shows the asset count
- [x] **P72-F02-tax-page-by-asset-04** Each asset row's expand button toggles that asset's events in place, exposes `aria-expanded`, and is keyboard operable with a visible focus
- [x] **P72-F02-tax-page-by-asset-05** Expand all and Collapse all open and close every asset; changing jurisdiction or tax year collapses all
- [x] **P72-F02-tax-page-by-asset-06** "Open holding" opens the asset's holding selected in the Investment tree
- [x] **P72-F02-tax-page-by-asset-07** No GUID is shown on the page
- [x] **P72-F02-tax-page-by-asset-08** The CSV has one row per event with `Asset`, `Ticker` and `Broker` columns, in on-screen asset order, and keeps `EvidenceReference`
- [x] **P72-F02-tax-page-by-asset-09** Export, Expand all and Collapse all are disabled when the workbook has no assets or another tax year is loading; loading, empty and error states behave as before
- [x] **P72-F02-tax-page-by-asset-10** The flat entries list is removed from the API contract, the snapshot and the generated types

### Cross-Feature Integration
- [x] **P72-CF-cross-feature-01** For every jurisdiction and tax year, the sum of all asset groups' totals for a column equals the sum of the category totals for that column
