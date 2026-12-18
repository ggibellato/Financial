import { fireEvent, render, screen, waitFor } from '../../test/renderWithFluent'
import { statusMessages } from '../../test-utils/status'
import { describe, expect, it, vi } from 'vitest'
import type { BrokerDto } from '../../api/types'
import BrokerFormDialog from '../BrokerFormDialog'

const AC = 'P73-F02-broker-legal-name-and-cnpj'
const XP_LEGAL_NAME = 'XP INVESTIMENTOS CCTVM S/A'
const XP_CNPJ = '02332886000104'
const REMOVAL_WARNING = 'The legal name and CNPJ will be removed when you save.'
const LEGAL_NAME_TOO_LONG = 'Legal name must be 120 characters or fewer.'
const INVALID_CNPJ = 'Enter a valid 14-digit CNPJ.'
const TITHE_AC = 'P77-F01-uk-investment-income-in-the-tithe-base'
const TITHE_REMOVAL_WARNING = 'This broker will no longer be included in the tithe when you save.'

function brlBroker(overrides: Partial<BrokerDto> = {}): BrokerDto {
  return { name: 'XPI', currency: 'BRL', status: 'Active', portfolioCount: 0, costBasisMethod: 'AverageCost', legalName: null, cnpj: null, includeInTithe: false, ...overrides }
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
      expect(onSubmit).toHaveBeenCalledWith({ name: 'XPI', currency: 'GBP', costBasisMethod: 'AverageCost', legalName: null, cnpj: null, includeInTithe: false }),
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
      expect(onSubmit).toHaveBeenCalledWith({ name: 'XPI', currency: 'BRL', costBasisMethod: 'SpecificId', legalName: null, cnpj: null, includeInTithe: false }),
    )
  })

  it(`[AC ${AC}-01] submits the legal name and CNPJ digits of a BRL broker`, async () => {
    const onSubmit = vi.fn().mockResolvedValue(undefined)
    render(<BrokerFormDialog broker={brlBroker()} onCancel={vi.fn()} onSubmit={onSubmit} />)

    fireEvent.change(screen.getByRole('textbox', { name: /^Legal name/ }), { target: { value: `  ${XP_LEGAL_NAME} ` } })
    fireEvent.change(screen.getByRole('textbox', { name: /^CNPJ/ }), { target: { value: '02.332.886/0001-04' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ legalName: XP_LEGAL_NAME, cnpj: XP_CNPJ, includeInTithe: false })),
    )
  })

  it('shows the stored CNPJ masked when editing', () => {
    render(<BrokerFormDialog broker={brlBroker({ legalName: XP_LEGAL_NAME, cnpj: XP_CNPJ, includeInTithe: false })} onCancel={vi.fn()} onSubmit={vi.fn()} />)

    expect(screen.getByRole('textbox', { name: /^Legal name/ })).toHaveValue(XP_LEGAL_NAME)
    expect(screen.getByRole('textbox', { name: /^CNPJ/ })).toHaveValue('02.332.886/0001-04')
  })

  it(`[AC ${AC}-02] blocks saving with an invalid CNPJ and keeps the other values`, async () => {
    const onSubmit = vi.fn()
    render(<BrokerFormDialog broker={brlBroker()} onCancel={vi.fn()} onSubmit={onSubmit} />)

    fireEvent.change(screen.getByRole('textbox', { name: /^Legal name/ }), { target: { value: XP_LEGAL_NAME } })
    fireEvent.change(screen.getByRole('textbox', { name: /^CNPJ/ }), { target: { value: '02.332.886/0001-05' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText(INVALID_CNPJ)).toBeInTheDocument()
    expect(onSubmit).not.toHaveBeenCalled()
    expect(screen.getByRole('textbox', { name: /^Legal name/ })).toHaveValue(XP_LEGAL_NAME)
  })

  it(`[AC ${AC}-03] blocks saving a legal name over 120 characters`, async () => {
    const onSubmit = vi.fn()
    render(<BrokerFormDialog broker={brlBroker()} onCancel={vi.fn()} onSubmit={onSubmit} />)

    fireEvent.change(screen.getByRole('textbox', { name: /^Legal name/ }), { target: { value: 'X'.repeat(121) } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText(LEGAL_NAME_TOO_LONG)).toBeInTheDocument()
    expect(onSubmit).not.toHaveBeenCalled()
  })

  it('saves a legal name of exactly 120 characters', async () => {
    const onSubmit = vi.fn().mockResolvedValue(undefined)
    render(<BrokerFormDialog broker={brlBroker()} onCancel={vi.fn()} onSubmit={onSubmit} />)

    const longestLegalName = 'X'.repeat(120)

    fireEvent.change(screen.getByRole('textbox', { name: /^Legal name/ }), { target: { value: longestLegalName } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ legalName: longestLegalName })))
  })

  it('shows a legal name or CNPJ error when the field loses focus, before Save', () => {
    render(<BrokerFormDialog broker={brlBroker()} onCancel={vi.fn()} onSubmit={vi.fn()} />)
    const legalName = screen.getByRole('textbox', { name: /^Legal name/ })
    const cnpj = screen.getByRole('textbox', { name: /^CNPJ/ })

    fireEvent.change(legalName, { target: { value: 'X'.repeat(121) } })
    fireEvent.change(cnpj, { target: { value: '02.332.886/0001-05' } })
    expect(screen.queryByText(LEGAL_NAME_TOO_LONG)).not.toBeInTheDocument()
    expect(screen.queryByText(INVALID_CNPJ)).not.toBeInTheDocument()

    fireEvent.blur(legalName)
    expect(screen.getByText(LEGAL_NAME_TOO_LONG)).toBeInTheDocument()
    expect(screen.queryByText(INVALID_CNPJ)).not.toBeInTheDocument()

    fireEvent.blur(cnpj)
    expect(screen.getByText(INVALID_CNPJ)).toBeInTheDocument()
  })

  it(`[AC ${AC}-04] shows neither field for a GBP broker`, () => {
    render(<BrokerFormDialog broker={brlBroker({ currency: 'GBP' })} onCancel={vi.fn()} onSubmit={vi.fn()} />)

    expect(screen.queryByRole('textbox', { name: /^Legal name/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('textbox', { name: /^CNPJ/ })).not.toBeInTheDocument()
  })

  it('warns that a currency change away from BRL removes the legal name and CNPJ, and submits neither', async () => {
    const onSubmit = vi.fn().mockResolvedValue(undefined)
    render(<BrokerFormDialog broker={brlBroker({ legalName: XP_LEGAL_NAME, cnpj: XP_CNPJ, includeInTithe: false })} onCancel={vi.fn()} onSubmit={onSubmit} />)

    const currencySelect = screen.getByLabelText(/^Currency/)
    expect(statusMessages()).not.toContain(REMOVAL_WARNING)

    fireEvent.change(currencySelect, { target: { value: 'USD' } })

    expect(currencySelect).toHaveAccessibleDescription(REMOVAL_WARNING)
    expect(statusMessages()).toContain(REMOVAL_WARNING)
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ currency: 'USD', legalName: null, cnpj: null, includeInTithe: false })))
  })

  it.each([
    ['only a legal name', { legalName: XP_LEGAL_NAME }, true],
    ['only a CNPJ', { cnpj: XP_CNPJ, includeInTithe: false }, true],
    ['neither a legal name nor a CNPJ', {}, false],
  ])('on a change away from BRL, a broker with %s shows the removal warning: %s', (_, identity, warns) => {
    render(<BrokerFormDialog broker={brlBroker(identity)} onCancel={vi.fn()} onSubmit={vi.fn()} />)

    fireEvent.change(screen.getByLabelText(/^Currency/), { target: { value: 'GBP' } })

    expect(statusMessages().includes(REMOVAL_WARNING)).toBe(warns)
  })

  it(`[AC ${TITHE_AC}-01] submits Include in tithe ticked for a new GBP broker`, async () => {
    const onSubmit = vi.fn().mockResolvedValue(undefined)
    render(<BrokerFormDialog broker={null} onCancel={vi.fn()} onSubmit={onSubmit} />)

    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'Trading 212' } })
    fireEvent.change(screen.getByLabelText(/^Currency/), { target: { value: 'GBP' } })
    fireEvent.click(screen.getByRole('checkbox', { name: 'Include in tithe' }))
    fireEvent.click(screen.getByRole('button', { name: 'Add broker' }))

    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ currency: 'GBP', includeInTithe: true })))
  })

  it(`[AC ${TITHE_AC}-01] shows an included GBP broker ticked and submits it cleared when unticked`, async () => {
    const onSubmit = vi.fn().mockResolvedValue(undefined)
    render(<BrokerFormDialog broker={brlBroker({ currency: 'GBP', includeInTithe: true })} onCancel={vi.fn()} onSubmit={onSubmit} />)

    const checkbox = screen.getByRole('checkbox', { name: 'Include in tithe' })
    expect(checkbox).toBeChecked()
    fireEvent.click(checkbox)
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ includeInTithe: false })))
  })

  it.each(['BRL', 'USD'])(`[AC ${TITHE_AC}-01] offers no Include in tithe checkbox for a %s broker`, (currency) => {
    render(<BrokerFormDialog broker={brlBroker({ currency })} onCancel={vi.fn()} onSubmit={vi.fn()} />)

    expect(screen.queryByRole('checkbox', { name: 'Include in tithe' })).not.toBeInTheDocument()
  })

  it('warns that a currency change away from GBP takes an included broker out of the tithe, and submits it off', async () => {
    const onSubmit = vi.fn().mockResolvedValue(undefined)
    render(<BrokerFormDialog broker={brlBroker({ currency: 'GBP', includeInTithe: true })} onCancel={vi.fn()} onSubmit={onSubmit} />)

    const currencySelect = screen.getByLabelText(/^Currency/)
    fireEvent.change(currencySelect, { target: { value: 'USD' } })

    expect(currencySelect).toHaveAccessibleDescription(TITHE_REMOVAL_WARNING)
    expect(screen.queryByRole('checkbox', { name: 'Include in tithe' })).not.toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))
    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ currency: 'USD', includeInTithe: false })))
  })

  it('gives no tithe warning on a currency change of a GBP broker that is not included', () => {
    render(<BrokerFormDialog broker={brlBroker({ currency: 'GBP' })} onCancel={vi.fn()} onSubmit={vi.fn()} />)

    fireEvent.change(screen.getByLabelText(/^Currency/), { target: { value: 'USD' } })

    expect(statusMessages()).not.toContain(TITHE_REMOVAL_WARNING)
  })
})
