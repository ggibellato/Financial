# Spec: Tax Page by Asset (Web)

**Complexity:** medium

## 1. Technical Overview

**What:** The Tax page (`/investments/tax`) stops listing every classified event in one flat table. It shows a description line, then the category totals, then an "Assets (N)" table with one row per `TaxWorkbookAssetDTO` from F01. Each row expands in place to show that asset's events. A row's "Open holding" link opens the holding in the Investment tree. The CSV export names each event's asset. Once nothing reads it, the flat `entries` list is removed from the API.

**Why:** In the user's data a tax year holds 250 to 350 events across 36 to 76 assets. As one flat list, the page reads like a to-do list, but it is a filing reference. Grouping by asset puts one line per holding on screen, keeps the event detail one click away, and puts the figures a declaration needs (category totals) first.

**Scope:**

*Included:*
- The description line, the reordered sections, the assets table with expandable rows, Expand all / Collapse all, and "Open holding"
- CSV export built from the asset groups, with `Asset`, `Ticker` and `Broker` columns
- Removing the flat `Entries` from `TaxWorkbookDTO`, the service, the snapshot and the generated types (PR 2)
- Web page, hook and util tests; backend tests moved from the flat list onto the groups

*Input contract (Consumes, from F01):* `TaxWorkbookDTO.assets`, each with `assetName`, `ticker`, `brokerName`, `portfolioName`, `scope` (`"Active" | "Historic"`), six nullable totals and date-ordered `entries`.

*Excluded:*
- Sorting, filtering or searching the assets table, and remembering expanded rows (PRD §7)
- Removing `CalculationStatus`, `TaxRuleLabel` or the `TaxRule` entity (P51 clean-up)
- Any change to the category totals' content or to how totals are computed

## 2. Architecture Impact

| Layer | File | Change | PR |
|---|---|---|---|
| Web | `Financial.Web/src/api/types.ts` | `TaxWorkbookAssetDto` alias | 1 |
| Web | `Financial.Web/src/utils/holdingNavigation.ts` | Exports `holdingRouteForScope` | 1 |
| Web | `Financial.Web/src/hooks/useTaxWorkbook.ts` | Expanded-asset state, `hasAssets`, CSV from groups | 1 |
| Web | `Financial.Web/src/utils/taxWorkbookCsv.ts` | Rows from `assets`, three new columns | 1 |
| Web | `Financial.Web/src/pages/TaxPage.tsx`, `TaxPage.css` | New layout | 1 |
| Application | `Financial.Investment.Application/DTOs/TaxWorkbookDTO.cs` | Drops `Entries` | 2 |
| Application | `Financial.Investment.Application/Services/TaxWorkbookService.cs` | Category totals and status from the groups | 2 |
| Presentation | `Tests/Financial.Api.Tests/Contract/openapi-v1.snapshot.json`, `src/api/generated/openapi.ts` | Regenerated | 2 |

`TaxWorkbookController` and Domain are unchanged. Dependency direction is untouched: the web reads the API only.

```mermaid
graph TD
    P[TaxPage] --> H[useTaxWorkbook]
    H --> A["apiClient.getTaxWorkbook"]
    H --> C["buildTaxWorkbookCsv(workbook)"]
    P --> N["holdingRouteForScope(scope)"]
    P --> L["Link to tree route, state.pendingSelection"]
    L --> T["InvestmentTree: readPendingSelection + findAssetInTree"]
```

## 3. Technical Decisions

