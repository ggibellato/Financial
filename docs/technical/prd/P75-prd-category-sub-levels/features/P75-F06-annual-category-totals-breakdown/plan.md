# Implementation Plan: Annual Category Totals Breakdown

**Prerequisites:**
- F05 (#1749) and this spec merged.
- Own worktree and branch off `origin/main`; F03 and F07 may be in progress in theirs.
- Local browsing on the dev API with the worktree's own data copy, never the live data file or port 8080.
- Strict no-comments policy in all code.

### Stage 1: Annual category totals breakdown (PR 1)

**1. Annual figures** - Build the annual rows from the month roll-up, with sub-levels, direct figures and tree order, keeping
the year's totals on top-level rows.

**2. Historic order** - List the historic averages' categories in the same order.

**3. Contract and parity** - Regenerate the contract and web types, and keep the parity report on top-level annual rows.

**4. Shared helpers** - Make the breakdown rows generic and share the set toggle with the Accounts page.

**5. Annual table** - Make the category rows expandable, with top-level sorting and filter, and remove the gap after Reserva.

**6. PRD boxes** - Tick the F06 boxes and its two cross-feature boxes, and update `context.md`, in their own commit.
