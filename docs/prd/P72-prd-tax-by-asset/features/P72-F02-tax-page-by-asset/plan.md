# Implementation Plan: Tax Page by Asset (Web)

**Prerequisites:**
- F01 merged (`assets` on the workbook): done, #1535
- `Financial.Web` dependencies installed (`npm ci`)
- Two PRs, each on its own branch off `origin/main`. PR 2 starts after PR 1 merges

### Stage 1: Web reads the asset groups (PR 1)

**1. Types and navigation helper** - Add the `TaxWorkbookAssetDto` alias. Export a scope-to-route helper from `holdingNavigation.ts` that reuses its existing scope locations.

**2. Hook state** - Extend `useTaxWorkbook` with the expanded-asset set and its toggle, expand-all and collapse-all actions, the group key, and `hasAssets` in place of `canExportCsv`. A new selection or a newly loaded workbook collapses everything (spec §3).

**3. CSV from groups** - Build the CSV rows from the asset groups in on-screen order, with the `Asset`, `Ticker` and `Broker` columns placed as spec §3 lists them.

**4. Page layout** - Rework `TaxPage`: description line, category totals first, the toolbar with Expand all and Collapse all, and the "Assets (N)" table. Each row has an expand button, a nested events table and an "Open holding" link. Remove the flat table and the Evidence column, and update the CSS.

**5. Web tests and checks** - Update the page, hook and CSV tests to spec §7 with the AC tags, then run lint, `npm test` and `npm run build`. Check every item of the UI review checklist against the page, and run the UI reviewer.

### Stage 2: Remove the flat entries list (PR 2)

**6. Service and DTO** - Remove `Entries` from `TaxWorkbookDTO`. Compute the category totals and the aggregate status from the asset groups' entries.

**7. Backend tests** - Move the service and acceptance tests that read the flat list onto the groups, and add the AC-10 acceptance test.

**8. Contract** - Regenerate the OpenAPI snapshot (then clear the switch) and the web's generated types. Drop `entries` from the web test fixtures. Run the full backend and web checks, and tick the P72 acceptance criteria in the PRD in their own commit.
