# Implementation Plan: Broker Legal Name and CNPJ

**Prerequisites:**
- P73 PRD updates merged (#1559, #1560, #1565) and this spec merged.
- Two PRs, each on its own branch off `origin/main`; stage 2 starts after stage 1 merges.
- Contract regeneration as in CLAUDE.md (`UPDATE_OPENAPI_SNAPSHOT`, then `npm run generate-api-types`) for stage 1.

### Stage 1: API (PR 1)

**1. Broker entity** - Add the legal name and CNPJ to the broker with their normalisation, the 120-character rule and
the BRL-only rule, and clear both when the currency changes away from BRL (spec §3).

**2. Twins** - Let broker creation and update take both values, set them on the same-named twin when the broker keeps
its name, and copy them to the historic record that archiving creates.

**3. Service and DTOs** - Add both fields to the broker create, update and read DTOs, validate them before the save in
the broker service, and map them back.

**4. Contract and acceptance tests** - Regenerate the OpenAPI snapshot and the web types, and add the acceptance tests
for criteria `-01` to `-06` (spec §7).

### Stage 2: Web (PR 2)

**5. Shared CNPJ field** - Extract the asset form's CNPJ input into a shared component and switch the asset form to it
with no change in behaviour.

**6. Broker form** - Show "Legal name" and "CNPJ" for BRL brokers with inline validation and the currency-change
warning, and submit both with the other values.

**7. Brokers page** - Send both fields on create and update, active and historic, and tick the PRD's F02 boxes in their
own commit.
