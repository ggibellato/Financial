# Implementation Plan: Remove Corporate Actions

**Prerequisites:**
- P51-F06 complete and merged (#1543–#1551).
- Five PRs, each on its own branch off `origin/main`; each starts after the previous one merges.

### Stage 1: Web (PR 1)

**1. Tab and form** - Delete the Corporate actions tab, its form, hook and type-label helper with their tests, and remove the tab from the Detail panel.

**2. Client** - Remove the corporate-action methods from the API client and its tests, and the two components from the Stryker components config.

**3. Docs** - This spec and plan, the P53 PRD withdrawal note; the UI document stops listing the tab.

### Stage 2: API surface (PR 2)

**4. Endpoints and service** - Delete the controller, service, both interfaces, the request/result and summary DTOs, and the DI registration.

**5. Tests and contract** - Delete the endpoint, acceptance and service tests; regenerate the snapshot and the web types.

### Stage 3: Asset details field (PR 3)

**6. DTO and mapper** - Remove `CorporateActions` from asset details, the DTO and its mapping; regenerate the contract and drop the field from web fixtures.

### Stage 4: Tax classification (PR 4)

**7. Asset** - Recording and retracting stop classifying; drop the broker-currency parameter and the classification helpers.

**8. Classification** - Remove the corporate-action factory, calculator method and enum values, the web label, and add migration version 9 (spec §3) with its test.

### Stage 5: Write path, entity, replay and persistence (PR 5)

**9. Domain** - Remove record, revise and retract with their guards; delete the entity and replay; the replay rules, `Transactions`, `ValuationRules` and `BalanceHoldingConversion` replay transactions only.

**10. Persistence and docs** - Unregister the type, add migration version 10 with its test, and update README and `context.md`.
