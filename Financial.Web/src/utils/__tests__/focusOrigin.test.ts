import { afterEach, describe, expect, it } from 'vitest'
import { focusOrigin } from '../focusOrigin'

function addButton(name: string) {
  const button = document.createElement('button')
  button.textContent = name
  const icon = document.createElement('span')
  button.append(icon)
  document.body.append(button)
  return { button, icon }
}

describe('focusOrigin', () => {
  afterEach(() => {
    document.body.replaceChildren()
  })

  it('is the focused element when one has focus', () => {
    const { button } = addButton('Edit')
    button.focus()

    expect(focusOrigin()).toBe(button)
  })

  it('falls back to the last clicked control when a click did not move focus', () => {
    const { button, icon } = addButton('Edit')
    ;(document.activeElement as HTMLElement | null)?.blur()

    icon.click()

    expect(document.activeElement).toBe(document.body)
    expect(focusOrigin()).toBe(button)
  })

  it('ignores a clicked control that has since left the page', () => {
    const { button } = addButton('Edit')
    button.click()
    button.remove()

    expect(focusOrigin()).toBe(document.body)
  })
})