| Decision | Chosen Approach | Alternative Considered | Trade-off |
|---|---|---|---|
| Two PRs | PR 1: web switches to `assets` (the flat list is still sent). PR 2: drop the flat list from the API | One PR | One PR comes to about 18 files, over the 15-file limit in `docs/rules/design.md`. The split keeps `main` deployable after each merge; PR 2 is a pure removal |
| Where expanded state lives | In `useTaxWorkbook`'s reducer as a `ReadonlySet<string>` of group keys. `SELECT` and `WORKBOOK_FETCH_SUCCESS` reset it to empty | `useState` in the page plus an effect that resets on selection | The reducer already owns the selection, so collapsing on change is one line with no effect ordering. Retry also collapses, which is harmless |
| Group key | `assetGroupKey(group)` = `scope`, broker, portfolio and asset name joined by `\u0000` | Array index | Index keys would expand the wrong row if the list changed; F01 guarantees the four fields identify a group |
| Expanded events layout | A full-width row under the asset row, holding a nested table labelled "Events for {asset}" (the `RealisedGainsTab` audit-trail pattern), with Date, Category and six amounts | Event rows spliced into the assets table's own columns | The assets table has 11 columns and events have 8 different ones, so aligning them would mean blank cells and confusing headers. A nested table keeps real column headers for screen readers and stacks cleanly on narrow screens |
| "Open holding" | A react-router `Link` to `holdingRouteForScope(group.scope)` with `state.pendingSelection = { brokerName, portfolioName, assetName }` | `useHoldingNavigation().navigateToHolding` | The group's `scope` already says which tree. `navigateToHolding` probes both trees with up to two API calls and cannot tell apart same-named brokers in both trees. A real link also gets standard link keyboard and focus behaviour |
| Scope → route | `holdingRouteForScope('Active' \| 'Historic')` in `holdingNavigation.ts`, reading the existing `SCOPE_LOCATIONS` | Hard-coding the two routes in the page | One place maps scope to route |
| Not-found holding | The tree page's existing behaviour: if `findAssetInTree` finds nothing, it opens with brokers expanded, selects nothing, and clears the router state. No error on the Tax page | A pre-check API call | Matches PRD F02 error handling; the case needs data changed between the two page loads |
| Asset label | `assetName`, plus ` (ticker)` when the ticker is non-empty and differs from the name, ignoring case | Separate Ticker column | One fewer column on an already wide table; the CSV still has a separate `Ticker` column |
| Categories cell | Distinct `eventCategory` values of the group's entries in first-seen (date) order, joined by `, ` | Sorted alphabetically | Derived on the client, as F01 decided. Date order gives a stable display without another rule |
| Events count | `entries.length`, right-aligned, header "Events" | — | — |
| CSV rows | `workbook.assets.flatMap(group => group.entries.map(...))`: on-screen order, one row per event. Columns: `Date, Jurisdiction, TaxYear, Asset, Ticker, Broker, EventCategory, Proceeds, CostBasis, GainLoss, GrossAmount, WithheldAmount, NetAmount, Currency, EvidenceReference`. `Asset` is the asset name only | Keep reading the flat list | Rows already in asset order and on-screen order; works unchanged once PR 2 drops the flat list |
| Export / expand availability | `hasAssets = (workbook?.assets.length ?? 0) > 0` replaces `canExportCsv`; Export CSV, Expand all and Collapse all are all disabled when false | Separate flags | All three depend on the same fact |
| Empty state test | `workbook.assets.length === 0` replaces `workbook.entries.length === 0`; texts unchanged | — | — |
| Description text | "Your sales and investment income for each tax year, for reference when filing. Nothing here needs action." as a `<p>` under the `h2`, secondary foreground colour | Fluent `MessageBar` | It is page context, not a status message |
| Category totals heading | Keeps `h3` "Category totals"; the assets table gets `h3` "Assets (N)". Each table's `aria-labelledby` points at its heading | `aria-label` strings | The visible heading becomes the accessible name, including the count |
| PR 2 service change | `GetWorkbook` builds `assets` as today. `CategoryTotals` groups `assets.SelectMany(a => a.Entries)`, and `CalculationStatus` reads the same sequence. The local flat `entries` list goes | Keep a local flat list | The flat list only existed for the removed field |

## 4. Component Overview

**PR 1 (web):**

| File Path | New/Modified | Purpose | Key Responsibilities |
|---|---|---|---|
| `Financial.Web/src/api/types.ts` | Modified | Type aliases | `export type TaxWorkbookAssetDto = Schema<'TaxWorkbookAssetDTO'>` |
| `Financial.Web/src/utils/holdingNavigation.ts` | Modified | Holding navigation helpers | `holdingRouteForScope(scope: 'Active' \| 'Historic'): string` from `SCOPE_LOCATIONS` |
| `Financial.Web/src/hooks/useTaxWorkbook.ts` | Modified | Page state | `expandedAssetKeys`, `toggleAsset(key)`, `expandAllAssets()`, `collapseAllAssets()`, `hasAssets`; exports `assetGroupKey`; resets on `SELECT` and `WORKBOOK_FETCH_SUCCESS`; `exportCsv` guards on `hasAssets` |
| `Financial.Web/src/utils/taxWorkbookCsv.ts` | Modified | CSV | Rows from `assets` in order; new columns as in §3 |
| `Financial.Web/src/pages/TaxPage.tsx` | Modified | Page | Description line; category totals first; `AssetRow` (expand button, cells, "Open holding" link, events panel); toolbar with Export CSV, Expand all, Collapse all; flat table and Evidence column removed |
| `Financial.Web/src/pages/TaxPage.css` | Modified | Page styles | Description line, expand column width, events panel indent; `.tax-page__evidence-cell` removed |

