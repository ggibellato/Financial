import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cleanup } from '@testing-library/react'
import { act, fireEvent, render, screen } from '../../test/renderWithFluent'
import CopyButton, { COPY_RESET_MS } from '../CopyButton'

const writeText = vi.fn<(value: string) => Promise<void>>()

function setClipboard(clipboard: { writeText: typeof writeText } | undefined) {
  Object.defineProperty(navigator, 'clipboard', { value: clipboard, configurable: true })
}

async function clickCopy() {
  await act(async () => {
    fireEvent.click(screen.getByRole('button', { name: /fund CNPJ$/ }))
  })
}

describe('CopyButton', () => {
  beforeEach(() => {
    vi.useFakeTimers()
    writeText.mockReset().mockResolvedValue(undefined)
    setClipboard({ writeText })
    render(<CopyButton value="09.552.812/0001-14" subject="fund CNPJ" />)
  })

  afterEach(() => {
    vi.useRealTimers()
    setClipboard(undefined)
  })

  it('is a button named for what it copies, with the visible text in its name', () => {
    expect(screen.getByRole('button', { name: 'Copy fund CNPJ' })).toBeInTheDocument()
    expect(screen.getByRole('status')).toBeEmptyDOMElement()
  })

  it('[AC P73-F06-tax-page-bens-e-direitos-dialog-04] copies_the_value_and_reads_copied_for_2_seconds', async () => {
    await clickCopy()

    expect(writeText).toHaveBeenCalledWith('09.552.812/0001-14')
    expect(screen.getByRole('button', { name: 'Copied fund CNPJ' })).toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent('Copied')

    act(() => vi.advanceTimersByTime(COPY_RESET_MS - 1))
    expect(screen.getByRole('button', { name: /fund CNPJ$/ })).toHaveTextContent('Copied')
    act(() => vi.advanceTimersByTime(1))
    expect(screen.getByRole('button', { name: /fund CNPJ$/ })).toHaveAccessibleName('Copy fund CNPJ')
    expect(screen.getByRole('status')).toBeEmptyDOMElement()
  })

  it('[AC P73-F06-tax-page-bens-e-direitos-dialog-09] reports_a_refused_copy', async () => {
    writeText.mockRejectedValue(new DOMException('Denied', 'NotAllowedError'))

    await clickCopy()

    expect(screen.getByRole('button', { name: 'Copy failed fund CNPJ' })).toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent("Couldn't copy. Select the text and copy it yourself.")
    act(() => vi.advanceTimersByTime(COPY_RESET_MS))
    expect(screen.getByRole('button', { name: /fund CNPJ$/ })).toHaveAccessibleName('Copy fund CNPJ')
  })

  it('reports a failure when the browser has no clipboard', async () => {
    setClipboard(undefined)

    await clickCopy()

    expect(screen.getByRole('button', { name: /fund CNPJ$/ })).toHaveTextContent('Copy failed')
  })

  it('starts no timer when unmounted before the copy finishes', async () => {
    let finishCopy!: () => void
    writeText.mockReturnValue(new Promise<void>((resolve) => (finishCopy = resolve)))
    fireEvent.click(screen.getByRole('button', { name: /fund CNPJ$/ }))
    cleanup()

    await act(async () => finishCopy())

    expect(vi.getTimerCount()).toBe(0)
  })

  it('restarts the 2 seconds when copied again', async () => {
    await clickCopy()
    act(() => vi.advanceTimersByTime(COPY_RESET_MS - 500))
    await clickCopy()
    act(() => vi.advanceTimersByTime(COPY_RESET_MS - 1))

    expect(screen.getByRole('button', { name: /fund CNPJ$/ })).toHaveTextContent('Copied')
  })
})
