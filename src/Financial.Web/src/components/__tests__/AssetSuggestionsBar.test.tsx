import { describe, expect, it, vi } from 'vitest'
import { fireEvent, render, screen, waitFor } from '../../test/renderWithFluent'
import AssetSuggestionsBar from '../AssetSuggestionsBar'

function renderBar(props: Partial<Parameters<typeof AssetSuggestionsBar>[0]> = {}) {
  const handlers = { onRetry: vi.fn(), onUseAll: vi.fn() }
  const bar = (current: typeof props) => (
    <div>
      <input aria-label="Date" />
      <AssetSuggestionsBar isLoading={false} hasFailed={false} emptyLineCount={0} {...handlers} {...current} />
    </div>
  )
  const { rerender } = render(bar(props))
  return { ...handlers, change: (changed: typeof props) => rerender(bar({ ...props, ...changed })) }
}

describe('AssetSuggestionsBar', () => {
  it('shows nothing to do without a suggestion for an empty line', () => {
    renderBar()

    expect(screen.queryByRole('button')).not.toBeInTheDocument()
    expect(screen.getByRole('status')).toBeEmptyDOMElement()
  })

  it.each([
    [1, '1 suggestion used.'],
    [3, '3 suggestions used.'],
  ])('uses the suggestions of %i empty lines and says so each time', (emptyLineCount, message) => {
    const { onUseAll, change } = renderBar({ emptyLineCount })

    fireEvent.click(screen.getByRole('button', { name: 'Use all suggestions' }))

    expect(onUseAll).toHaveBeenCalledTimes(1)
    change({ emptyLineCount: 0 })
    expect(screen.getByRole('status')).toHaveTextContent(message)
    change({ emptyLineCount })
    expect(screen.getByRole('status')).toBeEmptyDOMElement()
  })

  it('says it is loading', () => {
    renderBar({ isLoading: true })

    expect(screen.getByText('Loading suggestions…')).toBeInTheDocument()
  })

  it('[AC P78-F04-suggested-values-from-cashflow-accounts-06] says the request failed, with Try again', () => {
    const { onRetry } = renderBar({ hasFailed: true })

    expect(screen.getByRole('alert')).toHaveTextContent("Suggestions couldn't be loaded.")
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    expect(onRetry).toHaveBeenCalledTimes(1)
  })

  it('puts the focus on the first control beside it after a retry that leaves no button', async () => {
    const { change } = renderBar({ hasFailed: true })
    const tryAgain = screen.getByRole('button', { name: 'Try again' })
    tryAgain.focus()

    fireEvent.click(tryAgain)
    change({ hasFailed: false, isLoading: true })
    change({ hasFailed: false, isLoading: false })

    await waitFor(() => expect(screen.getByLabelText('Date')).toHaveFocus())
  })
})
