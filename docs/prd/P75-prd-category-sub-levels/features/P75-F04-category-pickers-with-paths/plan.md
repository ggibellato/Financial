# Implementation Plan: Category Pickers with Paths

**Prerequisites:**
- F01 and F02 merged; the F04 PRD review (#1737) and this spec merged.
- One PR on its own branch off `origin/main`; web plus one CashFlow Application change, no contract regeneration.
- Local browsing on the dev API (`data/dev/data-cashflow.json`), never the live data file or port 8080.
- Strict no-comments policy in all code.

### Stage 1: Category pickers with paths (PR 1)

**1. Matcher** - Add the every-word path matcher to the category tree helpers.

**2. Category picker** - Add the shared category combobox: options by path in tree order, type-to-filter, the empty
message, the "(no longer available)" option for a saved value, and the path in the title (spec §3).

**3. Form options** - Carry the unfiltered category list alongside the filtered one in the shared form options and pass
it to the expense and pot withdrawal forms; drop the repeated inherited-active checks.

**4. Pickers** - Replace the category selects in the expense form, the bill payment fields, the pot withdrawal form and
the Pots account dialog with the shared picker, keeping tree order.

**5. Pot withdrawal rules** - Leave out everything below a Pots account's category and make the default prefer the
same-named category nearest the top level.

**6. Server check** - Let the active-category check accept the category a saved expense or pot withdrawal already holds,
and pass it from the expense update and the pot withdrawal update.

**7. Test helper and browser specs** - Add the shared test helper for choosing a category and switch the existing web
tests and the Playwright specs to it.

**8. PRD boxes** - Tick the PRD's F04 boxes and the cross-feature box it completes, in their own commit.
