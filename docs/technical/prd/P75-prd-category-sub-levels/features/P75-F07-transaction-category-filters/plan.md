# Implementation Plan: Transaction Category Filters

**Prerequisites:**
- F04 and this spec merged.
- Own worktree and branch off `origin/main`; F03 and F06 may be in progress in theirs.
- Local browsing on the dev API with the worktree's own data copy, never the live data file or port 8080.
- Strict no-comments policy in all code.

### Stage 1: Transaction category filters (PR 1)

**1. Category path** - Return each transaction's category path, and regenerate the contract and web types.

**2. Filter options** - Build the tree options from the paths in the rows, with what each one covers.

**3. Setting several values** - Let the column filters select or clear a group of values in one change.

**4. Filter checklist** - Share one checklist between the flat columns and the category tree, with partly ticked categories and
the pickers' search.

**5. Grids** - Show the path and use the new filter in both transaction grids.

**6. PRD boxes** - Tick the F07 boxes and its cross-feature box, and update `context.md`, in their own commit.
