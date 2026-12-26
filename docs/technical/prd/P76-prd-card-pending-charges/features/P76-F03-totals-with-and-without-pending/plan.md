# Implementation Plan: Totals With and Without Pending

**Prerequisites:**
- F01 (#1681), F02 (#1689) and this spec merged.
- One PR off `origin/main` (spec §3, Delivery), one commit per step or closely related steps, each building.
- Contract regeneration as in CLAUDE.md (`UPDATE_OPENAPI_SNAPSHOT`, then `npm run generate-api-types`).
- `/code-review` and `/simplify` run on the final code before the push.
- Local checks on the worktree's copied `data/dev/data-cashflow.json` only, never the live data file or port 8080.
- No comments in any code.

### Stage 1: Excluding pending on the card header (PR 1)

**1. The two amounts** - Work out the viewed statement's amount to pay and "Total owed" without the card's pending charges, by the same rules as today's figures, and return them with the account, with the contract snapshot and web types regenerated (spec §3, §5).

**2. Header lines** - Show each amount under the figure it belongs to, with the states and texts of spec §4.

**3. Everything else stays the same** - Prove through the API that the amounts equal the figures after deleting the pending charges, and that no other figure moves (spec §7).

**4. Docs and PRD boxes** - Update the pending charges entry in `context.md`, then tick the PRD's F03 boxes and the two open cross-feature boxes in their own commit. If P74 F05 stage 1 has merged, add the test of spec §3.
