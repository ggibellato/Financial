import { describe, expect, it, vi } from 'vitest'
import { fireEvent, render, screen } from '../../test/renderWithFluent'
import { CHIP_LINE, chipSuggestion } from '../../test/assetRecord'
import AssetAmountField from '../AssetAmountField'

function renderField(props: Partial<Parameters<typeof AssetAmountField>[0]> = {}) {
  const onUseSuggestion = vi.fn()
  render(
    <AssetAmountField
      line={{ ...CHIP_LINE, note: null }}
      amount=""
      error={undefined}
      suggestion={undefined}
      noSuggestionReason={undefined}
      inputRef={null}
      onAmountChange={vi.fn()}
      onUseSuggestion={onUseSuggestion}
      {...props}
    />,
  )
  return onUseSuggestion
}

const chip = () => screen.getByRole('textbox', { name: 'Chip (GBP)' })

describe('AssetAmountField', () => {
  it('[AC P78-F04-suggested-values-from-cashflow-accounts-02] describes the input with the suggested value and its source, and passes on Use', () => {
    const suggestion = chipSuggestion(1234.56)
    const onUseSuggestion = renderField({ suggestion })

    expect(chip()).toHaveAccessibleDescription('Suggested: £1,234.56 — Chase balance on 1 Jan 2027')
    fireEvent.click(screen.getByRole('button', { name: 'Use the suggestion for Chip' }))

    expect(onUseSuggestion).toHaveBeenCalledWith(suggestion)
  })

  it('[AC P78-F04-suggested-values-from-cashflow-accounts-07] gives the reason when there is no suggestion, without a button', () => {
    renderField({ noSuggestionReason: "Chase's balance starts on 5 Nov 2026." })

    expect(chip()).toHaveAccessibleDescription("No suggestion: Chase's balance starts on 5 Nov 2026.")
    expect(screen.queryByRole('button')).not.toBeInTheDocument()
  })

  it('shows only the input for a line that is not linked', () => {
    renderField()

    expect(chip()).not.toHaveAccessibleDescription()
    expect(screen.queryByRole('button')).not.toBeInTheDocument()
  })
})
