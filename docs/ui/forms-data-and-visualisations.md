# Forms, Data, Trees, Charts, and Totals

## Forms

### Month/year selection

Any place the user picks a month and year together — a page's primary scope
(e.g. CashFlow Monthly's top-of-page period filter) **or** a form field
(e.g. a credit-card expense's Invoice Month) — uses **one control**, not two
separate fields the user operates independently. Web's native
`<input type="month">` is the reference: a single edit surface that holds
month and year together, with a built-in calendar affordance for picking the
value visually rather than typing/spinning it.

#### Year-only selection

Distinct from the month+year picker above — a scope that's just a bare year
(e.g. `AnnualSummaryPage`'s year filter, with no month component at all) uses
Web's native `<input type="number">` (spinner, native invalid-input
handling). It imposes no min/max on the year — match that unless a workflow
specifically calls for bounds. `AnnualSummaryPage.tsx` is the reference.

### Default field order

Unless an approved financial workflow requires another order:

1. Date and time
2. Related entities and classifications
3. Description and free-text detail
4. Quantity, price, amount, fees, and other financial values
5. Optional metadata
6. Actions

For a transaction form, the normal sequence is:

1. Date
2. Type
3. Account, broker, bank, card, category, or investment
4. Merchant and description
5. Quantity, unit price, amount, and fees
6. Notes
7. Save and Cancel

Documented exceptions:

- **Paying a card statement** (`PayCardStatementForm` from the bank,
  `CardStatementsTab`'s Pay form from the card): the payer or statement
  choice comes before Date, because Date defaults to today and rarely
  changes while that choice drives the amount (P60 F08 spec). Settling a
  Nothing due statement's pot withdrawals reuses the card's Pay form, so Bank
  comes before Date there too (P62 F04 spec).
- **Settling a two-currency Settlement account** (`SettlementEntryForm` in
  Settle mode): Currency comes before Date, because choosing it re-fills
  Paid by, Amount and the converted value from that currency's balance,
  while Date defaults and rarely changes (the same reasoning as paying a
  card statement). New entry and Edit entry keep Date first.
- **Paying a recurring bill** (`PayRecurringBillForm`): the Bill picker comes
  first, because the expense fields only appear, pre-filled, once a bill is
  chosen; the fields themselves (`BillExpenseFields`) follow the default
  order: Date, Bank, Category, Description, Value.

### Layout

Use a content-aware responsive form grid:

- Wide desktop: normally 4 columns
- Medium layout: normally 2 columns
- Narrow layout: normally 1 column

Typical field spans:

- Date, type, quantity, unit price, amount, and fees: 1 column
- Account, broker, category, and investment lookups: 1–2 columns
- Merchant and description: 2 or more columns
- Notes: full available group width

Do not create one ultra-wide row merely because the window is wide.
Do not force every field to equal width.

### Add/Edit variant layout continuity

When an entity's Add/Create and Edit forms are separate views with different
field sets by design, any field that appears in both variants — plus the
general error under the title and the trailing Save/Cancel action row — must occupy the same
absolute grid row in both views. Reserve empty, fixed-height rows in the
shorter variant for fields it doesn't show, rather than compacting its
shared field/action rows upward, so the value someone is editing and the
buttons they'll press stay in the same place whether they just opened Add or
Edit for the same entity. This does not require both variants to have the
same field count or add fields neither design calls for — it only fixes the
vertical position of what they already share.

### Field rules

Every editable field requires:

- Visible label
- Appropriate input control
- Accessible name
- Required indicator where relevant
- Contextual help where relevant
- Clear validation behavior
- Appropriate width
- Logical tab order

Do not use placeholders as labels.

**Read-only values:** a value the user can see but not change (a source
asset on edit, a statement amount, the account of a snapshot) uses
`components/ReadOnlyInput` — focusable, `readOnly`, `filled-darker` — never a
`disabled` input, which keyboard and screen-reader users skip. An input that
locks only in some states (a settled expense) sets `readOnly` with the same
`filled-darker` appearance while locked.

**Fixed context:** the account a form was opened from (the locked bank of a
pay or transfer form, the card of a refund, a settlement's currency) is not
a form value but the context the form acts in. It uses
`components/LockedValue`: a label and a bold value in a group named by the
label, never a Fluent `Field` around static text. Use `ReadOnlyInput` when
the value belongs to the record being edited.

**Money, amount, quantity and price inputs:** use `components/NumberField`
(a Fluent `Field` + `Input`), never `<Input type="number">`. It is a text box
with `inputMode="decimal"` (pass `inputMode="text"` on a field that takes
negatives, because the iOS decimal keypad has no minus key), so the user types
freely: `12`, `12.5`,
`1,234.56`, and a comma decimal (`1234,5`) when the comma is followed by one or
two digits and there is no dot. A comma group that cannot be thousands
(`0,123`, `1.234,56`) is unreadable, not guessed. It formats only when the
field loses focus, never while typing, with `decimals` fixed places (default
2; quantities use `QUANTITY_DECIMALS`, the 8 places `formatN8` shows in the
grids) and thousands separators in the app locale (`APP_LOCALE` in
`utils/formatters.ts`, which the grid formatters use too). It never rounds or
hides what was typed: digits beyond `decimals` stay visible. Focus selects the
whole value without changing it. Unreadable text stays as typed and the field
shows "Enter a number, for example 1,234.56." once the user has left it; the
form's own message takes its place when the form has one. The form state
receives a plain decimal string (`1234.5`, never `1,234.50` or `1.2e-7`), or
the unreadable text unchanged. Forms read it with `parseValidatedNumber` (or
`optionalAmount` for an optional field), which uses the same grammar as the
field (`utils/numberInput.ts`), so unreadable text fails validation with the
same message and is never saved. Day, year, count and percentage fields are
not money and keep their own inputs.

**Required indicator mechanism:** Web uses Fluent's `Field` component's
first-class `required` prop (`<Field label="X" required>`), which renders a
visible asterisk after the label and wires `aria-required` on the control —
do not hand-roll a separate asterisk.

**Contextual help mechanism:** for a field whose meaning isn't obvious from
its label alone, Web uses Fluent's `InfoLabel` in place of a plain string
label — `<Field label={{children: (_, props) => <InfoLabel {...props}
info="...">Label</InfoLabel>}}>` — which renders a trailing info button
opening a `Popover` with the explanation, and handles the `aria-owns`/focus
wiring itself. Use `InfoLabel` (not a plain tooltip) when the explanation is
more than a few words or needs any interaction — a plain tooltip is for
short, non-interactive text only. `BalanceAdjustmentForm.tsx`'s "Target
Balance" field is the reference. Exception, by the user's request: the
Settings → Tithe page keeps its legacy-setting explanation as a visible Field
`hint` beside "Ignore investment income through", because the user asked for
help text next to that field rather than behind an info button.

**Inline computed-value sentence bolding:** a prose sentence reporting a
computed value (e.g. "Current calculated balance for Barclays: £2,344.37",
"Adjustment of £4.20 recorded") bolds only the numeric portion, the same
"bold the value, not the label" principle as the Totals rule below — see
that rule's note on splitting a single bound/formatted string into separate
label/value elements, since you cannot bold part of one string.
`BalanceAdjustmentForm.tsx` is the reference.

**Post-submit itemized result view:** a one-time confirmation shown after a
form submits, itemizing what was recorded (e.g. a summary of amounts per
pot), uses a `MessageBar intent="success"` for the
confirmation line, and Fluent's `Table` with the shared `.data-table` CSS
class for its itemized rows — the same pattern every grid in this app uses
(`docs/ui/react.md` "Grid row height"), even though this one is a static,
one-time confirmation snippet rather than a grid a user sorts or filters.
Give the result its own small component-local CSS file for any table
variant it needs (e.g. a narrower value column) rather than reaching into
another page's stylesheet for classes it doesn't own.

### Form actions and saving

- Use one primary form action.
- Use specific action labels.
- Keep related Save and Cancel actions together.
- Keep destructive actions visually and spatially distinct.
- Prevent duplicate submission while saving.
- Show progress on the initiating action.
- Preserve values after failed save.
- Confirm discarding only when unsaved changes exist.
- Update dependent grids, totals, and charts after successful changes.
- Success toasts show at the top centre of the window (the one `Toaster` in
  `App.tsx`), so they don't cover the buttons of the lowest row.

**Save/Cancel/Confirm icons:** none. Fluent's own convention reserves
leading icons for actions where recognition value is high (Add, Delete,
Edit) and leaves primary form-submit actions as plain text — every existing
form already follows this. Do not add an icon to Save/
Cancel/Confirm to "match" a grid's Add/Edit/Delete icons; those are a
different action category.

### Batch async progress

An action that fetches or processes a list of items one at a time in the
background (e.g. checking current prices for every held asset) follows one
shared shape, not an ad hoc spinner:

- A determinate progress bar, driven by completed/total item count —
  not an indeterminate spinner, since the total is known up front.
- A text line under the bar naming the current item (the one that finished
  last, when several are fetched at the same time): `Fetching {n} of
  {total}: {item}…`.
- On completion, replace the progress line with a short result summary:
  `Completed! Loaded {loaded} of {total} {items}.`
- Disable the action that started the batch for its duration, so it can't be
  triggered twice concurrently.
- Surface a failure the same way an individual item's error would appear
  elsewhere in the app (message text, not a silent stop) — do not let one
  failed item abandon the rest of the batch without explanation.

This is drawn directly from `Financial.Web`'s `CurrentValuesPage.tsx` (native
`<progress>` + the `progress` state of `usePriceCheck`); this section names it
as the standard so any future batch-fetch feature matches it instead of
inventing a new one.

### Validation

- Validate client-side and server-side where appropriate.
- Keep field errors near the affected control.
- Use an error summary when several errors exist. Admin dialogs get one from
  `EntityFormDialog` (`FieldErrorSummary`): when a Save leaves more than one
  field invalid, a summary at the top lists each message as a link to its
  field and takes focus instead of the first field; with one invalid field,
  focus goes straight to it.
  The inline Settlement entry form (`SettlementEntryForm`) does the same.
  Both use `useFieldErrorSummary`: the summary drops each field once it is
  fixed and disappears when fewer than two remain or the form switches mode,
  so it never lists errors that are gone. Give a new inline form the same
  hook rather than copying the submit sequence.
- Make messages specific and actionable.
- Example: “Enter a quantity greater than 0.”
- Do not use only “Invalid value” or “Required.”
- Focus the first actionable error after failed submission where appropriate.
- Do not use colour alone for invalid state.

## Action buttons (applies everywhere — pages, dialogs, panels, grids alike)

Any button that performs a real action — creates something, refreshes data,
moves or deletes an entity, runs a check, submits a form — gets the **same**
treatment everywhere. This is not a grid-specific rule;
it covers a grid's own "New X" create trigger just as much as an Admin list
page's page-level "Create X" header button, a section's Refresh button, a
detail panel's contextual Move/Delete action row, and a form's Save button.

- **Style: primary-appearance, always.** `appearance="primary"`, using the
  pinned brand blue from `decisions/ADR-005-brand-and-status-colors.md` — the
  same blue, same size, everywhere. Don't hand-draw a "+" as a text character
  — that is the drift this rule exists to prevent. Two peer action buttons sitting side by side (New income
  split/New withdrawal; Move…/Delete portfolio; Transfer to/Transfer
  from) both stay primary, left-aligned, in the same style — never
  demote one to a lesser style just because there are two, and never treat
  a Move/Delete pair as if it were a Save/Cancel pair.
- **Position: left**, directly above or beside the content it acts on —
  never right-aligned via `justify-content: space-between`/`flex-end` or
  `margin-left: auto` — even when the button sits in a page header next to a title, where
  `space-between` is the single most common way this rule gets silently
  violated. CashFlow Monthly's Bank tab is the reference for a grid's own
  create trigger; every other tab under it (Expense, Credit Card, Income)
  must match, not the other way around.
- **Size: standard.** No ad hoc `font-size`/`padding` overrides, and no
  `size="small"` on a full action button with a visible text label —
  `size="small"` is reserved for compact icon-only row actions inside a
  grid (see "Grid row actions" below), not a page- or panel-level action.

**The one sanctioned exception**: a dialog's own dismiss button — a
confirmation dialog's Cancel, the button that backs out of the
Save/Delete/Confirm decision the dialog itself presents, or a read-only
dialog's Close, which leaves without changing anything (the Tax page's Bens
e Direitos dialog) — stays `appearance="secondary"` (grey, not blue).
The dialog's whole action row (Confirm + Cancel together) still moves left
as a group, matching this app's own inline-form action-row convention
rather than Fluent's default right-aligned dialog-footer convention — only
the dismiss button's *color* is exempt, never the row's *position*. A dismiss button being grey
is the only sanctioned "lesser style" anywhere in this rule; nothing else
earns it — a Refresh button, a Move button, a Delete-as-a-page-action
button are not "cancel-shaped" just because they aren't the single most
important action on the page.

**Exception — Apply refund:** in `RefundApplicationPanel`, "Leave not applied"
and "Remove choice" save something but stay secondary, because they are the
alternatives to the panel's one recommended action, "Apply N suggestions".

**Fix the whole file, not just the named button.** An audit or bug report
that names two broken buttons on a page does not mean the other three on
the same page are already correct — when a file is open for this reason,
check every action button in it, not only the ones named. A page with three
matching blue, left-aligned buttons and two left on the old grey/
right-aligned style looks *more* broken afterward, not less: the
inconsistency becomes the story instead of being fixed away. This is the
same "fix the whole chain together" principle as
"Trigger-to-form naming consistency" below, applied to styling instead of
wording.

## Data grids

### Grid create/new actions

A button that creates a new row for a grid (New expense, New income, New
transfer, New balance correction, etc.) follows the "Action buttons" rule
above like every other action button. The one grid-specific detail: position
it **directly above the grid it creates rows for**, left-aligned — not
floating in an unrelated toolbar elsewhere on the page.

### Trigger-to-form naming consistency

The "New X" trigger button, the form it opens, and that form's own confirm
action must all name the same thing, so cause and effect are traceable
without re-reading anything: **trigger button → form title → confirm
button**. The account screen's expense action (`AccountActionBar.tsx` →
`ExpenseForm.tsx`) is the reference: the trigger reads "New expense", the
form's own title reads "New expense" (and "Edit expense" once populated from
an existing row), and the confirm button reads "Add expense" (and "Save" once
editing) — never a generic
"Submit"/"Confirm"/"OK" that drops the entity name. Admin dialogs follow the
same shape: the page's "New broker" button opens a dialog titled "New broker"
whose confirm reads "Add broker"; editing a row opens "Edit broker" with
"Save". All of these labels, like every other piece of UI text, use sentence
case (`design-tokens.md`): only the first word, proper nouns and acronyms are
capitalised. A page name used mid-sentence is lowercase too ("will be archived
into historic investments"), while a navigation path quotes the menu labels
exactly ("Admin → CashFlow → Accounts") and Pots, the account type's name,
keeps its capital. Validation, error, load- and save-failure and
empty-state messages are full sentences ending with a full stop ("Date is
required.", "No income recorded for this month."); short labels, button text,
headings and brief status toasts ("Expense added") have none. Progress text,
truncation and a button that opens a further step use the single ellipsis
character ("Saving…", "Move…"), never three full stops.

Do not let the form re-title itself into different wording once open (e.g.
a "Transfer to" trigger opening a form titled "Move money") — the trigger's
noun carries through unchanged into both the form title and the confirm
button, in every mode (create and edit). A trigger that names its own
action with a verb instead of "New X" (Transfer to, Transfer from, Settle,
Pay card statement, Withdraw from pots) titles the form with the trigger's
own words and confirms with that action ("Transfer", "Save settlement",
"Pay card statement").

**Fix the whole chain together, not one link at a time.** An audit or PRD
item that names only one link (e.g. "the trigger drops the entity name")
does not mean the other two links are already correct — verify all three
before scoping a fix, and fix all three in the same change. A trigger-only
fix can make the chain look *more* broken than before: P38-F03 initially
fixed only the Investment Transaction/Credit/Price triggers to match this
rule, leaving each form's own title and confirm button untouched — the
Transaction form's title and confirm label still read "Add Transaction"/"Add", so the merged trigger ("New Transaction") no
longer matched its own form, a mismatch that didn't visibly exist before
because the trigger was just a bare, unremarkable "New". A reviewer caught
it before merge; the fix was to close all three links in one change rather
than ship the partial one. When a later feature (e.g. an F07-style
"normalize casing/verbs" item) is expected to touch the same three-link
chain a current feature is only partially fixing, either fix the whole
chain now or explicitly hold the trigger fix until the form/confirm fix
ships alongside it.

Grids must provide applicable:

- Clear column headers
- Sort state
- Filter state (All transactions keeps its column filters in the page
  address through `useColumnFilterAddress`, so a refresh or Back restores them;
  other grids keep filters in component state for now). The Category column of
  the transaction grids filters through a checklist of full paths (kind
  `categories` of `ColumnHeaderFilter`), where a category ticks its sub-levels
  with it and reads as partly ticked when only some are, and a "(direct)" line
  stands for the category's own rows. A checklist option stays on one line, with
  its full text in a tooltip on hover and focus. A free-text column
  such as Description filters through `TextFilterMenu`: a case-insensitive
  "contains" search in the same header popover as the checklist filters,
  combined with them and cleared by the same Clear filters. A grid with no
  totals footer (the Account screen's Transactions) shows "Showing N of M
  rows" beside Clear filters. Header filters are desktop-only: the stacked
  narrow layout clips the header row and offers only the filtered count and
  Clear filters
- Selection state
- Keyboard navigation
- Loading state
- Empty state
- Error state
- Stable row height and column layout
- Pagination or virtualization for larger data sets

Let the identifying/label column (leftmost, textual — e.g. "Bank", "Description")
take the remaining width so the grid fills its available space the way a
plain HTML table does by default; keep numeric/status columns compact. Do not
leave fixed-width columns that add up to less than the container width — the
gap reads as an unfinished/broken grid, not intentional whitespace.

### Grid row actions

Row-level actions (Edit, Delete, and similar per-row commands) live in a
single **Actions** column at the **trailing (rightmost)** edge of the grid,
after the data columns — not leading. `AccountTransactionsGrid.tsx` (through
`grid/RowActionsCell.tsx`) is the reference: each row's action `Button`s (`appearance="subtle"`,
`size="small"`, an explicit `aria-label`, no visible text) share one trailing
`TableCell`, using `EditRegular`/`DeleteRegular` from `@fluentui/react-icons`.
This keeps the action affordance in a fixed,
predictable place regardless of how many data columns a given grid has.
The column's header cell is `grid/ActionsColumnHeader.tsx`: it stays visually
blank but carries the accessible name "Actions", so screen readers name the
column; pass the action column's class when it is not the default
`.data-table__col--action`.

Show up to **two** actions as direct icon buttons in the Actions cell (e.g.
Edit and Delete, the pair every grid in this repo has today). This is one
shared `TableCell` — **never one cell or column per action** — with both
buttons adjacent inside it. A grid with only one action still uses this same single-cell shape, just
with one button in it instead of two.

When a row has exactly 3 actions, show all 3 as direct icon buttons — the
third slot is that action's own icon, executing it directly like the other
two. There is no menu and no ⋯ glyph at 3 actions.

Only once a row has **4 or more actions** does a real **More actions (⋯)**
overflow trigger appear: keep the 2 most-frequent as direct buttons and put
everything else — 2 or more actions — behind the ⋯ trigger's menu.

The ⋯ trigger (when one exists, at 4+ actions) needs its own accessible name
(`aria-label="More actions for {row}"`), same
as any other icon-only action. Do not add it for a grid with only 1-3
actions — it's pure visual noise until a row actually grows a 4th action.
No grid in this repo currently needs it; when one does, build the menu with
`Menu`/`MenuTrigger`/`MenuButton`/`MenuPopover`/`MenuList`/`MenuItem` (see
`StatusMenuButton.tsx` for the existing pattern).

A status indicator that isn't clickable (e.g. a lock glyph on a row that can't
be edited) is not a row action and does not count toward this — it stays wherever
it currently sits and never occupies the Actions cell.

`CardStatementsTab.tsx`'s Pay, Settle pot withdrawals, Unmark, Unmark settled,
Due date and Minimum buttons are an exception: they are named text buttons in
`.data-table__col--action-wide`, as the P60 F08 and F13, P62 F04 and P74 F03
specs define them.

`AccountTransactionsGrid.tsx`'s pending charges are an exception: their row shows
four direct icons, Confirm, Move, Edit and Delete, as the P76 F02 spec defines.
Confirm goes once it is used, and the row is back to three icons. The refunds
of a card that tracks part payments are another exception, with four direct
icons: Apply refund, Move, Edit and Delete, as the P74 F05 spec defines.

A row's Edit and Delete are never reached through a link on its description:
the description stays plain text. A row that another screen or record owns
still gets the Edit and Delete icons. Its Edit opens that record where it
lives (the account screen's statement-payment rows open the card's
Statements tab, and pot-operation rows open the deposit or withdrawal, in
place or on its Pots account). A Delete that cannot run here stays focusable
but inert, with a tooltip that says where to do it (the `RowActionsCell`
`deleteBlockedReason` prop): for example "Unmark the statement to remove this
payment.", "Its card statement is paid. Unmark the statement to delete it." or
"Delete it from the pots account." An Edit that cannot run here works the same
way (the `editBlockedReason` prop), for example "Edit from the income." on a
line of an older split income, or "Its BA Amex statement is paid. Unmark it on
the BA Amex account to change it." on a bank's copy of a settled card charge.
No row leaves its Actions cell empty.
Both transaction grids take these decisions from one rule, `rowEdit` and
`rowDeleteBlockedReason` in `accountActions.ts`, and only map the result to
their own callbacks or navigation.

A grid that lists rows owned by several screens edits each row where it
lives and deletes it in place. `MonthTransactionsGrid.tsx` (the Accounts
page's All transactions tab) is the reference: Edit opens the account screen
with that row's form open (`?edit={kind}-{id}` beside `?month=`), a pot
operation as on the account screen (`?operation=`), a statement payment on the
card's Statements tab, and a bankless income on the Income tab
(`?tab=income&edit={id}`); Delete confirms, deletes and refreshes the month
without leaving the grid, under the account screen's rules. Its accessible
names add the account and category ("Edit expense Tesco, 28/10/2026, Barclays,
Groceries"), so the two sides of one transfer or card payment, and the lines of
a split expense, differ.

Each action column sizes to its icon button's own width plus comfortable
padding — never auto/flex-adjusted to share the grid's leftover space the way
the identifying/label column does above. A narrow, fixed action column next
to data columns that stretch to fill the container is the intended contrast,
not a bug to "fix" by letting it grow: a wide, loosely-clickable action column
reads as broken alignment, not intentional whitespace. The action column is
excluded from the "leftmost column takes the remaining width" rule above —
that rule applies to the leftmost *data* column, not the trailing action
column.

Column-header click-to-sort is a designed feature, via the shared
`useSortableRows` hook (`hooks/useSortableRows.ts`) + `SortableColumnHeader`
component — a 3-state cycle (unsorted -> ascending -> descending ->
unsorted), null-last in both directions.

A grid with a genuine per-row date/month/year column — whether that's the
row's primary identity (Transactions, the account screen's Transactions
tab, Credits, Price History, Realised gains, Dividend History
and its by-year totals) or a secondary column (Portfolio Holdings' "first
investment") — defaults to **descending by that column**,
with the header showing the same active-sort indicator it would after the
user clicked it — `useSortableRows`' `defaultSort` parameter (seeded with
the exported `DATE_DESC_SORT` constant, or an equivalent literal for a
non-`date` columnKey).

While one row's delete is running, the grid blocks every other row's
Delete: `RowActionsCell` takes `isDeleting` and `isOtherDeleting`, spread from
`components/grid/rowDeleteState(deletingKey, rowKey)`. A blocked Delete stays
focusable (`disabledFocusable`) and is described by a tooltip, "Another delete
is in progress.", so keyboard and screen-reader users learn why it does
nothing. Every row icon button shows its own label as a hover tooltip.

After a row leaves the grid (a confirmed delete, or a reload that drops it),
focus goes to the same control on the row that took its place, else on the
previous row, else to the grid's fallback (its heading or table). A grid gets
this by passing its region to `useRowFocusRecovery` and `onFocus={recordRowFocus}`
on that region; the region covers only the grid, not sibling tabs with their own
focus rules. Recovery waits for a modal confirm dialog to close, and it leaves
the row alone once focus has moved to a non-modal part of the page (an inline
form): that part's own close decides where focus goes.

A grid gets no default sort only when it genuinely has no per-row
date/month/year field to sort by — an aggregate/summary grid pivoting
months or years into separate columns (Annual Summary), a grid scoped to
a single month with no row-level date (Investment Snapshots), a fixed
calendar of one row per month of one year that selects a month rather than
listing records (the Accounts page's Tithe history, January to December), or a field
that's a plain integer rather than a date (Recurring Bills'/Mensais'
day-of-month `dueDay`). A grid with no default sort still loads in a meaningful
order set by the server — Mensais and Recurring Bills by due day, then
description — and no column header shows a sort direction until the user picks one.

### Row a link points to

When a link opens a grid to show one row, mark the row and don't open it for editing. It gets `aria-current="true"` and
the `account-screen__row--viewed` class (background plus a bar on the left, so the mark isn't colour alone), scrolls into
view once, and old filters can't hide it. Wait for content above the grid to settle before scrolling, and don't scroll if
the user already has, or while the focus is in an editable control; the row stays marked. Focus goes to the heading of the grid's section, because rows aren't focusable.
Reference: `AccountTransactionsGrid.tsx` and `CardStatementsTab.tsx`.

### Chart filter/mode toggle ("chip") pattern

A chart's period filter (This month/Last 3/6/12 months/YTD/All time),
display-mode toggle (Bar/Line), or grouping toggle (Stacked/Grouped) is a
single-select control among mutually-exclusive options — that's a tab
semantic, not an independent multi-toggle one. Web uses the shared
`FilterTabList` component (`components/FilterTabList.tsx`, wrapping Fluent's
`TabList`/`Tab`, `appearance="subtle" size="small"`), which also gets ARIA
tablist semantics and keyboard navigation for free — do not hand-roll a
`<button>`-per-option toggle for this again. Every `FilterTabList` has an
accessible name: its visible `label`, or an `aria-label` (for example
"Period") when it shows none; the component's props require one of the two.

### Alignment and financial values

- Text normally aligns left.
- Numeric and financial values normally align right.
- Dates align consistently.
- Do not center data by default.
- Use consistent currency, decimal precision, sign convention, date format, and
  locale behavior.
- Clearly distinguish percentage, currency, quantity, price, and rate.
- Show a value that is absent as `components/MissingValue` (an em dash spoken
  by its `label`), never a bare dash or an empty cell: `orMissing(value,
  format)` (`utils/orMissing.tsx`) formats a present value or renders it.
  The default label is "Not available"; say what the dash means when it is
  known instead: "None" for a zero or no link, "Ongoing" for an open end,
  "Loading" while the value loads.
- A label reaches screen readers only. When a grid repeats a dash whose meaning
  is not "not available" (a holding tracked by balance has no quantity or unit
  price, a holding outside ARCA, the only holding in a portfolio, no credit
  yet), explain it once in visible text next to the grid with
  `components/DashLegend`: one line per dash meaning the grid is showing, each
  line shown only while a cell uses that dash, rather than making every dash a
  tab stop. A per-row status that carries its own
  detail (a price badge's as-of date) is a focusable tooltip trigger instead:
  see `docs/ui/react.md` on `TruncatedText`.
- Every data table has an accessible name: `aria-labelledby` its visible
  heading, or an `aria-label`. `components/grid/__tests__/tablesAreNamed.test.ts`
  fails on an unnamed `<Table>`.

### Totals

Totals must:

- Have a clear label.
- Be visually distinct from ordinary rows — in practice, bold the value
  (`<strong>`). If a total's text is otherwise one formatted string (e.g.
  "Bank balance: 45.00 · Round-up: 0.00"), split it into separate label/value
  elements instead so only the values are bold — you cannot make part of a
  single formatted string bold.
- State whether they are filtered subtotal, period total, or grand total.
  A total that still covers every row while a column filter hides some of
  them names what it covers — "Total (all categories)", "Bank Balance (all
  banks)" — through `allItemsTotalLabel`
  (`Financial.Web/src/utils/allItemsTotalLabel.ts`); `TotalsGrid` applies it
  to its footer whenever it is given a `filter` (with the `itemsNoun` it
  requires). A total computed from the filtered rows instead says so with
  its row count, as `MonthTransactionsGrid`'s "N of M rows" footer does.
- Be marked up as totals, not only styled as them: total rows pinned below
  a grid's data rows go in its `<tfoot>` (Annual Summary's three tabs,
  Investment Snapshots), outside sorting and filtering, and a totals line
  rendered below a grid is a `role="group"` named after that grid, "Totals
  for {grid label}" — or `TotalsGrid`'s `totalsLabel` when the grid label
  already says "totals" ("Totals for categories", not "Totals for Category
  totals") — (`SectionTotals` through `TotalsGrid`, `MonthTransactionsGrid`'s
  footer, Annual Summary's Investments summary), so several totals on one
  page stay distinguishable. `data-table.css` makes `<tfoot>` cells bold on
  the page background (no zebra or hover); on desktop widths only, a single
  1px `colorNeutralForeground3` rule replaces the last body row's border above the first
  footer row (stacked mobile cards keep their own borders). A footer row's
  first cell carries the card label "Total", not the column's name. Row
  borders go on the cells: the shared `border-collapse: separate` never draws
  a `<tr>` border. When a grid totals several of its columns, give
  `TotalsGrid` `columnTotals` instead of `footerItems`: one `<tfoot>` row per
  currency, each total under its own column and the row's label in the first
  cell (the Accounts tab's "Bank total GBP", "Card total GBP"). A column with no
  total stays empty on desktop and is hidden in the stacked mobile card.
- Show a figure that is worked out from other figures on the page as a sum
  the user can follow, not as one sentence: `components/CalculationCard`
  (the Summary tab's "Month result", the Tithe tab's "Tithe for <month>")
  lays the parts out as a small table named by the card's heading, each line's
  label its row header and its value right-aligned and signed as it is applied
  (a figure taken off is negative), with the result in a bold `<tfoot>` row.
  A line that totals the lines above it is a subtotal (`isSubtotal`: ruled
  like the result, its value in `<strong>`), and a line that starts a new part
  of the sum begins its own row group with extra space above (`startsGroup`):
  the Tithe card totals Income and Investment income as "Income base", then
  starts "Tithe (10%)", Tithe paid, carry-in and the balance as a second group.
  The result's label says what it means in words ("Surplus", "Balance owed");
  its green or red tone only repeats that. The account screen's "What you owe
  today" panel (`CardBreakdownPanel`) is the exception: its lines carry dates
  and links, so they are a list, followed by a `role="group"` named "Total owed".
- Use consistent calculation and formatting rules.
- Update after relevant changes.
- Avoid appearing editable unless they genuinely are editable.

## Tree views

Trees must support:

- Clear hierarchy
- Expand/collapse affordances
- Visible selection
- Keyboard navigation
- Loading for asynchronous children
- Empty branch behavior
- Accessible expanded/collapsed state

Do not rely on indentation alone when the relationship could be unclear.

## Charts and graphs

Every chart must provide:

- Clear title
- Units and labels
- Date range or period
- Legend where multiple series exist
- Meaningful tooltips
- Loading state
- Empty state. When no month in the selected period has a non-zero value (a
  month whose amounts net to zero counts as empty), every View option (Bar, Line
  and Table) shows "No values in this period." centred in the chart's place under
  the chart title, not empty axes or an empty table. `components/MonthChartBody`
  owns this check and the Table choice for every month-bucket chart.
- Error state
- Accessible alternative data or summary. For a chart of month buckets, that is a
  "Table" option in the chart's own View switch (next to Bar and Line), which
  shows `components/MonthTotalsTable` in the chart's place: every month with a
  value, one column per series, the total column bold, a period-total row, and
  its own keyboard-reachable scroll area. Taking the chart's place keeps the page
  layout fixed; a table added under the chart would squeeze the grid below it.
  The tooltip alone is not an equivalent: it needs a mouse.
- Non-colour distinction between series where needed

Charts must answer a user question. Do not use them as decoration.

The chart graphic is `role="img"` named by its visible title
(`aria-labelledby`), and Recharts' own keyboard layer is off
(`accessibilityLayer={false}`) so the image holds no focus stop.

### Status indicators

A color-coded status indicator (e.g. the "●" position-type dot for Long/
Flat/Short) must never rely on color alone — pair it with an accessible
text alternative naming the state, not just a visible label somewhere else
on the page. Web: `role="img"` plus `aria-label`/`title` set to the state
name on the glyph itself (`InvestmentTree.tsx`'s asset nodes are the
reference — the dot's accessible name becomes part of the tree item's own
name, so a screen reader hears e.g. "Long KLBN4", not just "KLBN4"). Where
the state name is already visible as adjacent text (e.g.
`DetailPanel.tsx`'s "● Long"), mark the glyph itself `aria-hidden="true"`
instead, so a screen reader doesn't announce the raw bullet character on
top of the text that already names the state.

### Series color

Single-series bars and lines are **blue**, not grey/neutral: the theme's
`var(--colorBrandForeground1)`, as the Transactions, Credits and Price History
charts use. A chart is not exempt from this because it started out grey for an
unrelated reason (e.g. reusing a neutral/disabled color). Series colours are
theme variables, never hex, so they follow light and dark mode (ADR-005's
2026-11-21 addendum): Buy/Sell markers use the success and danger status
variables, multi-type Credits bars use the per-type `--credit-type-*`
variables, and categorical charts (the allocation pie) use Fluent
`colorPalette*BorderActive` hues that clear 3:1 against the page in both
themes. `styles/charts.css` themes the shared Recharts parts (axis text,
axis lines, grid, tooltip, legend text).

### Value labels

When a chart shows a value directly on/at a bar or point, position the label
so it reads clearly regardless of the mark's own fill color — above/outside
the mark in `var(--colorNeutralForeground1)`, not inside a colored fill where
contrast depends on which color in a gradient palette that particular bar
happens to be. With Recharts' `LabelList` that means rendering through
`components/ChartValueLabel` as its `content`: it draws above a positive bar and
below a negative one, and takes its colour from `.recharts-label-list text` in
`styles/charts.css`. A stacked bar shows one label, the stack total, at the top of
the stack, not one per segment.

Chart text (axis ticks and value labels) is 12px, Fluent's Caption 1 size
(`fontSizeBase200`), through `styles/chartText.ts` (`CHART_TEXT_STYLE`); never a
smaller inline `fontSize`. It is a literal rather than the token's CSS variable
because Recharts measures tick text from the `fontSize` prop. Y axes use
`width="auto"` so their labels are never clipped, whatever the value or locale.

Every bar chart shows its value on top of the bar whenever there is room for
it — this is the standard, not an enhancement one chart happens to have.
"Room" means the bar is at least as wide as the label's estimated text width,
so neighbouring labels never overlap; in a dense period the labels are left out
rather than drawn on top of each other.
A chart that currently shows no value labels at all (not just badly
positioned ones) is missing this, the same as one with unreadable labels.

### Month-axis labels

Every chart bucketed by month uses the same axis label format,
**`MM/yyyy`** (e.g. `09/2025`) — never a short month name like `Sep` or
`Sept`. This applies to every such chart
(Transactions, Credits, and any future one), not just the ones that already
happened to agree. On Web, build the label through one shared formatter
(`formatMonthKey` in `utils/formatters.ts`) rather than each chart hook
formatting its own month string — that divergence is exactly how Transactions
ended up different from Credits.

## Grid-and-chart pages

A page pairing one grid with one chart over the same data (e.g. Investment
Transactions/Credits/Price History) defaults to one layout rule, decided by
how much width the grid's columns actually need — not by convention or
habit — unless a specific page has a documented exception (see below):

- **Filters/period controls (e.g. "This month", "Last 3 months") always go at
  the top of the page**, above both the grid and the chart — never below
  either.
- **If the grid's columns fit comfortably in a fixed side panel** (roughly
  260–450px — few columns, or values that don't need much horizontal room,
  as in Price History), lay the page out **side by side**: grid in a
  resizable left panel, chart filling the remaining width on the right.
  Both stay visible without scrolling.
- **If the grid has enough columns/values that a side panel would cramp it**
  (as in Transactions — action icons, date, type, quantity, unit price, fees,
  and total), **stack instead**: chart full-width on top, grid full-width
  below. Do not force a wide grid into a narrow side panel just to keep a
  side-by-side layout consistent across pages — the grid's actual column
  count decides the default, the page doesn't get to override it without a
  documented reason.
- Whichever layout applies, the New/action toolbar for the grid sits directly
  above that grid (inside its panel when side by side), not detached from it.

This is drawn directly from `Financial.Web`'s existing Transactions/Credits/
Price History tabs (React is the UX source of truth — see
`docs/ui/decisions/ADR-001-ui-standards-stack.md`): `TransactionsTab.tsx`
stacks (its grid has 8 columns including actions); `PriceHistoryTab.tsx`
splits side by side for a share holding's Price history (5 columns, via the
shared `SplitPanel` component) and stacks for a balance holding's Balance
history (7 columns including actions).

**Documented exception — Credits stacks despite fitting a side panel.**
`CreditsTab.tsx`'s grid (Date, Type, Value, Withheld, Net, FX, Actions) still
fits a fixed side panel by the column-count test above, but Credits is
deliberately stacked (chart on top, grid below) to match Transactions'
reading order instead, rather than split side by side
(`Financial.Web/src/components/CreditsTab.tsx`). A share holding's Price history remains the only side-by-side reference.

### Resizable split panels are keyboard-operable

A resize handle between two panels (`SplitPanel`'s divider) is an interactive control, not a decorative border, so
it must be reachable and usable without a mouse:

- The handle is keyboard-focusable, exposes a visible focus state, and follows
  the WAI-ARIA "window splitter" pattern — `role="separator"`,
  `aria-orientation`, and `aria-valuenow`/`aria-valuemin`/`aria-valuemax`
  reflecting the current and allowed panel width.
- Arrow keys (Left/Right for a vertical divider, Up/Down for a horizontal one)
  step the width by a fixed increment; Home/End jump to the minimum and
  maximum allowed width.
- The minimum width is the same bound the mouse drag already enforces (so
  keyboard resizing can never produce a narrower or more cramped panel than
  dragging can); the maximum keeps the other panel from being squeezed away
  entirely.

`SplitPanel` implements this directly (`Financial.Web/src/components/
SplitPanel.tsx`). A share holding's Price history is now the only side-by-side
view, so it's the only one still using `SplitPanel`. Stacked views
(Transactions, Credits and a balance holding's Balance history) don't use a
resizable divider — the chart panel is a fixed compact height above the grid,
and the tab scrolls when the grid and an open inline form need more room.

## Inline form, dialog, drawer, or page

Use an inline form when the task is short, repeated, and benefits from nearby
grid, chart, and total context.

Use a dialog for focused, self-contained confirmation or short blocking work.

Use a drawer for contextual details, filters, supporting information, or
secondary editing that should preserve the page context.

Use a dedicated page for complex, long, or multi-stage workflows.

### "New X" create actions are inline forms, not popup dialogs

A "New X" / "+ New X" button (New expense, New income, New deposit, New
transaction, New credit, New price, etc.) creating one row for the grid
immediately below it **always expands an inline form in place on the same
tab/page** — it never opens a separate modal dialog.
The account screen (`AccountScreenPage.tsx` with `AccountActionBar.tsx`) is
the reference: each action opens its form inline, positioned between the
action bar and the Transactions grid it feeds, so the user keeps the grid, chart, and
totals in view while filling it in.

Do not use a modal popup for this class of action: it blocks the rest of the
page and disconnects the form from the grid/chart it's populating. Convert
any such dialog into an inline form embedded in the view it creates rows
for, following the same pattern, and reuse the same form for Edit (populate
its fields from the selected row instead of defaults) so Add and Edit don't
need two separate implementations.

A genuine confirmation ("Delete this transaction?") or another short,
self-contained, blocking interaction unrelated to populating a specific grid
row may still use a real dialog — this rule is specifically about the
create/edit-a-row action, not dialogs in general.

**Exception — Admin lookup-entity CRUD:** Broker, Category, IncomeSource, InvestmentAccount, Portfolio, RecurringBill, Pots (Manage pots),
Asset, and Account create/edit forms are exempt from this rule and may use a modal
`Dialog` instead of an inline panel — see
`decisions/ADR-006-admin-crud-modal-dialogs.md` for the rationale (no
associated chart/running total, rarely edited, genuinely short forms). Do not
extend this exception to any other entity without a documented reason.

### Transaction workspace default

When users benefit from seeing a graph, entering a transaction, and immediately
reviewing the transaction grid and totals, keep the transaction form inline
between the graph and grid unless the form’s complexity makes that impractical.

See "Grid row actions" above for the Actions-column standard (trailing
placement, direct-button vs. overflow-menu split).