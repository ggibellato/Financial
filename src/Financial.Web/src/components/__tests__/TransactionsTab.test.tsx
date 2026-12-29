import AsViewer from '../../test/AsViewer'
import { expectReadOnlyGrid } from '../../test/expectReadOnlyGrid'
import { act, fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ReactNode } from 'react'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type {
  AssetDetailsDto,
  OpenLotDto,
  SelectedNode,
  TransactionDto,
  TransactionSummaryItemDto,
  TransactionTypeEffectDto,
} from '../../api/types'
import { confirmDelete as confirmDeleteOf, requestDelete as requestDeleteOf } from '../../test-utils/confirmDelete'
import { pinDate } from '../../test-utils/pinDate'
import { renderWithSelectedNode } from '../../test-utils/renderWithSelectedNode'
import TransactionsTab from '../TransactionsTab'
import { formatAmount } from '../../utils/formatters'
import { findErrorAlert } from '../../test-utils/errorAlert'
import { deferred, never } from '../../test-utils/deferred'
import { OPENING_SERIES, RECALCULATION_TODAY, recalculableFund } from '../../test-utils/cvmFund'
import { findDialog, queryDialog } from '../../test-utils/findDialog'
import { WithAppToaster } from '../../test/withAppToaster'

vi.mock('recharts', () => ({
  BarChart: ({ children, accessibilityLayer }: { children: ReactNode; accessibilityLayer?: boolean }) => (
    <div data-testid="bar-chart" data-accessibility-layer={String(accessibilityLayer)}>
      {children}
    </div>
  ),
  LineChart: ({ children, accessibilityLayer }: { children: ReactNode; accessibilityLayer?: boolean }) => (
    <div data-testid="line-chart" data-accessibility-layer={String(accessibilityLayer)}>
      {children}
    </div>
  ),
  Bar: ({ children }: { children?: ReactNode }) => <>{children}</>,
  Line: () => null,
  LabelList: () => null,
  XAxis: () => null,
  YAxis: () => null,
  CartesianGrid: () => null,
  Tooltip: ({ formatter }: { formatter: (value: unknown) => unknown }) => (
    <div data-testid="tooltip" data-number={String(formatter(12.5))} data-text={String(formatter('n/a'))} />
  ),
  ResponsiveContainer: ({ children }: { children: ReactNode }) => (
    <div data-testid="responsive-container">{children}</div>
  ),
}))

const {
  getAssetDetailsMock,
  getTransactionsByBrokerMock,
  getTransactionsByPortfolioMock,
  getTransactionTypeEffectsMock,
  getOpenLotsMock,
  addTransactionMock,
  updateTransactionMock,
  deleteTransactionMock,
  getPriceOnDateMock,
  getPriceSeriesMock,
  recalculateQuotasMock,
} = vi.hoisted(() => ({
  getAssetDetailsMock: vi.fn<FinancialApiClient['getAssetDetails']>(),
  getTransactionsByBrokerMock: vi.fn<FinancialApiClient['getTransactionsByBroker']>(),
  getTransactionsByPortfolioMock: vi.fn<FinancialApiClient['getTransactionsByPortfolio']>(),
  getTransactionTypeEffectsMock: vi.fn<FinancialApiClient['getTransactionTypeEffects']>(),
  getOpenLotsMock: vi.fn<FinancialApiClient['getOpenLots']>(),
  addTransactionMock: vi.fn<FinancialApiClient['addTransaction']>(),
  updateTransactionMock: vi.fn<FinancialApiClient['updateTransaction']>(),
  deleteTransactionMock: vi.fn<FinancialApiClient['deleteTransaction']>(),
  getPriceOnDateMock: vi.fn<FinancialApiClient['getPriceOnDate']>(),
  getPriceSeriesMock: vi.fn<FinancialApiClient['getPriceSeries']>(),
  recalculateQuotasMock: vi.fn<FinancialApiClient['recalculateQuotas']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAssetDetails: getAssetDetailsMock,
    getTransactionsByBroker: getTransactionsByBrokerMock,
    getTransactionsByPortfolio: getTransactionsByPortfolioMock,
    getTransactionTypeEffects: getTransactionTypeEffectsMock,
    getOpenLots: getOpenLotsMock,
    addTransaction: addTransactionMock,
    updateTransaction: updateTransactionMock,
    deleteTransaction: deleteTransactionMock,
    getPriceOnDate: getPriceOnDateMock,
    getPriceSeries: getPriceSeriesMock,
    recalculateQuotas: recalculateQuotasMock,
  } as Partial<FinancialApiClient>,
}))

const ASSET_NODE: SelectedNode = {
  nodeType: 'Asset',
  brokerName: 'XPI',
  portfolioName: 'Acoes',
  assetName: 'KLBN4',
  ticker: 'KLBN4',
  exchange: 'BVMF',
  positionType: 'Long',
}

const BROKER_NODE: SelectedNode = { nodeType: 'Broker', brokerName: 'XPI' }

const PORTFOLIO_NODE: SelectedNode = { nodeType: 'Portfolio', brokerName: 'XPI', portfolioName: 'Acoes' }

const TRANSACTION_BUY: TransactionDto = {
  id: 'aaa',
  date: '2024-03-15T00:00:00',
  type: 'Buy',
  quantity: 100,
  unitPrice: 4.2,
  fees: 0.5,
  withheld: 0,
  netCash: -420.5,
  currency: 'GBP',
  fxRateSnapshot: null,
  amount: null,
  balanceBefore: null,
  realisedGain: null,
}

const TRANSACTION_SELL: TransactionDto = {
  id: 'bbb',
  date: '2024-01-10T00:00:00',
  type: 'Sell',
  quantity: 50,
  unitPrice: 5.0,
  fees: 1.0,
  withheld: 0,
  netCash: 251.0,
  currency: 'GBP',
  fxRateSnapshot: null,
  amount: null,
  balanceBefore: null,
  realisedGain: null,
}

const TRANSACTION_NEW: TransactionDto = {
  id: 'ccc',
  date: '2024-05-01T00:00:00',
  type: 'Sell',
  quantity: 10,
  unitPrice: 4.5,
  fees: 0.1,
  withheld: 0,
  netCash: 44.9,
  currency: 'GBP',
  fxRateSnapshot: null,
  amount: null,
  balanceBefore: null,
  realisedGain: null,
}

const TYPE_EFFECTS: TransactionTypeEffectDto[] = [
  { type: 'Buy', quantityEffect: 'Increase', cashEffect: 'Out' },
  { type: 'Sell', quantityEffect: 'Decrease', cashEffect: 'In' },
  { type: 'Fee', quantityEffect: 'None', cashEffect: 'Out' },
  { type: 'TransferIn', quantityEffect: 'Increase', cashEffect: 'None' },
]

const OPEN_LOT: OpenLotDto = {
  sourceTransactionId: 'lot-a',
  date: '2024-06-01T00:00:00',
  remainingQuantity: 15,
  unitCost: 12.5,
}

const SUMMARY_ITEMS: TransactionSummaryItemDto[] = [
  { assetName: 'KLBN4', date: '2024-02-10T00:00:00', netCash: -169.5, type: 'Buy' },
]

function assetWith(
  transactions: TransactionDto[],
  costBasisMethod: AssetDetailsDto['costBasisMethod'] = 'AverageCost',
): AssetDetailsDto {
  return {
    name: 'KLBN4',
    brokerName: 'XPI',
    portfolioName: 'Acoes',
    ticker: 'KLBN4',
    isin: 'BRKLBN',
    cnpj: null,
    exchange: 'BVMF',
    currency: 'BRL',
    country: 'BR',
    localTypeCode: 'ON',
    class: 'Equity',
    valuationMethod: 'Unspecified',
    isTrackedByBalance: false,
    isPricedFromCvm: false,
    canRecalculateQuotas: false,
    incomePolicy: 'Unknown',
    quantity: 100,
    averagePrice: 20,
    averageSellPrice: null,
    positionType: 'Long',
    totalBought: 2000,
    totalSold: 0,
    totalCredits: 0,
    realisedGainLoss: 0,
    realisedGainLossSharesOnly: 0,
    marketValue: null,
    costOfUnitsHeld: 2000,
    unrealisedGain: null,
    resultPercent: null,
    resultWithCreditsPercent: null,
    priceAsOfDate: null,
    marketStatus: 'Current',
    priceOnlyReturn: null,
    totalReturn: null,
    transactions,
    credits: [],
    priceSnapshots: [],
    realisedGains: [],
    costBasisMethod,
    taxJurisdictions: [],
    realisedGainGross: null,
    netFlowsSinceBalance: null,
  }
}

