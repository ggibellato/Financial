# UI Review Checklist

## Workflow and financial clarity

- [ ] The primary user task is obvious.
- [ ] The relevant account, portfolio, period, category, or scope is visible.
- [ ] Financial values, units, signs, precision, and date formats are unambiguous.
- [ ] Filtered totals and grand totals are clearly distinguished.
- [ ] User context is preserved through loading, saving, success, and recoverable failure.
- [ ] The design supports efficient repeated single-user financial work.

## Fluent and visual consistency

- [ ] Existing Fluent components or project wrappers are reused.
- [ ] Semantic tokens/resources are used.
- [ ] No repeated arbitrary visual values were introduced.
- [ ] Spacing follows the shared rhythm.
- [ ] Typography provides clear hierarchy.
- [ ] Cards, borders, shadows, and surfaces are restrained.
- [ ] Light and dark behavior is considered.
- [ ] Every action button (create, refresh, move, delete-as-a-page-action,
      submit — anything that isn't a dialog's own Cancel or read-only Close) is
      primary-appearance, standard size, and left-positioned per
      `forms-data-and-visualisations.md`'s "Action buttons" rule — checked
      for every action button in the file being touched, not only the one
      named in the task/bug report.

## Forms

- [ ] For any changed trigger, form title, or confirm button: the full
      trigger → title → confirm chain was checked together, not just the
      element named in the task — a fix to one link can leave (or create) a
      mismatch in the other two.
- [ ] Field order follows the documented default or has a documented exception.
- [ ] Labels are visible and associated with controls.
- [ ] Field widths suit their data.
- [ ] One primary *save/submit* action exists per form (peer action buttons
      that aren't a save/cancel pair — e.g. Move/Delete side by side — are
      exempt; see "Action buttons" in `forms-data-and-visualisations.md`).
- [ ] Validation is specific, actionable, and accessible.
- [ ] Saving state prevents duplicate actions.
- [ ] Failed saves preserve entered data.
- [ ] Unsaved changes are protected where applicable.

## Data views

- [ ] Grids provide clear headers, filtering, sorting, selection, loading, empty, and error states.
- [ ] Numeric and financial values align and format consistently.
- [ ] Totals are visually and semantically distinct.
- [ ] Trees communicate hierarchy and support keyboard navigation.
- [ ] Charts have titles, labels, units, correct state handling, and accessible equivalents.
- [ ] Dense views remain readable.
- [ ] Free-text grid columns (description/note/label) truncate to one line
      with the shared truncate+tooltip pattern instead of wrapping — row
      heights stay uniform across the whole grid.
- [ ] Every grid uses Fluent's `Table`/`TableHeader`/`TableBody`/`TableRow`/
      `TableCell` with the `.data-table` class present — matching the app's
      ~32px baseline row height, not a taller Fluent default.

## Responsive and adaptive behavior

- [ ] Web layout works at wide, medium, and narrow widths.
- [ ] Web forms reflow without unusable controls.
- [ ] Web remains usable at required zoom/text scale.
- [ ] Essential information/actions are not removed without an alternative.
- [ ] On mobile, the page is allowed to grow taller than the viewport and
      scroll vertically — no `height: 100vh`/`100%` chain or `overflow: hidden`
      clips content instead of letting the user scroll to it.
- [ ] Wide tables/grids that can't reflow scroll horizontally in their own
      `overflow-x: auto` container, not clipped or forced to shrink illegibly.

## Accessibility

- [ ] All functionality is keyboard operable.
- [ ] Focus is visible and logical.
- [ ] Dialogs, drawers, and menus restore focus correctly.
- [ ] Icon-only controls have accessible names.
- [ ] Status is not communicated by colour alone.
- [ ] Contrast is sufficient.
- [ ] Errors are clear, accessible, and recoverable.
- [ ] High contrast is considered where supported.