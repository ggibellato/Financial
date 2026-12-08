import { vi } from 'vitest'

export function mockClipboard() {
  const writeText = vi.fn<(value: string) => Promise<void>>().mockResolvedValue(undefined)
  setClipboard({ writeText })
  return writeText
}

export function removeClipboard() {
  setClipboard(undefined)
}

function setClipboard(clipboard: { writeText: (value: string) => Promise<void> } | undefined) {
  Object.defineProperty(navigator, 'clipboard', { value: clipboard, configurable: true })
}
