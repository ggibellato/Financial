# Implementation Plan: Pot Withdrawals on Tracked Cards

**Prerequisites:**
- P74 F01 to F05 merged, and this PRD change, spec and plan merged.
- Three PRs, each on its own branch off `origin/main`, opened as a draft until verified; each starts after the previous one
  merges.
- `/code-review` and `/simplify` run with the Skill tool before every push, however small the change.
- Contract regeneration as in CLAUDE.md (`UPDATE_OPENAPI_SNAPSHOT`, then `npm run generate-api-types`) for stage 3.
- Local checks only on copies of `data/dev/data-cashflow.json`, with Investment pointed at a copy too; never the live
  files, and never ports 8080, 5190 or 5173.
- Strict no-comments policy in all code.

### Stage 1: Record the withdrawal

**1. Covering payment** - Make the payment order say which payment covers each pot withdrawal on the card.

**2. Sync** - Compare the covered withdrawals with the recorded ones and write the difference, changing nothing when they
already match.

**3. Triggers** - Run the sync in the same save as every change to the card's payments, charges, refunds and withdrawals.

**4. Lock and amounts** - Lock a withdrawal once it is paid, leave it out of the "from Pots" amounts, and correct the
form's texts.

### Stage 2: Allow the withdrawal

**5. Rules** - Remove the three blocks on tracked cards (new withdrawals, turning tracking on, unmarking a statement) and
sync after a statement is unmarked or unsettled.

**6. Screens** - Offer tracked cards in the withdrawal form and make the unmark dialog the same as on other cards.

### Stage 3: Payment message and acceptance

**7. Payment message** - Return what a payment took from the pots and say it in the success message.

**8. PayPal example** - Prove the December 2026 case end to end against an untracked card with the same records.

**9. PRD boxes** - Tick the PRD's F06 boxes and the cross-feature box in their own commit.
