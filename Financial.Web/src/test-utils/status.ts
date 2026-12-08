import { screen } from '@testing-library/react'

export function statusMessages(): string[] {
  return screen.queryAllByRole('status').map((status) => status.textContent ?? '')
}