async function renderAssetTab(transactions: TransactionDto[] = [TRANSACTION_BUY], costBasisMethod?: AssetDetailsDto['costBasisMethod']) {
  getAssetDetailsMock.mockResolvedValue(assetWith(transactions, costBasisMethod))
  renderWithSelectedNode(<TransactionsTab />, ASSET_NODE)
  await screen.findByRole('button', { name: 'New transaction' })
}

async function openNewForm() {
  fireEvent.click(screen.getByRole('button', { name: 'New transaction' }))
  await screen.findByRole('heading', { name: 'New transaction' })
}

function fillValidSale() {
  fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2024-05-01' } })
  fireEvent.change(screen.getByLabelText('Type'), { target: { value: 'Sell' } })
  fireEvent.change(screen.getByLabelText(/^Quantity/), { target: { value: '10' } })
  fireEvent.change(screen.getByLabelText(/^Unit price/), { target: { value: '4.5' } })
  fireEvent.change(screen.getByLabelText('Fees'), { target: { value: '0.1' } })
}

const brl = (value: number) => formatAmount(value, 'BRL')

async function totalRows() {
  const table = await screen.findByRole('table', { name: 'Transaction total' })
  return within(table).getAllByRole('row').map((row) => row.textContent)
}

function dataRows() {
  return within(screen.getByRole('table')).getAllByRole('row').slice(1)
}

const BUY_NAME = 'transaction Buy -£420.50, 15/03/2024'
const SELL_NAME = 'transaction Sell £251.00, 10/01/2024'
const FX_SNAPSHOT = { rate: 1.27, toCurrency: 'USD', source: 'Frankfurter', retrievedAt: '2024-01-10T00:00:00Z' }

function rowButton(name: string) {
  return screen.getByRole('button', { name, hidden: true })
}

const requestDelete = (name: string) => requestDeleteOf(name, 'transaction')
const confirmDelete = (name: string) => confirmDeleteOf(name, 'transaction')

function rowTypes() {
  return dataRows().map((row) => (within(row).queryByText('Buy') ? 'Buy' : 'Sell'))
}

