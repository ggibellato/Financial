# Component Selection

Where a form opens (inline, dialog, drawer or page) is in `docs/ui/forms-data-and-visualisations.md`.

## Controls

| Need | Use |
|---|---|
| An action | Primary button; secondary only to leave without a change ("Action buttons") |
| Destructive action | Primary button kept apart from the others, confirmed in a dialog |
| Actions on a grid row | Icons in the Actions column ("Grid row actions") |
| Navigation | Link, navigation item, breadcrumb or tab |
| A setting that applies at once | Switch |
| Independent choice | Checkbox |
| One of a few options | Radio group |
| Find and select an entity | Combobox |
| Short known list | Select |
| Date | Date input |
| Long text | Textarea |
| Status changed inside a grid row | `docs/ui/status-menu-button.md` |

## Messages

| Situation | Use |
|---|---|
| One invalid field | Message at the field |
| Several invalid fields | Summary and a message at each field |
| The page cannot load | Error on the page, with retry |
| Something succeeded | Short success message |
| An important failure | A message that stays |
| Confirm something destructive | Dialog |
| Guidance | Help or text beside the field |
