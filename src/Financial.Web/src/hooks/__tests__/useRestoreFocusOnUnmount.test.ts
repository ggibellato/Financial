import { renderHook } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { useRestoreFocusOnUnmount } from '../useRestoreFocusOnUnmount'

function focusedButton(label: string): HTMLButtonElement {
  const button = document.createElement('button')
  button.textContent = label
  document.body.append(button)
  button.focus()
  return button
}

describe('useRestoreFocusOnUnmount', () => {
  afterEach(() => {
    document.body.replaceChildren()
  })

  it('returns focus to the element that had it when the hook mounted', () => {
    const opener = focusedButton('Open')
    const { unmount } = renderHook(() => useRestoreFocusOnUnmount())
    focusedButton('Inside the dialog')

    unmount()

    expect(document.activeElement).toBe(opener)
  })

  it('leaves focus alone when that element has left the page', () => {
    const opener = focusedButton('Open')
    const { unmount } = renderHook(() => useRestoreFocusOnUnmount())
    const replacement = focusedButton('Replacement')
    opener.remove()

    unmount()

    expect(document.activeElement).toBe(replacement)
  })
})
