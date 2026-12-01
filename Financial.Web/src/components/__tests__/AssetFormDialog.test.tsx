import { fireEvent, render, screen, waitFor, within } from '../../test/renderWithFluent'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import AssetFormDialog from '../AssetFormDialog'
import type { AssetAdminDto, BrokerDto, PortfolioDto } from '../../api/types'
import { duplicateNameRejection, expectDuplicateUnderName, saveFromTheSaveButton } from '../../test-utils/duplicateName'
import { optionNames } from '../../test-utils/optionNames'

const ACTIVE_BROKERS: BrokerDto[] = [
  { name: 'XPI', currency: 'BRL', status: 'Active', portfolioCount: 1, costBasisMethod: 'AverageCost' },
  { name: 'Avenue', currency: 'USD', status: 'Active', portfolioCount: 1, costBasisMethod: 'AverageCost' },
]

const PORTFOLIOS: PortfolioDto[] = [
  { name: 'Default', brokerName: 'XPI', brokerStatus: 'Active', assetCount: 1, arcaBucket: null },
  { name: 'ISA', brokerName: 'Avenue', brokerStatus: 'Active', assetCount: 0, arcaBucket: null },
]

const EXISTING_ASSET: AssetAdminDto = {
  name: 'BCIA11',
  brokerName: 'XPI',
  portfolioName: 'Default',
  brokerStatus: 'Active',
  isin: 'BR0000000001',
  cnpj: null,
  administratorCnpj: null,
  exchange: 'BVMF',
  ticker: 'BCIA11',
  country: 'BR',
  localTypeCode: 'FII',
  class: 'RealEstate',
  valuationMethod: 'Unspecified',
  isTrackedByBalance: false,
  hasRecords: false,
  incomePolicy: 'Unknown',
  quantity: 100,
  positionType: 'Long',
  segment: 'Logistics',
  pickSource: null,
}

const SEGMENTS = ['Logistics', 'Paper']

const segmentOptions = () =>
  within(screen.getByRole('listbox')).getAllByRole('option').map((option) => option.textContent)

function renderEditing(asset: Partial<AssetAdminDto> = {}, onSubmit = vi.fn().mockResolvedValue(undefined)) {
  render(
    <AssetFormDialog
      asset={{ ...EXISTING_ASSET, ...asset }}
      activeBrokers={ACTIVE_BROKERS}
      portfolios={PORTFOLIOS}
      segments={SEGMENTS}
      onCancel={vi.fn()}
      onSubmit={onSubmit}
    />,
  )
  return onSubmit
}

