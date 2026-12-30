# React and Accessibility Rules

Component and hook names refer to `src/Financial.Web/src`.

## Fluent documentation

Before adding a Fluent component, or changing how one is used, read its current page. Do not rely on memory. The normal
website cannot be read by a tool, but it has a plain-text copy with one page per component.

1. Find the page; the names are not regular:

   ```bash
   curl -sL https://storybooks.fluentui.dev/react/llms.txt | grep '\[Components/' | grep -i dialog
   ```

2. Read the advice, accessibility notes and properties, which come before the examples:

   ```bash
   curl -sL https://storybooks.fluentui.dev/react/llms/components-dialog.txt | sed '/^## Examples/q'
   ```

3. For a behaviour the app does not have yet, also read the example that fits: some keyboard and accessibility details are
   only there. List them with `grep -n '^### '`.

- These rules win over Fluent's advice (`README.md` §Standards).
- The page describes the newest version. When it differs from the installed package, the types in
  `src/Financial.Web/node_modules/@fluentui/` are right.
- If the site cannot be reached, use those types and say so in the report.

## Component system

- Use the Fluent UI React version adopted in `decisions/ADR-004-fluent-component-library-adoption.md`. Reuse project
  components and wrappers before raw Fluent components.
- Do not add another component or styling system without approval.
- When a page moves to a new component or pattern, check every form and grid on it. A sibling can look finished and
  still use the old one: check what it imports.

### Tab strips

