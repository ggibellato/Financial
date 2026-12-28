import { screen, waitFor } from '@testing-library/react'
import { expect } from 'vitest'

// Under jsdom, Tabster can leave aria-hidden on a newly opened Fluent dialog, which empties its accessible name.
export function queryDialog(title: string): HTMLElement | null {
  const dialogs = screen.queryAllByRole('dialog', { hidden: true })
  return dialogs.find((candidate) => candidate.querySelector('h2')?.textContent === title) ?? null
}

export function findDialog(title: string): Promise<HTMLElement> {
  return waitFor(() => {
    const dialog = queryDialog(title)
    expect(dialog).not.toBeNull()
    return dialog as HTMLElement
  })
}
