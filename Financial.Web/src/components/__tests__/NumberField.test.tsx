import { useState } from 'react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { render, screen } from '../../test/renderWithFluent'
import { INVALID_NUMBER_MESSAGE } from '../../utils/numberInput'
import NumberField from '../NumberField'

interface HarnessProps {
  initialValue?: string
  decimals?: number
  validationMessage?: string
  showsInvalidNumberMessage?: boolean
  onValueChange?: (value: string) => void
}

function Harness({ initialValue = '', decimals, validationMessage, showsInvalidNumberMessage, onValueChange }: HarnessProps) {
  const [value, setValue] = useState(initialValue)
  return (
    <>
      <NumberField
        label="Amount"
        decimals={decimals}
        showsInvalidNumberMessage={showsInvalidNumberMessage}
        validationState={validationMessage ? 'error' : 'none'}
        validationMessage={validationMessage}
        value={value}
        onValueChange={(next) => {
          setValue(next)
          onValueChange?.(next)
        }}
      />
      <output aria-label="Stored value">{value}</output>
      <button type="button">Next</button>
    </>
  )
}

const amountInput = () => screen.getByRole('textbox', { name: 'Amount' })
const storedValue = () => screen.getByLabelText('Stored value').textContent

describe('NumberField', () => {
  it('is a decimal textbox, not a spin button', () => {
    render(<Harness />)

    expect(amountInput()).toHaveAttribute('type', 'text')
    expect(amountInput()).toHaveAttribute('inputmode', 'decimal')
    expect(screen.queryByRole('spinbutton')).not.toBeInTheDocument()
  })

  it('shows 12 as 12.00 after leaving the field and stores 12', async () => {
    const user = userEvent.setup()
    render(<Harness />)

    await user.type(amountInput(), '12')
    expect(amountInput()).toHaveValue('12')
    await user.tab()

    expect(amountInput()).toHaveValue('12.00')
    expect(storedValue()).toBe('12')
  })

  it('shows 1234,5 as 1,234.50 after leaving the field and stores 1234.5', async () => {
    const user = userEvent.setup()
    render(<Harness />)

    await user.type(amountInput(), '1234,5')
    await user.tab()

    expect(amountInput()).toHaveValue('1,234.50')
    expect(storedValue()).toBe('1234.5')
  })

  it('keeps unreadable text and shows an error only after leaving the field', async () => {
    const user = userEvent.setup()
    render(<Harness />)

    await user.type(amountInput(), 'abc')
    expect(screen.queryByText(INVALID_NUMBER_MESSAGE)).not.toBeInTheDocument()
    await user.tab()

    expect(amountInput()).toHaveValue('abc')
    expect(amountInput()).toHaveAttribute('aria-invalid', 'true')
    expect(amountInput()).toHaveAccessibleDescription(INVALID_NUMBER_MESSAGE)
  })

  it('leaves unreadable text unflagged when the caller renders its own messages', async () => {
    const user = userEvent.setup()
    render(<Harness showsInvalidNumberMessage={false} />)

    await user.type(amountInput(), 'abc')
    await user.tab()

    expect(amountInput()).toHaveValue('abc')
    expect(amountInput()).not.toHaveAttribute('aria-invalid', 'true')
    expect(screen.queryByText(INVALID_NUMBER_MESSAGE)).not.toBeInTheDocument()
  })

  it('does not flag a loaded unreadable value before the field is left', () => {
    render(<Harness initialValue="abc" />)

    expect(amountInput()).not.toHaveAttribute('aria-invalid', 'true')
    expect(screen.queryByText(INVALID_NUMBER_MESSAGE)).not.toBeInTheDocument()
  })

  it('treats a field left with only spaces as blank, not as an unreadable number', async () => {
    const user = userEvent.setup()
    render(<Harness />)

    await user.type(amountInput(), '   ')
    await user.tab()

    expect(screen.queryByText(INVALID_NUMBER_MESSAGE)).not.toBeInTheDocument()
  })

  it('clears its error once the text becomes a number', async () => {
    const user = userEvent.setup()
    render(<Harness />)
    await user.type(amountInput(), 'abc')
    await user.tab()

    await user.clear(amountInput())
    await user.type(amountInput(), '5')

    expect(screen.queryByText(INVALID_NUMBER_MESSAGE)).not.toBeInTheDocument()
  })

  it('drops its error when the form replaces the value', async () => {
    const user = userEvent.setup()
    const { rerender } = render(<NumberField label="Amount" value="" onValueChange={vi.fn()} />)
    rerender(<NumberField label="Amount" value="abc" onValueChange={vi.fn()} />)
    await user.click(amountInput())
    await user.tab()
    expect(amountInput()).toHaveAccessibleDescription(INVALID_NUMBER_MESSAGE)

    rerender(<NumberField label="Amount" value="25" onValueChange={vi.fn()} />)

    expect(amountInput()).toHaveValue('25.00')
    expect(screen.queryByText(INVALID_NUMBER_MESSAGE)).not.toBeInTheDocument()
  })

  it('offers a keyboard with a minus sign when the value may be negative', () => {
    render(<NumberField label="Amount" inputMode="text" value="" onValueChange={vi.fn()} />)

    expect(amountInput()).toHaveAttribute('inputmode', 'text')
  })

  it('hides its error while the field is being edited again', async () => {
    const user = userEvent.setup()
    render(<Harness />)
    await user.type(amountInput(), 'abc')
    await user.tab()

    await user.click(amountInput())

    expect(screen.queryByText(INVALID_NUMBER_MESSAGE)).not.toBeInTheDocument()
  })

  it('shows a value saved in exponent form as a plain number', () => {
    render(<Harness initialValue="5e-7" decimals={8} />)

    expect(amountInput()).toHaveValue('0.00000050')
  })

  it('shows the form message instead of its own', async () => {
    const user = userEvent.setup()
    render(<Harness validationMessage="Enter an amount greater than 0." />)

    await user.type(amountInput(), 'abc')
    await user.tab()

    expect(amountInput()).toHaveAccessibleDescription('Enter an amount greater than 0.')
  })

  it('shows a loaded value with its decimals', () => {
    render(<Harness initialValue="15.4" />)

    expect(amountInput()).toHaveValue('15.40')
  })

  it('uses its own decimal count', () => {
    render(<Harness initialValue="400" decimals={8} />)

    expect(amountInput()).toHaveValue('400.00000000')
  })

  it('selects the whole value on focus without changing it', async () => {
    const user = userEvent.setup()
    render(<Harness initialValue="1234.5" />)

    await user.click(amountInput())

    const input = amountInput() as HTMLInputElement
    expect(input).toHaveValue('1,234.50')
    expect([input.selectionStart, input.selectionEnd]).toEqual([0, '1,234.50'.length])
  })

  it('replaces the selected value with what is typed next', async () => {
    const user = userEvent.setup()
    render(<Harness initialValue="1234.5" />)

    await user.click(amountInput())
    await user.keyboard('7')
    await user.tab()

    expect(amountInput()).toHaveValue('7.00')
    expect(storedValue()).toBe('7')
  })

  it('keeps every typed character while typing a long number', async () => {
    const user = userEvent.setup()
    const onValueChange = vi.fn()
    render(<Harness onValueChange={onValueChange} />)

    await user.type(amountInput(), '1234567,89')

    expect(amountInput()).toHaveValue('1234567,89')
    expect(onValueChange).toHaveBeenLastCalledWith('1234567.89')
  })

  it('stores an empty value when cleared', async () => {
    const user = userEvent.setup()
    render(<Harness initialValue="12" />)

    await user.clear(amountInput())
    await user.tab()

    expect(amountInput()).toHaveValue('')
    expect(storedValue()).toBe('')
  })
})