Tabs that switch the content of a page use `components/PageTabList` (Fluent's `TabList`/`Tab`), never a group of
`<button>`s. It requires an `aria-label` and wraps its tabs at narrow widths.

Wire the tabs with `hooks/useTabPanel(activeTab)`: spread `tabProps(value)` on every `Tab`, and `panelProps` on the one
element that holds every state of the panel (loading, error, loaded). `AccountsPage.tsx` is the reference.

A chart's period or mode switch is a different pattern: see "Chart filter/mode toggle" in
`forms-data-and-visualisations.md`.

## Grid row height

- Every table uses Fluent's `Table`, `TableHeader`, `TableBody`, `TableRow` and `TableCell`, static tables included. The
  only raw `<table>` is the small sum inside `CalculationCard`.
- Every `Table` carries the `.data-table` class (`styles/data-table.css`), which gives every row a height of about 32px.
- Never omit `.data-table` and never pass a `size` prop: Fluent's own cell heights (44, 34 or 24px) do not match.

## Long/variable-length text in grid cells

Grid rows stay one line high. Never let a cell wrap.

Free text (description, note, label) uses `components/TruncatedText`: it cuts the text with an ellipsis and shows all of
it in a tooltip on hover or keyboard focus. Keep the tooltip's `relationship="inaccessible"`: the cell already holds the
full text for screen readers.

`components/PriceBadge` does the same for a short status such as "(S)": a focusable trigger with a visible focus ring,
hidden text for screen readers, and a tooltip.

## Column widths in grids

Fluent gives every column the same width. A grid that needs different widths uses one of these classes from
`data-table.css`, for 600px and up:

- **`.data-table--shared-text`** when long text may be cut. Mark the text columns' headers and cells and use
  `TruncatedText` in them:
  - `.data-table__col--text-long`: the end of the value matters, such as a category path
  - `.data-table__col--text`: Description, Note, or a name that can be long, such as an asset line's
  - `.data-table__col--text-short`: a name, such as Account

  `MonthTransactionsGrid` and `AccountTransactionsGrid` are the reference.
- **`.data-table--fit-content`** when no value may be cut. Every column takes its content's width and a wide grid scrolls
  sideways.

## Layout

- CSS Grid for page and form structure, Flexbox for small linear groups.
- Keep a logical DOM reading order when the layout reflows.
- Put a new form grid inside `panel` (`formPanelStyles`) or `EntityFormDialog`. Its columns (4, 2 or 1) follow the width of
  that container, not of the window.
- A component's own class must not assume where it is used. If it stretches or has a `max-height` only inside a row of
  grids, put that rule on the row's selector. Otherwise the component shows a large gap when used alone.

### Mobile scrolling

Pages are designed for a wide screen first. On a small one, scrolling is expected:

- Let the page grow taller than the window and scroll. Do not force `height: 100vh` or `100%` on it.
- Do not use `overflow: hidden` where it cuts content.
- Reflow and stack content instead of squeezing the desktop layout.
- A wide grid scrolls sideways in its own `overflow-x: auto` container.
- Nothing available on desktop is dropped on mobile.

## Forms

- Use visible labels; an `aria-label` does not replace one.
- Use a `form` element where submission applies, with suitable input types, input modes and autocomplete.
- Connect help and validation messages to their inputs.

The rules for fields, saving and validation are in `forms-data-and-visualisations.md`.

## Accessibility

Meet WCAG 2.2 AA. The page must stay usable at 200% text size, at 400% browser zoom and in a 320px wide viewport, without
cutting labels, values, messages or actions.

### Semantics and names

- Prefer native HTML to ARIA roles. Use landmarks and logical heading levels.
- Every control has an accessible name, icon-only ones included. A tooltip does not replace it.
- Never use colour alone for status, error, warning, selection or required fields.
- Announce relevant changes that happen without a page load.
- Support light and dark themes, and high contrast where the platform offers it.
- Charts have an accessible summary or the same data as a table.

### Keyboard and focus

- Everything works with the keyboard, in a logical Tab order, with no trap except inside an open dialog.
- Focus is always visible. A focusable scroll region (`role="region"`, `tabIndex={0}`) gets its outline from `index.css`;
  leave 4px around it where a container would cut the outline.
- Escape closes temporary UI. Closing a dialog, drawer or menu returns focus to the control that opened it.
- Menus, trees and grids follow the expected keyboard patterns.
- Never lose focus after an asynchronous update or a failed validation.

### Errors

- An error names the field or region it affects and how to correct it. A server error keeps the entered data where
  possible.
- A save or delete error that takes focus (`ActionErrorAlert`) is not also a `role="alert"` region, or it would be read
  twice.
- After "Try again" on a load error, focus goes to the first control of the reloaded content, or to the content itself. If
  the retry fails, it goes back to the error, which is then a group named by its message.
  - Pages get this from `ErrorState` and `LoadingState`.
  - A grid that shows a skeleton calls `useFocusReloadedContent(regionRef, isLoading)`.
  - Put `LoadingState`, the error and the content in one region.
- An expired sign-in shows one bar above every page (`SignInExpiredBar`), with a link that opens the sign-in in a new tab. The
  page and what was typed stay. The bar goes away with the first request that works. A dialog covers the
  bar, so the API client's message also says what to do: a dialog shows that message, not a fixed one.
- A failed delete says how to recover ("The credit could not be deleted. Try again."). The message clears once a later
  save succeeds.

### Breadcrumb

`<nav aria-label="Breadcrumb">` with an `<ol>`, one `<li>` per segment and `aria-current="page"` on the last. A category
has no page of its own, so its segment is plain text, not a link. `Breadcrumb.tsx` is the reference.

### Main navigation

`Sidebar.tsx` is one level of category buttons, with labels or reduced to icons.

- A category's pages open in a flyout on hover, focus or click. It is rendered right after its button, so Tab reaches its
  links. Escape closes it and returns focus to the button.
- Admin's groups are plain headings that never fold.
- The current category has a side bar as well as a colour.
- On a phone, a drawer lists every page under its category heading.

## A person who can only read

A viewer (P79) sees the same figures without anything that saves. `useCanSave()` (`context/AccessContext.tsx`) answers for
the whole app; no component reads the role. An admin gets the same screens while the public address is read-only;
`useIsPublicReadOnly()` is only for the text that says why, and for the room its label needs.

- Don't render a control that saves, or a button that opens an entry form, when it is false. Don't disable it: a viewer has
  no use for the reason.
- A value shown inside a control stays, as text (`StatusMenuButton`).
- An address, a drag or a shortcut that opens a form or saves needs the same check as a button.
- An empty state says only what is missing, without inviting to add it.
- A page made only for changing data gets `onlyForChanges` in `navigation/navTree.ts`. It leaves a viewer's menu, and its
  address shows `ChangesOnlyPage`. The Admin category has the mark, so its pages need none.
- Test each such page or component with `test/renderAsViewer.tsx`, and its grid with `test/expectReadOnlyGrid.ts`.

The server refuses a viewer's saves in any case (`docs/baseline/06-api.md` §Authentication).

## Required state model

- **Data that loads:** initial, loading, loaded, empty, error, and retry where it helps.
- **Data that is edited:** clean, dirty, valid, invalid, saving, saved, save failed.

## Verification

Update the tests that apply: component or hook tests, contract tests when API data changes, Playwright when a critical
workflow changes, and accessibility checks. The commands to run are in `docs/rules/implementation.md` §Checks to run.
