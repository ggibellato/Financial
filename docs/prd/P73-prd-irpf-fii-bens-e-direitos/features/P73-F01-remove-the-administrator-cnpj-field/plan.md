# Implementation Plan: Remove the Administrator CNPJ Field

**Prerequisites:**
- P73 PRD merged (#1559, #1560) and this spec merged.
- Three PRs, each on its own branch off `origin/main`; each starts after the previous one merges.
- Contract regeneration as in CLAUDE.md (`UPDATE_OPENAPI_SNAPSHOT`, then `npm run generate-api-types`) for stage 2.

### Stage 1: Web (PR 1)

**1. Asset form** - Remove the Administrator CNPJ field from the asset create/edit dialog, with its hint, validation and removal message, so the dialog shows and submits the fund CNPJ only (spec §4 Stage 1).

**2. Assets page and summary** - Stop sending the administrator CNPJ in create and update requests, remove it from the asset summary tab, and delete the helper that decided where it applied.

**3. P69 record** - Update P69's PRD: criterion `-02` superseded by P73-F01 so it leaves the traceability count, `-03` and `-07` reworded to the fund CNPJ, and a note in the F06 description (spec §3).

### Stage 2: API contract (PR 2)

**4. DTOs and services** - Remove the administrator CNPJ from the asset create, update, admin and details DTOs, and stop the asset admin and navigation services from setting or mapping it.

**5. Contract and fixtures** - Regenerate the OpenAPI snapshot and the web types, delete the now-unknown property from the web test fixtures, and add the contract and acceptance checks named in spec §7.

### Stage 3: Domain and data (PR 3)

**6. Asset entity** - Remove the administrator CNPJ property, its accept rule, its setter and its clearing on reclassification from the asset.

**7. Data version 11** - Raise the investment data version to 11 with a migration step that removes the key from every asset, following the version 10 step (spec §6).
