# P75 Category Sub-Levels

## 1. Executive Summary

Category sub-levels turn the CashFlow category list into a tree. Today the app has a flat list of 14 categories (Gleison, Casa, Mercado, Dizimo, Investimento, Reserva and others), and every expense belongs to exactly one of them. With this PRD a category can have a parent, so `Gleison` can be broken down into `Gleison › Clothes` and `Gleison › Clothes › Sportswear`. An expense still belongs to exactly one category, at any depth, and assigning it straight to `Gleison` stays valid.

It is for the single user of this self-hosted tool, who wants to see where the money inside a category goes without losing the category totals the rest of the app depends on (month result, annual summary, tithe, Resultado).

Every category shows two figures: its **direct** amount (expenses assigned to that exact category) and its **total** (direct plus everything below it). A top-level category's total is the same number the app shows today, so nothing changes until the user adds a sub-level. Totals are worked out from the tree when they are read; only the parent link is stored.

## 2. Problem and Opportunity

### The Problem

**A category total can't be broken down**
- The 14 categories are broad: `Gleison` mixes clothes, sport, lunches and gifts in one figure.
- The only way to see what is inside a category is to filter the transactions grid and read the descriptions one by one.
- The Annual summary shows 12 monthly totals per category and no way to see which part of a category grew.

**Adding detail today breaks the existing totals**
- Creating a new flat category such as "Gleison clothes" takes that spend out of `Gleison`, so month-on-month and year-on-year figures for `Gleison` stop being comparable.
- The historic summary average works by category, so a split category shows as a drop in one row and a new row with no history.

**Hierarchy has been deferred twice**
- P33 (tithe accuracy) chose a per-expense "counts as tithe" switch and deferred nested categories such as `Dizimo › Offer` to a future PRD.
- P39-F06 (category CRUD) left category hierarchy out of scope.

**Category names are assumed to be unique everywhere**
- Month category totals are grouped by category name, and the annual totals and transaction rows identify a category by its name only.
- The same sub-level name under two parents (`Clothes` under `Gleison` and under `Ariana`) would be merged into one row or be impossible to tell apart.

### The Opportunity

- **Break down without breaking totals:** a parent's total always includes its sub-levels, so every existing figure (month result, annual totals, Resultado, tithe) stays the same when sub-levels are added.
- **Optional, expense by expense:** the user adds a sub-level only where they want detail, and may keep assigning to the parent. The parent's direct amount shows what was not broken down.
- **Nothing to migrate:** existing categories become top-level categories as they are, and existing expenses keep their category.
- **Unambiguous names:** every place that shows a category shows its full path, and totals are keyed by category id.

## 3. Target Audience

### Primary Users

**The household finance owner**
- Records every expense by hand, on desktop and mobile, and reviews the month's category totals and the annual summary.
- Wants more detail inside a few categories, not a new category scheme.
- Expects every existing total to keep matching past months and the spreadsheet history.

## 4. Objectives

### Product Objectives

- **Allow** any category to have sub-levels, with no depth limit, while an expense keeps exactly one category.
- **Show** a direct amount and a rolled-up total for every category in the month and annual category totals.
- **Keep** every existing total unchanged for categories with no sub-levels and for top-level categories after sub-levels are added.
- **Make** category names unambiguous wherever a category is shown or picked.
- **Protect** expenses from being orphaned when a sub-level is moved or deleted.

### Success Metrics

- 100% of the existing categories and expenses load unchanged after the release, with no migration command and no data version change (the file stays at version 5).
- For any month and year, the sum of top-level totals equals the "Category total" and "Total despesas" figures the app showed before the release, to the penny.
- For every category in every view, total = direct + the sum of its children's totals, to the penny.
- A sub-level can be created and used on an expense in under 30 seconds: 1 action on the Categories page plus 1 selection in the expense form.
- 0 expenses without a valid category after any move or delete of a sub-level.

## 5. User Stories

### F01. Category Tree
- As a user, I want a category to have an optional parent so that I can break a category into sub-levels.
- As a user, I want to assign an expense to a top-level category or to any sub-level so that detail is optional.
- As a user, I want the same sub-level name under different parents so that `Clothes` can exist under each person.
- As a user, I want my existing categories and expenses to stay exactly as they are so that nothing changes until I add a sub-level.
- As the system, I want sub-levels to take the Investment and Tithe flags of their top-level category so that tithe and Resultado calculations stay consistent inside a tree.

### F02. Manage Sub-Levels
- As a user, I want to see the categories as an indented tree on the Categories page so that I understand the structure.
- As a user, I want an "Add sub-category" action on any category so that I can create a sub-level in place.
- As a user, I want to change a category's parent in the edit dialog so that I can move it, with everything below it, to another place in the tree.
- As a user, I want renaming a category to change only its name so that its expenses and sub-levels follow.
- As a user, I want deactivating a category to hide it and its sub-levels from the pickers so that I stop using a whole branch at once.

### F03. Delete a Sub-Level in Use
- As a user, I want to delete a sub-level that has expenses and have them moved to its parent so that I don't have to re-categorise them one by one.
- As a user, I want to see how many expenses and sub-categories will move before I confirm so that I know what the delete does.
- As a user, I want a top-level category in use to stay protected from deletion so that I can't lose a category by accident.

