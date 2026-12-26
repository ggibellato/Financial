# Implementation Plan: Refund Applications

**Prerequisites:**
- P74 F04 (last PR #1684), the F05 PRD review (#1688), this spec and P76 F02 merged.
- Four PRs, each on its own branch off `origin/main`, opened as a draft until verified; each starts after the previous one
  merges.
- `/code-review` and `/simplify` run with the Skill tool before every push, however small the change.
- Contract regeneration as in CLAUDE.md (`UPDATE_OPENAPI_SNAPSHOT`, then `npm run generate-api-types`) for stage 2.
- Local checks only on copies of `data/dev/data-cashflow.json`, with Investment pointed at a copy too; never the live
  files, and never ports 8080, 5190 or 5173.
- Strict no-comments policy in all code.

### First PR: Payment order gaps

**1. Earlier statements** - Let money left over pay statements that were paid short before tracking started, before it
becomes card credit, and say so in the payment message.

**2. Calendar and credit refunds** - Reproduce each gap with a failing test, then make a tracked card's calendar amount use
the payment order and its "Refund credit to bank" check use the card's balance on the refund date.

### Stage 1: Rules and storage

**3. Stored choice** - Let a refund hold where it was applied, with its rules, its effect on the card's balance and its
optional place in the data file.

**4. Payment order** - Apply decided refunds on their date, lower what a closed statement asks for without touching its
minimum, and turn any excess into credit that is reported.

**5. Suggestion** - Work out the targets, what each owed on the refund date and how the refund would be shared.

**6. Guards** - Protect a purchase with a refund applied, and refuse turning tracking off while a refund is decided.

### Stage 2: API

**7. Refund service** - Read a refund's targets and suggestion, store a choice after checking it against them, and remove
it.

**8. Endpoints and grid status** - Expose the service, add each refund's status to the card's transactions, leave out
a refund with the pending purchase it's applied to in "Excluding pending", and regenerate the contract.

### Stage 3: Screen

**9. Panel** - Show the suggestion in an editable table with its three outcomes, all its states and the messages of spec
§5.

**10. Opening it** - Open the panel after a refund is saved or changed and from the refund's row, with the
unsaved-changes guard and focus handling. Show success toasts at the top of the window, where they cover no button.

**11. Grid** - Show each refund's status next to its description.

**12. PRD boxes** - Tick the PRD's F05 boxes and the cross-feature box in their own commit.
