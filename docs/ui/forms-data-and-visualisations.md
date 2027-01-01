# Forms, Data, Trees, Charts, and Totals

Component and hook names refer to `src/Financial.Web/src`.

## Forms

### Month/year selection

Choosing a month and year uses one control, the native `<input type="month">`, for a page filter and for a form field
alike. Never two separate fields.

#### Year-only selection

A year alone uses the native `<input type="number">`, with no minimum or maximum unless the workflow needs one.
`AnnualSummaryPage.tsx` is the reference.

### Default field order

1. Date and time
2. Related entity or classification (type, account, broker, bank, card, category, investment)
3. Description and free text
4. Quantity, price, amount, fees
5. Optional details and notes
6. Save and Cancel

Another order needs a reason in the workflow and a line here.

Documented exceptions:

- **Paying a card statement** (`PayCardStatementForm`, and the Pay form in `CardStatementsTab`): the payer or
  statement comes before Date, because it decides the amount and Date rarely changes.
- **Settling a two-currency Settlement account** (`SettlementEntryForm` in Settle mode): Currency comes before Date,
  because it fills Paid by, Amount and the converted value. New and Edit entry keep Date first.
- **Paying a recurring bill** (`PayRecurringBillForm`): the Bill comes first, because it fills the other fields. Those
  follow Date, Bank, Category, Description, Value.
- **Admin dialogs for a named entity** (`CategoryFormDialog`, `InvestmentAccountFormDialog`, `AssetLineFormDialog`): Name
  comes first, because it identifies the record.

### Layout

- By default, forms use a grid of 4 columns on wide layouts, 2 on medium and 1 on narrow (`react.md` §Layout).
- Typical widths: date, type, quantity, price, amount and fees take 1 column; account, broker, category and investment
  1 or 2; descriptions 2 or more; notes the full width.
- Do not make one very wide row, and do not force every field to the same width.
- The grid is for a set of independent fields. A dialog that is a sequence of choices, such as `MoveAssetDialog`, uses a
  simple vertical layout.

### Add/Edit variant layout continuity

When Add and Edit show different fields, the shared fields, the error under the title and the Save/Cancel row stay in the
same place in both. Leave empty rows instead of moving them up.

### Remembered values

A new form starts with the date and the choices (account, category, type) last used in this browser session, as long as the
date fits the month on the screen. Amounts and free text are never remembered: they start empty, unless the form fills
them from a balance, statement or bill. Use `utils/createFormDefaults.ts`.

Exception: a new asset record (`AssetRecordForm`) always starts with today, because its date is rarely used twice, and with the amounts of the newest record, which it names, because most change little.

### Field rules

Every field has a visible label, a suitable control and width, an accessible name, a clear validation behaviour and a
logical tab order. A placeholder is not a label.

- **Required fields:** Fluent `Field`'s `required` prop. Do not add your own asterisk.
- **Help:** Fluent's `InfoLabel` when the label is not enough. Use a tooltip only for a few words without interaction.
  "Target Balance" in `BalanceAdjustmentForm.tsx` is the reference. Exception, by the user's request: Settings → Tithe
  shows its explanation as a visible `hint`.
- **Read-only values** use `components/ReadOnlyInput`, never a `disabled` input, which keyboard and screen-reader users
  skip. An input that is locked only sometimes sets `readOnly` with the same `filled-darker` look.
- **Fixed context**, such as the account a form was opened from, uses `components/LockedValue`, never a `Field` around
  static text. Use `ReadOnlyInput` instead when the value belongs to the record being edited.
- **Money, amount, quantity and price** use `components/NumberField`, never `<Input type="number">`:
  - The user types freely, with a dot or a comma decimal. An ambiguous number, such as `1.234,56`, is not guessed.
  - It formats only when the field loses focus: 2 decimals by default, `QUANTITY_DECIMALS` for quantities. It never
    rounds or hides digits.
  - Pass `inputMode="text"` when negatives are allowed, because the iOS decimal keypad has no minus.
  - Read it with `parseValidatedNumber`, or `optionalAmount` for an optional field. Text that cannot be read fails
    validation and is never saved.
  - Day, year, count and percentage fields keep their own inputs.
