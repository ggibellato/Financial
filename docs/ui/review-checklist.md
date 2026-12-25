# UI Review Checklist

Check every item against each touched view or component, not only the ones related to the change.

## Workflow and financial clarity

- [ ] The primary task is obvious.
- [ ] The account, portfolio, period, category or scope is visible.
- [ ] Values, units, signs, precision and dates are unambiguous.
- [ ] Filtered totals and grand totals are clearly different.
- [ ] Context is kept through loading, saving, success and a failure the user can recover from.
- [ ] Repeated work is efficient.

## Fluent and visual consistency

- [ ] Existing Fluent components or project wrappers are reused.
- [ ] Colours come from theme variables; no repeated arbitrary values.
- [ ] Spacing follows the 4px rhythm.
- [ ] Typography shows a clear hierarchy.
- [ ] Cards, borders, shadows and surfaces are restrained.
- [ ] Light and dark modes both work.
- [ ] Every action button in the touched file is primary, standard size and on the left, except a dialog's or form's Cancel
      and a read-only dialog's Close ("Action buttons" in `forms-data-and-visualisations.md`).

## Forms

- [ ] Trigger, form title and confirm button name the same thing, all three checked together.
- [ ] Field order follows the default or a documented exception.
- [ ] Labels are visible and connected to their controls.
- [ ] Field widths suit their data.
- [ ] There is one primary save action per form.
- [ ] Validation is specific, helpful and accessible.
- [ ] Saving prevents a second submit.
- [ ] A failed save keeps the entered data.
- [ ] Unsaved changes are protected where it applies.

## Data views

- [ ] Grids have clear headers, filtering, sorting, selection, loading, empty and error states.
- [ ] Numbers align right and are formatted consistently.
- [ ] Totals look different and are marked up as totals.
- [ ] Trees show the hierarchy and work with the keyboard.
- [ ] Charts have a title, labels, units, correct states and an accessible equivalent.
- [ ] Dense views stay readable.
- [ ] Free text in grids is cut to one line with a tooltip (`TruncatedText`), so rows keep the same height.
- [ ] Every grid uses Fluent's `Table` components with the `.data-table` class (rows of about 32px).

## Responsive behaviour

- [ ] The layout works at wide, medium and narrow widths.
- [ ] Forms reflow and their controls stay usable.
- [ ] The page is usable at the required zoom and text size.
- [ ] Nothing essential disappears without an alternative.
- [ ] On mobile the page scrolls; no fixed height or `overflow: hidden` cuts content.
- [ ] Wide grids scroll sideways in their own container.

## Accessibility

- [ ] Everything works with the keyboard.
- [ ] Focus is visible and logical.
- [ ] Dialogs, drawers and menus return focus correctly.
- [ ] Icon-only controls have accessible names.
- [ ] Status does not depend on colour alone.
- [ ] Contrast is sufficient.
- [ ] Errors are clear, accessible and recoverable.
- [ ] High contrast is considered where supported.
