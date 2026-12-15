# Implementation Plan: Balance Breakdown and Warnings

**Prerequisites:**
- P74 F01 and F03 (last PR #1667), the F04 PRD review (#1669) and this spec merged.
- Four PRs, each on its own branch off `origin/main`; each stage starts after the previous one merges.
- Contract regeneration as in CLAUDE.md (`UPDATE_OPENAPI_SNAPSHOT`, then `npm run generate-api-types`) for stages 1 and 4.
- Local checks only on copies of `data/dev/data-cashflow.json`, with Investment pointed at a copy too; never the live
  files, and never ports 8080, 5190 or 5173.
- Strict no-comments policy in all code.

### Stage 1: Breakdown API (PR 1)

**1. Figures for the lines** - Make the payment order give what is still owed today on each statement and on earlier
statements paid short, and let credit from before tracking pay those earlier statements first (spec §3).

**2. Breakdown rule** - Add the domain rule that turns the payment order into the amount to pay, the ordered lines and
the check against the card's balance.

**3. Warning rule** - Add the domain rule that gives a card's ordered warnings, with one overdue warning per card.

**4. Endpoint** - Expose both through a new service and a read endpoint on the account, refusing accounts that don't
track part payments; regenerate the contract.

### Stage 2: Panel and messages (PR 2)

**5. Breakdown data** - Add the client call and the hook that loads the breakdown for tracked cards and refreshes it after
every save on the screen.

**6. Panel** - Show "What you owe today" under the card's header with its headline, lines, total, states and narrow
layout, keeping the table below usable on short windows.

**7. Message bars** - Show the warnings above the panel with the texts and severities of spec §5.

### Stage 3: Links (PR 3)

**8. Line links** - Link each statement, offer and new-purchases line to its place on the card's screen, through the
unsaved-changes guard.

**9. Highlighted charge** - Mark and scroll to the linked charge in the transactions table, and move focus to the section
a link opens.

### Stage 4: Payment-due banner (PR 4)

**10. Banner rows** - Give the payments-due list its tracked-card rows from the payment order and the warnings: due soon,
overdue and offers, with amounts; regenerate the contract.

**11. Banner** - Show overdue and offer rows, amounts and the count of offers ending soon.

**12. PRD boxes** - Tick the PRD's F04 boxes and the cross-feature boxes whose features have all shipped, in their own
commit.
