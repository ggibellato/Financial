import { describe, expect, it, vi } from 'vitest'
import { fireEvent, render, screen } from '../../test/renderWithFluent'
import AssetSuggestionsBar from '../AssetSuggestionsBar'

function renderBar(props: Partial<Parameters<typeof AssetSuggestionsBar>[0]> = {}) {
  const handlers = { onRetry: vi.fn(), onUseAll: vi.fn() }
  render(<AssetSuggestionsBar isLoading={false} hasFailed={false} emptyLineCount={0} {...handlers} {...props} />)
  return handlers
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
  ])('uses the suggestions of %i empty lines and says so', (emptyLineCount, message) => {
    const { onUseAll } = renderBar({ emptyLineCount })

    fireEvent.click(screen.getByRole('button', { name: 'Use all suggestions' }))

    expect(onUseAll).toHaveBeenCalledTimes(1)
    expect(screen.getByRole('status')).toHaveTextContent(message)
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
})
