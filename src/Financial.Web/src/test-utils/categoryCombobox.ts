import { fireEvent, screen, within } from '@testing-library/react'

export function categoryCombobox(label: RegExp = /^Category/): HTMLElement {
  return screen.getByRole('combobox', { name: label, hidden: true })
}

function openListbox(label?: RegExp): HTMLElement {
  const combobox = categoryCombobox(label)
  fireEvent.click(combobox)
  const listbox = document.getElementById(combobox.getAttribute('aria-controls') ?? '')
  if (!listbox) throw new Error('The category list did not open.')
  return listbox
}

export function chooseCategory(path: string, label?: RegExp): void {
  fireEvent.click(within(openListbox(label)).getByRole('option', { name: path, hidden: true }))
}

export function comboboxOptionNames(label?: RegExp): (string | null)[] {
  const names = within(openListbox(label)).getAllByRole('option', { hidden: true }).map((option) => option.textContent)
  fireEvent.click(categoryCombobox(label))
  return names
}
