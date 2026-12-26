# P75 Category Sub-Levels: summary

Full PRD: [prd-category-sub-levels.md](prd-category-sub-levels.md)

## What matters

- **The idea.** A category can have a parent. An expense still has exactly one category, at any depth. Each category shows a **direct** amount and a rolled-up **total**; a top-level total is the figure the app shows today.
- **Nothing changes until you add a sub-level.** The 14 categories become top-level as they are. No migration, no data version change (stays 5): the parent is an optional field.
- **How the proposal differs from the code:**
  - Only expenses have categories. Income is grouped by income source, so there is no income tree.
  - There is no category "type". There are two flags, Investment and Tithe; sub-levels inherit them from their top-level category.
  - Budgets, charts and import rules by category don't exist, so those points are out of scope.
  - Month totals are grouped by category **name** today and the totals rows carry only a name. They move to category id plus full path, otherwise two `Clothes` would merge.
- **Eight features:**

  | Wave | Feature | What it adds |
  |---|---|---|
  | 1 | F01 Category tree | Optional parent, sibling-unique names, derived path, inherited flags, storage and API |
  | 2 | F02 Manage sub-levels | Tree on the Categories page, "Add sub-category", move by changing Parent |
  | 2 | F04 Pickers with paths | Every category picker lists `Gleison › Clothes › Sportswear`, with type-to-filter |
  | 2 | F05 Month totals breakdown | Expandable rows in the month's Category totals, with a "(direct)" line |
  | 2 | F07 Transaction filters | Category column shows the path; the filter checklist ticks a category with its sub-levels, or its "(direct)" line alone |
  | 3 | F03 Delete a sub-level in use | Moves its expenses and sub-categories to the parent |
  | 3 | F06 Annual totals breakdown | Expandable rows in Annual summary › Category totals |
  | 4 | F08 Historic average breakdown | Expandable rows in Annual summary › Historic summary average, sharing the expanded rows with Category totals |

## What you need to decide

Nothing is open. Review the "By the AI" list below.

## Decisions already taken

### By you

- A transaction can be assigned to any node, including a parent that has sub-levels; it counts as direct for that parent.
- The breakdown shows in the **month Category totals grid and the Annual "Category totals" tab**. The Historic summary average stays top-level, rolled up (changed on 2026-12-22: F08 adds the breakdown there too). Category filters on transaction grids include sub-levels.
- **Investment and Tithe flags are set on the top level only** and inherited by every sub-level.
- **Deleting a sub-level in use offers to move its expenses to the parent.** A top-level category in use stays refused, as today.
- **No depth limit.**
- Sub-levels are listed **alphabetically** under their parent; no manual reordering (2026-12-19).
- Expanding a category shows a **"<category> (direct)"** line (for example "Gleison (direct)") with the amount assigned to the category itself, so the expanded lines add up to the row above. It is hidden when zero (2026-12-19).
- **F01 review decisions** (2026-12-19):
  - Top-level categories are sorted A–Z too, so Dizimo, Investimento and Reserva move up among the others in the Categories page and pickers. The annual and historic tables keep their order until F06.
  - The category list returns inherited Investment and Tithe flags, so today's screens work for sub-levels unchanged. Flags sent for a sub-level are ignored. Active comes back as the category's own value plus whether it is active once its parents count; the pickers switch to the second in F04.
  - Until F05 and F06, every total (month, annual, historic averages, Resultado) groups expenses under their top-level category, so the figures stay right from the day sub-levels exist.
  - F01 is built in three stages: domain and storage, totals by top-level category, then the API.
- **F01 spec decisions** (2026-12-19): the move rule (a move never changes the inherited flags) is enforced from F01, when the API first allows moves; the Categories page edit save sends the current parent so it never moves a sub-level to the top level; the pot withdrawal server check also refuses categories below a Pots account's category. Deleting a category that has sub-categories is refused from F01, so no delete leaves a parent pointing nowhere; F03 replaces this for sub-levels with the move to the parent.
- **F02 review decisions** (2026-12-20):
  - "Show inactive" filters on whether a category is active once its parents count, not on its own value.
  - The Active column keeps the category's own value and shows "Yes (parent inactive)" when a category above it is inactive.
  - The delete dialog blocks a category that has sub-categories, with "Delete or move the sub-categories of … first", until F03.
  - Saving a category deleted in the meantime shows "This category no longer exists." and reloads the table.
  - A duplicate name after a parent change shows on the Parent field.
  - F02 is one stage, web only: the API from F01 already does everything it needs.
- **F02 spec decisions** (2026-12-20):
  - Saving a category deleted in the meantime closes the dialog and shows the message above the table, as Income does.
  - The move note names the old and new top-level categories (one name when they are the same) and counts every sub-category below.
  - The category pickers switch to "active once its parents count" in F02 instead of F04, because F02 is the first time a parent with sub-levels can be deactivated.
- **F04 review decisions** (2026-12-20):
  - A saved category that a picker no longer offers shows as "Gleison › Clothes (no longer available)" in every picker, the expense form included.
  - Options show the full path with no indentation; a long selected path is cut at the end, with the full path in the title.
  - Typing matches when every typed word appears somewhere in the path, in any order.
  - The pot withdrawal default takes the matching category nearest the top level, and the pot withdrawal list leaves out everything below a Pots account's category.
  - The "active once its parents count" filter runs once, in the shared category options; the repeated checks go.
  - Editing an expense or a pot withdrawal may keep its current category even if it is now inactive; a different inactive category, or a bill payment on one, is still refused. So F04 also changes the server's shared active-category check.
  - F04 is one PR, even though it goes over the usual size limit (about 17 test files change with the picker).
