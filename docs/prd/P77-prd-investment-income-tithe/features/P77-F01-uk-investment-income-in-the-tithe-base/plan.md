# Implementation Plan: UK Investment Income in the Tithe Base

**Prerequisites:**
- PRD (#1707) and this spec merged.
- Each stage is one PR off `origin/main`, one commit per step or closely related steps, each building.
- Contract regeneration in every stage that changes a DTO, as in CLAUDE.md (`UPDATE_OPENAPI_SNAPSHOT`, then `npm run generate-api-types`, then remove the variable).
- `/code-review` and `/simplify` run on the final code before each push.
- Local checks on the worktree's copied data only, never the live data file or port 8080.
- No comments in any code, including `///`.

### Stage 1: Include a broker in the tithe (PR 1)

**1. Broker setting** - Add the "Include in tithe" setting to the broker with its GBP-only rule, copy it to the other record of the same name, and carry it through the broker DTOs and service, with Domain and Application tests and the regenerated contract.

**2. Broker dialog** - Add the "Include in tithe" checkbox to the broker dialog for GBP brokers and send it on create and edit, with its tests and the UI review checklist for the dialog.

### Stage 2: Credits of included brokers in a period (PR 2)

**3. Period credit query** - Add the query of the included brokers' credits in a date range across active and historic records, returning the lean credit row of spec §3 and §4, with its Application tests.

### Stage 3: Investment income in the tithe (PR 3)

**4. Counting rule** - Add the Domain rule of which investment income counts (GBP only; the start-month window lives in the tithe calculation), with its tests.

**5. Port and setting** - Declare the investment income port and its model in CashFlow.Application, and the start month options with validation (spec §3).

**6. Tithe calculation and contract** - Make the tithe read the port once per request and add the counted income to each month's base, returning `income` and `investmentIncome` beside `incomeBase`, with the Application tests of spec §7.

**7. Adapter and composition** - Add the adapter in `Financial.Api`, register it and the options, set `2027-01` in the Production and Development configuration, and regenerate the contract snapshot and web types.

**8. End-to-end proof and docs** - Add the API acceptance tests of spec §7 and update the tithe and broker entries in `context.md`. F01's PRD boxes are ticked in their own commit in this PR; the cross-feature box waits for F02.
