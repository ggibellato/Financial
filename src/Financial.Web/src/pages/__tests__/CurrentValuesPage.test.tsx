import { renderAsViewer } from '../../test/renderAsViewer'
import { act, fireEvent, render, screen, waitFor, within } from '../../test/renderWithFluent'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import CurrentValuesPage from '../CurrentValuesPage'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { PriceCheckAssetDto, PriceCheckQuoteDto } from '../../api/types'
import { deferred, never } from '../../test-utils/deferred'
import { findDialog } from '../../test-utils/findDialog'
import { formatDateTime } from '../../utils/formatters'

const { getAssetsMock, getQuoteMock, saveMock } = vi.hoisted(() => ({
  getAssetsMock: vi.fn<FinancialApiClient['getPriceCheckAssets']>(),
  getQuoteMock: vi.fn<FinancialApiClient['getPriceCheckQuote']>(),
  saveMock: vi.fn<FinancialApiClient['saveCheckedPrices']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: { getPriceCheckAssets: getAssetsMock, getPriceCheckQuote: getQuoteMock, saveCheckedPrices: saveMock } as Partial<FinancialApiClient>,
}))

const asset = (assetName: string, overrides: Partial<PriceCheckAssetDto> = {}): PriceCheckAssetDto => ({
  brokerName: 'XPI',
  portfolioName: 'FII',
  assetName,
  ticker: assetName,
  currency: 'BRL',
  canReadAutomatically: true,
  isTrackedByBalance: false,
  ...overrides,
})
const quote = (overrides: Partial<PriceCheckQuoteDto> = {}): PriceCheckQuoteDto => ({
  price: 10.5,
  source: 'Google',
  sourceReference: null,
  readAt: '2026-12-24T10:00:00Z',
  publishedOn: '2026-12-23',
  historyDate: '2026-12-24',
  replacesManualPrice: false,
  failureReason: null,
  ...overrides,
})
const FAILED = quote({ price: null, source: null, readAt: null, publishedOn: null, historyDate: null, failureReason: 'Google is blocked.' })
const MANUAL_BALANCE = asset('Grao', { ticker: '', canReadAutomatically: false, isTrackedByBalance: true })

const checkButton = () => screen.findByRole('button', { name: 'Check prices' })
const saveButton = () => screen.getByRole('button', { name: 'Save prices' })
const bodyRows = () => screen.getAllByRole('row').filter((row) => within(row).queryAllByRole('cell').length > 0)
const rowOf = (assetName: string) => bodyRows().find((row) => within(row).getAllByRole('cell')[0].textContent === `Asset:${assetName}`)!
const cellsOf = (assetName: string) => within(rowOf(assetName)).getAllByRole('cell').map((cell) => cell.textContent)
const assetOrder = () => bodyRows().map((row) => within(row).getAllByRole('cell')[0].textContent?.replace('Asset:', ''))
const typePrice = (name: string, value: string) => fireEvent.change(screen.getByRole('textbox', { name }), { target: { value } })

async function renderChecked(assets: PriceCheckAssetDto[], quotes: Record<string, PriceCheckQuoteDto>) {
  getAssetsMock.mockResolvedValue(assets)
  getQuoteMock.mockImplementation(async (_broker, _portfolio, name) => quotes[name])
  render(<CurrentValuesPage />)
  fireEvent.click(await checkButton())
  await screen.findAllByText(/^Completed!/)
}

async function confirmSave() {
  fireEvent.click(saveButton())
  const dialog = await findDialog('Save prices')
  fireEvent.click(within(dialog).getByRole('button', { name: 'Save prices', hidden: true }))
}

