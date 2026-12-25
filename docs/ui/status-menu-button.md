# Status Tag with a Menu

A coloured status tag inside a grid cell. Clicking anywhere on it opens a menu with every possible status.
Reference: `components/StatusMenuButton.tsx`, used by the Mensais grid.

## When to use

Use it for a short, closed list of 2 to 5 states that the user changes often from the row. Use a full form when the change
needs validation, more context or more values.

## How it is built

- **Trigger:** Fluent's `MenuButton`. Not a `SplitButton`, because there is no separate default action.
- **Tag:** a filled `Badge` inside it. Colour: `subtle` for no action, `informative` for in progress, `success` for done.
  Keep `warning` and `danger` for states that need attention; "Scheduled" is not a warning.
- **Menu:** `Menu`, `MenuPopover`, `MenuList` (`hasCheckmarks`) and `MenuItem`. It lists every value; the current one is
  checked and disabled.

## Behaviour

- Choosing a value saves it at once, with no confirmation. So use it only for a change that is easy to undo.
- The button is disabled while saving.
- If saving fails, it goes back to the previous value and shows the error the way the page shows its other errors.
- It changes only this one field.

## Accessibility

- The button's name has the field and its value: `aria-label="Status: Paid. Change status"`.
- The tag always has text; colour alone is not enough.
- Fluent's `Menu` provides the keyboard behaviour: Enter or Space opens, arrows move, Escape closes without a change.