### F04. Category Pickers with Paths
- As a user, I want every category picker to show the full path (`Gleison › Clothes › Sportswear`) so that I can tell same-named sub-levels apart.
- As a user, I want to type any part of the path to find a category so that picking stays fast with many categories.
- As a user, I want the picker to keep remembering my last category so that repeated entries stay quick.

### F05. Month Category Totals Breakdown
- As a user, I want each category row in the month's Category totals to show its rolled-up total so that the figures match what I see today.
- As a user, I want to expand a category to see its sub-levels and its direct amount so that the breakdown always adds up to the total.
- As a user, I want collapsed rows by default so that the grid looks the same as today until I expand one.

### F06. Annual Category Totals Breakdown
- As a user, I want to expand a category in the Annual summary "Category totals" tab so that I see each sub-level's 12 monthly totals, annual total and average.
- As a user, I want Total despesas and Resultado to stay the same as today so that the annual figures remain comparable.
- As a user, I want the "Historic summary average" tab to keep one row per top-level category so that past years stay comparable.

### F07. Transaction Category Filters
- As a user, I want the Category column in the transaction grids to show the full path so that I know exactly where an expense is.
- As a user, I want filtering by `Gleison` to include all its sub-levels so that the filtered spend matches the category total.
- As a user, I want to tick a category's "(direct)" line on its own in the filter so that I can find the expenses that were not broken down.

### F08. Historic Average Breakdown
- As a user, I want to expand a category in the Annual summary "Historic summary average" tab so that I see each sub-level's average for every year.
- As a user, I want the top-level rows to keep their rolled-up averages, collapsed by default, so that past years stay comparable.
- As a user, I want a category I expand to stay expanded in both annual tabs so that I can switch between totals and averages without opening it again.

## 6. Functionalities

### F01. Category Tree

**Provides:**
- Category tree: each category's id, name, parent id, full path, depth, own active state, effective active state, effective Investment and Tithe flags, whether it has sub-categories, whether it has references (used by F02, F03, F04, F05, F06, F07)

**Capabilities:**
- A category gains one optional field, the parent category. A category with no parent is top-level. All 14 existing categories are top-level.
- There is no depth limit.
- An expense keeps a single category and may use any category in the tree, including one that has sub-levels. The same applies to the bill payment expense, the pot withdrawal expense and the Pots account's category.
- **Names are unique among siblings**, case-insensitive, as the flat rule is today. Top-level names stay unique among top-level categories. The same name may exist under different parents.
- **Full path** is derived, never stored: the names from the top-level category down, joined by ` › ` (for example `Gleison › Clothes › Sportswear`). A category name can't contain `›`.
- **Tree order** is parents before their children, with the categories at every level, top level included, sorted alphabetically (case-insensitive). Every list, picker and grid in this PRD that says "tree order" uses it.
- **Flags are inherited.** Investment and Tithe are set on top-level categories only. A sub-level's effective flags are those of its top-level category. Every rule that reads a flag today (tithe totals, "counts as tithe", Resultado, pot withdrawal eligibility, Pots account category) reads the effective flag. When a sub-level is created or edited, any Investment or Tithe value sent is ignored.
- **Active is per category, effective down the tree.** A category is effectively active when it and all its ancestors are active. New expenses require an effectively active category, as they require an active one today.
- **A parent must be valid:** it exists, it is not the category itself and it is not one of the category's own descendants. Categories never form a loop through their parents; a data file where they do fails to load.
- **Storage:** the parent id is an optional key on the category, left out when the category is top-level. The data file version stays 5 and no migration step is needed. A parent id that points to no category stops the file from loading, with the same "referenced but not found" error an unknown expense category gives today.
- **Totals group by top-level category until F05 and F06.** The month category totals, the annual category totals, the historic summary averages and Resultado put each expense under its top-level category. A sub-level never shows as a row of its own, and every figure stays what it would be if the expense were on the top-level category. F05 and F06 replace this with the breakdown in the month and annual category totals; the historic summary averages keep it.
- The category list endpoint returns every category with the fields listed under Provides, in tree order.
- The public API shape changes (category, create and update contracts gain the parent), so the OpenAPI snapshot and the generated web types are regenerated in the same change.

**Experience:**
- No visible change on its own beyond the API: every screen keeps working with the 14 top-level categories, and the totals show top-level categories only. F02 adds the screens that create sub-levels.

**Error Handling:**
- Parent not found: "The parent category was not found."
- Parent is the category itself or one of its sub-categories: "A category can't be moved under itself or one of its sub-categories."
- Duplicate sibling name: "A category named "Clothes" already exists under Gleison." (top level: "A category named "Clothes" already exists.", as today).
- Name contains `›`: "A category name can't contain ›."
- Data file with an unknown parent id: the load fails and names the category and the missing parent id.

### F02. Manage Sub-Levels

**Consumes:**
- F01: category tree (id, name, parent id, full path, depth, own and effective active state, effective Investment and Tithe flags, has sub-categories, has references)