**PR 2 (API):**

| File Path | New/Modified | Purpose |
|---|---|---|
| `Financial.Investment.Application/DTOs/TaxWorkbookDTO.cs` | Modified | Removes `Entries` |
| `Financial.Investment.Application/Services/TaxWorkbookService.cs` | Modified | Totals and status from the groups |
| `Tests/Financial.Api.Tests/Contract/openapi-v1.snapshot.json` | Regenerated | — |
| `Financial.Web/src/api/generated/openapi.ts` | Regenerated | — |

**Tests:**

| File Path | PR |
|---|---|
| `Financial.Web/src/pages/__tests__/TaxPage.test.tsx` | 1 |
| `Financial.Web/src/hooks/__tests__/useTaxWorkbook.test.ts` | 1 (fixture `entries` removed in 2) |
| `Financial.Web/src/utils/__tests__/taxWorkbookCsv.test.ts` | 1 (fixture `entries` removed in 2) |
| `Tests/Financial.Investment.Application.Tests/Services/TaxWorkbookServiceTests.cs` | 2 |
| `Tests/Financial.Api.Tests/Acceptance/TaxYearWorkbookAcceptanceTests.cs` | 2 |

PR 1: 6 code files, 3 test files, spec and plan: 11 files. PR 2: 2 code files, 5 test files, the snapshot and the PRD (acceptance ticks): 9 files, with `openapi.ts` not counted. Both are within the limit.

**Database:** none.

## 5. API Contracts

**Endpoint: Get tax-year workbook** (`GET /api/v1/financial/tax-workbook`), PR 2 only.

| Field | Change |
|---|---|
| `entries` | Removed. Every event is in exactly one `assets[].entries` |
| `assets`, `categoryTotals`, `calculationStatus`, `jurisdiction`, `taxYear` | Unchanged |

Request, error codes and the 400 responses are unchanged.

**Page structure (PR 1):**

```
h2 Tax
p  Your sales and investment income for each tax year, for reference when filing. Nothing here needs action.
[Jurisdiction ▾] [Tax year ▾]
[Export CSV] [Expand all] [Collapse all]
h3 Category totals
  table: Category | Proceeds | Cost basis | Gain/loss | Gross | Withheld | Net
h3 Assets (36)
  table: (expand) | Asset | Broker | Categories | Proceeds | Cost basis | Gain/loss | Gross | Withheld | Net | Events | (Open holding)
    ▸ Itaúsa (ITSA4) | XPI | Dividend, Interest on capital | – | – | – | 120.00 | 0.00 | 120.00 | 4 | Open holding
    ▾ PETR4          | XPI | Capital gain                  | …                                              | 2 | Open holding
        table "Events for PETR4": Date | Category | Proceeds | Cost basis | Gain/loss | Gross | Withheld | Net
```

Expand button: Fluent `Button` with `appearance="subtle"` and `size="small"`, showing `ChevronRightRegular` or `ChevronDownRegular`. It has `aria-expanded` and `aria-controls="tax-asset-events-{index}"`, and its accessible name is "Show events for {asset label}" or "Hide events for {asset label}". The panel id uses the row's position on screen: the key contains spaces and symbols, so it is not a safe id.

"Open holding" link: accessible name "Open holding {asset label}" (visible text "Open holding", `aria-label` with the asset label), so a screen reader's links list can tell the 36 links apart.

## 6. Data Model

No persisted change.

## 7. Testing Strategy

Levels follow `testing-guide-Financial`. Page tests run in Vitest with `financialApiClient` mocked (`vi.mock` + `vi.hoisted`), and the router is real (`MemoryRouter` plus a probe route that shows the location state). Acceptance criteria are tagged `[AC P72-F02-tax-page-by-asset-NN]` in the test name. Backend tests in PR 2 are Unit (`StubInvestmentRepository`) and Integration (`ApiEndpointTests`).

