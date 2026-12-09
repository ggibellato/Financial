import { fireEvent, render, screen, waitFor } from '../../test/renderWithFluent'
import { statusMessages } from '../../test-utils/status'
import { describe, expect, it, vi } from 'vitest'
import type { BrokerDto } from '../../api/types'
import BrokerFormDialog from '../BrokerFormDialog'

const AC = 'P73-F02-broker-legal-name-and-cnpj'
const XP_LEGAL_NAME = 'XP INVESTIMENTOS CCTVM S/A'

function brlBroker(overrides: Partial<BrokerDto> = {}): BrokerDto {
  return { name: 'XPI', currency: 'BRL', status: 'Active', portfolioCount: 0, costBasisMethod: 'AverageCost', legalName: null, cnpj: null, ...overrides }
}

describe('BrokerFormDialog', () => {
  it('renders in create mode with an empty name, the first currency, and Average cost selected', () => {
    render(<BrokerFormDialog broker={null} onCancel={vi.fn()} onSubmit={vi.fn()} />)

    expect(screen.getByRole('heading', { name: 'New broker' })).toBeInTheDocument()
    expect(screen.getByLabelText(/^Name/)).toHaveValue('')
    expect(screen.getByRole('combobox', { name: /^Cost basis method/ })).toHaveValue('AverageCost')
  })

  it('offers contextual help explaining Cost basis method', () => {
    render(<BrokerFormDialog broker={null} onCancel={vi.fn()} onSubmit={vi.fn()} />)

    expect(screen.getByRole('button', { name: /Cost basis method information/ })).toBeInTheDocument()
  })

  it('renders in edit mode pre-filled with the broker being edited', () => {
    render(
      <BrokerFormDialog
        broker={brlBroker({ currency: 'USD', costBasisMethod: 'FIFO' })}
        onCancel={vi.fn()}
        onSubmit={vi.fn()}
      />,
    )

    expect(screen.getByRole('heading', { name: 'Edit broker' })).toBeInTheDocument()
    expect(screen.getByLabelText(/^Name/)).toHaveValue('XPI')
    expect(screen.getByLabelText(/^Currency/)).toHaveValue('USD')
    expect(screen.getByRole('combobox', { name: /^Cost basis method/ })).toHaveValue('FIFO')
  })

  it('submits the trimmed name and selected currency', async () => {
    const onSubmit = vi.fn().mockResolvedValue(undefined)
    render(<BrokerFormDialog broker={null} onCancel={vi.fn()} onSubmit={onSubmit} />)

    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: '  XPI  ' } })
    fireEvent.change(screen.getByLabelText(/^Currency/), { target: { value: 'GBP' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add broker' }))

    await waitFor(() =>
      expect(onSubmit).toHaveBeenCalledWith({ name: 'XPI', currency: 'GBP', costBasisMethod: 'AverageCost', legalName: null, cnpj: null }),
    )
  })

  it('submits a changed cost basis method', async () => {
    const onSubmit = vi.fn().mockResolvedValue(undefined)
    render(
      <BrokerFormDialog
        broker={brlBroker()}
        onCancel={vi.fn()}
        onSubmit={onSubmit}
      />,
    )

    fireEvent.change(screen.getByRole('combobox', { name: /^Cost basis method/ }), { target: { value: 'SpecificId' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(onSubmit).toHaveBeenCalledWith({ name: 'XPI', currency: 'BRL', costBasisMethod: 'SpecificId', legalName: null, cnpj: null }),
    )
  })

  it(`[AC ${AC}-01] submits the legal name and CNPJ digits of a BRL broker`, async () => {
    const onSubmit = vi.fn().mockResolvedValue(undefined)
    render(<BrokerFormDialog broker={brlBroker()} onCancel={vi.fn()} onSubmit={onSubmit} />)

    fireEvent.change(screen.getByRole('textbox', { name: /^Legal name/ }), { target: { value: `  ${XP_LEGAL_NAME} ` } })
    fireEvent.change(screen.getByRole('textbox', { name: /^CNPJ/ }), { target: { value: '02.332.886/0001-04' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ legalName: XP_LEGAL_NAME, cnpj: '02332886000104' })),
    )
  })

  it('shows the stored CNPJ masked when editing', () => {
    render(<BrokerFormDialog broker={brlBroker({ legalName: XP_LEGAL_NAME, cnpj: '02332886000104' })} onCancel={vi.fn()} onSubmit={vi.fn()} />)

    expect(screen.getByRole('textbox', { name: /^Legal name/ })).toHaveValue(XP_LEGAL_NAME)
    expect(screen.getByRole('textbox', { name: /^CNPJ/ })).toHaveValue('02.332.886/0001-04')
  })

  it(`[AC ${AC}-02] blocks saving with an invalid CNPJ and keeps the other values`, async () => {
    const onSubmit = vi.fn()
    render(<BrokerFormDialog broker={brlBroker()} onCancel={vi.fn()} onSubmit={onSubmit} />)

    fireEvent.change(screen.getByRole('textbox', { name: /^Legal name/ }), { target: { value: XP_LEGAL_NAME } })
    fireEvent.change(screen.getByRole('textbox', { name: /^CNPJ/ }), { target: { value: '02.332.886/0001-05' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Enter a valid 14-digit CNPJ.')).toBeInTheDocument()
    expect(onSubmit).not.toHaveBeenCalled()
    expect(screen.getByRole('textbox', { name: /^Legal name/ })).toHaveValue(XP_LEGAL_NAME)
  })

  it(`[AC ${AC}-03] blocks saving a legal name over 120 characters`, async () => {
    const onSubmit = vi.fn()
    render(<BrokerFormDialog broker={brlBroker()} onCancel={vi.fn()} onSubmit={onSubmit} />)

    fireEvent.change(screen.getByRole('textbox', { name: /^Legal name/ }), { target: { value: 'X'.repeat(121) } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Legal name must be 120 characters or fewer.')).toBeInTheDocument()
    expect(onSubmit).not.toHaveBeenCalled()
  })

  it('saves a legal name of exactly 120 characters', async () => {
    const onSubmit = vi.fn().mockResolvedValue(undefined)
    render(<BrokerFormDialog broker={brlBroker()} onCancel={vi.fn()} onSubmit={onSubmit} />)

    fireEvent.change(screen.getByRole('textbox', { name: /^Legal name/ }), { target: { value: 'X'.repeat(120) } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ legalName: 'X'.repeat(120) })))
  })

  it('shows a legal name or CNPJ error when the field loses focus, before Save', () => {
    render(<BrokerFormDialog broker={brlBroker()} onCancel={vi.fn()} onSubmit={vi.fn()} />)
    const legalName = screen.getByRole('textbox', { name: /^Legal name/ })
    const cnpj = screen.getByRole('textbox', { name: /^CNPJ/ })

    fireEvent.change(legalName, { target: { value: 'X'.repeat(121) } })
    fireEvent.change(cnpj, { target: { value: '02.332.886/0001-05' } })
    expect(screen.queryByText('Legal name must be 120 characters or fewer.')).not.toBeInTheDocument()
    expect(screen.queryByText('Enter a valid 14-digit CNPJ.')).not.toBeInTheDocument()

    fireEvent.blur(legalName)
    expect(screen.getByText('Legal name must be 120 characters or fewer.')).toBeInTheDocument()
    expect(screen.queryByText('Enter a valid 14-digit CNPJ.')).not.toBeInTheDocument()

    fireEvent.blur(cnpj)
    expect(screen.getByText('Enter a valid 14-digit CNPJ.')).toBeInTheDocument()
  })

  it(`[AC ${AC}-04] shows neither field for a GBP broker`, () => {
    render(<BrokerFormDialog broker={brlBroker({ currency: 'GBP' })} onCancel={vi.fn()} onSubmit={vi.fn()} />)

    expect(screen.queryByRole('textbox', { name: /^Legal name/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('textbox', { name: /^CNPJ/ })).not.toBeInTheDocument()
  })

  it('warns that a currency change away from BRL removes the legal name and CNPJ, and submits neither', async () => {
    const onSubmit = vi.fn().mockResolvedValue(undefined)
    render(<BrokerFormDialog broker={brlBroker({ legalName: XP_LEGAL_NAME, cnpj: '02332886000104' })} onCancel={vi.fn()} onSubmit={onSubmit} />)

    const warning = 'The legal name and CNPJ will be removed when you save.'
    const currencySelect = screen.getByLabelText(/^Currency/)
    expect(statusMessages()).not.toContain(warning)

    fireEvent.change(currencySelect, { target: { value: 'USD' } })

    expect(currencySelect).toHaveAccessibleDescription(warning)
    expect(statusMessages()).toContain(warning)
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ currency: 'USD', legalName: null, cnpj: null })))
  })

  it.each([
    ['only a legal name', { legalName: XP_LEGAL_NAME }],
    ['only a CNPJ', { cnpj: '02332886000104' }],
  ])('warns about the removal when the broker has %s', (_, identity) => {
    render(<BrokerFormDialog broker={brlBroker(identity)} onCancel={vi.fn()} onSubmit={vi.fn()} />)
    const currencySelect = screen.getByLabelText(/^Currency/)

    fireEvent.change(currencySelect, { target: { value: 'GBP' } })

    expect(currencySelect).toHaveAccessibleDescription('The legal name and CNPJ will be removed when you save.')
  })

  it('does not warn about a removal when the broker has neither a legal name nor a CNPJ', () => {
    render(<BrokerFormDialog broker={brlBroker()} onCancel={vi.fn()} onSubmit={vi.fn()} />)

    fireEvent.change(screen.getByLabelText(/^Currency/), { target: { value: 'GBP' } })

    expect(statusMessages()).not.toContain('The legal name and CNPJ will be removed when you save.')
    expect(screen.getByLabelText(/^Currency/)).not.toHaveAccessibleDescription('The legal name and CNPJ will be removed when you save.')
  })
})