- **A sentence with a calculated value** has only the number in bold: "Current calculated balance for Barclays:
  **£2,344.37**".
- **An itemised result after saving** uses a `MessageBar` with `intent="success"` and a `.data-table` Fluent `Table`, with
  its own CSS file for any variant.

### Form actions and saving

- One primary action with a specific label. Save and Cancel stay together.
- Destructive actions are clearly separate.
- While saving, show progress on the button and prevent a second submit.
- A failed save keeps the values. Ask before discarding only when there are unsaved changes.
- A page with one long form (`AssetRecordsPage`) also asks before the user leaves it: `useLeaveGuard` holds back the move to
  another page and turns on the browser's warning on closing or reloading the tab.
- Saving a changed asset record (`UpdateAssetRecordDialog`) asks whether to update it or add a new one, because each record is a dated picture
  and replacing one loses it. Other forms save without asking.
- After a save, update the grids, totals and charts that depend on it.
- Success messages appear at the top centre of the window (the one `Toaster` in `App.tsx`).
- Save, Cancel and Confirm have no icon. Icons are for Add, Edit and Delete.

### Batch async progress

An action that works through a list in the background, such as checking prices, behaves like `CurrentValuesPage.tsx`:

- a progress bar with completed and total items, not a spinner;
- a line below it: `Fetching {n} of {total}: {item}…`;
- at the end: `Completed! Loaded {loaded} of {total} {items}.`;
- the button that started it is disabled until it ends;
- a failed item shows its message and does not stop the rest.

### Validation

- Validate in the browser and on the server where appropriate.
- Show each error near its field, with a specific message: "Enter a quantity greater than 0.", never only "Invalid value"
  or "Required."
- Do not use colour alone.
- After a failed submit, focus goes to the invalid field. With more than one, a summary at the top lists each message as a
  link to its field and takes the focus.
- Admin dialogs get the summary from `EntityFormDialog`. An inline form uses `useFieldErrorSummary`, as
  `SettlementEntryForm` does. It drops a field once it is fixed and disappears with fewer than two left.

## Action buttons (applies everywhere — pages, dialogs, panels, grids alike)

A button that performs an action (creates, refreshes, moves, deletes, checks, submits) looks the same everywhere:

- **Primary** (`appearance="primary"`). Two actions side by side are both primary; neither is reduced because there are
  two. Do not write "+" as a text character.
- **On the left**, directly above or beside what it acts on. Never pushed right with `space-between`, `flex-end` or
  `margin-left: auto`, page headers included.
- **Standard size.** `size="small"` is only for icon buttons, never for an action button with text. No own `font-size` or
  `padding`.

Exceptions:

- **Leaving without a change:** the Cancel of a form or dialog and the Close of a read-only dialog are
  `appearance="secondary"`. The whole button row still stays on the left.
- **Apply refund** (`RefundApplicationPanel`): "Leave not applied" and "Remove choice" are secondary, because they are the
  alternatives to its recommended action.

When you open a file to fix a button, check every action button in it.

## Data grids

### Grid create/new actions

The "New X" button goes directly above the grid it adds rows to, on the left.

### Trigger-to-form naming consistency

The button, the form title and the confirm button name the same thing:

