import { fireEvent, render, screen } from '../../test/renderWithFluent'
import { describe, expect, it, vi } from 'vitest'
import CnpjField from '../CnpjField'

describe('CnpjField', () => {
  it('is a numeric textbox named CNPJ with its hint button', () => {
    render(<CnpjField value="" info="The broker's CNPJ." validationState="none" validationMessage="" onChange={vi.fn()} onBlur={vi.fn()} />)

    expect(screen.getByRole('textbox', { name: /^CNPJ/ })).toHaveAttribute('inputmode', 'numeric')
    expect(screen.getByRole('button', { name: /CNPJ information/ })).toBeInTheDocument()
  })

  it('shows the validation message and marks the input invalid', () => {
    render(
      <CnpjField
        value="02.332.886/0001-05"
        info="Hint"
        validationState="error"
        validationMessage="Enter a valid 14-digit CNPJ."
        onChange={vi.fn()}
        onBlur={vi.fn()}
      />,
    )

    expect(screen.getByText('Enter a valid 14-digit CNPJ.')).toBeInTheDocument()
    expect(screen.getByRole('textbox', { name: /^CNPJ/ })).toHaveAttribute('aria-invalid', 'true')
  })

  it('reports typed text and leaving the field', () => {
    const onChange = vi.fn()
    const onBlur = vi.fn()
    render(<CnpjField value="" info="Hint" validationState="none" validationMessage="" onChange={onChange} onBlur={onBlur} />)
    const input = screen.getByRole('textbox', { name: /^CNPJ/ })

    fireEvent.change(input, { target: { value: '02332886000104' } })
    fireEvent.blur(input)

    expect(onChange).toHaveBeenCalledWith('02332886000104')
    expect(onBlur).toHaveBeenCalled()
  })
})