describe('CurrentValuesPage', () => {
  beforeEach(() => {
    getAssetsMock.mockReset()
    getQuoteMock.mockReset()
    saveMock.mockReset()
  })

  it('lists every asset on opening without reading any price', async () => {
    getAssetsMock.mockResolvedValue([asset('BCIA11'), MANUAL_BALANCE])

    render(<CurrentValuesPage />)
    expect(screen.getByText('Loading assets…')).toBeInTheDocument()
    await checkButton()

    expect(cellsOf('BCIA11')[2]).toContain('Not checked')
    expect(cellsOf('Grao')[2]).toContain('Manual entry required')
    expect(screen.getByRole('textbox', { name: 'Grao balance in BRL, XPI FII' })).toHaveValue('')
    expect(saveButton()).toHaveAttribute('aria-disabled', 'true')
    expect(getQuoteMock).not.toHaveBeenCalled()
  })

  it('shows each result in its own currency as it arrives, while the others are still being read', async () => {
    getAssetsMock.mockResolvedValue([asset('BCIA11'), asset('VUSA', { currency: 'GBP', ticker: 'VUSA-L' })])
    const first = deferred<PriceCheckQuoteDto>()
    getQuoteMock.mockImplementation((_broker, _portfolio, name) => (name === 'VUSA' ? first.promise : never()))

    render(<CurrentValuesPage />)
    fireEvent.click(await checkButton())
    expect(screen.getByText('Fetching 0 of 2…')).toBeInTheDocument()
    await act(async () => first.resolve(quote()))

    expect(screen.getByText('Fetching 1 of 2: VUSA…')).toBeInTheDocument()
    expect(screen.getByRole('progressbar', { name: 'Prices checked' })).toHaveAttribute('value', '1')
    expect(cellsOf('VUSA VUSA-L')).toEqual([
      'Asset:VUSA VUSA-L',
      'Source:Google',
      'Status:Ready',
      'Price:£10.50',
      `Read at:${formatDateTime('2026-12-24T10:00:00Z')}`,
      'Published at:23/12/2026',
      expect.stringContaining('Reason:'),
    ])
    expect(cellsOf('BCIA11')[2]).toContain('Checking…')
    expect(screen.getByRole('button', { name: 'Checking…' })).toHaveAttribute('aria-disabled', 'true')
    expect(saveButton()).toHaveAttribute('aria-disabled', 'true')
  })

  it('keeps a failed asset in the grid with its reason and lets its price be typed', async () => {
    await renderChecked([asset('BCIA11'), asset('KLBN4')], { BCIA11: FAILED, KLBN4: quote() })

    expect(screen.getAllByText('Completed! Loaded 1 of 2 prices.')).not.toHaveLength(0)
    expect(cellsOf('BCIA11')[2]).toContain('Failed')
    expect(cellsOf('BCIA11')[6]).toContain('Google is blocked.')

    typePrice('BCIA11 price in BRL, XPI FII', '9.75')

    expect(cellsOf('BCIA11')[1]).toContain('Manual')
    expect(screen.queryByRole('textbox', { name: 'KLBN4 price in BRL, XPI FII' })).not.toBeInTheDocument()
  })

  it('says why a typed price is not valid and skips it', async () => {
    getAssetsMock.mockResolvedValue([asset('Fund', { canReadAutomatically: false })])
    render(<CurrentValuesPage />)
    await checkButton()

    typePrice('Fund price in BRL, XPI FII', '0')

    expect(screen.getByText('Enter a price greater than 0.')).toBeInTheDocument()
    expect(saveButton()).toHaveAttribute('aria-disabled', 'true')
  })

  it('confirms the counts, saves only the valid prices and reports the outcome', async () => {
    await renderChecked([asset('BCIA11'), asset('KLBN4'), asset('TAEE3'), MANUAL_BALANCE], { BCIA11: FAILED, KLBN4: quote(), TAEE3: quote() })
    typePrice('Grao balance in BRL, XPI FII', '1500')
    saveMock.mockResolvedValue({ savedCount: 2, failures: [{ brokerName: 'XPI', portfolioName: 'FII', assetName: 'TAEE3', reason: 'Asset not found.' }] })

    saveButton().focus()
    fireEvent.click(saveButton())
    const dialog = await findDialog('Save prices')
    expect(dialog).toHaveTextContent('Save 3 prices (1 manual, 1 skipped)?')
    expect(saveMock).not.toHaveBeenCalled()
    fireEvent.click(within(dialog).getByRole('button', { name: 'Save prices', hidden: true }))

    await waitFor(() => expect(screen.getAllByText('Saved 2, skipped 1, failed 1.')).not.toHaveLength(0))
    expect(saveMock.mock.calls[0][0].prices.map(({ assetName, price }) => [assetName, price])).toEqual([['KLBN4', 10.5], ['TAEE3', 10.5], ['Grao', 1500]])
    expect(screen.getByText('TAEE3 (XPI, FII): Asset not found.')).toBeInTheDocument()
    expect(screen.getAllByText('Saved')).toHaveLength(2)
    await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
    expect(saveButton()).toHaveFocus()
  })

  it('saves nothing when the confirmation is cancelled', async () => {
    await renderChecked([asset('BCIA11')], { BCIA11: quote() })

    fireEvent.click(saveButton())
    fireEvent.click(within(await findDialog('Save prices')).getByRole('button', { name: 'Cancel', hidden: true }))

    await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
    expect(saveMock).not.toHaveBeenCalled()
  })

  it('keeps the confirmation open with the reason when the save fails', async () => {
    await renderChecked([asset('BCIA11')], { BCIA11: quote() })
    saveMock.mockRejectedValue(new Error('Disk is full.'))

    await confirmSave()

    expect(await screen.findByText('Disk is full.')).toBeInTheDocument()
    expect(screen.getByText('Save 1 price (0 manual, 0 skipped)?')).toBeInTheDocument()
  })

  it.each([
    ['Asset', ['A1', 'B2', 'C3', 'Grao'], ['C3', 'B2', 'A1', 'Grao']],
    ['Source', ['A1', 'C3', 'B2', 'Grao'], ['C3', 'A1', 'B2', 'Grao']],
    ['Status', ['B2', 'C3', 'A1', 'Grao'], ['C3', 'A1', 'B2', 'Grao']],
    ['Price', ['A1', 'C3', 'B2', 'Grao'], ['C3', 'A1', 'B2', 'Grao']],
    ['Read at', ['A1', 'C3', 'B2', 'Grao'], ['C3', 'A1', 'B2', 'Grao']],
    ['Published at', ['A1', 'C3', 'B2', 'Grao'], ['C3', 'A1', 'B2', 'Grao']],
    ['Reason', ['B2', 'C3', 'A1', 'Grao'], ['B2', 'C3', 'A1', 'Grao']],
  ])('sorts by %s and keeps manual assets last in their portfolio', async (column, ascending, descending) => {
    await renderChecked([MANUAL_BALANCE, asset('C3'), asset('A1'), asset('B2')], {
      A1: quote({ price: 1, source: 'Google', readAt: '2026-12-24T09:00:00Z', publishedOn: '2026-12-20' }),
      B2: FAILED,
      C3: quote({ price: 2, source: 'Yahoo', readAt: '2026-12-24T10:00:00Z', publishedOn: '2026-12-21' }),
    })
    const header = screen.getByRole('button', { name: column })

    fireEvent.click(header)
    expect(assetOrder()).toEqual(ascending)
    expect(header.closest('th')).toHaveAttribute('aria-sort', 'ascending')

    fireEvent.click(header)
    expect(assetOrder()).toEqual(descending)
  })

  it('groups the assets by broker and portfolio and collapses each level on its own', async () => {
    await renderChecked(
      [
        asset('KLBN4', { portfolioName: 'Acoes' }),
        asset('BCIA11'),
        MANUAL_BALANCE,
        asset('BTC', { brokerName: 'Coinbase', portfolioName: 'Crypto', currency: 'GBP' }),
      ],
      { KLBN4: quote(), BCIA11: FAILED, BTC: quote() },
    )
    const headings = () => screen.getAllByRole('rowheader').map((heading) => heading.textContent)

    expect(assetOrder()).toEqual(['BTC', 'KLBN4', 'BCIA11', 'Grao'])
    expect(headings()).toEqual(['Coinbase (GBP)1 asset', 'Crypto1 asset', 'XPI (BRL)3 assets, 2 need a price', 'Acoes1 asset', 'FII2 assets, 2 need a price'])

    typePrice('BCIA11 price in BRL, XPI FII', '9.75')
    fireEvent.click(screen.getByRole('button', { name: 'Hide assets of XPI, FII' }))
    expect(assetOrder()).toEqual(['BTC', 'KLBN4'])
    expect(headings()).toContain('FII2 assets, 1 needs a price')

    fireEvent.click(screen.getByRole('button', { name: 'Hide portfolios of XPI' }))
    expect(assetOrder()).toEqual(['BTC'])
    expect(headings()).toEqual(['Coinbase (GBP)1 asset', 'Crypto1 asset', 'XPI (BRL)3 assets, 1 needs a price'])

    const showBroker = screen.getByRole('button', { name: 'Show portfolios of XPI' })
    expect(showBroker).toHaveAttribute('aria-expanded', 'false')
    fireEvent.click(showBroker)
    expect(assetOrder()).toEqual(['BTC', 'KLBN4'])

    fireEvent.click(screen.getByRole('button', { name: 'Show assets of XPI, FII' }))
    expect(screen.getByRole('textbox', { name: 'BCIA11 price in BRL, XPI FII' })).toHaveValue('9.75')
  })

  it('still saves the prices of a collapsed broker', async () => {
    await renderChecked([asset('BCIA11')], { BCIA11: quote() })
    saveMock.mockResolvedValue({ savedCount: 1, failures: [] })
    fireEvent.click(screen.getByRole('button', { name: 'Hide portfolios of XPI' }))

    await confirmSave()

    await waitFor(() => expect(saveMock.mock.calls[0][0].prices.map(({ assetName }) => assetName)).toEqual(['BCIA11']))
  })

  it('says so when there is no active asset', async () => {
    getAssetsMock.mockResolvedValue([])

    render(<CurrentValuesPage />)

    expect(await screen.findByText('No active assets to price.')).toBeInTheDocument()
    expect(await checkButton()).toHaveAttribute('aria-disabled', 'true')
  })

  it('offers a retry when the assets cannot be loaded', async () => {
    getAssetsMock.mockRejectedValueOnce('offline').mockResolvedValueOnce([asset('BCIA11')])

    render(<CurrentValuesPage />)
    expect(await screen.findByRole('alert')).toHaveTextContent('Unable to load the assets.')
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await checkButton()).toBeEnabled()
  })
})

describe('CurrentValuesPage as a viewer', () => {
  it('[AC P79-F03-read-only-screens-02] [AC P79-F03-read-only-screens-03] reads the prices, with no field to type one and no save', async () => {
    getAssetsMock.mockReset().mockResolvedValue([asset('BCIA11'), MANUAL_BALANCE])
    getQuoteMock.mockReset().mockResolvedValue(quote())
    renderAsViewer(<CurrentValuesPage />)

    fireEvent.click(await checkButton())
    await screen.findAllByText(/^Completed!/)

    expect(cellsOf('BCIA11')[3]).toContain('R$')
    expect(screen.queryByRole('textbox')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Save prices' })).not.toBeInTheDocument()
  })
})
