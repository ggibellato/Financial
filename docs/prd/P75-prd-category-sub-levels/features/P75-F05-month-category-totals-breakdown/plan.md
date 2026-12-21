# Implementation Plan: Month Category Totals Breakdown

**Prerequisites:**
- F01 and F02 merged; the F05 PRD review (#1746) and this spec merged.
- One PR on its own branch off `origin/main`; the API contract is regenerated in the same PR.
- Local browsing on the dev API (`data/dev/data-cashflow.json`), never the live data file or port 8080.
- Strict no-comments policy in all code.

### Stage 1: Month category totals breakdown (PR 1)

**1. Tree order** - Move the category tree order from the category service to a domain rule both services can use.

**2. Roll-up rule** - Add the domain rule that gives each category its direct amount and its total for a set of expenses.

**3. Month totals** - Return every level from the month category totals endpoint through the roll-up, regenerate the API
contract and the web types, and keep the parity report on the top-level rows.

**4. Name cell** - Extract the indented name with its expand arrow from the Categories page into a shared component, with no
visible change there.

**5. Breakdown rows** - Build the top-level rows and the rows below an expanded category in a pure helper.

**6. Grid** - Let the shared totals grid draw rows below a row, and make the Category totals grid expandable with top-level
sorting and filter.

**7. Expand state** - Keep the expanded categories on the Accounts page so they survive month and tab changes.

**8. PRD boxes** - Tick the PRD's F05 boxes and the cross-feature box it completes, in their own commit.
