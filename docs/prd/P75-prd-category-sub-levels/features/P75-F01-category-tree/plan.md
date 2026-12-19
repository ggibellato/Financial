# Implementation Plan: Category Tree

**Prerequisites:**
- The P75 PRD (#1666, #1728), the F01 PRD review (#1729) and this spec merged.
- Three PRs, each on its own branch off `origin/main`; each stage starts after the previous one merges.
- Contract regeneration as in CLAUDE.md (`UPDATE_OPENAPI_SNAPSHOT`, then `npm run generate-api-types`) for stage 3.
- Local checks on `data/dev/data-cashflow.json` only, never the live data file.
- Strict no-comments policy in all code.

### Stage 1: Domain and storage (PR 1)

**1. Category tree** - Give a category an optional parent with the derived top level, effective flags, effective active
state, path and depth; keep a sub-level's own flags off, refuse `›` in names, and add the move with its loop and
flag rules (spec §3).

**2. Persistence** - Write the parent as an optional `ParentId` key left out for top-level categories, and read it in a
second pass once every category is loaded, failing the load for an unknown parent or a loop; the data version stays 5.

**3. Effective readers** - Switch the tithe total, the pot withdrawal category check, the Pots account category check
and the new-entry active check to the effective values, and refuse a category below a Pots account's category for
withdrawal expenses.

### Stage 2: Totals by top-level category (PR 2)

**4. Month totals** - Group the month's category totals under each expense's top-level category.

**5. Annual totals and Resultado** - Build the annual rows for top-level categories only, grouping expenses under their
top level, with Resultado taken from the top-level Investment row.

**6. Historic averages** - Group, fill and order the historic averages by top-level categories.

**7. Acceptance** - Add the category tree acceptance tests that seed a sub-level in the data file and check the three
totals.

### Stage 3: API (PR 3)

**8. Category contract** - Add the parent and the derived fields to the category read DTO with effective flags, and an
optional parent to the create and update DTOs; regenerate the contract snapshot and the web types.

**9. Category service** - Resolve and validate the parent, check names among siblings, apply moves on update, ignore
flags for sub-levels, refuse deleting a category that has sub-categories, and list categories in tree order (spec §3, §5).

**10. Controller docs** - Update the categories endpoints' API documentation for the parent and its errors.

**11. Edit save** - Make the Categories page's edit save send the category's current parent.

**12. PRD boxes** - Tick the PRD's F01 boxes in their own commit.