describe('TransactionsTab', () => {
  beforeEach(() => {
    pinDate('2024-06-01T12:00:00+01:00')
    sessionStorage.clear()
    getAssetDetailsMock.mockReset()
    getTransactionsByBrokerMock.mockReset()
    getTransactionsByPortfolioMock.mockReset()
    getTransactionTypeEffectsMock.mockReset().mockResolvedValue(TYPE_EFFECTS)
    getOpenLotsMock.mockReset().mockResolvedValue([])
    addTransactionMock.mockReset()
    updateTransactionMock.mockReset()
    deleteTransactionMock.mockReset()
  })

  afterEach(() => {
    vi.useRealTimers()
    vi.restoreAllMocks()
  })

  it('renders_loading_state', async () => {
    getAssetDetailsMock.mockReturnValue(never())
    renderWithSelectedNode(<TransactionsTab />, ASSET_NODE)
    expect(await screen.findByText('Loading…')).toBeInTheDocument()
  })

  it('renders_error_state_with_retry_and_refetches_on_try_again', async () => {
    getAssetDetailsMock.mockRejectedValueOnce(new Error('Network error'))
    getAssetDetailsMock.mockResolvedValue(assetWith([TRANSACTION_BUY]))
    renderWithSelectedNode(<TransactionsTab />, ASSET_NODE)

    expect(await screen.findByText('Network error')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByText('15/03/2024')).toBeInTheDocument()
    expect(getAssetDetailsMock).toHaveBeenCalledTimes(2)
    expect(screen.queryByText('Network error')).not.toBeInTheDocument()
  })

  it.each([
    ['Broker', BROKER_NODE, getTransactionsByBrokerMock],
    ['Portfolio', PORTFOLIO_NODE, getTransactionsByPortfolioMock],
  ])('renders_chart_only_for_%s_node_selection', async (_name, node, mock) => {
    mock.mockResolvedValue(SUMMARY_ITEMS)
    renderWithSelectedNode(<TransactionsTab />, node)
    await waitFor(() => expect(mock).toHaveBeenCalled())

    expect(await screen.findByText('Net invested by month')).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'New transaction' })).not.toBeInTheDocument()
  })

  it.each([
    ['Broker', BROKER_NODE, getTransactionsByBrokerMock],
    ['Portfolio', PORTFOLIO_NODE, getTransactionsByPortfolioMock],
  ])('renders_error_state_with_retry_on_%s_fetch_failure', async (_name, node, mock) => {
    mock.mockRejectedValueOnce(new Error('Unable to load transactions.'))
    mock.mockResolvedValue(SUMMARY_ITEMS)
    renderWithSelectedNode(<TransactionsTab />, node)

    expect(await screen.findByText('Unable to load transactions.')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByText('Net invested by month')).toBeInTheDocument()
    expect(mock).toHaveBeenCalledTimes(2)
  })

  it('renders_chart_above_table_for_asset_node_selection', async () => {
    await renderAssetTab()
    expect(screen.getByText('Net invested by month')).toBeInTheDocument()
    expect(screen.getByRole('table')).toBeInTheDocument()
    expect(screen.getByText('15/03/2024')).toBeInTheDocument()
  })

  it('the_table_view_lists_each_months_net_invested_with_the_period_total', async () => {
    await renderAssetTab()

    fireEvent.click(screen.getByRole('tab', { name: 'Table' }))

    const table = await screen.findByRole('table', { name: 'Net invested by month' })
    const cells = within(table).getAllByRole('row').slice(1).map((row) => within(row).getAllByRole('cell').map((cell) => cell.textContent?.replace(/^[^:]+:/, '')))
    expect(cells).toEqual([['03/2024', '420.50'], ['Period total', '420.50']])
  })

  it.each(['Bar', 'Line', 'Table'])('the_%s_view_says_so_in_the_charts_place_when_no_month_in_the_period_has_a_transaction', async (view) => {
    await renderAssetTab([])

    fireEvent.click(screen.getByRole('tab', { name: view }))

    expect(screen.getByText('No values in this period.')).toBeInTheDocument()
    expect(screen.getByText('Net invested by month')).toBeInTheDocument()
    expect(screen.queryByTestId('responsive-container')).not.toBeInTheDocument()
    expect(screen.queryByRole('table', { name: 'Net invested by month' })).not.toBeInTheDocument()
  })

  it('renders_bar_line_toggle_defaulting_to_bar', async () => {
    await renderAssetTab()
    expect(screen.getByRole('tab', { name: 'Bar' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('tab', { name: 'Line' })).toHaveAttribute('aria-selected', 'false')
    expect(screen.getByTestId('bar-chart')).toBeInTheDocument()
  })

  it('clicking_line_toggle_selects_line_chart', async () => {
    await renderAssetTab()
    fireEvent.click(screen.getByRole('tab', { name: 'Line' }))
    expect(screen.getByRole('tab', { name: 'Line' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('tab', { name: 'Bar' })).toHaveAttribute('aria-selected', 'false')
    expect(screen.getByTestId('line-chart')).toBeInTheDocument()
  })

  it.each([
    ['Bar', 'bar-chart'],
    ['Line', 'line-chart'],
  ])('the_%s_chart_turns_off_the_recharts_keyboard_layer_so_the_chart_image_holds_no_focus_stop', async (chart, testId) => {
    await renderAssetTab()

    fireEvent.click(screen.getByRole('tab', { name: chart }))

    expect(screen.getByTestId(testId)).toHaveAttribute('data-accessibility-layer', 'false')
  })

  it('clicking_filter_button_selects_that_period', async () => {
    await renderAssetTab()
    expect(screen.getByRole('tab', { name: 'Last 12 months' })).toHaveAttribute('aria-selected', 'true')
    fireEvent.click(screen.getByRole('tab', { name: 'YTD' }))
    expect(screen.getByRole('tab', { name: 'YTD' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('tab', { name: 'Last 12 months' })).toHaveAttribute('aria-selected', 'false')
  })

  it('renders_table_with_correct_columns', async () => {
    await renderAssetTab()
    for (const header of ['Date', 'Type', 'Quantity', 'Unit price', 'Fees', 'Withheld', 'Net']) {
      expect(screen.getByText(header)).toBeInTheDocument()
    }
  })

  it.each([
    [TRANSACTION_BUY, 'Buy', 'transactions-tab__type--buy'],
    [TRANSACTION_SELL, 'Sell', 'transactions-tab__type--sell'],
  ])('renders_%#_transaction_type_%s_with_its_class', async (transaction, label, typeClass) => {
    await renderAssetTab([transaction])
    expect(screen.getByText(label)).toHaveClass(typeClass)
  })

  it.each([
    ['Redemption', 'Redemption', 'transactions-tab__type--sell'],
    ['ReturnOfCapital', 'Return of capital', 'transactions-tab__type--sell'],
    ['Fee', 'Fee', 'transactions-tab__type--buy'],
    ['TransferIn', 'Transfer in', 'transactions-tab__type--neutral'],
    ['Bonus', 'Bonus', 'transactions-tab__type--neutral'],
  ])('renders_a_%s_transaction_as_%s_with_the_%s_style', async (type, label, typeClass) => {
    await renderAssetTab([{ ...TRANSACTION_BUY, type }])
    expect(screen.getByText(label)).toHaveClass(typeClass)
  })

  it('chart_tooltip_formats_numbers_to_two_decimals_and_leaves_other_values_untouched', async () => {
    await renderAssetTab()
    const tooltip = screen.getByTestId('tooltip')
    expect(tooltip).toHaveAttribute('data-number', '12.50')
    expect(tooltip).toHaveAttribute('data-text', 'n/a')
  })

  it('line_chart_tooltip_formats_numbers_to_two_decimals', async () => {
    await renderAssetTab()
    fireEvent.click(screen.getByRole('tab', { name: 'Line' }))
    expect(screen.getByTestId('tooltip')).toHaveAttribute('data-number', '12.50')
  })

  it('names_the_transactions_table', async () => {
    await renderAssetTab([TRANSACTION_BUY])

    expect(screen.getByRole('table', { name: 'Transactions' })).toBeInTheDocument()
  })

  it('shows_an_empty_state_instead_of_the_table_when_the_holding_has_no_transactions', async () => {
    await renderAssetTab([])
    expect(screen.getByText('No transactions yet — nothing has been bought or sold in this holding.')).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('new_button_shows_the_new_transaction_form', async () => {
    await renderAssetTab()
    expect(screen.queryByRole('heading', { name: 'New transaction' })).not.toBeInTheDocument()
    await openNewForm()
  })

  it('renders_form_fields_when_form_visible', async () => {
    await renderAssetTab()
    await openNewForm()
    expect(screen.getByLabelText(/^Date/)).toBeInTheDocument()
    expect(screen.getByLabelText('Type')).toBeInTheDocument()
    expect(screen.getByLabelText(/^Quantity/)).toBeInTheDocument()
    expect(screen.getByLabelText(/^Unit price/)).toBeInTheDocument()
    expect(screen.getByLabelText('Fees')).toBeInTheDocument()
    expect(screen.getByLabelText('Withheld')).toBeInTheDocument()
    expect(screen.getByLabelText(/^Date/)).toHaveValue('2024-06-01')
  })

  it('cancel_hides_the_form', async () => {
    await renderAssetTab()
    await openNewForm()
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(screen.queryByRole('heading', { name: 'New transaction' })).not.toBeInTheDocument()
  })

  it('hides_quantity_and_unit_price_when_type_has_no_quantity_effect', async () => {
    await renderAssetTab()
    await openNewForm()
    fireEvent.change(screen.getByLabelText('Type'), { target: { value: 'Fee' } })
    await waitFor(() => expect(screen.queryByLabelText(/^Quantity/)).not.toBeInTheDocument())
    expect(screen.queryByLabelText(/^Unit price/)).not.toBeInTheDocument()
  })

  it('prompts_for_quantity_and_unit_price_before_showing_the_total', async () => {
    await renderAssetTab()
    await openNewForm()
    expect(screen.getByText('Enter the quantity and unit price to see the total.')).toBeInTheDocument()
  })

  it('shows_the_net_paid_as_a_sum_of_its_parts_before_adding_a_buy', async () => {
    await renderAssetTab()
    await openNewForm()
    fireEvent.change(screen.getByLabelText(/^Quantity/), { target: { value: '10' } })
    fireEvent.change(screen.getByLabelText(/^Unit price/), { target: { value: '4.5' } })
    fireEvent.change(screen.getByLabelText('Fees'), { target: { value: '1.25' } })
    fireEvent.change(screen.getByLabelText('Withheld'), { target: { value: '0.5' } })
    expect(await totalRows()).toEqual([
      `Quantity × unit price${brl(45)}`,
      `Fees${brl(1.25)}`,
      `Withheld${brl(0.5)}`,
      `Net paid${brl(46.75)}`,
    ])
  })

  it('takes_fees_off_the_gross_for_a_sale', async () => {
    await renderAssetTab()
    await openNewForm()
    fillValidSale()
    expect(await totalRows()).toEqual([
      `Quantity × unit price${brl(45)}`,
      `Fees${brl(-0.1)}`,
      `Withheld${brl(0)}`,
      `Net received${brl(44.9)}`,
    ])
  })

  it('names_invalid_fees_instead_of_the_filled_quantity_and_unit_price', async () => {
    await renderAssetTab()
    await openNewForm()
    fireEvent.change(screen.getByLabelText(/^Quantity/), { target: { value: '10' } })
    fireEvent.change(screen.getByLabelText(/^Unit price/), { target: { value: '4.5' } })
    fireEvent.change(screen.getByLabelText('Fees'), { target: { value: '-1' } })
    expect(await screen.findByText('Enter valid fees to see the total.')).toBeInTheDocument()
  })

  it('names_an_invalid_withheld_amount_instead_of_showing_the_total', async () => {
    await renderAssetTab()
    await openNewForm()
    fireEvent.change(screen.getByLabelText(/^Quantity/), { target: { value: '10' } })
    fireEvent.change(screen.getByLabelText(/^Unit price/), { target: { value: '4.5' } })
    fireEvent.change(screen.getByLabelText('Withheld'), { target: { value: '-1' } })
    expect(await screen.findByText('Enter a valid withheld amount to see the total.')).toBeInTheDocument()
  })

  it('totals_fees_and_withheld_for_a_type_without_quantity', async () => {
    await renderAssetTab()
    await openNewForm()
    fireEvent.change(screen.getByLabelText('Type'), { target: { value: 'Fee' } })
    fireEvent.change(screen.getByLabelText('Fees'), { target: { value: '3' } })
    await waitFor(() => expect(screen.queryByLabelText(/^Quantity/)).not.toBeInTheDocument())
    expect(await totalRows()).toEqual([`Fees${brl(3)}`, `Withheld${brl(0)}`, `Net paid${brl(3)}`])
  })

  it('counts_only_the_fee_for_a_transfer', async () => {
    await renderAssetTab()
    await openNewForm()
    fireEvent.change(screen.getByLabelText('Type'), { target: { value: 'TransferIn' } })
    fireEvent.change(screen.getByLabelText('Fees'), { target: { value: '2' } })
    fireEvent.change(screen.getByLabelText('Withheld'), { target: { value: '5' } })
    expect(await totalRows()).toEqual([`Fees${brl(2)}`, `Net paid${brl(2)}`])
  })

  it('form_shows_the_type_effects_error_with_retry_instead_of_fields_when_they_fail_to_load', async () => {
    getTransactionTypeEffectsMock.mockReset().mockRejectedValueOnce(new Error('offline')).mockResolvedValue(TYPE_EFFECTS)
    await renderAssetTab()
    await openNewForm()

    expect(await screen.findByRole('alert')).toHaveTextContent('offline')
    expect(screen.queryByLabelText(/^Date/)).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Add transaction' })).not.toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByLabelText(/^Date/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Add transaction' })).toBeEnabled()
    expect(getTransactionTypeEffectsMock).toHaveBeenCalledTimes(2)
  })

  it('cancel_on_the_type_effects_error_closes_the_untouched_form_without_asking', async () => {
    getTransactionTypeEffectsMock.mockReset().mockRejectedValue(new Error('offline'))
    await renderAssetTab()
    await openNewForm()
    await screen.findByRole('alert')

    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(screen.queryByRole('heading', { name: 'New transaction' })).not.toBeInTheDocument()
    expect(screen.queryByRole('dialog', { name: 'Discard unsaved changes?', hidden: true })).not.toBeInTheDocument()
  })

  it('type_select_includes_every_new_transaction_type', async () => {
    await renderAssetTab()
    await openNewForm()
    const select = screen.getByLabelText('Type') as HTMLSelectElement
    expect(Array.from(select.options).map((o) => o.value)).toEqual([
      'Buy',
      'Sell',
      'Fee',
      'Redemption',
      'TransferIn',
      'TransferOut',
      'CapitalCall',
      'ReturnOfCapital',
    ])
  })

  it('editing_each_form_field_changes_its_displayed_value', async () => {
    await renderAssetTab()
    await openNewForm()

    const fields: [RegExp | string, string][] = [
      [/^Date/, '2024-05-01'],
      ['Type', 'Sell'],
      [/^Quantity/, '10'],
      [/^Unit price/, '4.5'],
      ['Fees', '0.1'],
      ['Withheld', '0.2'],
    ]
    for (const [label, typed] of fields) {
      fireEvent.change(screen.getByLabelText(label), { target: { value: typed } })
      expect(screen.getByLabelText(label)).toHaveValue(typed)
    }
  })

  it('edit_icon_opens_the_edit_form_prefilled_with_the_transaction', async () => {
    await renderAssetTab()
    fireEvent.click(screen.getByRole('button', { name: /^Edit transaction / }))

    expect(await screen.findByRole('heading', { name: 'Edit transaction' })).toBeInTheDocument()
    expect(screen.getByLabelText(/^Date/)).toHaveValue('2024-03-15')
    expect(screen.getByLabelText('Type')).toHaveValue('Buy')
    expect(screen.getByLabelText(/^Quantity/)).toHaveValue('100.00000000')
    expect(screen.getByLabelText(/^Unit price/)).toHaveValue('4.20')
    expect(screen.getByLabelText('Fees')).toHaveValue('0.50')
    expect(screen.getByLabelText('Withheld')).toHaveValue('0.00')
    expect(screen.getByRole('button', { name: 'Save' })).toBeInTheDocument()
  })

  it('save_adds_the_transaction_and_shows_the_new_row_after_reload', async () => {
    addTransactionMock.mockResolvedValue(assetWith([TRANSACTION_BUY, TRANSACTION_NEW]))
    await renderAssetTab()
    await openNewForm()
    fillValidSale()

    fireEvent.click(screen.getByRole('button', { name: 'Add transaction' }))

    expect(await screen.findByText('01/05/2024')).toBeInTheDocument()
    expect(addTransactionMock).toHaveBeenCalledWith({
      brokerName: 'XPI',
      portfolioName: 'Acoes',
      assetName: 'KLBN4',
      scope: 'active',
      date: '2024-05-01',
      type: 'Sell',
      quantity: 10,
      unitPrice: 4.5,
      fees: 0.1,
      withheld: 0,
      amount: null,
      balanceBefore: null,
      specificLotAllocations: null,
    })
    expect(screen.queryByRole('heading', { name: 'New transaction' })).not.toBeInTheDocument()
  })

  it('save_in_edit_mode_updates_the_transaction', async () => {
    updateTransactionMock.mockResolvedValue(assetWith([{ ...TRANSACTION_BUY, quantity: 120 }]))
    await renderAssetTab()
    fireEvent.click(screen.getByRole('button', { name: /^Edit transaction / }))
    await screen.findByRole('heading', { name: 'Edit transaction' })
    fireEvent.change(screen.getByLabelText(/^Quantity/), { target: { value: '120' } })

    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('120.00000000')).toBeInTheDocument()
    expect(updateTransactionMock).toHaveBeenCalledWith({
      brokerName: 'XPI',
      portfolioName: 'Acoes',
      assetName: 'KLBN4',
      scope: 'active',
      id: 'aaa',
      date: '2024-03-15',
      type: 'Buy',
      quantity: 120,
      unitPrice: 4.2,
      fees: 0.5,
      withheld: 0,
      amount: null,
      balanceBefore: null,
    })
    expect(addTransactionMock).not.toHaveBeenCalled()
  })

  it('save_without_quantity_and_unit_price_shows_validation_messages_and_does_not_call_the_api', async () => {
    await renderAssetTab()
    await openNewForm()

    fireEvent.click(screen.getByRole('button', { name: 'Add transaction' }))

    const summary = await screen.findByRole('group', { name: 'Fix 2 fields before saving' })
    expect(within(summary).getAllByRole('button').map((link) => link.textContent)).toEqual([
      'Quantity must be a positive number.',
      'Unit price must be a positive number.',
    ])
    expect(addTransactionMock).not.toHaveBeenCalled()
  })

  it('save_without_a_date_shows_the_date_validation_message', async () => {
    await renderAssetTab()
    await openNewForm()
    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '' } })

    fireEvent.click(screen.getByRole('button', { name: 'Add transaction' }))

    expect((await screen.findAllByText('Date is required.')).length).toBeGreaterThan(0)
    expect(addTransactionMock).not.toHaveBeenCalled()
  })

  it('save_button_disabled_while_saving', async () => {
    addTransactionMock.mockReturnValue(never())
    await renderAssetTab()
    await openNewForm()
    fillValidSale()

    fireEvent.click(screen.getByRole('button', { name: 'Add transaction' }))

    expect(await screen.findByRole('button', { name: 'Saving…' })).toBeDisabled()
  })

  it('renders_save_error_below_form', async () => {
    addTransactionMock.mockRejectedValue(new Error('Failed to save'))
    await renderAssetTab()
    await openNewForm()
    fillValidSale()

    fireEvent.click(screen.getByRole('button', { name: 'Add transaction' }))

    expect(await screen.findByText('Failed to save')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'New transaction' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Add transaction' })).not.toBeDisabled()
  })

  it('delete_icon_deletes_the_transaction_after_the_user_confirms', async () => {
    deleteTransactionMock.mockResolvedValue(assetWith([TRANSACTION_SELL]))
    await renderAssetTab([TRANSACTION_BUY, TRANSACTION_SELL])

    const dialog = await requestDelete(BUY_NAME)
    expect(dialog).toHaveAccessibleDescription(`Delete the ${BUY_NAME}? This cannot be undone.`)
    fireEvent.click(within(dialog).getByRole('button', { name: 'Delete', hidden: true }))

    await waitFor(() => expect(screen.queryByText('15/03/2024')).not.toBeInTheDocument())
    expect(screen.getByText('10/01/2024')).toBeInTheDocument()
    expect(deleteTransactionMock).toHaveBeenCalledWith({
      brokerName: 'XPI',
      portfolioName: 'Acoes',
      assetName: 'KLBN4',
      scope: 'active',
      id: 'aaa',
    })
  })

  it('row_actions_name_the_transaction_by_type_net_and_date', async () => {
    await renderAssetTab([TRANSACTION_BUY, TRANSACTION_SELL])

    const buyRow = within(dataRows()[0])
    expect(buyRow.getByRole('button', { name: `Edit ${BUY_NAME}` })).toBeInTheDocument()
    expect(buyRow.getByRole('button', { name: `Delete ${BUY_NAME}` })).toBeInTheDocument()
  })

  it('delete_icon_does_not_delete_when_the_user_cancels_the_confirmation', async () => {
    await renderAssetTab()

    const dialog = await requestDelete(BUY_NAME)
    fireEvent.click(within(dialog).getByRole('button', { name: 'Cancel', hidden: true }))

    await waitFor(() => expect(rowButton(`Delete ${BUY_NAME}`)).toHaveFocus())
    expect(deleteTransactionMock).not.toHaveBeenCalled()
    expect(screen.getByText('15/03/2024')).toBeInTheDocument()
  })

  it('keeps_focus_on_the_row_while_the_delete_is_in_progress', async () => {
    deleteTransactionMock.mockReturnValue(never())
    await renderAssetTab([TRANSACTION_BUY, TRANSACTION_SELL])

    await confirmDelete(BUY_NAME)

    await waitFor(() => expect(rowButton(`Deleting ${BUY_NAME}`)).toHaveFocus())
    expect(rowButton(`Deleting ${BUY_NAME}`)).toHaveAttribute('aria-disabled', 'true')
  })

  it('moves_focus_to_the_next_row_delete_after_a_delete', async () => {
    deleteTransactionMock.mockResolvedValue(assetWith([TRANSACTION_SELL]))
    await renderAssetTab([TRANSACTION_BUY, TRANSACTION_SELL])

    await confirmDelete(BUY_NAME)

    await waitFor(() => expect(screen.getByRole('button', { name: `Delete ${SELL_NAME}` })).toHaveFocus())
  })

  it('moves_focus_to_the_next_transaction_not_the_lot_picker_when_the_sale_form_is_open', async () => {
    getOpenLotsMock.mockResolvedValue([OPEN_LOT])
    deleteTransactionMock.mockResolvedValue(assetWith([TRANSACTION_SELL], 'SpecificId'))
    await renderAssetTab([TRANSACTION_BUY, TRANSACTION_SELL], 'SpecificId')
    await openNewForm()
    fillValidSale()
    await screen.findByRole('textbox', { name: /Allocate quantity/ })

    await confirmDelete(BUY_NAME)

    await waitFor(() => expect(rowButton(`Delete ${SELL_NAME}`)).toHaveFocus())
  })

  it('blocks_a_second_delete_while_one_is_in_progress', async () => {
    deleteTransactionMock.mockReturnValue(never())
    await renderAssetTab([TRANSACTION_BUY, TRANSACTION_SELL])
    await confirmDelete(BUY_NAME)

    const blocked = await screen.findByRole('button', { name: `Delete ${SELL_NAME}`, hidden: true })
    await waitFor(() => expect(blocked).toHaveAttribute('aria-disabled', 'true'))
    fireEvent.click(blocked)
    expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument()

    expect(blocked).toHaveAccessibleDescription('Another delete is in progress.')
    expect(deleteTransactionMock).toHaveBeenCalledOnce()
  })

  it('closes_the_edit_form_when_the_transaction_being_edited_is_deleted', async () => {
    deleteTransactionMock.mockResolvedValue(assetWith([TRANSACTION_SELL]))
    await renderAssetTab([TRANSACTION_BUY, TRANSACTION_SELL])
    fireEvent.click(rowButton(`Edit ${BUY_NAME}`))
    await screen.findByRole('heading', { name: 'Edit transaction' })

    await confirmDelete(BUY_NAME)

    await waitFor(() => expect(screen.queryByRole('heading', { name: 'Edit transaction', hidden: true })).not.toBeInTheDocument())
  })

  it('keeps_a_new_form_open_when_a_delete_started_on_another_asset_finishes_late', async () => {
    const pendingDelete = deferred<AssetDetailsDto>()
    deleteTransactionMock.mockReturnValue(pendingDelete.promise)
    getAssetDetailsMock.mockResolvedValue(assetWith([TRANSACTION_BUY]))
    const { setNode } = renderWithSelectedNode(<TransactionsTab />, ASSET_NODE)
    await screen.findByRole('table')
    await confirmDelete(BUY_NAME)

    setNode({ ...ASSET_NODE, assetName: 'TAEE3' })
    await waitFor(() => expect(getAssetDetailsMock).toHaveBeenCalledTimes(2))
    await screen.findByRole('table')
    await openNewForm()
    await act(async () => pendingDelete.resolve(assetWith([])))

    expect(screen.getByRole('heading', { name: 'New transaction' })).toBeInTheDocument()
  })

  it('moves_focus_to_the_previous_row_delete_after_deleting_the_last_row', async () => {
    deleteTransactionMock.mockResolvedValue(assetWith([TRANSACTION_BUY]))
    await renderAssetTab([TRANSACTION_BUY, TRANSACTION_SELL])

    await confirmDelete(SELL_NAME)

    await waitFor(() => expect(rowButton(`Delete ${BUY_NAME}`)).toHaveFocus())
  })

  it('lands_on_the_delete_of_a_row_with_an_fx_button_after_deleting_a_row_without_one', async () => {
    const sellWithFx = { ...TRANSACTION_SELL, fxRateSnapshot: FX_SNAPSHOT }
    deleteTransactionMock.mockResolvedValue(assetWith([sellWithFx]))
    await renderAssetTab([TRANSACTION_BUY, sellWithFx])

    await confirmDelete(BUY_NAME)

    await waitFor(() => expect(rowButton(`Delete ${SELL_NAME}`)).toHaveFocus())
  })

  it('moves_focus_to_new_transaction_after_deleting_the_only_row', async () => {
    deleteTransactionMock.mockResolvedValue(assetWith([]))
    await renderAssetTab()

    await confirmDelete(BUY_NAME)

    await waitFor(() => expect(screen.getByRole('button', { name: 'New transaction' })).toHaveFocus())
    expect(screen.getByText(/^No transactions yet/)).toBeInTheDocument()
  })

  it('announces_a_failed_delete_and_moves_focus_to_it', async () => {
    deleteTransactionMock.mockRejectedValue(new Error('Failed to delete'))
    await renderAssetTab()

    await confirmDelete(BUY_NAME)

    const alert = await findErrorAlert({ hidden: true })
    expect(alert).toHaveTextContent('Failed to delete')
    await waitFor(() => expect(alert).toHaveFocus())
    expect(rowButton(`Delete ${BUY_NAME}`)).toBeInTheDocument()
  })

  it('does_not_show_the_lot_allocation_picker_for_a_sale_on_a_non_specific_id_asset', async () => {
    await renderAssetTab([TRANSACTION_BUY], 'AverageCost')
    await openNewForm()
    fireEvent.change(screen.getByLabelText('Type'), { target: { value: 'Sell' } })

    expect(screen.queryByText(/Allocated/)).not.toBeInTheDocument()
    expect(getOpenLotsMock).not.toHaveBeenCalled()
  })

  it('[AC P50-F04-react-disposals-and-cost-basis-05] shows_the_lot_allocation_picker_for_a_sale_on_a_specific_id_asset', async () => {
    getOpenLotsMock.mockResolvedValue([OPEN_LOT])
    await renderAssetTab([TRANSACTION_BUY], 'SpecificId')
    await openNewForm()
    fireEvent.change(screen.getByLabelText('Type'), { target: { value: 'Sell' } })
    fireEvent.change(screen.getByLabelText(/^Quantity/), { target: { value: '10' } })

    expect(await screen.findByText('15.00000000')).toBeInTheDocument()
    expect(screen.getByText(/Allocated 0.00000000 of 10.00000000/)).toBeInTheDocument()
    expect(getOpenLotsMock).toHaveBeenCalledWith('XPI', 'Acoes', 'KLBN4', 'active')
  })

  it('does_not_show_the_lot_allocation_picker_when_editing_a_specific_id_sale', async () => {
    await renderAssetTab([TRANSACTION_SELL], 'SpecificId')
    fireEvent.click(screen.getByRole('button', { name: /^Edit transaction / }))
    await screen.findByRole('heading', { name: 'Edit transaction' })

    expect(screen.queryByText(/Allocated/)).not.toBeInTheDocument()
    expect(getOpenLotsMock).not.toHaveBeenCalled()
  })

  async function openSpecificIdSaleForm() {
    getOpenLotsMock.mockResolvedValue([OPEN_LOT])
    await renderAssetTab([TRANSACTION_BUY], 'SpecificId')
    await openNewForm()
    fillValidSale()
    return screen.findByRole('textbox', { name: /Allocate quantity/ })
  }

  it('editing_a_lot_allocation_input_changes_its_value_and_the_allocated_summary', async () => {
    const allocationInput = await openSpecificIdSaleForm()

    fireEvent.change(allocationInput, { target: { value: '4' } })

    expect(screen.getByRole('textbox', { name: /Allocate quantity/ })).toHaveValue('4')
    expect(screen.getByText(/Allocated 4.00000000 of 10.00000000/)).toBeInTheDocument()
  })

  it('[AC P50-F04-react-disposals-and-cost-basis-05] disables_Save_until_the_allocation_exactly_matches_the_sale_quantity', async () => {
    const allocationInput = await openSpecificIdSaleForm()

    fireEvent.change(allocationInput, { target: { value: '4' } })

    expect(screen.getByRole('button', { name: 'Add transaction' })).toBeDisabled()
  })

  it('enables_Save_once_the_allocation_exactly_matches_the_sale_quantity_and_sends_it', async () => {
    addTransactionMock.mockResolvedValue(assetWith([TRANSACTION_BUY, TRANSACTION_NEW], 'SpecificId'))
    const allocationInput = await openSpecificIdSaleForm()

    fireEvent.change(allocationInput, { target: { value: '10' } })

    const saveButton = screen.getByRole('button', { name: 'Add transaction' })
    expect(saveButton).not.toBeDisabled()
    fireEvent.click(saveButton)

    expect(await screen.findByText('01/05/2024')).toBeInTheDocument()
    expect(addTransactionMock).toHaveBeenCalledWith(
      expect.objectContaining({
        type: 'Sell',
        quantity: 10,
        specificLotAllocations: [{ sourceTransactionId: 'lot-a', quantity: 10 }],
      }),
    )
  })

  it('[AC P50-F04-react-disposals-and-cost-basis-06] shows_a_refused_specific_id_sale_inline_and_keeps_the_entered_form', async () => {
    addTransactionMock.mockRejectedValue(new Error('Lot lot-a has only 5 units left to sell.'))
    const allocationInput = await openSpecificIdSaleForm()
    fireEvent.change(allocationInput, { target: { value: '10' } })

    fireEvent.click(screen.getByRole('button', { name: 'Add transaction' }))

    expect(await screen.findByText('Lot lot-a has only 5 units left to sell.')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'New transaction' })).toBeInTheDocument()
    expect(screen.getByLabelText(/^Quantity/)).toHaveValue('10')
    expect(screen.getByLabelText(/^Unit price/)).toHaveValue('4.5')
    expect(screen.getByRole('textbox', { name: /Allocate quantity/ })).toHaveValue('10')
  })

  it('clicking_total_header_sorts_rows_ascending_then_descending', async () => {
    await renderAssetTab([TRANSACTION_BUY, TRANSACTION_SELL])

    fireEvent.click(screen.getByRole('button', { name: 'Net' }))
    let rows = dataRows()
    expect(within(rows[0]).getByText('-420.50')).toBeInTheDocument()
    expect(within(rows[1]).getByText('251.00')).toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: 'Net' }))
    rows = dataRows()
    expect(within(rows[0]).getByText('251.00')).toBeInTheDocument()
    expect(within(rows[1]).getByText('-420.50')).toBeInTheDocument()
  })

  it('defaults_to_sorting_by_date_descending_with_the_header_showing_the_active_sort', async () => {
    await renderAssetTab([TRANSACTION_SELL, TRANSACTION_BUY])
    const table = screen.getByRole('table')
    const dateHeaderButton = within(table).getByRole('button', { name: 'Date' })
    const dateHeader = dateHeaderButton.closest('th')

    expect(dateHeader).toHaveAttribute('aria-sort', 'descending')
    let rows = dataRows()
    expect(within(rows[0]).getByText('15/03/2024')).toBeInTheDocument()
    expect(within(rows[1]).getByText('10/01/2024')).toBeInTheDocument()

    fireEvent.click(dateHeaderButton)
    expect(dateHeader).toHaveAttribute('aria-sort', 'none')

    fireEvent.click(dateHeaderButton)
    expect(dateHeader).toHaveAttribute('aria-sort', 'ascending')
    rows = dataRows()
    expect(within(rows[0]).getByText('10/01/2024')).toBeInTheDocument()
    expect(within(rows[1]).getByText('15/03/2024')).toBeInTheDocument()

    fireEvent.click(dateHeaderButton)
    expect(dateHeader).toHaveAttribute('aria-sort', 'descending')
  })

  it.each([
    ['Type', ['Buy', 'Sell']],
    ['Quantity', ['Sell', 'Buy']],
    ['Unit price', ['Buy', 'Sell']],
    ['Fees', ['Buy', 'Sell']],
  ])('clicking_%s_header_sorts_rows_ascending_then_descending', async (header, ascendingTypes) => {
    await renderAssetTab([TRANSACTION_BUY, TRANSACTION_SELL])

    fireEvent.click(screen.getByRole('button', { name: header }))
    expect(rowTypes()).toEqual(ascendingTypes)

    fireEvent.click(screen.getByRole('button', { name: header }))
    expect(rowTypes()).toEqual([...ascendingTypes].reverse())
  })

  it.each(['Type', 'Quantity', 'Unit price', 'Fees', 'Withheld', 'Net'])(
    'clicking_the_%s_header_marks_it_as_the_active_sort',
    async (header) => {
      await renderAssetTab([TRANSACTION_BUY, TRANSACTION_SELL])

      fireEvent.click(screen.getByRole('button', { name: header }))

      expect(screen.getByRole('button', { name: header }).closest('th')).toHaveAttribute('aria-sort', 'ascending')
    },
  )

  it('shows_the_fx_provenance_affordance_for_a_transaction_with_a_captured_snapshot', async () => {
    await renderAssetTab([
      {
        ...TRANSACTION_BUY,
        currency: 'BRL',
        fxRateSnapshot: { toCurrency: 'GBP', rate: 0.146, source: 'Frankfurter', retrievedAt: '2026-07-01T08:00:00Z' },
      },
    ])

    expect(screen.getByRole('button', { name: 'FX conversion details' })).toBeInTheDocument()
  })

  it('does_not_show_the_fx_provenance_affordance_for_a_transaction_without_a_captured_snapshot', async () => {
    await renderAssetTab([{ ...TRANSACTION_BUY, currency: 'GBP', fxRateSnapshot: null }])

    expect(screen.queryByRole('button', { name: 'FX conversion details' })).not.toBeInTheDocument()
  })
  it('shows_a_negative_withheld_as_an_error_on_the_withheld_field_and_does_not_save', async () => {
    await renderAssetTab()
    await openNewForm()
    fillValidSale()
    fireEvent.change(screen.getByLabelText('Withheld'), { target: { value: '-1' } })

    fireEvent.click(screen.getByRole('button', { name: 'Add transaction' }))

    const withheld = await screen.findByLabelText('Withheld')
    await waitFor(() => expect(withheld).toHaveAttribute('aria-invalid', 'true'))
    expect(withheld).toHaveAccessibleDescription('Withheld must be a number of 0 or more.')
    expect(addTransactionMock).not.toHaveBeenCalled()
  })

  it('shows_fees_that_are_not_a_number_as_an_error_on_the_fees_field_and_does_not_save', async () => {
    await renderAssetTab()
    await openNewForm()
    fillValidSale()
    fireEvent.change(screen.getByLabelText('Fees'), { target: { value: '1.234,56' } })

    fireEvent.click(screen.getByRole('button', { name: 'Add transaction' }))

    const fees = await screen.findByLabelText('Fees')
    await waitFor(() => expect(fees).toHaveAttribute('aria-invalid', 'true'))
    expect(fees).toHaveAccessibleDescription('Enter a number, for example 1,234.56.')
    expect(addTransactionMock).not.toHaveBeenCalled()
  })

  it('asks_before_discarding_a_dirty_transaction_form_and_closes_a_clean_one_at_once', async () => {
    await renderAssetTab()
    await openNewForm()
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(screen.queryByRole('heading', { name: 'New transaction' })).not.toBeInTheDocument()

    await openNewForm()
    fireEvent.change(screen.getByLabelText(/^Quantity/), { target: { value: '10' } })
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    const dialog = await findDialog('Discard unsaved changes?')
    fireEvent.click(within(dialog).getByRole('button', { name: 'Keep editing', hidden: true }))
    expect(screen.getByLabelText(/^Quantity/)).toHaveValue('10')

    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    fireEvent.click(await screen.findByRole('button', { name: 'Discard', hidden: true }))
    await waitFor(() => expect(screen.queryByRole('heading', { name: 'New transaction' })).not.toBeInTheDocument())
  })

  it('asks_before_opening_a_new_transaction_over_unsaved_edits', async () => {
    await renderAssetTab([TRANSACTION_BUY, TRANSACTION_SELL])
    fireEvent.click(rowButton(`Edit ${BUY_NAME}`))
    await screen.findByRole('heading', { name: 'Edit transaction' })
    fireEvent.change(screen.getByLabelText('Fees'), { target: { value: '9' } })

    fireEvent.click(screen.getByRole('button', { name: 'New transaction' }))

    expect(await findDialog('Discard unsaved changes?')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Edit transaction', hidden: true })).toBeInTheDocument()
  })

  it('asks_before_discarding_unsaved_edits_when_the_transaction_being_edited_is_deleted', async () => {
    await renderAssetTab([TRANSACTION_BUY, TRANSACTION_SELL])
    fireEvent.click(rowButton(`Edit ${BUY_NAME}`))
    await screen.findByRole('heading', { name: 'Edit transaction' })
    fireEvent.change(screen.getByLabelText('Fees'), { target: { value: '9' } })

    fireEvent.click(rowButton(`Delete ${BUY_NAME}`))

    expect(await findDialog('Discard unsaved changes?')).toBeInTheDocument()
    expect(queryDialog('Delete transaction')).not.toBeInTheDocument()
  })
})

