# Implementation Plan: Historic Average Breakdown

**Prerequisites:**
- F06 (#1751) and this spec merged.
- Own branch off `origin/main`.
- Local browsing on the dev API with the worktree's own data copy, never the live data file or port 8080.
- Strict no-comments policy in all code.

### Stage 1: Historic average breakdown (PR 1)

**1. Historic figures** - Move the annual totals' year rows and average rule into a shared helper, then build the historic
averages from it, with sub-level rows in every year, direct
averages and tree order, and keep Total despesas and Resultado on the top-level rows.

**2. Contract and parity** - Regenerate the contract and web types, and keep the parity report on top-level historic rows.

**3. Historic rows** - Turn the historic years into breakdown sources, with income rows kept by name.

**4. Historic table** - Make the category rows expandable, sharing the expanded rows with the Category totals tab, with
top-level sorting and filter.

**5. PRD boxes** - Tick the F08 boxes and its cross-feature box, and update `context.md`, in their own commit.