**Capabilities:**
- The Admin › CashFlow › Categories page shows the categories as an indented tree in one table: Name (indented by depth, with an expand/collapse control on categories that have sub-levels), Active, Investment, Tithe and the row actions.
- Row actions: **Add sub-category**, Edit, Delete. "New category" in the page header keeps creating a top-level category.
- The Active column shows the category's own value. A category that is active itself but sits below an inactive category shows "Yes (parent inactive)", so the state is not carried by colour or indentation alone.
- Delete is blocked in the confirmation dialog for a category that has sub-categories, as it is today for a category in use: "Delete or move the sub-categories of Gleison first." F03 replaces this for sub-levels with the move to the parent.
- The create/edit dialog gains a **Parent** field: "None (top level)" or any category shown by its full path, in a plain select in tree order (the type-to-filter combobox belongs to F04). In edit, the category itself and its descendants are not offered.
- **Moving** is changing the Parent in the edit dialog. The whole subtree moves with the category, and its expenses follow because they point to the category, not to its path.
- The Investment and Tithe switches are editable only when Parent is "None (top level)". For a sub-level they show the inherited values, disabled, with the hint "Inherited from Gleison".
- **A move never changes a category's effective Investment or Tithe flag.** A move that would is refused, so tithe and Resultado figures of past months never change because of a move. This covers every case: a sub-level can't leave or enter the `Dizimo` or `Investimento` tree, a top-level category with a flag on can't go under a category without it, and a Pots account's category can't go under an Investment category. A sub-level of an unflagged tree can become top-level, with both flags off.
- Turning Investment on for a top-level category, or deactivating a category, is not refused when a Pots account's category is below it. This is today's rule for the Pots account's own category, which can be edited freely after the account is saved.
- Deactivating a category makes its whole subtree effectively inactive. The sub-levels keep their own Active value, so reactivating the parent brings them back as they were.
- "Show inactive" filters on effective active state (today it filters on the category's own value): an inactive branch is hidden unless the switch is on.
- Rename changes only the name; paths everywhere update because they are derived.

**Experience:**
- The tree opens fully expanded. Expand/collapse state is not remembered between visits.
- "Add sub-category" opens the dialog with Parent prefilled with that row's category and focus on Name.
- On save the dialog closes, the table reloads and the saved row is visible (its ancestors are expanded).
- When Parent changes in edit and the category has expenses or sub-levels, the dialog shows a note before saving: "Moves this category and its 3 sub-categories to Ariana. Totals of Gleison and Ariana will change for every month."
- States: loading skeleton for the table; empty state with the "New category" action; inline field errors for name and parent; the Save button shows progress and is disabled while saving; a server error shows in the dialog and keeps the typed values; closing a dialog with unsaved changes asks for confirmation, as the other Admin dialogs do (the category dialog keeps using the shared entity form dialog, which already provides it).
- Keyboard: rows are reachable in order, expand/collapse works with the keyboard and announces its state, and indentation is not the only cue for depth (each row's accessible name is its full path).
- On mobile the Investment and Tithe columns follow the page's existing narrow-screen behaviour; the indentation step is small enough that three levels stay readable at 375 px.

**Error Handling:**
- Duplicate sibling name at the destination when moving: "A category named "Clothes" already exists under Ariana." on the Parent field when the parent was changed, on the Name field otherwise.
- A move that would change the effective Investment or Tithe flag: "Moving Offer out of Dizimo would change whether its expenses count as tithe. Change the category on those expenses instead." (the wording names the flag and the tree involved).
- The category was deleted in the meantime: "This category no longer exists." in place of the server's "Category '<id>' was not found.", and the table reloads.

### F03. Delete a Sub-Level in Use

**Consumes:**
- F01: category tree (parent id, full path, has sub-categories, has references)

**Provides:**
- Category tree: each category's expense count, count of sub-categories one level down, and the Pots account that uses it

**Capabilities:**
- A category with no expenses, no sub-categories and no account using it is deleted as today, at any level.
- A **sub-level** that has expenses or sub-categories can be deleted by moving what it holds to its parent, in one save:
  - its expenses take the parent as their category;
  - its sub-categories one level down become children of the parent, with everything below them;
  - a recurring bill whose remembered category is the deleted one remembers the parent instead.
- The parent's total is unchanged by the delete; its direct amount grows by the deleted category's direct amount.
- The delete is refused when one of the moved sub-categories has the same name as an existing child of the parent.
- The delete is refused when the category is a Pots account's category, as today.
- A **top-level** category that has expenses is refused as today. A top-level category that has sub-categories is refused too.
- The category tree reports each category's expense count, its count of sub-categories one level down, and the Pots account that uses it, so the dialog shows them before anything is sent.
- The API answers a plain delete of a sub-level in use with a conflict whose message names the counts and the parent; the move happens only when the request says to move them to the parent.

**Experience:**
- Delete on an unused category shows today's confirmation. The in-use confirmation below extends the same delete dialog.
- Delete on a sub-level in use shows: "Delete Gleison › Clothes? Its 42 expenses and 1 sub-category move to Gleison. Gleison's totals don't change. This can't be undone." with "Move to Gleison and delete" and "Cancel". Cancel has the initial focus.
- After the delete a success message says "Deleted Clothes. 42 expenses and 1 sub-category moved to Gleison." and the table reloads. A delete that moves nothing says "Deleted Clothes."
- While deleting, the confirm button shows progress and both buttons are disabled.

**Error Handling:**
- Top-level category in use: "Cannot delete a category that is still used by a transaction." (unchanged).
- Top-level category with sub-categories: "Delete or move the sub-categories of Gleison first."
- Name clash on the way up: "Gleison already has a sub-category named "Sportswear". Rename one of them first."
- Category of a Pots account: "Reserva › Emergency is the category of the account Pots. Choose another category for that account first."
- Save failure: nothing is moved or deleted, and the dialog stays open with the error; the same button tries again. This holds for every category delete.

### F04. Category Pickers with Paths

**Consumes:**
- F01: category tree (id, full path, effective active state, effective Investment flag)

**Capabilities:**
- Every category picker lists categories by full path, in tree order: the expense form, the bill payment expense fields (pay recurring bill and the UK expense prompt), the pot withdrawal form and the Pots account's category in the account dialog.
- Each picker offers the effectively active categories that its current rule allows, with the rule applied to effective flags (F02 already switched the pickers to the effective active state, spec decision 3):
  - expense and bill payment: every effectively active category;
  - pot withdrawal: effectively active, not Investment, and not a Pots account's category or anything below one;
  - Pots account category: effectively active and not Investment, or the one already saved.
- A picker that holds a saved category that is no longer offered shows it as "Gleison › Clothes (no longer available)".
- The server's active-category check accepts the category a saved expense or pot withdrawal already holds, even when it is no longer active once its parents count, so editing one keeps its category. Choosing a different inactive category is still refused, and a bill payment, which always creates a new expense, still refuses an inactive one.
- Typing filters the list: an option matches when every typed word appears in its path, case-insensitive. "sport" finds `Gleison › Clothes › Sportswear`, "gle clo" finds `Gleison › Clothes` and everything below it.
- The remembered category (last expense category, a bill's last paid category) keeps working by id and may be a sub-level.
- The pot withdrawal default (the category named like the pot) matches on the category's own name; when several match, the one nearest the top level wins.
- The tithe field in the expense form appears when the selected category's effective Tithe flag is on.

**Experience:**
- The picker is the Fluent combobox with type-to-filter in place of today's plain select, one shared category picker modelled on the ticker picker of the asset dialog; with no text typed it lists everything, so picking a top-level category takes the same number of actions as today.
- Options show the full path, with no indentation. The selected value shows the full path, cut at the end when too long, with the full path in the title.
- "No categories match" is shown when the filter has no results. Required-field validation and its message are unchanged.

### F05. Month Category Totals Breakdown

**Consumes:**
- F01: category tree (id, name, parent id, full path, depth)

**Provides:**
- Roll-up rule: for a set of expenses, each category's direct amount and its total (direct plus the totals of all categories below it) (used by F06)

**Capabilities:**
- The month category totals return one row per category that has an expense in the month or has a category below it that does (so a parent whose amounts cancel out to 0.00 still has its row), with: category id, name, parent id, full path, direct amount and total. Rows are keyed by id, no longer by name, and come in tree order. This replaces F01's grouping by top-level category.
- Direct = the sum of the month's expenses assigned to that exact category. Total = direct + the totals of its children. Expenses are placed in a month by the same reporting date as today.
- The month's "Category total" (used by the month result) is the sum of the top-level totals and is the same figure as today.
- Amounts keep their sign rules: a negative expense (refund, pot withdrawal counter-entry) reduces its category's direct amount and every total above it.

**Experience:**
- The Category totals grid on Accounts › Summary shows the top-level categories A–Z, collapsed, with their rolled-up totals. When no sub-level is in use, the rows and figures are the same as today; only the order changes.
- A category with sub-levels that have amounts in the month has an expand arrow inside its name cell, as on the Categories page (F02). Expanded, it shows its sub-levels indented below it, each with its total, and, when the parent's direct amount is not zero, a first line "Gleison (direct)" with the direct amount. The expanded lines of a category always add up to its total.
- Sub-levels expand the same way, to any depth.
- Sorting applies to the top-level rows; sub-levels stay under their parent in tree order, and the "(direct)" line stays first.
- The Category column filter lists the top-level categories, as today; leaving one out hides it with everything below it.
- On a narrow screen, where rows stack, a sub-level shows its parent's path before its name, as on the Categories page.
- Amounts stay right-aligned; the footer total is the sum of the top-level totals and does not change when rows are expanded.
- Expand state is kept while the user stays on the Accounts page, through month and tab changes. Sorting and filter reset with the month, as today.

### F06. Annual Category Totals Breakdown

**Consumes:**
- F01: category tree (id, name, parent id, full path, depth)
- F05: roll-up rule (direct amount and total per category)

**Capabilities:**
- The annual category totals return every top-level category, as today, and each sub-level with an expense that year on itself or below it, in the tree's order, with: category id, name, parent id, full path, 12 monthly totals, annual total and average (all rolled up), plus the same figures for its direct amounts.
- Averages follow today's rule (the current month is left out), applied to each row's own series.
- Total despesas is the sum of the top-level rows, the same figure as today. Resultado uses the rolled-up total of the top-level Investment category.
- The "Historic summary average" tab keeps one row per top-level category (F08 lets these rows expand), with rolled-up values, now listed A–Z like the "Category totals" tab, without the gap after Reserva. Its synthetic rows (Resultado, Total despesas, Salary and the others) are unchanged.

**Experience:**
- The "Category totals" tab shows top-level rows collapsed, as today. Expanding a category shows its sub-levels indented, and a "Gleison (direct)" line when its direct amount is not zero in at least one month; in every month column the expanded lines add up to the parent's figure.
- Sorting and the category filter follow the F05 rules: both act on the top-level rows, and everything below a row stays with it.
- Expanded rows stay expanded when the year or the tab changes, until the page is left.
- The totals rows at the bottom don't change when rows are expanded.
- The table keeps today's layout: horizontal scroll when it doesn't fit, and one card per row on phones, where a sub-level shows its path.

### F07. Transaction Category Filters

**Consumes:**
- F01: each category's full path, which also names the categories above it

**Capabilities:**
- Transaction rows carry the category's full path. The Category column in the All transactions grid and in the account screen's transactions grid shows it.
- The Category column keeps its checklist, where several categories can be ticked. It lists the categories of the rows in the grid, and every category above them, by full path in tree order.
- Ticking or unticking a category does the same to all its sub-levels; each sub-level can still be changed on its own. A category whose sub-levels are only partly ticked shows as partly ticked.
- A category that has both direct expenses and sub-levels among the rows also has a "Gleison (direct)" line, so its direct expenses can be listed or left out on their own.
- The All transactions footer "spend" (shown when the category column is filtered) sums the filtered rows, as today: with only `Gleison` ticked it gives the spend of Gleison and all its sub-levels among the rows the grid lists, and with only "Gleison (direct)" ticked the spend assigned to Gleison itself.

**Experience:**
- The checklist's search box uses the same type-to-filter matching as the pickers.
- The All transactions filter stays in the page address, as today.
- Sorting the Category column sorts by full path, so a category's sub-levels sort next to it.

### F08. Historic Average Breakdown

**Consumes:**
- F01: category tree (id, name, parent id, full path, depth)
- F05: roll-up rule (direct amount and total per category)
- F06: the annual tabs' expanded rows, sorting and filter rules

**Capabilities:**
- The historic summary averages return, for each year, every top-level category, as today, and each sub-level with an expense on itself or below it in any of the years returned, in the tree's order. Each category row carries its category id, parent id, full path, its rolled-up average and the average of its direct amounts.
- A sub-level is returned in every year, with 0.00 in the years where it has no expense.
- Averages follow today's rule (the current month and later months are left out), applied to each row's own series. Each is rounded on its own, so the lines below a category may differ from its average by a cent.
- Total despesas is the sum of the top-level rows, and Resultado, Salary, Tax difference and Dividendo/Juros are unchanged. These rows carry no category id.

**Experience:**
- The tab shows top-level rows collapsed, as today. Expanding a category shows its sub-levels indented, and a "Gleison (direct)" line when its direct average is not zero in at least one year.
- Sorting by a year column and the Category filter act on the top-level rows, and everything below a row stays with it, as in F05 and F06.
- The "Category totals" and "Historic summary average" tabs share one set of expanded rows: a category expanded in one is expanded in the other, and stays expanded when the year or the tab changes, until the page is left.
- The income and totals rows don't change or move when rows are expanded.
- The table keeps today's layout: horizontal scroll when it doesn't fit, and one card per row on phones, where a sub-level shows its path.

## 7. Out of Scope

**Budgets and planning**
- Budgets per category or per sub-level. The app has no budgets today.

**Import and migration**
- The spreadsheet import tools keep resolving the 14 top-level category names; they don't create or resolve sub-levels by path.
- Bulk re-categorising of existing expenses into new sub-levels. Old expenses stay on the parent until edited one by one.
- A stored path or a closure table. With a few dozen categories the tree is walked when totals are read.

**Category management**
- Drag and drop to move categories. Moving is done with the Parent field.
- Reordering categories or sub-levels by hand.
- Flags per sub-level (a non-tithe sub-level under Dizimo, an investment sub-level under a spending category). The per-expense "counts as tithe" switch stays as it is.
- Merging two categories, or deleting a top-level category in use.
- A depth limit.

**Reports**
- Charts by category. The app has none.
- Income categories. Income is grouped by income source, not by category.

## 8. Dependency Graph

| # | Feature | Priority | Dependencies |
|---|---------|----------|--------------|
| F01 | Category Tree | 1 | None |
| F02 | Manage Sub-Levels | 1 | F01 |
| F03 | Delete a Sub-Level in Use | 2 | F01, F02 |
| F04 | Category Pickers with Paths | 1 | F01 |
| F05 | Month Category Totals Breakdown | 1 | F01 |
| F06 | Annual Category Totals Breakdown | 2 | F01, F05 |
| F07 | Transaction Category Filters | 2 | F01 |
| F08 | Historic Average Breakdown | 3 | F01, F05, F06 |

### Execution Waves
Features within the same wave can be built in parallel. A wave starts only after every feature in earlier waves is complete.

- **Wave 1**: F01
- **Wave 2**: F02, F04, F05, F07
- **Wave 3**: F03, F06
- **Wave 4**: F08

### Priority levels
- **1** = Essential — product does not work without it
- **2** = Important — significant value addition
- **3** = Desirable — incremental improvement

```mermaid
graph TD
  F01[F01 Tree] --> F02[F02 Manage]
  F01 --> F03[F03 Delete]
  F02 --> F03
  F01 --> F04[F04 Pickers]
  F01 --> F05[F05 Month totals]
  F01 --> F06[F06 Annual totals]
  F05 --> F06
  F01 --> F07[F07 Filters]
  F01 --> F08[F08 Historic averages]
  F05 --> F08
  F06 --> F08
```

## 9. Acceptance Criteria

### F01. Category Tree
- [x] **P75-F01-category-tree-01** A data file at version 5 with no parent ids loads unchanged; every category is top-level and every expense keeps its category.
- [x] **P75-F01-category-tree-02** A category saved with a parent is written with its parent id; a top-level category is written without the key; the file version stays 5.
- [x] **P75-F01-category-tree-03** A category can be created under a parent at any depth (a fifth level under four existing levels is accepted).
- [x] **P75-F01-category-tree-04** Creating `Clothes` under `Gleison` and under `Ariana` both succeed; a second `clothes` under `Gleison` is refused with the sibling-name message.
- [x] **P75-F01-category-tree-05** Setting a category's parent to itself or to one of its descendants is refused.
- [x] **P75-F01-category-tree-06** A name containing `›` is refused.
- [x] **P75-F01-category-tree-07** The category list returns each category's full path, depth, effective active state and effective flags, parents before children.
- [x] **P75-F01-category-tree-08** A sub-level under `Dizimo` reports Tithe on; a sub-level under `Investimento` reports Investment on; neither can have its own flag set.
- [x] **P75-F01-category-tree-09** An expense can be created on a category that has sub-levels and on a sub-level.
- [x] **P75-F01-category-tree-10** An expense on a sub-level whose parent is inactive is refused for new entries, with the same message as an inactive category today.
- [x] **P75-F01-category-tree-11** A tithe-month total includes an expense on a sub-level of `Dizimo` that counts as tithe.
- [x] **P75-F01-category-tree-12** A data file whose category points to a missing parent fails to load with an error naming the category.
- [x] **P75-F01-category-tree-13** A data file whose categories form a loop through their parents fails to load.
- [x] **P75-F01-category-tree-14** With 40.00 on `Gleison` and 150.00 on `Gleison › Clothes` in a month, the month category totals show one `Gleison` row of 190.00 and no `Clothes` row; the annual totals and historic averages show the same 190.00 under `Gleison`.
- [x] **P75-F01-category-tree-15** An expense on a sub-level of `Investimento` counts in Resultado.
- [x] **P75-F01-category-tree-16** Creating or editing a sub-level with Investment or Tithe sent as true saves it with its top-level category's flags.
- [x] **P75-F01-category-tree-17** The category list is in tree order, top-level categories included.
- [x] **P75-F01-category-tree-18** The category list returns a sub-level of an inactive category with its own Active value and as not effectively active.

### F02. Manage Sub-Levels
- [x] **P75-F02-manage-sub-levels-01** The Categories page shows sub-levels indented under their parent with an expand/collapse control operable by keyboard.
- [x] **P75-F02-manage-sub-levels-02** "Add sub-category" on a row opens the dialog with that row as Parent.
- [x] **P75-F02-manage-sub-levels-03** Changing Parent in edit moves the category and everything below it; its expenses now roll up to the new parent.
- [x] **P75-F02-manage-sub-levels-04** The Parent field never offers the category itself or its descendants.
- [x] **P75-F02-manage-sub-levels-05** Investment and Tithe switches are disabled for a sub-level and show the inherited values.
- [x] **P75-F02-manage-sub-levels-06** A move that would change the category's effective Investment or Tithe flag is refused with the "would change" message: a sub-level out of `Dizimo`, a category into `Investimento`, a top-level category with Tithe on under a category without it, and a Pots account's category under an Investment category.
- [x] **P75-F02-manage-sub-levels-07** A sub-level of a category with neither flag can be moved to the top level and has both flags off.
- [x] **P75-F02-manage-sub-levels-08** Deactivating a parent hides it and its sub-levels when "Show inactive" is off, and removes them all from the pickers; reactivating it restores the sub-levels that were active.
- [x] **P75-F02-manage-sub-levels-09** A category that is active itself below an inactive category shows "Yes (parent inactive)" in the Active column.
- [x] **P75-F02-manage-sub-levels-10** Delete is blocked in the confirmation dialog for a category with sub-categories, with the "Delete or move the sub-categories" message.
- [x] **P75-F02-manage-sub-levels-11** Saving a category deleted in the meantime shows "This category no longer exists." and reloads the table.
- [x] **P75-F02-manage-sub-levels-12** A duplicate name after a parent change is shown on the Parent field.
- [x] **P75-F02-manage-sub-levels-13** Renaming a parent changes the path shown for all its sub-levels and their expenses.
- [x] **P75-F02-manage-sub-levels-14** Loading, empty, validation, saving, server-error and unsaved-changes states behave as on the other Admin CRUD dialogs.

### F03. Delete a Sub-Level in Use
- [x] **P75-F03-delete-a-sub-level-in-use-01** An unused sub-level with no sub-categories is deleted with today's confirmation.
- [x] **P75-F03-delete-a-sub-level-in-use-02** Deleting a sub-level with expenses shows the count of expenses and sub-categories and the parent's name before anything changes, with the focus on Cancel.
- [x] **P75-F03-delete-a-sub-level-in-use-03** After confirming, every expense of the deleted sub-level has the parent as its category and its sub-categories are children of the parent.
- [x] **P75-F03-delete-a-sub-level-in-use-04** The parent's total for every month is the same before and after the delete.
- [x] **P75-F03-delete-a-sub-level-in-use-05** A recurring bill that remembered the deleted category now remembers the parent.
- [x] **P75-F03-delete-a-sub-level-in-use-06** The delete is refused when a moved sub-category's name clashes with a child of the parent, and nothing changes.
- [x] **P75-F03-delete-a-sub-level-in-use-07** The delete is refused when the sub-level is a Pots account's category, naming the account.
- [x] **P75-F03-delete-a-sub-level-in-use-08** A top-level category with expenses or with sub-categories is refused, each with its own message.
- [x] **P75-F03-delete-a-sub-level-in-use-09** A plain delete request for a sub-level in use, without the move instruction, changes nothing and its message gives the counts.
- [x] **P75-F03-delete-a-sub-level-in-use-10** When the save fails, nothing is moved or deleted, and the dialog stays open with the error and can be tried again.

### F04. Category Pickers with Paths
- [x] **P75-F04-category-pickers-with-paths-01** The expense form, bill payment fields, pot withdrawal form and Pots account dialog list categories by full path in tree order.
- [x] **P75-F04-category-pickers-with-paths-02** Typing "sport" shows `Gleison › Clothes › Sportswear`; typing text that matches nothing shows "No categories match".
- [x] **P75-F04-category-pickers-with-paths-03** A category whose ancestor is inactive is not offered.
- [x] **P75-F04-category-pickers-with-paths-04** The pot withdrawal picker doesn't offer Investment categories, a Pots account's category, or any sub-level of either.
- [x] **P75-F04-category-pickers-with-paths-05** When several categories are named like the pot, the pot withdrawal default is the one nearest the top level.
- [x] **P75-F04-category-pickers-with-paths-06** The last used expense category is preselected when it is a sub-level.
- [x] **P75-F04-category-pickers-with-paths-07** Selecting a sub-level of `Dizimo` shows the "counts as tithe" field.
- [x] **P75-F04-category-pickers-with-paths-08** A saved category that is no longer offered is still shown as "<path> (no longer available)" when editing, in the expense form and the pot withdrawal form, and stays selected on save.
- [x] **P75-F04-category-pickers-with-paths-09** The picker is fully operable by keyboard and each option's accessible name is its full path.

### F05. Month Category Totals Breakdown
- [x] **P75-F05-month-category-totals-breakdown-01** With 40.00 on `Gleison`, 50.00 on `Gleison › Clothes` and 100.00 on `Gleison › Clothes › Sportswear` in a month: Gleison shows direct 40.00 and total 190.00; Clothes direct 50.00 and total 150.00; Sportswear direct 100.00 and total 100.00.
- [x] **P75-F05-month-category-totals-breakdown-02** Collapsed, the grid shows one `Gleison` row with 190.00.
- [x] **P75-F05-month-category-totals-breakdown-03** Expanded, `Gleison` shows "Gleison (direct)" 40.00 and `Clothes` 150.00; expanding `Clothes` shows "Clothes (direct)" 50.00 and `Sportswear` 100.00.
- [x] **P75-F05-month-category-totals-breakdown-04** No "(direct)" line is shown when a category's direct amount is zero.
- [x] **P75-F05-month-category-totals-breakdown-05** Two sub-levels named `Clothes` under different parents appear as separate rows under their own parents.
- [x] **P75-F05-month-category-totals-breakdown-06** The month's "Category total" and the month result equal their values before any sub-level existed for the same expenses.
- [x] **P75-F05-month-category-totals-breakdown-07** A refund on a sub-level reduces that sub-level's total and every total above it.
- [x] **P75-F05-month-category-totals-breakdown-08** With -50.00 on `Gleison` and 50.00 on `Gleison › Clothes` in a month, the `Gleison` row is shown with total 0.00 and expands to both lines.
- [x] **P75-F05-month-category-totals-breakdown-09** A month with no sub-level amounts renders the same rows and figures as before this PRD, listed A–Z, with no expand arrow.
- [x] **P75-F05-month-category-totals-breakdown-10** Sorting by Category or Total reorders the top-level rows only; expanded sub-levels stay under their parent.
- [x] **P75-F05-month-category-totals-breakdown-11** The Category filter lists top-level categories only, and leaving `Gleison` out hides it with its sub-levels and its "(direct)" line.
- [x] **P75-F05-month-category-totals-breakdown-12** A category expanded in one month is still expanded after changing month, or after switching to another Accounts tab and back.

### F06. Annual Category Totals Breakdown
- [x] **P75-F06-annual-category-totals-breakdown-01** Each top-level row's monthly totals, annual total and average include all its sub-levels.
- [x] **P75-F06-annual-category-totals-breakdown-02** Expanding a category shows its sub-levels and its "(direct)" line; in each month column the expanded lines add up to the parent's figure.
- [x] **P75-F06-annual-category-totals-breakdown-03** The "(direct)" line is shown when a month's direct amount is not zero, even if the year adds up to zero, and hidden when every month is zero.
- [x] **P75-F06-annual-category-totals-breakdown-04** Total despesas and Resultado for a year equal their values before any sub-level existed for the same expenses.
- [x] **P75-F06-annual-category-totals-breakdown-05** Sorting and the Category filter act on top-level rows only; everything below a row stays with it.
- [x] **P75-F06-annual-category-totals-breakdown-06** A sub-level with no expense that year, on itself or below it, is not listed; every top-level category still is.
- [x] **P75-F06-annual-category-totals-breakdown-07** Category rows run A–Z in both the "Category totals" and the "Historic summary average" tab.
- [x] **P75-F06-annual-category-totals-breakdown-08** The "Historic summary average" tab shows one row per top-level category with rolled-up values and no sub-level rows. F08 makes these rows expandable; collapsed, the tab still shows exactly this.
- [x] **P75-F06-annual-category-totals-breakdown-09** A category expanded in one year is still expanded after changing the year or the tab.

### F07. Transaction Category Filters
- [x] **P75-F07-transaction-category-filters-01** The Category column shows the full path in the All transactions grid and the account screen grid.
- [x] **P75-F07-transaction-category-filters-02** With only `Gleison` ticked, the grid lists the expenses of `Gleison`, `Gleison › Clothes` and `Gleison › Clothes › Sportswear`.
- [x] **P75-F07-transaction-category-filters-03** With only "Gleison (direct)" ticked, only the expenses assigned to `Gleison` itself are listed.
- [x] **P75-F07-transaction-category-filters-04** "(direct)" is listed only for a category with both direct expenses and sub-levels among the rows.
- [x] **P75-F07-transaction-category-filters-05** With the F05 example's three expenses listed in the grid, the footer spend is 190.00 with only `Gleison` ticked, and 40.00 with only "Gleison (direct)" ticked.
- [x] **P75-F07-transaction-category-filters-06** Unticking `Gleison › Clothes` also unticks `Gleison › Clothes › Sportswear` and shows `Gleison` as partly ticked.
- [x] **P75-F07-transaction-category-filters-07** Sorting by Category puts a category's sub-levels next to it.

### F08. Historic Average Breakdown
- [ ] **P75-F08-historic-average-breakdown-01** Each top-level row's average for every year includes all its sub-levels and equals its value before F08.
- [ ] **P75-F08-historic-average-breakdown-02** Expanding a category shows its sub-levels, in tree order, and its "(direct)" line, each with an average for every year.
- [ ] **P75-F08-historic-average-breakdown-03** A sub-level is listed when it or a category below it has an expense in any year shown, with 0.00 in the years where it has none; a sub-level with no expense in any year is not listed.
- [ ] **P75-F08-historic-average-breakdown-04** The "(direct)" line is shown when the direct average is not zero in at least one year, and hidden when it is zero in every year.
- [ ] **P75-F08-historic-average-breakdown-05** Two sub-levels with the same name under different parents are separate rows, each with its own averages.
- [ ] **P75-F08-historic-average-breakdown-06** Sorting by a year column and the Category filter act on top-level rows only; everything below a row stays with it.
- [ ] **P75-F08-historic-average-breakdown-07** A category expanded in either annual tab is expanded in the other, and still expanded after changing the year or the tab.
- [ ] **P75-F08-historic-average-breakdown-08** Total despesas, Resultado, Salary, Tax difference and Dividendo/Juros show the same values as before F08 and don't move when rows are expanded.

### Cross-Feature Integration
- [x] A sub-level created on the Categories page (F02) is returned by the category tree (F01) with the right parent, path and inherited flags.
- [x] The delete confirmation (F03) shows the counts and parent path that the category tree (F01) reports, and after the delete the tree no longer has the category.
- [x] A sub-level created in the tree (F01) appears in every picker (F04) by its full path, and an expense saved with it is stored with that category.
- [x] The month totals (F05) use the tree's parent links (F01): moving a sub-level to another parent moves its amounts to the new parent's total.
- [x] The annual totals (F06) give, for each month, the same direct amount and total per category as the month totals (F05) for that month.
- [x] The annual rows (F06) follow the tree's order and paths (F01).
- [x] The transaction filter (F07) uses the full path (F01) to include descendants: an expense on a sub-level created in the tree is listed when filtering by its top-level category.
- [ ] For the current year, the historic averages (F08) give each category and its direct line the same average as the annual totals (F06).
