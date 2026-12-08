import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { act, fireEvent, render, screen } from '../../test/renderWithFluent'
import CopyButton, { COPY_RESET_MS } from '../CopyButton'

const writeText = vi.fn<(value: string) => Promise<void>>()

function setClipboard(clipboard: { writeText: typeof writeText } | undefined) {
  Object.defineProperty(navigator, 'clipboard', { value: clipboard, configurable: true })
}

async function clickCopy() {
  await act(async () => {
    fireEvent.click(screen.getByRole('button', { name: 'Copy fund CNPJ' }))
  })
}

describe('CopyButton', () => {
  beforeEach(() => {
    vi.useFakeTimers()
    writeText.mockReset().mockResolvedValue(undefined)
    setClipboard({ writeText })
    render(<CopyButton value="09.552.812/0001-14" accessibleName="Copy fund CNPJ" />)
  })

  afterEach(() => {
    vi.useRealTimers()
    setClipboard(undefined)
  })

  it('is a button named for what it copies, with the visible text Copy', () => {
    expect(screen.getByRole('button', { name: 'Copy fund CNPJ' })).toHaveTextContent('Copy')
    expect(screen.getByRole('status')).toBeEmptyDOMElement()
  })

  it('[AC P73-F06-tax-page-bens-e-direitos-dialog-04] copies_the_value_and_reads_copied_for_2_seconds', async () => {
    await clickCopy()

    expect(writeText).toHaveBeenCalledWith('09.552.812/0001-14')
    expect(screen.getByRole('button', { name: 'Copy fund CNPJ' })).toHaveTextContent('Copied')
    expect(screen.getByRole('status')).toHaveTextContent('Copied')

    act(() => vi.advanceTimersByTime(COPY_RESET_MS - 1))
    expect(screen.getByRole('button', { name: 'Copy fund CNPJ' })).toHaveTextContent('Copied')
    act(() => vi.advanceTimersByTime(1))
    expect(screen.getByRole('button', { name: 'Copy fund CNPJ' })).toHaveTextContent(/^Copy$/)
    expect(screen.getByRole('status')).toBeEmptyDOMElement()
  })

  it('[AC P73-F06-tax-page-bens-e-direitos-dialog-09] reports_a_refused_copy', async () => {
    writeText.mockRejectedValue(new DOMException('Denied', 'NotAllowedError'))

    await clickCopy()

    expect(screen.getByRole('button', { name: 'Copy fund CNPJ' })).toHaveTextContent('Copy failed')
    expect(screen.getByRole('status')).toHaveTextContent("Couldn't copy. Select the text and copy it yourself.")
    act(() => vi.advanceTimersByTime(COPY_RESET_MS))
    expect(screen.getByRole('button', { name: 'Copy fund CNPJ' })).toHaveTextContent(/^Copy$/)
  })

  it('reports a failure when the browser has no clipboard', async () => {
    setClipboard(undefined)

    await clickCopy()

    expect(screen.getByRole('button', { name: 'Copy fund CNPJ' })).toHaveTextContent('Copy failed')
  })

  it('restarts the 2 seconds when copied again', async () => {
    await clickCopy()
    act(() => vi.advanceTimersByTime(COPY_RESET_MS - 500))
    await clickCopy()
    act(() => vi.advanceTimersByTime(COPY_RESET_MS - 1))

    expect(screen.getByRole('button', { name: 'Copy fund CNPJ' })).toHaveTextContent('Copied')
  })
})
