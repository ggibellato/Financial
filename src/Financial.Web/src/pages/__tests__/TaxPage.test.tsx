import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { fireEvent, render, screen, waitFor, within } from '../../test/renderWithFluent'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { TaxWorkbookAssetDto, TaxWorkbookDto, TaxWorkbookOptionDto } from '../../api/types'
import { never } from '../../test-utils/deferred'
import { optionNames } from '../../test-utils/optionNames'
import { bensEDireitos } from '../../test/bensEDireitos'
import { CanSaveContext } from '../../context/AccessContext'
import TaxPage from '../TaxPage'

const { getTaxWorkbookOptionsMock, getTaxWorkbookMock, getBensEDireitosMock, downloadCsvMock } = vi.hoisted(() => ({
  getTaxWorkbookOptionsMock: vi.fn<FinancialApiClient['getTaxWorkbookOptions']>(),
  getTaxWorkbookMock: vi.fn<FinancialApiClient['getTaxWorkbook']>(),
  getBensEDireitosMock: vi.fn<FinancialApiClient['getBensEDireitos']>(),
  downloadCsvMock: vi.fn(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getTaxWorkbookOptions: getTaxWorkbookOptionsMock,
    getTaxWorkbook: getTaxWorkbookMock,
    getBensEDireitos: getBensEDireitosMock,
  } as Partial<FinancialApiClient>,
}))

vi.mock('../../utils/taxWorkbookCsv', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../../utils/taxWorkbookCsv')>()),
  downloadCsv: downloadCsvMock,
}))

const OPTIONS: TaxWorkbookOptionDto[] = [
  { jurisdiction: 'BR', taxYear: '2025' },
  { jurisdiction: 'BR', taxYear: '2026' },
  { jurisdiction: 'UK', taxYear: '2025/26' },
]

const GUID_PATTERN = /[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}/i

const ITAUSA: TaxWorkbookAssetDto = {
  assetName: 'Itaúsa',
  ticker: 'ITSA4',
  brokerName: 'XPI',
  portfolioName: 'Dividends',
  scope: 'Active',
  isFii: false,
  totalProceeds: 500,
  totalCostBasis: 400,
  totalGainLoss: 100,
  totalGrossAmount: 100,
  totalWithheldAmount: 10,
  totalNetAmount: 90,
  entries: [
    {
      id: '0b8f2a8e-1c11-4d0f-9d55-6f0f1f0e0a01',
      date: '2025-06-01',
      eventCategory: 'Dividend',
      proceeds: null,
      costBasis: null,
      gainLoss: null,
      grossAmount: 100,
      withheldAmount: 10,
      netAmount: 90,
      evidenceReference: '6b1f4c1e-2a3b-4c5d-8e9f-0a1b2c3d4e01',
    },
    {
      id: '0b8f2a8e-1c11-4d0f-9d55-6f0f1f0e0a02',
      date: '2025-07-01',
      eventCategory: 'CapitalGain',
      proceeds: 500,
      costBasis: 400,
      gainLoss: 100,
      grossAmount: null,
      withheldAmount: null,
      netAmount: null,
      evidenceReference: '6b1f4c1e-2a3b-4c5d-8e9f-0a1b2c3d4e02',
    },
  ],
}

const PETR4: TaxWorkbookAssetDto = {
  assetName: 'PETR4',
  ticker: 'petr4',
  brokerName: 'Clear',
  portfolioName: 'Default',
  scope: 'Historic',
  isFii: false,
  totalProceeds: null,
  totalCostBasis: null,
  totalGainLoss: null,
  totalGrossAmount: 20,
  totalWithheldAmount: 2,
  totalNetAmount: 18,
  entries: [
    {
      id: '0b8f2a8e-1c11-4d0f-9d55-6f0f1f0e0a03',
      date: '2025-08-01',
      eventCategory: 'Interest',
      proceeds: null,
      costBasis: null,
      gainLoss: null,
      grossAmount: 20,
      withheldAmount: 2,
      netAmount: 18,
      evidenceReference: '6b1f4c1e-2a3b-4c5d-8e9f-0a1b2c3d4e03',
    },
  ],
}

const WORKBOOK: TaxWorkbookDto = {
  jurisdiction: 'BR',
  taxYear: '2025',
  assets: [ITAUSA, PETR4],
  categoryTotals: [
    {
      eventCategory: 'Dividend',
      totalProceeds: null,
      totalCostBasis: null,
      totalGainLoss: null,
      totalGrossAmount: 100,
      totalWithheldAmount: 10,
      totalNetAmount: 90,
    },
    {
      eventCategory: 'CapitalGain',
      totalProceeds: 500,
      totalCostBasis: 400,
      totalGainLoss: 100,
      totalGrossAmount: null,
      totalWithheldAmount: null,
      totalNetAmount: null,
    },
  ],
}