- **F04 spec decisions** (2026-12-21): the Pots account dialog's kept category uses the same "(no longer available)" label as every other picker, replacing "(inactive)".
- **F05 review decisions** (2026-12-21):
  - The month's Category totals are listed A–Z, with sub-levels A–Z under their parent, instead of in the order of the first recorded expense.
  - Sorting reorders the top-level rows only, with sub-levels staying under their parent, the rule F06 already had.
  - The expand arrow sits inside the name cell, as on the Categories page, not in a column of its own as on the Tax page.
  - The Category filter lists top-level categories only and hides a category with everything below it. F06 follows the same rule.
  - Expanded rows are kept through month and tab changes on the Accounts page; sorting and filter still reset with the month.
  - F05 is one PR, over the usual size limit, because the table and the API rows change together.
- **F05 spec decisions** (2026-12-21): still one PR after the spec counted 12 code files, not the 9 estimated in the review (13 with the parity report script, which reads the same endpoint and must keep to the top-level rows). Three of them only share what the Categories page already has: the tree order and the indented name with its arrow, which F06 needs too.
- **F03, F06 and F07 review decisions** (2026-12-21):
  - The three features are built in parallel, each in its own session with its own PR, after one shared spec PR.
  - F07 keeps the filter's checklist, by full path, where ticking a category also ticks its sub-levels. This replaces the "pick one category plus Direct only" filter.
  - F06 lists every top-level category, zeros included, but only the sub-levels with an expense that year.
  - The annual "Category totals" and "Historic summary average" tabs both list categories A–Z.
- **F08 review decisions** (2026-12-22):
  - The "Historic summary average" tab gets the sub-level breakdown after all, as a new feature F08. This replaces the earlier choice to keep it top-level only; collapsed, it looks as before.
  - Each category row in the historic averages carries its id, parent id, path and direct average, because sub-level names repeat under different parents. The income and totals rows stay as they are.
  - A sub-level is listed when it has an expense, on itself or below it, in any year shown, with 0.00 in the other years.
  - The "(direct)" line, rounding, sorting and filter follow the F05 and F06 rules, with years in place of months; both annual tabs share one set of expanded rows.
  - F08 is one PR, server and page together.
- **F08 spec decisions** (2026-12-22):
  - The historic list keeps its shape; each item gains category id, parent id, path and direct average, left empty on the income and totals rows.
  - Total despesas adds the top-level rows only, and Resultado finds the Investment category by id, the first top-level one in saved order.
  - Each year's averages come from the same month roll-up as the annual totals, so the current year matches the Category totals tab.
  - The income rows stay top-level rows that can't expand, sorting and filtering with the categories as today.
  - The parity report reads the top-level historic rows only.

### By the AI (review these)

**Tree rules**
- Path separator is ` › `; a category name can't contain it.
- Names are unique among siblings, case-insensitive, like today's flat rule.
- Active is per category but effective down the tree: deactivating a parent hides its sub-levels from pickers; they keep their own value for when it is reactivated.

**Moving**
- Moving is done with a Parent field in the edit dialog, not drag and drop.
- A move can never change a category's effective Investment or Tithe flag; such a move is refused. So a sub-level can't leave or enter the Dizimo or Investimento tree, and past tithe and Resultado figures never change because of a move. To do it anyway, change the category on the expenses.
- Turning Investment on, or deactivating, a category above a Pots account's category (Reserva) is not refused, as today for the Pots category itself.
- The Parent field is a plain select by path; only the pickers of F04 get type-to-filter.

**Deleting**
- A top-level category with sub-categories is refused: delete or move them first.
- Deleting a sub-level also moves its own sub-categories up to the parent; refused on a name clash there.
- A recurring bill that remembered the deleted category remembers the parent instead.
- A sub-level that is a Pots account's category can't be deleted, as today.

**Pickers**
- The plain select becomes a combobox with type-to-filter on any part of the path.
- Pot withdrawals don't offer a Pots account's category **or anything below it**, nor anything in an Investment tree.
- The pot withdrawal default (category named like the pot) prefers the match nearest the top level.

**Totals**
- Rows are collapsed by default, so the grids show the same rows and figures as today until you expand.
- Tithe keeps the per-expense "counts as tithe" switch; a sub-level such as `Dizimo › Offer` is still a tithe category.

**Filters**
- A category with both direct expenses and sub-levels has a "(direct)" line in the checklist, as in the totals tables, instead of a "Direct only" checkbox. A partly ticked category shows as partly ticked.
- The filter works from the full path; transaction rows don't need the category id.

**Annual totals (F06)**
- The "(direct)" line shows when any month's direct amount is not zero. The PRD said the year's, but then a refund in another month could hide it and the months would not add up.
- Expanded rows survive a year or tab change, like the month table.
- The category column is not fixed while scrolling: the PRD said it was, but it never has been.
- Rows with an expand arrow are now the same height as the others, in this table and in the month's Category totals.

**Deleting (F03)**
- The category list itself carries the counts, so a plain delete's refusal gives them in its message and needs no special error format.
- Every category delete now shows its error in the dialog, which stays open while saving, instead of above the table.

**Out of scope**
- Budgets, charts, income categories, import by path, bulk re-categorising of old expenses, merging categories, per-sub-level flags, a stored path or closure table.

**Priorities**
- F01, F02, F04 and F05 are essential (priority 1). F03, F06 and F07 are priority 2; F08 is priority 3.
