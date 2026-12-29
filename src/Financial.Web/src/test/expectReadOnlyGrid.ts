import { expect } from 'vitest'
import { within } from '@testing-library/react'

export function expectReadOnlyGrid(table: HTMLElement) {
  const headers = within(table).getAllByRole('columnheader')
  expect(headers.map((header) => header.getAttribute('aria-label'))).not.toContain('Actions')

  const cellCounts = Array.from(table.querySelectorAll('tbody tr'), (row) =>
    Array.from(row.querySelectorAll<HTMLTableCellElement>('td, th')).reduce((count, cell) => count + cell.colSpan, 0),
  )
  expect(cellCounts.length).toBeGreaterThan(0)
  expect(new Set(cellCounts)).toEqual(new Set([headers.length]))
}