**Page tests (`TaxPage.test.tsx`, fixture rebuilt with two asset groups: one active with two events of different categories, one historic with one event):**

| Test | AC | Assertions |
|---|---|---|
| `shows_the_filing_reference_description` | 01 | Description text present |
| `category_totals_come_before_the_assets_table` | 02 | "Category totals" heading precedes "Assets (2)" in document order |
| `assets_table_has_one_row_per_group_with_totals_and_event_count` | 03 | Heading "Assets (2)"; per row: label with ticker, broker, categories "Dividend, Capital gain", the amounts, event count; ticker suffix omitted when equal to the name |
| `expand_button_toggles_the_assets_events` | 04 | Starts with `aria-expanded="false"` and no "Events for" table. Clicking shows the events table, sets `aria-expanded="true"`, and `aria-controls` names an element in the DOM; clicking again hides it. The control is a `button` with name "Show events for …" (keyboard operable by role; focus visibility is Fluent's and covered by review, per the tabster note) |
| `expand_all_and_collapse_all_open_and_close_every_asset` | 05 | Two events tables after Expand all, none after Collapse all |
| `changing_tax_year_collapses_expanded_assets` | 05 | Expand one, change tax year, new workbook shows all collapsed |
| `open_holding_links_to_the_holding_in_its_tree` | 06 | Clicking the active group's link lands on `/investments/active-investments` with `pendingSelection` of its broker, portfolio and asset; the historic group's link goes to `/investments/historic-investments` |
| `shows_no_guid` | 07 | No text matching a GUID pattern anywhere in the page, after Expand all |
| existing export test, updated | 08 | Download called with the file name and a row containing the asset and broker |
| existing empty-workbook test, extended | 09 | Export CSV, Expand all and Collapse all disabled; empty text unchanged |
| existing loading, error, options and selection tests | 09 | Unchanged behaviour on the new fixture |
| `shows_no_calculation_status_on_entries_or_the_workbook` (existing) | — | Kept, run with every asset expanded |

**Hook tests (`useTaxWorkbook.test.ts`):** `toggleAsset` adds and removes a key; `expandAllAssets` and `collapseAllAssets`; a new selection clears the keys; `hasAssets` is false for an empty workbook; `exportCsv` does nothing without assets.

**CSV tests (`taxWorkbookCsv.test.ts`):**

| Test | AC | Assertions |
|---|---|---|
| header lists the new columns in order | 08 | Exact header line |
| rows follow asset order, then each group's entry order | 08 | Two groups produce rows in group order, and `Asset`, `Ticker`, `Broker` match each row's group |
| `EvidenceReference` is the last field | 08 | Last field equals the entry's evidence reference |
| quoting (existing) | — | A comma in an asset name is quoted |

**PR 2 backend tests:**
- `TaxWorkbookServiceTests`: tests that read `result.Entries` read the single group's entries (`result.Assets.Should().ContainSingle().Which.Entries`) or `result.Assets.SelectMany(a => a.Entries)`. Category totals and aggregate status tests stay and must pass unchanged.
- `TaxYearWorkbookAcceptanceTests`: same move. `Workbook_TotalsMultipleEntriesOfTheSameCategory` drops the flat-list assertion that F01 added for `P72-F01-…-07`. A new test tagged `P72-F02-tax-page-by-asset-10` asserts that the raw JSON response has no `entries` property at the top level and that the events appear under `assets`.
- `OpenApiContractTests` (existing) against the regenerated snapshot; `openapiFreshness.test.ts` (existing) against the regenerated `openapi.ts`.

**Cross-feature criterion `P72-CF-cross-feature-01`:** proven at Application level by F01's `GetWorkbook_AssetTotals_MatchCategoryTotals`. The page shows the API's figures unformatted except for `formatN2`, so no web test repeats it.

**E2E:** none added. Answering the four E2E questions in `references/e2e-environment.md`: the page is read-only, its states are covered by page tests, and the only cross-page step ("Open holding") hands off through router state, which the page test asserts. The tree's handling of `pendingSelection` is already covered by `InvestmentTree` tests.

**UI review:** before PR 1 is pushed, every item of `docs/ui/review-checklist.md` is checked against `TaxPage`, and the `ui-reviewer` agent runs on the diff.
