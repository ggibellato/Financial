# Implementation Plan: Pending Status on a Charge

**Prerequisites:**
- F01 (#1681) and this spec merged.
- One PR off `origin/main` for the whole feature (spec §3, Delivery), one commit per step or closely related steps, each building.
- Contract regeneration as in CLAUDE.md (`UPDATE_OPENAPI_SNAPSHOT`, then `npm run generate-api-types`).
- Local checks on the worktree's copied `data/dev/data-cashflow.json` only, never the live data file or port 8080.
- No comments in any code.

### Stage 1: Pending status on a charge (PR 1)

**1. Charge status** - Let a card charge be marked pending and confirmed, with the rules on which charges qualify, and keep those rules when the charge is edited (spec §3).

**2. Persistence** - Store the status as an optional part of the expense, left out when the charge is confirmed, with the data version unchanged (spec §6).

**3. Turn-off guard** - Refuse turning a card's pending tracking off while it has pending charges, tell the account dialog whether it has any, and show the refusal on the switch (spec §3, §4).

**4. Expense contract and form** - Carry the status on expense create, update and read, refuse marking a charge on a paid statement, and add the "Pending" checkbox to the expense form, with the contract snapshot and web types regenerated (spec §4, §5).

**5. Tags** - Show the "Pending" and "0% until" tags from one shared component in the card's transaction list and the "All transactions" grid (spec §4).

**6. Confirm** - Add the confirm endpoint and the row action on the card's page, with its progress, success, failure and unsaved-changes behaviour (spec §4, §5).

**7. Docs and PRD boxes** - Update the pending charges line in `context.md`, then tick the PRD's F02 boxes, and the cross-feature box that F01 and F02 complete, in their own commit.