const EMPTY_WORKBOOK: TaxWorkbookDto = { ...WORKBOOK, assets: [], categoryTotals: [] }

function LocationProbe() {
  const location = useLocation()
  return (
    <output aria-label="Current location">
      {location.pathname} {JSON.stringify(location.state)}
    </output>
  )
}

function renderPage(canSave = true) {
  render(
    <MemoryRouter initialEntries={['/investments/tax']}>
      <Routes>
        <Route path="/investments/tax" element={<CanSaveContext.Provider value={canSave}><TaxPage /></CanSaveContext.Provider>} />
        <Route path="*" element={<LocationProbe />} />
      </Routes>
    </MemoryRouter>,
  )
}

async function renderLoaded(canSave = true) {
  renderPage(canSave)
  await screen.findByRole('heading', { name: 'Assets (2)' })
}

function assetsTable() {
  return screen.getByRole('table', { name: 'Assets (2)' })
}

function assetRow(name: string) {
  return within(assetsTable()).getByRole('cell', { name: new RegExp(`^Asset:${name}`) }).closest('tr')!
}

describe('TaxPage', () => {
  it('[AC P79-F03-read-only-screens-03] keeps the actions that only open things for a viewer', async () => {
    await renderLoaded(false)

    expect(within(assetsTable()).getByRole('columnheader', { name: 'Actions' })).toBeInTheDocument()
    expect(within(assetRow('Itaúsa')).getByRole('button', { name: /^Open holding / })).toBeInTheDocument()
  })

  beforeEach(() => {
    getTaxWorkbookOptionsMock.mockReset().mockResolvedValue(OPTIONS)
    getTaxWorkbookMock.mockReset().mockResolvedValue(WORKBOOK)
    downloadCsvMock.mockReset()
  })

  it('renders_loading_indicator_while_options_load', () => {
    getTaxWorkbookOptionsMock.mockReturnValue(never())
    renderPage()
    expect(screen.getByText('Loading…')).toBeInTheDocument()
  })

  it('renders_error_state_and_retry_loads_the_tax_years', async () => {
    getTaxWorkbookOptionsMock.mockRejectedValueOnce(new Error('Unable to load tax years.'))
    renderPage()

    expect(await screen.findByText('Unable to load tax years.')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('heading', { name: 'Assets (2)' })).toBeInTheDocument()
    expect(getTaxWorkbookOptionsMock).toHaveBeenCalledTimes(2)
  })

  it('renders_explanatory_empty_state_when_no_jurisdictions_exist', async () => {
    getTaxWorkbookOptionsMock.mockResolvedValue([])
    renderPage()
    expect(await screen.findByText(/No classified realised gains or income events yet/)).toBeInTheDocument()
  })

  it('[AC P51-F04-react-tax-reporting-01] offers only the classified jurisdiction and tax-year pairs, and shows the chosen workbook', async () => {
    getTaxWorkbookMock.mockImplementation(async (jurisdiction, taxYear) =>
      jurisdiction === 'UK' ? { ...WORKBOOK, jurisdiction, taxYear, assets: [{ ...PETR4, assetName: 'Vodafone', ticker: '' }] } : WORKBOOK,
    )
    await renderLoaded()

    expect(optionNames(screen.getByLabelText('Jurisdiction'))).toEqual(['BR', 'UK'])
    expect(optionNames(screen.getByLabelText('Tax year'))).toEqual(['2025', '2026'])

    fireEvent.change(screen.getByLabelText('Jurisdiction'), { target: { value: 'UK' } })

    expect(await screen.findByRole('heading', { name: 'Assets (1)' })).toBeInTheDocument()
    expect(screen.getByRole('cell', { name: 'Asset:Vodafone' })).toBeInTheDocument()
    expect(optionNames(screen.getByLabelText('Tax year'))).toEqual(['2025/26'])
  })

  it('selecting_a_jurisdiction_loads_its_first_tax_year', async () => {
    await renderLoaded()
    fireEvent.change(screen.getByLabelText('Jurisdiction'), { target: { value: 'UK' } })
    await waitFor(() => expect(getTaxWorkbookMock).toHaveBeenLastCalledWith('UK', '2025/26'))
  })

  it('selecting_a_tax_year_loads_that_year', async () => {
    await renderLoaded()
    fireEvent.change(screen.getByLabelText('Tax year'), { target: { value: '2026' } })
    await waitFor(() => expect(getTaxWorkbookMock).toHaveBeenLastCalledWith('BR', '2026'))
  })

  it('[AC P72-F02-tax-page-by-asset-01] shows_the_filing_reference_description', async () => {
    await renderLoaded()
    expect(
      screen.getByText(
        'Your sales and investment income for each tax year, for reference when filing. Nothing here needs action.',
      ),
    ).toBeInTheDocument()
  })

  it('[AC P72-F02-tax-page-by-asset-02] category_totals_come_before_the_assets_table', async () => {
    await renderLoaded()
    const totalsTable = screen.getByRole('table', { name: 'Category totals' })

    expect(totalsTable.compareDocumentPosition(assetsTable()) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    expect(within(totalsTable).getAllByRole('cell', { name: /^Category:/ }).map((cell) => cell.textContent)).toEqual([
      'Category:Dividend',
      'Category:Capital gain',
    ])
  })

  it('[AC P72-F02-tax-page-by-asset-03] assets_table_has_one_row_per_group_with_totals_and_event_count', async () => {
    await renderLoaded()

    const itausa = within(assetRow('Itaúsa'))
    expect(itausa.getByRole('cell', { name: 'Asset:Itaúsa (ITSA4)' })).toBeInTheDocument()
    expect(itausa.getByRole('cell', { name: 'Broker:XPI' })).toBeInTheDocument()
    expect(itausa.getByRole('cell', { name: 'Categories:Dividend, Capital gain' })).toBeInTheDocument()
    expect(itausa.getByRole('cell', { name: 'Proceeds:500.00' })).toBeInTheDocument()
    expect(itausa.getByRole('cell', { name: 'Gain/loss:100.00' })).toBeInTheDocument()
    expect(itausa.getByRole('cell', { name: 'Net:90.00' })).toBeInTheDocument()
    expect(itausa.getByRole('cell', { name: 'Events:2' })).toBeInTheDocument()

    const petr4 = within(assetRow('PETR4'))
    expect(petr4.getByRole('cell', { name: 'Asset:PETR4' })).toBeInTheDocument()
    expect(petr4.getByRole('cell', { name: 'Events:1' })).toBeInTheDocument()
  })

  it('[AC P72-F02-tax-page-by-asset-04] expand_button_toggles_the_assets_events', async () => {
    await renderLoaded()
    const showButton = screen.getByRole('button', { name: 'Show events for Itaúsa (ITSA4)' })
    expect(showButton).toHaveAttribute('aria-expanded', 'false')
    expect(screen.queryByRole('table', { name: 'Events for Itaúsa (ITSA4)' })).not.toBeInTheDocument()

    fireEvent.click(showButton)

    const hideButton = screen.getByRole('button', { name: 'Hide events for Itaúsa (ITSA4)' })
    expect(hideButton).toHaveAttribute('aria-expanded', 'true')
    const events = screen.getByRole('table', { name: 'Events for Itaúsa (ITSA4)' })
    expect(document.getElementById(hideButton.getAttribute('aria-controls')!)).toContainElement(events)
    expect(within(events).getAllByRole('cell', { name: /^Date:/ }).map((cell) => cell.textContent)).toEqual([
      'Date:01/07/2025',
      'Date:01/06/2025',
    ])
    expect(within(events).getByRole('columnheader', { name: 'Date' })).toHaveAttribute('aria-sort', 'descending')
    expect(within(events).getAllByRole('cell', { name: /^Category:/ }).map((cell) => cell.textContent)).toEqual([
      'Category:Capital gain',
      'Category:Dividend',
    ])

    fireEvent.click(hideButton)

    expect(screen.queryByRole('table', { name: 'Events for Itaúsa (ITSA4)' })).not.toBeInTheDocument()
  })

  it('expanded_events_show_each_events_own_amounts_under_the_amount_headers', async () => {
    await renderLoaded()
    expect(within(assetsTable()).getAllByRole('columnheader').map((header) => header.textContent)).toEqual(
      expect.arrayContaining(['Proceeds', 'Cost basis', 'Gain/loss', 'Gross', 'Withheld', 'Net']),
    )

    fireEvent.click(screen.getByRole('button', { name: 'Show events for Itaúsa (ITSA4)' }))

    const [capitalGain, dividend] = within(screen.getByRole('table', { name: 'Events for Itaúsa (ITSA4)' }))
      .getAllByRole('cell', { name: /^Category:/ })
      .map((cell) => within(cell.closest('tr')!))
    expect(capitalGain.getByRole('cell', { name: 'Proceeds:500.00' })).toBeInTheDocument()
    expect(capitalGain.getByRole('cell', { name: 'Cost basis:400.00' })).toBeInTheDocument()
    expect(dividend.getByRole('cell', { name: 'Gross:100.00' })).toBeInTheDocument()
    expect(dividend.getByRole('cell', { name: 'Withheld:10.00' })).toBeInTheDocument()
    expect(dividend.getByRole('cell', { name: 'Net:90.00' })).toBeInTheDocument()
  })

  it('[AC P72-F02-tax-page-by-asset-05] expand_all_and_collapse_all_open_and_close_every_asset', async () => {
    await renderLoaded()

    fireEvent.click(screen.getByRole('button', { name: 'Expand all' }))
    expect(screen.getAllByRole('table', { name: /^Events for/ })).toHaveLength(2)

    fireEvent.click(screen.getByRole('button', { name: 'Collapse all' }))
    expect(screen.queryAllByRole('table', { name: /^Events for/ })).toHaveLength(0)
  })

  it('[AC P72-F02-tax-page-by-asset-05] changing_tax_year_collapses_expanded_assets', async () => {
    await renderLoaded()
    fireEvent.click(screen.getByRole('button', { name: 'Expand all' }))

    fireEvent.change(screen.getByLabelText('Tax year'), { target: { value: '2026' } })

    await waitFor(() => expect(getTaxWorkbookMock).toHaveBeenLastCalledWith('BR', '2026'))
    await screen.findByRole('heading', { name: 'Assets (2)' })
    expect(screen.queryAllByRole('table', { name: /^Events for/ })).toHaveLength(0)
  })

  it('[AC P72-F02-tax-page-by-asset-06] open_holding_on_an_active_asset_opens_it_in_active_investments', async () => {
    await renderLoaded()

    fireEvent.click(screen.getByRole('button', { name: 'Open holding Itaúsa (ITSA4)' }))

    expect(await screen.findByRole('status', { name: 'Current location' })).toHaveTextContent(
      '/investments/active-investments {"pendingSelection":{"brokerName":"XPI","portfolioName":"Dividends","assetName":"Itaúsa"}}',
    )
  })

  it('[AC P72-F02-tax-page-by-asset-06] open_holding_on_a_historic_asset_opens_it_in_historic_investments', async () => {
    await renderLoaded()

    fireEvent.click(screen.getByRole('button', { name: 'Open holding PETR4' }))

    expect(await screen.findByRole('status', { name: 'Current location' })).toHaveTextContent(
      '/investments/historic-investments {"pendingSelection":{"brokerName":"Clear","portfolioName":"Default","assetName":"PETR4"}}',
    )
  })

  it('[AC P72-F02-tax-page-by-asset-07] shows_no_guid_even_with_every_asset_expanded', async () => {
    await renderLoaded()
    fireEvent.click(screen.getByRole('button', { name: 'Expand all' }))

    expect(document.body.textContent).not.toMatch(GUID_PATTERN)
  })

  it('shows_no_calculation_status_on_entries_or_the_workbook', async () => {
    await renderLoaded()
    fireEvent.click(screen.getByRole('button', { name: 'Expand all' }))

    expect(screen.queryByRole('columnheader', { name: 'Status' })).not.toBeInTheDocument()
    expect(screen.queryByText('Incomplete')).not.toBeInTheDocument()
    expect(screen.queryByText(/Requires review/)).not.toBeInTheDocument()
    expect(screen.queryByText(/Overall status/)).not.toBeInTheDocument()
  })

  it('[AC P51-F04-react-tax-reporting-07] [AC P72-F02-tax-page-by-asset-09] export_and_expand_controls_are_disabled_and_a_specific_empty_state_shows_when_the_selection_has_no_assets', async () => {
    getTaxWorkbookMock.mockResolvedValue(EMPTY_WORKBOOK)
    renderPage()
    expect(await screen.findByText(/No classified events for BR 2025 yet/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Export CSV' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Expand all' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Collapse all' })).toBeDisabled()
  })

  it('[AC P72-F02-tax-page-by-asset-08] export_csv_downloads_the_selected_workbook_naming_each_asset', async () => {
    await renderLoaded()
    fireEvent.click(screen.getByRole('button', { name: 'Export CSV' }))
    expect(downloadCsvMock).toHaveBeenCalledWith(
      'tax-workbook-BR-2025.csv',
      expect.stringContaining('2025-06-01,BR,2025,Itaúsa,ITSA4,XPI,Dividend'),
    )
  })

  it('[AC P72-F02-tax-page-by-asset-09] export_and_expand_controls_are_disabled_while_another_tax_year_loads', async () => {
    await renderLoaded()
    getTaxWorkbookMock.mockReturnValue(never())

    fireEvent.change(screen.getByLabelText('Tax year'), { target: { value: '2026' } })

    expect(await screen.findByText('Loading…')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Export CSV' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Expand all' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Collapse all' })).toBeDisabled()
  })

  it('[AC P72-F02-tax-page-by-asset-09] renders_loading_indicator_while_the_workbook_loads', async () => {
    getTaxWorkbookMock.mockReturnValue(never())
    renderPage()
    await waitFor(() => expect(getTaxWorkbookMock).toHaveBeenCalled())
    expect(screen.getByText('Loading…')).toBeInTheDocument()
  })

  it('[AC P72-F02-tax-page-by-asset-09] renders_error_state_and_retry_loads_the_workbook', async () => {
    getTaxWorkbookMock.mockRejectedValueOnce(new Error('Unable to load the tax workbook.'))
    renderPage()

    expect(await screen.findByText('Unable to load the tax workbook.')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('heading', { name: 'Assets (2)' })).toBeInTheDocument()
  })
})

describe('TaxPage Bens e Direitos', () => {
  const asset = (assetName: string, isFii: boolean, scope: TaxWorkbookAssetDto['scope'] = 'Active'): TaxWorkbookAssetDto => ({
    ...ITAUSA,
    assetName,
    ticker: assetName,
    portfolioName: 'FII',
    scope,
    isFii,
  })
  const BR_WORKBOOK: TaxWorkbookDto = {
    ...WORKBOOK,
    assets: [asset('BTCI11', true, 'Historic'), asset('PETR4', false), asset('BOVA11', false), asset('GUEPARDO', false)],
  }

  beforeEach(() => {
    getTaxWorkbookOptionsMock.mockReset().mockResolvedValue(OPTIONS)
    getTaxWorkbookMock.mockReset().mockResolvedValue(BR_WORKBOOK)
    getBensEDireitosMock.mockReset().mockResolvedValue(bensEDireitos())
  })

  async function renderLoadedWorkbook() {
    renderPage()
    await screen.findByRole('heading', { name: 'Assets (4)' })
  }

  it('[AC P73-F06-tax-page-bens-e-direitos-dialog-01] shows_bens_e_direitos_only_on_fii_rows_of_a_br_workbook', async () => {
    await renderLoadedWorkbook()

    const buttons = screen.getAllByRole('button', { name: /^Bens e Direitos for / })
    expect(buttons.map((button) => button.getAttribute('aria-label'))).toEqual(['Bens e Direitos for BTCI11'])
    expect(screen.getAllByRole('button', { name: /^Open holding / })).toHaveLength(4)
  })

  it('[AC P73-F06-tax-page-bens-e-direitos-dialog-02] shows_no_bens_e_direitos_button_on_a_uk_workbook', async () => {
    getTaxWorkbookMock.mockResolvedValue({ ...BR_WORKBOOK, jurisdiction: 'UK', taxYear: '2025/26' })

    await renderLoadedWorkbook()

    expect(screen.queryByRole('button', { name: /^Bens e Direitos for / })).not.toBeInTheDocument()
  })

  it('[AC P73-F06-tax-page-bens-e-direitos-dialog-07] escape_closes_the_dialog_and_returns_focus_to_the_row_button', async () => {
    await renderLoadedWorkbook()
    const rowButton = screen.getByRole('button', { name: 'Bens e Direitos for BTCI11' })
    rowButton.focus()

    fireEvent.click(rowButton)

    const title = await screen.findByRole('heading', { name: 'Bens e Direitos – BTCI11' })
    await waitFor(() => expect(title).toHaveFocus())
    expect(getBensEDireitosMock).toHaveBeenCalledWith({
      brokerName: 'XPI',
      portfolioName: 'FII',
      assetName: 'BTCI11',
      scope: 'Historic',
      jurisdiction: 'BR',
      taxYear: '2025',
    })
    fireEvent.keyDown(screen.getByRole('dialog'), { key: 'Escape' })

    await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
    expect(rowButton).toHaveFocus()
  })

  it('returns focus to the row button even when the click did not focus it', async () => {
    await renderLoadedWorkbook()
    const rowButton = screen.getByRole('button', { name: 'Bens e Direitos for BTCI11' })
    expect(rowButton).not.toHaveFocus()

    fireEvent.click(rowButton)
    await screen.findByRole('heading', { name: 'Bens e Direitos – BTCI11' })
    fireEvent.keyDown(screen.getByRole('dialog'), { key: 'Escape' })

    await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
    expect(rowButton).toHaveFocus()
  })
})
