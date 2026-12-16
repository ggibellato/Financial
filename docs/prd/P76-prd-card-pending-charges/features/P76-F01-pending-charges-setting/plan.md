# Implementation Plan: Pending Charges Setting

**Prerequisites:**
- The P76 PRD (#1679) and this spec merged.
- Two PRs, each on its own branch off `origin/main`; stage 2 starts after stage 1 merges.
- Contract regeneration as in CLAUDE.md (`UPDATE_OPENAPI_SNAPSHOT`, then `npm run generate-api-types`) for stage 1.
- Local checks on `data/dev/data-cashflow.json` only, never the live data file.
- No comments in any code.

### Stage 1: Setting, storage and API contract (PR 1)

**1. Card account** - Let a credit card hold the "track pending charges" setting, refuse turning it on for an account without statements, and drop it when the template changes away from a card (spec §3).

**2. Persistence** - Read and write the setting as an optional part of the account in the CashFlow data file, left out when off, with the data version unchanged (spec §6).

**3. Account contract** - Add the setting to the account create, update and read DTOs, validate it in the account admin service before anything is saved, apply it, and map it back (spec §3, §5).

**4. Contract snapshot and web types** - Regenerate the OpenAPI snapshot and the web types, and give the web test fixtures the new read field so the web build stays green (spec §4).

### Stage 2: Account dialog (PR 2)

**5. Account form** - Add the "Track pending charges" switch with its hint to the "Statement" section, directly above the 0% tracking switch, for templates with statements only, with dirty tracking and the value in the submitted request (spec §4).

**6. Account requests** - Send the setting from the create mapping and from every other path that builds an account update, so none drops it (spec §3, §4).

**7. Docs and PRD boxes** - Add the setting where `context.md` lists the card settings, and tick the PRD's F01 boxes in their own commit.