| | Create | Edit |
|---|---|---|
| Button | New expense | (row's Edit icon) |
| Form title | New expense | Edit expense |
| Confirm | Add expense | Save |

- An action with its own verb keeps it: "Transfer to", "Settle", "Pay card statement", "Withdraw from pots". The form title
  uses the same words, and the confirm names the action ("Transfer", "Save settlement").
- A form's confirm button never says only "Submit", "Confirm" or "OK".
- Check and fix all three together.

Text rules:

- **Sentence case** everywhere: only the first word, proper nouns and acronyms have a capital. A page name inside a
  sentence is lowercase. A menu path keeps the menu's words ("Admin → CashFlow → Accounts"). "Pots", the account type,
  keeps its capital.
- **Full stop** on validation, error and empty-state messages. None on labels, buttons, headings and short success
  messages.
- **One ellipsis character** ("Saving…", "Move…"), never three dots.

### What every grid provides

Provide what applies: clear headers, sort and filter state, selection, keyboard navigation, loading, empty and error
states, stable row height and columns, and paging or virtualisation for large data.

- The first text column takes the remaining width; number and status columns stay compact. Leave no empty gap at the side.
- **Sorting:** `useSortableRows` with `SortableColumnHeader`: unsorted, ascending, descending. Empty values come last.
- **Default sort:** a grid with a date, month or year per row starts with the newest first, even when that column is not the
  main one, such as "First investment" in Portfolio holdings. Use `defaultSort` with `DATE_DESC_SORT`, or the same for
  another column key.
- **No default sort:** a grid without such a column shows no sort arrow and keeps the server's order, such as Mensais by due
  day. The same goes for a fixed calendar that selects a month, such as the Tithe history.
- **A grid loaded in batches as the user scrolls** (`AllAccountTransactionsGrid`) filters on the server, never on the loaded
  rows, and takes its filter values from the server too. Its order is fixed: the header shows the sort but is not a
  button. A failed batch or refresh keeps the rows and offers "Try again".
- **Filters:** All transactions keeps its filters in the address (`useColumnFilterAddress`); other grids keep them in
  component state. A free-text column uses `TextFilterMenu` (contains, ignoring case).
- **The Category filter** is a list of full paths. Ticking a category ticks its sub-levels, and "(direct)" stands for its
  own rows. An option stays on one line, with a tooltip.
- A grid with no totals footer shows "Showing N of M rows" beside Clear filters.
- Header filters are for desktop only. The narrow layout shows only the filtered count and Clear filters.

### Grid row actions

Row actions share one **Actions** column at the right end, never on the left and never one column per action.
`AccountTransactionsGrid.tsx`, through `grid/RowActionsCell.tsx`, is the reference.

- They are icon buttons (`EditRegular`, `DeleteRegular`; `appearance="subtle"`, `size="small"`) with an
  `aria-label` that is also the tooltip.
- The header is `grid/ActionsColumnHeader.tsx`: empty to the eye, named "Actions" for screen readers.
- The column is only as wide as its buttons.
- For a person who can only read, `RowActionsCell` and `ActionsColumnHeader` render nothing. A cell that spans the grid adds
  `useActionsColumnCount()` to its columns. A grid whose actions only open things, such as the one of `TaxPage.tsx`, renders
  `ActionsCell` with `IconAction` and its own header, so a viewer keeps them.

| Actions in a row | Show |
|---|---|
| 1 to 3 | All as icons |
| 4 or more | The 2 most used as icons, the rest in a "More actions (⋯)" menu named `More actions for {row}` |

No grid needs that menu yet. Build it with Fluent's `Menu` parts, as `StatusMenuButton.tsx` does.

Exceptions:

- `CardStatementsTab.tsx` uses named text buttons in `.data-table__col--action-wide`.
- In `AccountTransactionsGrid.tsx`, a pending charge shows Confirm, Move, Edit and Delete, and a refund on a card that
  tracks part payments shows Apply refund, Move, Edit and Delete. All four are icons.
- `AssetLinesPage.tsx` shows Move up, Move down, Edit and Delete, all as icons, because a line is moved several places by
  pressing the same button again.

An icon that only shows a state, such as a lock, is not an action and stays out of this column.

**Rows that belong to another screen:**

- They still have Edit and Delete. The description stays plain text, never a link.
- Edit opens the record where it lives.
- An action that cannot run here stays focusable but does nothing, with a tooltip that says where to do it
  (`editBlockedReason`, `deleteBlockedReason`): "Unmark the statement to remove this payment."
- No row has an empty Actions cell.
- Both transaction grids take these decisions from `rowEdit` and `rowDeleteBlockedReason` in `accountActions.ts`.
- `MonthTransactionsGrid.tsx` is the reference for a grid with rows of several screens: Edit opens the account screen with
  the form open, a statement payment opens the card's Statements tab, and an income with no bank opens the Income tab.
  Delete asks for confirmation and happens in place. Its accessible names add the account and category, so the two sides of
  a transfer differ.

**While a delete runs**, the other rows' Delete is blocked but focusable, with the tooltip "Another delete is in
progress." (`grid/rowDeleteState`).

**After a row disappears**, focus goes to the same control of the row that took its place, then to the previous row, then
to the grid's heading, table or "New" button. Pass the grid's region to `useRowFocusRecovery` and set
`onFocus={recordRowFocus}` on it. The region covers only the grid.

### Row a link points to

When a link opens a grid to show one row, mark the row; do not open it for editing.

- It has `aria-current="true"` and the class `account-screen__row--viewed` (background and a side bar).
- It scrolls into view once, after the content above has settled. It does not scroll if the user already has, or while an
  editable control has the focus.
- Old filters must not hide it.
- Focus goes to the heading of the grid's section.

`AccountTransactionsGrid.tsx` and `CardStatementsTab.tsx` are the reference.

### Chart filter/mode toggle ("chip") pattern

A chart's period, display mode or grouping is one choice out of several. Use `components/FilterTabList`, never a group of
`<button>`s. It needs a visible `label` or an `aria-label`.

### Alignment and financial values

- Text aligns left; numbers and money align right; dates align the same way in every row. Do not centre by default.
- Currency, decimals, signs, dates and locale are consistent. Percentage, currency, quantity, price and rate are easy to
  tell apart.
- A missing value uses `components/MissingValue` or `orMissing(value, format)`, never a bare dash or an empty cell. Its
  label is "Not available" by default; say more when it is known ("None", "Ongoing", "Loading").
- When a dash means something else and repeats, explain it once next to the grid with `components/DashLegend`, only for the
  dashes the grid is showing. Do not make each dash a focusable tooltip; that is for a status with its own detail, such as
  a price badge.
- Every table has an accessible name: `aria-labelledby` its heading, or an `aria-label`. `tablesAreNamed.test.ts` checks it.

### Totals

- **Label and look:** a clear label, and the value in bold (`<strong>`). Split a formatted sentence so only the values are
  bold.
- **What it covers:** say whether it is filtered, for the period or for everything. A total that ignores the filter names
  what it covers, "Total (all categories)", with `allItemsTotalLabel`. A total of filtered rows shows the row count.
- **Markup:** total rows go in the grid's `<tfoot>`, outside sorting and filtering, and the first cell's card label is
  "Total". A line below the grid is a `role="group"` named "Totals for {grid label}" (`totalsLabel` when the
  label already says "totals"). Put row borders on the cells: a `<tr>` border is not drawn.
- **Several columns with totals:** use `TotalsGrid`'s `columnTotals`: one footer row per currency, each total under its
  column.
- **A figure worked out from others** is shown as a sum the user can follow, with `components/CalculationCard`: one line per
  part, signed as it is applied, and the result in bold. `isSubtotal` marks a subtotal and `startsGroup` a new part. The
  result's label says its meaning in words ("Surplus", "Balance owed"). Exception: "What you owe today"
  (`CardBreakdownPanel`) is a list, because its lines carry dates and links.
- Totals update after changes and never look editable.

## Tree views

Trees show a clear hierarchy, expand and collapse, a visible selection, keyboard navigation, loading for children that
load later, empty branches, and an accessible expanded state. Do not rely on indentation alone.

## Charts and graphs

A chart answers a question; it is not decoration. It has a title, units, labels, a period, a legend when there are several
series, helpful tooltips, and loading, empty and error states.

- **Empty:** when no month has a value other than zero, every view shows "No values in this period." in the chart's place.
  `components/MonthChartBody` does this for month charts.
- **Accessible data:** a month chart has a "Table" option beside Bar and Line, which shows `components/MonthTotalsTable` in
  its place. A tooltip alone is not enough, because it needs a mouse.
- **Markup:** the chart is `role="img"` named by its title, with Recharts' keyboard layer off
  (`accessibilityLayer={false}`).
- Series differ by more than colour where needed.

### Status indicators

A coloured sign, such as the position dot, always has its meaning in text. Without text beside it, give it `role="img"` and
an `aria-label` (`InvestmentTree.tsx`). With text beside it, mark it `aria-hidden="true"` (`DetailPanel.tsx`).

### Series color

- One series is blue: `var(--colorBrandForeground1)`, never grey.
- Series colours are theme variables, so they follow light and dark mode. The only hex values are the credit types'
  `--credit-type-*` (`CreditsTab.css`), with a value for each mode.
- Buy and Sell use the success and danger variables. Categories, such as the allocation
  pie, use `colorPalette*BorderActive` colours with at least 3:1 contrast in both themes.
- `styles/charts.css` styles the shared parts: axes, grid, tooltip and legend.

### Value labels

- Every bar chart shows its value above the bar (below for a negative one) when the bar is at least as wide as the label.
  When there is no room, leave the labels out.
- A stacked bar shows one label, its total.
- Use `components/ChartValueLabel` with Recharts' `LabelList`. The text colour does not depend on the bar's colour.
- Chart text is 12px, from `CHART_TEXT_STYLE` in `styles/chartText.ts`. It is a number, not a variable, because Recharts
  measures it.
- Y axes use `width="auto"`, so labels are never cut.

### Month-axis labels

Every month axis uses `MM/yyyy`, such as `09/2025`, from `formatMonthKey` in `utils/formatters.ts`. Never "Sep".

## Grid-and-chart pages

For one grid and one chart over the same data:

- Period filters are at the top, above both.
- **A grid that fits in 260 to 450px** goes in a resizable left panel, with the chart on the right (`SplitPanel`). Example: the
  Price history of a share holding.
- **A wider grid** goes below a full-width chart. Example: Transactions.
- The "New" button is directly above the grid.

Exception: Credits is stacked although its grid would fit beside the chart, to match Transactions.

### Resizable split panels are keyboard-operable

The divider is focusable with a visible focus. It has `role="separator"`, `aria-orientation` and the `aria-value*`
attributes. Arrow keys resize it in steps, and Home and End go to the limits, which are the same as with the mouse.
`SplitPanel` does all of this.

In a stacked view there is no divider: the chart has a fixed height and the tab scrolls.

## Inline form, dialog, drawer, or page

| Use | For |
|---|---|
| Inline form | Short, repeated entry where the grid, chart or totals nearby matter |
| Dialog | A focused decision, a confirmation, or short work that blocks the page |
| Drawer | Details, filters or secondary editing that keep the page in view, often for the selected row or tree item |
| Page | Long or multi-stage work |

### "New X" create actions are inline forms, not popup dialogs

A "New X" button for a grid opens an inline form on the same page, never a dialog, so the grid, chart and totals stay in
view. Edit uses the same form, filled from the row. The account screen (`AccountScreenPage.tsx`, `AccountActionBar.tsx`) is
the reference: the form opens between the action bar and the grid.

Confirmations, such as deleting, may use a dialog.

**Exception — admin entities:** Broker, Category, Income source, Investment account, Portfolio, Recurring bill, Pots
(Manage pots), Asset, Asset line and Account use a dialog (`decisions/ADR-006-admin-crud-modal-dialogs.md`). Do not extend
the list without a documented reason.

### Transaction workspace default

Keep the transaction form inline between the chart and the grid, unless its complexity makes that impractical. Do not move
it to a dialog only to save space.