describe('TransactionsTab buy by amount', () => {
  const FOUND_QUOTE = { date: '2024-05-31', price: 2.5, issue: null }

  beforeEach(() => {
    pinDate('2024-06-01T12:00:00+01:00')
    sessionStorage.clear()
    getTransactionTypeEffectsMock.mockReset().mockResolvedValue(TYPE_EFFECTS)
    getPriceOnDateMock.mockReset().mockResolvedValue(FOUND_QUOTE)
    addTransactionMock.mockReset()
  })

  afterEach(() => {
    vi.useRealTimers()
    vi.restoreAllMocks()
  })

  function cvmFund(): AssetDetailsDto {
    return { ...assetWith([TRANSACTION_BUY]), class: 'Fund', cnpj: '11222333000181', isPricedFromCvm: true }
  }

  async function openBuyOnCvmFund() {
    getAssetDetailsMock.mockReset().mockResolvedValue(cvmFund())
    renderWithSelectedNode(<TransactionsTab />, ASSET_NODE)
    await screen.findByRole('button', { name: 'New transaction' })
    await openNewForm()
  }

  const amountInput = () => screen.getByRole('textbox', { name: /^Amount/ })
  const feesInput = () => screen.getByRole('textbox', { name: /^Fees/ })
  const quotaDateInput = () => screen.getByLabelText(/^Quota date/)
  const quotaStatus = () => screen.getByRole('status')
  const quotaArea = () => quotaStatus().parentElement as HTMLElement

  async function waitForQuote(text = 'Quota value R$2.50 on 31/05/2024 (CVM)') {
    await waitFor(() => expect(quotaStatus()).toHaveTextContent(text))
  }

  it('[AC P69-F08-fund-purchases-by-amount-01] defaults a new Buy to Enter by: Amount on a CVM-priced fund', async () => {
    await openBuyOnCvmFund()

    expect(screen.getByRole('radio', { name: 'Amount' })).toBeChecked()
    expect(amountInput()).toBeInTheDocument()
    expect(quotaDateInput()).toHaveValue('2024-06-01')
    expect(screen.queryByRole('textbox', { name: /^Quantity/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('textbox', { name: /^Withheld/ })).not.toBeInTheDocument()
  })

  it('[AC P69-F08-fund-purchases-by-amount-01] keeps the Buy form unchanged on a holding not priced from CVM', async () => {
    await renderAssetTab()
    await openNewForm()

    expect(screen.queryByRole('radiogroup')).not.toBeInTheDocument()
    expect(screen.getByRole('textbox', { name: /^Quantity/ })).toBeInTheDocument()
    expect(getPriceOnDateMock).not.toHaveBeenCalled()
  })

  it('[AC P69-F08-fund-purchases-by-amount-02] [AC P69-CF-cross-feature-09] saves an amount as an ordinary Buy of quotas from the quota on the quota date', async () => {
    addTransactionMock.mockResolvedValue(cvmFund())
    await openBuyOnCvmFund()
    fireEvent.change(amountInput(), { target: { value: '1000' } })
    await waitForQuote()
    expect(quotaArea()).toHaveTextContent('→ 400.00000000 quotas')

    fireEvent.click(screen.getByRole('button', { name: 'Add transaction' }))

    await waitFor(() =>
      expect(addTransactionMock).toHaveBeenCalledWith(
        expect.objectContaining({ date: '2024-06-01', type: 'Buy', quantity: 400, unitPrice: 2.5, fees: 0, withheld: 0 }),
      ),
    )
    expect(getPriceOnDateMock).toHaveBeenCalledWith('XPI', 'Acoes', 'KLBN4', '2024-06-01')
  })

  it('[AC P69-F08-fund-purchases-by-amount-03] deducts fees before dividing', async () => {
    addTransactionMock.mockResolvedValue(cvmFund())
    await openBuyOnCvmFund()
    fireEvent.change(amountInput(), { target: { value: '1000' } })
    fireEvent.change(feesInput(), { target: { value: '10' } })
    await waitForQuote()
    expect(quotaArea()).toHaveTextContent('→ 396.00000000 quotas')

    fireEvent.click(screen.getByRole('button', { name: 'Add transaction' }))

    await waitFor(() => expect(addTransactionMock).toHaveBeenCalledWith(expect.objectContaining({ quantity: 396, fees: 10 })))
  })

  it('[AC P69-F08-fund-purchases-by-amount-04] shows and updates the quota line, looking up again only when the quota date changes', async () => {
    await openBuyOnCvmFund()
    expect(await screen.findByText('Enter an amount to see the quotas.')).toBeInTheDocument()

    fireEvent.change(amountInput(), { target: { value: '500' } })
    expect(quotaArea()).toHaveTextContent('→ 200.00000000 quotas')
    fireEvent.change(feesInput(), { target: { value: '5' } })
    expect(quotaArea()).toHaveTextContent('→ 198.00000000 quotas')
    expect(getPriceOnDateMock).toHaveBeenCalledTimes(1)

    getPriceOnDateMock.mockResolvedValue({ date: '2024-05-28', price: 2, issue: null })
    fireEvent.change(quotaDateInput(), { target: { value: '2024-05-28' } })

    await waitForQuote('Quota value R$2.00 on 28/05/2024 (CVM)')
    expect(quotaArea()).toHaveTextContent('→ 247.50000000 quotas')
    expect(getPriceOnDateMock).toHaveBeenCalledTimes(2)
    expect(within(quotaArea()).getByText('247.50000000').tagName).toBe('STRONG')
    expect(within(quotaStatus()).queryByText('247.50000000')).not.toBeInTheDocument()
  })

  it('[AC P69-F08-fund-purchases-by-amount-05] disables Save when CVM has no quota for the date', async () => {
    getPriceOnDateMock.mockResolvedValue({ date: null, price: null, issue: 'NotFound' })
    await openBuyOnCvmFund()
    fireEvent.change(amountInput(), { target: { value: '1000' } })

    expect(await screen.findByText('CVM has no quota value for 01/06/2024. Pick another quota date or enter quantity and price.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Add transaction' })).toBeDisabled()
  })

  it('[AC P69-F08-fund-purchases-by-amount-06] lets quantity and price override the derived figures', async () => {
    addTransactionMock.mockResolvedValue(cvmFund())
    await openBuyOnCvmFund()
    fireEvent.change(amountInput(), { target: { value: '1000' } })
    await waitForQuote()

    fireEvent.click(screen.getByRole('radio', { name: 'Quantity and price' }))

    expect(screen.getByRole('textbox', { name: /^Quantity/ })).toHaveValue('400.00000000')
    expect(screen.getByRole('textbox', { name: /^Unit price/ })).toHaveValue('2.50')
    fireEvent.change(screen.getByRole('textbox', { name: /^Quantity/ }), { target: { value: '401' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add transaction' }))

    await waitFor(() => expect(addTransactionMock).toHaveBeenCalledWith(expect.objectContaining({ quantity: 401, unitPrice: 2.5 })))
  })

  it('shows the lookup failure with a Try again button that looks up again', async () => {
    getPriceOnDateMock.mockRejectedValueOnce(new Error('Network down'))
    await openBuyOnCvmFund()

    expect(await screen.findByText("Couldn't get the quota value from CVM. Try again or enter quantity and price.")).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    await waitForQuote()
    expect(screen.queryByRole('button', { name: 'Try again' })).not.toBeInTheDocument()
  })

  it('asks for a valid amount and fees when the quote is found but the fees are not', async () => {
    await openBuyOnCvmFund()
    fireEvent.change(amountInput(), { target: { value: '1000' } })
    fireEvent.change(feesInput(), { target: { value: '1.123' } })
    await waitForQuote()

    expect(quotaArea()).toHaveTextContent('Enter a valid amount and fees to see the quotas.')
    fireEvent.click(screen.getByRole('button', { name: 'Add transaction' }))

    expect(await screen.findByText('Enter an amount with up to 2 decimals.')).toBeInTheDocument()
    expect(addTransactionMock).not.toHaveBeenCalled()
  })

  it('flags a future quota date at once, looks nothing up and refuses to save it', async () => {
    await openBuyOnCvmFund()
    await waitFor(() => expect(getPriceOnDateMock).toHaveBeenCalledTimes(1))
    fireEvent.change(amountInput(), { target: { value: '1000' } })

    fireEvent.change(quotaDateInput(), { target: { value: '2024-06-02' } })

    expect(screen.getByText('Quota date must not be in the future.')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Add transaction' }))
    expect(addTransactionMock).not.toHaveBeenCalled()
    expect(getPriceOnDateMock).toHaveBeenCalledTimes(1)
  })

  it('names a blank quota date and moves focus to it on save', async () => {
    await openBuyOnCvmFund()
    fireEvent.change(amountInput(), { target: { value: '1000' } })
    fireEvent.change(quotaDateInput(), { target: { value: '' } })

    expect(screen.getByText('Quota date is required.')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Add transaction' }))

    expect(quotaDateInput()).toHaveFocus()
    expect(addTransactionMock).not.toHaveBeenCalled()
  })

  it('lists every invalid field in a summary when several are wrong on save', async () => {
    await openBuyOnCvmFund()
    await waitForQuote()
    fireEvent.change(feesInput(), { target: { value: '-1' } })

    fireEvent.click(screen.getByRole('button', { name: 'Add transaction' }))

    const summary = await screen.findByRole('group', { name: 'Fix 2 fields before saving' })
    expect(within(summary).getByRole('button', { name: 'Enter an amount greater than 0.' })).toBeInTheDocument()
    expect(within(summary).getByRole('button', { name: "Fees can't be negative." })).toBeInTheDocument()
  })
})

describe('TransactionsTab recalculate quotas', () => {
  const ACTION = 'Recalculate quotas from CVM'

  beforeEach(() => {
    pinDate(RECALCULATION_TODAY)
    sessionStorage.clear()
    getTransactionTypeEffectsMock.mockReset().mockResolvedValue(TYPE_EFFECTS)
    getPriceSeriesMock.mockReset().mockResolvedValue(OPENING_SERIES)
    recalculateQuotasMock.mockReset()
  })

  afterEach(() => {
    vi.useRealTimers()
    vi.restoreAllMocks()
  })

  async function renderFundTab(asset: AssetDetailsDto) {
    getAssetDetailsMock.mockReset().mockResolvedValue(asset)
    renderWithSelectedNode(
      <WithAppToaster>
        <TransactionsTab />
      </WithAppToaster>,
      ASSET_NODE,
    )
    await screen.findByRole('button', { name: 'New transaction' })
  }

  it.each([
    [true, true],
    [false, false],
  ])('[AC P69-F08-fund-purchases-by-amount-07] shows the recalculation action only when the holding can be recalculated (%s)', async (canRecalculateQuotas, shown) => {
    await renderFundTab(recalculableFund({ canRecalculateQuotas }))

    expect(screen.queryByRole('button', { name: ACTION }) !== null).toBe(shown)
  })

  it('blocks the recalculation while a transaction form is open, saying why', async () => {
    await renderFundTab(recalculableFund())

    fireEvent.click(screen.getByRole('button', { name: 'New transaction' }))
    await screen.findByRole('heading', { name: 'New transaction' })

    const action = screen.getByRole('button', { name: ACTION })
    expect(action).toHaveAttribute('aria-disabled', 'true')
    expect(action).toHaveAccessibleDescription('Save or cancel the open transaction first.')
    fireEvent.click(action)
    expect(screen.queryByRole('dialog', { name: ACTION })).not.toBeInTheDocument()
  })

  it('applies the recalculation to the grid, closes the dialog and confirms with a toast', async () => {
    const recalculated = recalculableFund({
      transactions: recalculableFund().transactions.map((t) => ({ ...t, quantity: t.quantity === 100 ? 80 : t.quantity, unitPrice: t.quantity === 100 ? 2.5 : t.unitPrice })),
    })
    recalculateQuotasMock.mockResolvedValue(recalculated)
    await renderFundTab(recalculableFund())

    fireEvent.click(screen.getByRole('button', { name: ACTION }))
    const dialog = await findDialog(ACTION)
    await within(dialog).findByRole('table', { name: 'Purchases to recalculate' })
    fireEvent.click(within(dialog).getByRole('button', { name: 'Recalculate quotas' }))

    expect(await screen.findByText('Quotas recalculated for 2 purchases')).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
    expect(within(screen.getByRole('table', { name: 'Transactions' })).getByText('80.00000000')).toBeInTheDocument()
  })
})

describe('TransactionsTab as a viewer', () => {
  it('[AC P79-F03-read-only-screens-02] shows the transactions with nothing to add or change', async () => {
    getAssetDetailsMock.mockResolvedValue({ ...assetWith([TRANSACTION_BUY]), canRecalculateQuotas: true })
    renderWithSelectedNode(
      <AsViewer>
        <TransactionsTab />
      </AsViewer>,
      ASSET_NODE,
    )

    await screen.findByText('Buy')
    expectReadOnlyGrid(screen.getByRole('table', { name: 'Transactions' }))
    expect(screen.queryByRole('button', { name: /new transaction|recalculate|edit|delete/i })).not.toBeInTheDocument()
  })
})