describe('AssetFormDialog', () => {
  it('renders in create mode with the first active broker and its portfolios selected', () => {
    render(
      <AssetFormDialog asset={null} activeBrokers={ACTIVE_BROKERS} portfolios={PORTFOLIOS} segments={SEGMENTS} onCancel={vi.fn()} onSubmit={vi.fn()} />,
    )

    expect(screen.getByRole('heading', { name: 'New asset' })).toBeInTheDocument()
    expect(screen.getByLabelText(/^Name/)).toHaveValue('')
    expect(screen.getByLabelText(/^Broker/)).toHaveValue('XPI')
    expect(optionNames(screen.getByLabelText(/^Portfolio/))).toEqual(['Select a portfolio', 'Default'])
  })

  it('changing the broker resets and rescopes the portfolio picker', () => {
    render(
      <AssetFormDialog asset={null} activeBrokers={ACTIVE_BROKERS} portfolios={PORTFOLIOS} segments={SEGMENTS} onCancel={vi.fn()} onSubmit={vi.fn()} />,
    )

    fireEvent.change(screen.getByLabelText(/^Broker/), { target: { value: 'Avenue' } })

    expect(optionNames(screen.getByLabelText(/^Portfolio/))).toEqual(['Select a portfolio', 'ISA'])
    expect(screen.getByLabelText(/^Portfolio/)).toHaveValue('')
  })

  it('renders in edit mode with read-only broker/portfolio and editable identity fields', () => {
    render(
      <AssetFormDialog
        asset={EXISTING_ASSET}
        activeBrokers={ACTIVE_BROKERS}
        portfolios={PORTFOLIOS} segments={SEGMENTS}
        onCancel={vi.fn()}
        onSubmit={vi.fn()}
      />,
    )

    expect(screen.getByRole('heading', { name: 'Edit asset' })).toBeInTheDocument()
    expect(screen.getByLabelText(/^Name/)).toHaveValue('BCIA11')
    expect(screen.getByLabelText('Broker')).toHaveValue('XPI')
    expect(screen.getByLabelText('Broker')).toHaveAttribute('readonly')
    expect(screen.getByLabelText('Portfolio')).toHaveValue('Default')
    expect(screen.getByLabelText('Portfolio')).toHaveAttribute('readonly')
  })

  it('shows the ISIN format message after Save and does not submit', async () => {
    const onSubmit = vi.fn()
    render(
      <AssetFormDialog asset={null} activeBrokers={ACTIVE_BROKERS} portfolios={PORTFOLIOS} segments={SEGMENTS} onCancel={vi.fn()} onSubmit={onSubmit} />,
    )
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'NEWASSET' } })
    fireEvent.change(screen.getByLabelText(/^Portfolio/), { target: { value: 'Default' } })

    fireEvent.change(screen.getByLabelText('ISIN'), { target: { value: 'NOT-AN-ISIN' } })
    expect(screen.queryByText(/^ISIN must be/)).not.toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: 'Add asset' }))

    expect(await screen.findByText(/^ISIN must be/)).toBeInTheDocument()
    await waitFor(() => expect(screen.getByLabelText('ISIN')).toHaveFocus())
    expect(onSubmit).not.toHaveBeenCalled()
  })

  it('a blank ISIN is valid (optional field)', () => {
    render(
      <AssetFormDialog asset={null} activeBrokers={ACTIVE_BROKERS} portfolios={PORTFOLIOS} segments={SEGMENTS} onCancel={vi.fn()} onSubmit={vi.fn()} />,
    )
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'NEWASSET' } })
    fireEvent.change(screen.getByLabelText(/^Portfolio/), { target: { value: 'Default' } })

    expect(screen.getByRole('button', { name: 'Add asset' })).not.toBeDisabled()
  })

  it('submits the selected broker/portfolio and trimmed identity fields', async () => {
    const onSubmit = vi.fn().mockResolvedValue(undefined)
    render(
      <AssetFormDialog asset={null} activeBrokers={ACTIVE_BROKERS} portfolios={PORTFOLIOS} segments={SEGMENTS} onCancel={vi.fn()} onSubmit={onSubmit} />,
    )

    fireEvent.change(screen.getByLabelText(/^Portfolio/), { target: { value: 'Default' } })
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: '  NEWASSET  ' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add asset' }))

    await waitFor(() =>
      expect(onSubmit).toHaveBeenCalledWith(
        expect.objectContaining({ brokerName: 'XPI', portfolioName: 'Default', name: 'NEWASSET' }),
      ),
    )
  })

  it('focuses Broker, the first field, when creating', async () => {
    render(<AssetFormDialog asset={null} activeBrokers={ACTIVE_BROKERS} portfolios={PORTFOLIOS} segments={SEGMENTS} onCancel={vi.fn()} onSubmit={vi.fn()} />)

    await waitFor(() => expect(screen.getByLabelText(/^Broker/)).toHaveFocus())
  })

  it('drops a duplicate-name message once a different portfolio under the same broker is chosen', async () => {
    const message = 'Portfolio "Default" already holds an asset named "BCIA11".'
    const onSubmit = vi.fn().mockRejectedValue(duplicateNameRejection(message))
    const portfolios: PortfolioDto[] = [...PORTFOLIOS, { name: 'Growth', brokerName: 'XPI', brokerStatus: 'Active', assetCount: 0, arcaBucket: null }]
    render(<AssetFormDialog asset={null} activeBrokers={ACTIVE_BROKERS} portfolios={portfolios} segments={SEGMENTS} onCancel={vi.fn()} onSubmit={onSubmit} />)
    fireEvent.change(screen.getByLabelText(/^Portfolio/), { target: { value: 'Default' } })
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'BCIA11' } })
    saveFromTheSaveButton('Add asset')
    await expectDuplicateUnderName(message)

    fireEvent.change(screen.getByLabelText(/^Portfolio/), { target: { value: 'Growth' } })

    expect(screen.queryByText(message)).not.toBeInTheDocument()
  })

  it('drops a duplicate-name message once a different broker is chosen', async () => {
    const message = 'Portfolio "Default" already holds an asset named "BCIA11".'
    const onSubmit = vi.fn().mockRejectedValue(duplicateNameRejection(message))
    render(<AssetFormDialog asset={null} activeBrokers={ACTIVE_BROKERS} portfolios={PORTFOLIOS} segments={SEGMENTS} onCancel={vi.fn()} onSubmit={onSubmit} />)
    fireEvent.change(screen.getByLabelText(/^Portfolio/), { target: { value: 'Default' } })
    fireEvent.change(screen.getByLabelText(/^Name/), { target: { value: 'BCIA11' } })
    saveFromTheSaveButton('Add asset')
    await expectDuplicateUnderName(message)

    fireEvent.change(screen.getByLabelText(/^Broker/), { target: { value: 'Avenue' } })

    expect(screen.queryByText(message)).not.toBeInTheDocument()
  })

  it('focuses Name, not the disabled Portfolio, when Save fails for a broker with no portfolios', async () => {
    const onSubmit = vi.fn()
    render(<AssetFormDialog asset={null} activeBrokers={[ACTIVE_BROKERS[0]]} portfolios={[]} segments={SEGMENTS} onCancel={vi.fn()} onSubmit={onSubmit} />)

    fireEvent.click(screen.getByRole('button', { name: 'Add asset' }))

    expect(await screen.findByText('A portfolio is required.')).toBeInTheDocument()
    await waitFor(() => expect(screen.getByLabelText(/^Name/)).toHaveFocus())
    expect(onSubmit).not.toHaveBeenCalled()
  })

  it('shows Segment only for Equity and RealEstate', () => {
    renderEditing()
    expect(screen.getByRole('combobox', { name: 'Segment' })).toHaveValue('Logistics')

    fireEvent.change(screen.getByLabelText('Class'), { target: { value: 'Equity' } })
    expect(screen.getByRole('combobox', { name: 'Segment' })).toBeInTheDocument()

    fireEvent.change(screen.getByLabelText('Class'), { target: { value: 'Bond' } })
    expect(screen.queryByRole('combobox', { name: 'Segment' })).not.toBeInTheDocument()
  })

  it('lists the segments already used and keeps a new typed segment', async () => {
    const onSubmit = renderEditing({ segment: null })
    const segment = screen.getByRole('combobox', { name: 'Segment' })

    await userEvent.click(segment)
    expect(segmentOptions()).toEqual(['Logistics', 'Paper'])

    await userEvent.type(segment, '  Hybrid  ')
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ segment: 'Hybrid' })))
  })

  it('filters the segment suggestions by the typed text', async () => {
    renderEditing({ segment: null })

    await userEvent.type(screen.getByRole('combobox', { name: 'Segment' }), 'pap')

    expect(segmentOptions()).toEqual(['Paper'])
  })

  it('refuses a segment over 40 characters and moves focus to Segment', async () => {
    const onSubmit = renderEditing()
    const segment = screen.getByRole('combobox', { name: 'Segment' })
    fireEvent.change(segment, { target: { value: 'a'.repeat(41) } })

    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Segment must be 40 characters or fewer.')).toBeInTheDocument()
    await waitFor(() => expect(segment).toHaveFocus())
    expect(onSubmit).not.toHaveBeenCalled()
  })

  it('warns that the segment will be removed when Class changes to one without segments', () => {
    renderEditing()

    fireEvent.change(screen.getByLabelText(/^Class/), { target: { value: 'ETF' } })

    expect(screen.getByText('The segment will be removed when you save')).toBeInTheDocument()
  })

  it('offers Not set, Recommended and My choice as pick source and submits the choice', async () => {
    const onSubmit = renderEditing()
    const pickSource = screen.getByRole('combobox', { name: /^Pick source/ })
    expect(optionNames(pickSource)).toEqual(['Not set', 'Recommended', 'My choice'])
    expect(pickSource).toHaveValue('')

    fireEvent.change(pickSource, { target: { value: 'MyChoice' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ pickSource: 'MyChoice' })))
  })

  it('keeps the entered values and shows the server message when the save is refused', async () => {
    renderEditing({}, vi.fn().mockRejectedValue(new Error('Pick source must be Recommended or MyChoice.')))
    fireEvent.change(screen.getByRole('combobox', { name: /^Pick source/ }), { target: { value: 'Recommended' } })

    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Pick source must be Recommended or MyChoice.')).toBeInTheDocument()
    expect(screen.getByRole('combobox', { name: /^Pick source/ })).toHaveValue('Recommended')
  })

  it('offers Tracked by with Quantity and price selected on a new asset', () => {
    render(
      <AssetFormDialog asset={null} activeBrokers={ACTIVE_BROKERS} portfolios={PORTFOLIOS} segments={SEGMENTS} onCancel={vi.fn()} onSubmit={vi.fn()} />,
    )

    const group = screen.getByRole('radiogroup', { name: 'Tracked by' })
    expect(within(group).getByRole('radio', { name: 'Quantity and price' })).toBeChecked()
    expect(within(group).getByRole('radio', { name: 'Balance' })).not.toBeChecked()
    expect(screen.getByText(/whose broker shows only a balance/)).toBeInTheDocument()
  })

  it('shows Balance on an existing balance-tracked holding and submits the chosen mode', async () => {
    const onSubmit = renderEditing({ valuationMethod: 'Manual', isTrackedByBalance: true })
    const group = screen.getByRole('radiogroup', { name: 'Tracked by' })
    expect(within(group).getByRole('radio', { name: 'Balance' })).toBeChecked()

    await userEvent.click(within(group).getByRole('radio', { name: 'Quantity and price' }))
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ trackingMode: 'quantity' })))
  })

  it('[AC P69-F01-balance-tracked-holding-option-04] shows the mode read-only with the locked hint when the holding has history', () => {
    renderEditing({ isTrackedByBalance: true, hasRecords: true })

    expect(screen.queryByRole('radiogroup', { name: 'Tracked by' })).not.toBeInTheDocument()
    expect(screen.getByRole('textbox', { name: /^Tracked by/ })).toHaveValue('Balance')
    expect(screen.getByRole('textbox', { name: /^Tracked by/ })).toHaveAttribute('readonly')
    expect(screen.getByText(/Can't change how this holding is tracked/)).toBeInTheDocument()
  })

  it('[AC P69-F01-balance-tracked-holding-option-08] Tracked by is a named radio group operable with the keyboard', async () => {
    renderEditing()
    const group = screen.getByRole('radiogroup', { name: 'Tracked by' })
    within(group).getByRole('radio', { name: 'Quantity and price' }).focus()

    await userEvent.keyboard('{ArrowDown}')

    expect(within(group).getByRole('radio', { name: 'Balance' })).toBeChecked()
    expect(within(group).getByRole('radio', { name: 'Balance' })).toHaveFocus()
  })

  it('counts a changed tracking mode as an unsaved change', async () => {
    const onCancel = vi.fn()
    render(
      <AssetFormDialog asset={EXISTING_ASSET} activeBrokers={ACTIVE_BROKERS} portfolios={PORTFOLIOS} segments={SEGMENTS} onCancel={onCancel} onSubmit={vi.fn()} />,
    )

    await userEvent.click(screen.getByRole('radio', { name: 'Balance' }))
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(await screen.findByRole('dialog', { name: 'Discard unsaved changes?' })).toBeInTheDocument()
    expect(onCancel).not.toHaveBeenCalled()
  })

  it('keeps the chosen mode after a failed save', async () => {
    renderEditing({}, vi.fn().mockRejectedValue(new Error('The asset could not be saved.')))
    await userEvent.click(screen.getByRole('radio', { name: 'Balance' }))

    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('The asset could not be saved.')).toBeInTheDocument()
    expect(screen.getByRole('radio', { name: 'Balance' })).toBeChecked()
  })

  it('[AC P69-F06-brazilian-cnpj-identifiers-01] shows CNPJ under ISIN for every BR asset and for no other country', () => {
    renderEditing({ class: 'Equity' })
    expect(screen.getByRole('textbox', { name: /^CNPJ/ })).toBeInTheDocument()

    fireEvent.change(screen.getByRole('combobox', { name: 'Country' }), { target: { value: 'UK' } })

    expect(screen.queryByRole('textbox', { name: /^CNPJ/ })).not.toBeInTheDocument()
  })

  it('[AC P69-F06-brazilian-cnpj-identifiers-02] shows Administrator CNPJ only for BR funds, FIIs and ETFs', () => {
    renderEditing({ class: 'RealEstate' })
    const classPicker = screen.getByRole('combobox', { name: 'Class' })
    expect(screen.getByRole('textbox', { name: /^Administrator CNPJ/ })).toBeInTheDocument()

    for (const assetClass of ['Fund', 'ETF']) {
      fireEvent.change(classPicker, { target: { value: assetClass } })
      expect(screen.getByRole('textbox', { name: /^Administrator CNPJ/ })).toBeInTheDocument()
    }
    for (const assetClass of ['Equity', 'Pension']) {
      fireEvent.change(classPicker, { target: { value: assetClass } })
      expect(screen.queryByRole('textbox', { name: /^Administrator CNPJ/ })).not.toBeInTheDocument()
    }
    fireEvent.change(classPicker, { target: { value: 'Fund' } })
    fireEvent.change(screen.getByRole('combobox', { name: 'Country' }), { target: { value: 'US' } })
    expect(screen.queryByRole('textbox', { name: /^Administrator CNPJ/ })).not.toBeInTheDocument()
  })

  it("shows a CNPJ field's message on blur and not the other's", () => {
    renderEditing({ class: 'Fund' })
    const cnpj = screen.getByRole('textbox', { name: /^CNPJ/ })
    const administratorCnpj = screen.getByRole('textbox', { name: /^Administrator CNPJ/ })
    fireEvent.change(cnpj, { target: { value: '11222333000182' } })
    fireEvent.change(administratorCnpj, { target: { value: '11444777000162' } })

    fireEvent.blur(cnpj)

    expect(screen.getAllByText('Enter a valid 14-digit CNPJ.')).toHaveLength(1)
    expect(cnpj).toHaveAttribute('aria-invalid', 'true')
    expect(administratorCnpj).not.toHaveAttribute('aria-invalid', 'true')
  })

  it('[AC P69-F06-brazilian-cnpj-identifiers-04] refuses an invalid CNPJ on Save and moves focus to it', async () => {
    const onSubmit = renderEditing({ class: 'Equity' })
    const cnpj = screen.getByRole('textbox', { name: /^CNPJ/ })
    fireEvent.change(cnpj, { target: { value: '11.222.333/0001-82' } })

    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Enter a valid 14-digit CNPJ.')).toBeInTheDocument()
    await waitFor(() => expect(cnpj).toHaveFocus())
    expect(onSubmit).not.toHaveBeenCalled()
  })

  it('submits the 14 digits of a masked CNPJ', async () => {
    const onSubmit = renderEditing({ class: 'Equity' })
    fireEvent.change(screen.getByRole('textbox', { name: /^CNPJ/ }), { target: { value: '11.222.333/0001-81' } })

    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ cnpj: '11222333000181' })))
  })

  it("[AC P69-F06-brazilian-cnpj-identifiers-06] opens stored CNPJs masked and submits '' when cleared", async () => {
    const onSubmit = renderEditing({ class: 'Fund', cnpj: '11222333000181', administratorCnpj: '11444777000161' })
    const cnpj = screen.getByRole('textbox', { name: /^CNPJ/ })
    expect(cnpj).toHaveValue('11.222.333/0001-81')
    expect(screen.getByRole('textbox', { name: /^Administrator CNPJ/ })).toHaveValue('11.444.777/0001-61')

    fireEvent.change(cnpj, { target: { value: '' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ cnpj: '', administratorCnpj: '11444777000161' })),
    )
  })

  it('[AC P69-F06-brazilian-cnpj-identifiers-05] saves a BR asset with both CNPJ fields empty', async () => {
    const onSubmit = renderEditing({ class: 'Fund' })

    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ cnpj: '', administratorCnpj: '' })))
    expect(screen.queryByText('Enter a valid 14-digit CNPJ.')).not.toBeInTheDocument()
  })

  it("submits '' for a hidden field", async () => {
    const onSubmit = renderEditing({ class: 'Fund', cnpj: '11222333000181', administratorCnpj: '11444777000161' })
    fireEvent.change(screen.getByRole('combobox', { name: 'Class' }), { target: { value: 'Equity' } })

    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(onSubmit).toHaveBeenCalledWith(expect.objectContaining({ cnpj: '11222333000181', administratorCnpj: '' })),
    )
  })

  it('counts an unchanged stored CNPJ as no change', () => {
    const onCancel = vi.fn()
    render(
      <AssetFormDialog
        asset={{ ...EXISTING_ASSET, class: 'Fund', cnpj: '11222333000181' }}
        activeBrokers={ACTIVE_BROKERS}
        portfolios={PORTFOLIOS}
        segments={SEGMENTS}
        onCancel={onCancel}
        onSubmit={vi.fn()}
      />,
    )

    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(onCancel).toHaveBeenCalled()
  })

  it('warns that the CNPJs will be removed when Country changes away from BR', () => {
    renderEditing({ class: 'Fund', cnpj: '11222333000181' })

    fireEvent.change(screen.getByRole('combobox', { name: 'Country' }), { target: { value: 'UK' } })

    expect(screen.getByText('The CNPJ fields will be removed when you save')).toBeInTheDocument()
  })

  it('warns that the administrator CNPJ will be removed when Class changes to one without it', () => {
    renderEditing({ class: 'Fund', administratorCnpj: '11444777000161' })

    fireEvent.change(screen.getByRole('combobox', { name: 'Class' }), { target: { value: 'Equity' } })

    expect(screen.getByText(/The administrator CNPJ will be removed when you save/)).toBeInTheDocument()
  })
})
