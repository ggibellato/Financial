# Implementation Plan: Remove Tax Rules and Calculation Status

**Prerequisites:**
- P72 complete and merged (#1535–#1542).
- Six PRs, each on its own branch off `origin/main`; each starts after the previous one merges.

### Stage 1: Tax rules API surface (PR 1)

**1. Endpoints and service** - Delete the tax-rules controller, service, interface and three DTOs, and their DI registration.

**2. Workbook label** - Remove `TaxRuleLabel` from the workbook entry and its lookup in the workbook service.

**3. Tests and contract** - Delete the tax-rule service and acceptance tests, adjust the workbook tests, regenerate the OpenAPI snapshot and the web types, and drop `taxRuleLabel` from web fixtures.

### Stage 2: Tax rule domain (PR 2)

**4. Entity and aggregate** - Delete `TaxRule` and the aggregate's rule collection and methods; remove `TaxRuleId` from `TaxClassification` and rule lookup from the calculator.

**5. Persistence** - Unregister `TaxRule` from the type resolver and add migration version 7 (spec §6), with its tests.

**6. Tests** - Delete the rule tests and drop the `taxRuleId` argument everywhere tests build classifications.

### Stage 3: Corporate actions without a tax status (PR 3)

**7. Backend** - Remove the corporate-action status from both DTOs and their mappers, and the awaiting-review query and DTO from the data-quality report.

**8. Web** - Remove the status column from the Corporate actions tab, delete `StatusBadge`, and remove the corporate-action section from the dashboard warnings; regenerate the contract; run the UI checklist and reviewer.

### Stage 3b: Corporate-action deep link (PR 3b)

**8b. Web navigation** - Remove the unused corporate-action argument from holding navigation, the pending corporate-action router state, and the Detail panel's jump to a focused corporate action, with their tests (spec §4).

### Stage 4: Calculation status (PR 4)

**9. Domain and workbook** - Remove `CalculationStatus` from `TaxClassification`, the calculator and the workbook DTOs and service, then delete the enum.

**10. Warning and migration** - Flag only `Unrecognized` classifications as unresolved; add migration version 8; regenerate the contract and web fixtures; update the P51 PRD note.

### Stage 5: No aggregate threading (PR 5)

**11. Domain signatures** - Remove the `Investments?` parameter from `Asset` and `RealisedGainRegenerator` so classification always runs.

**12. Callers and tests** - Update the Application services, the backfill and the tests; add the no-duplicate classification test (spec §7); list the acceptance checks in the PR body.
