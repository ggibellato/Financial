import { fireEvent, render, screen, within } from '../../test/renderWithFluent'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { AggregatedSummaryData } from '../../hooks/useAggregatedSummary'
import type { PortfolioAssetSummaryData, RowPriceState } from '../../hooks/usePortfolioAssetSummary'
import type { AggregatedSummaryDto, InvestmentScope, PortfolioAssetSummaryItemDto } from '../../api/types'
import { SelectedNodeProvider } from '../../context/SelectedNodeContext'
import { formatN2 } from '../../utils/formatters'
import PortfolioHoldingsTab from '../PortfolioHoldingsTab'
import { pinDate } from '../../test-utils/pinDate'

function renderComponent(scope: InvestmentScope = 'active') {
  return render(
    <SelectedNodeProvider scope={scope}>
      <PortfolioHoldingsTab />
    </SelectedNodeProvider>,
  )
}

function totalsRow() {
  return screen.getByRole('rowheader', { name: /^Total/ }).closest('tr')!
}

function footerTotals() {
  return within(totalsRow())
}

function footerTotal(label: string) {
  return footerTotals().getByText(`${label}:`).parentElement!.textContent!.slice(`${label}:`.length)
}

const totalAnnouncement = () => screen.getAllByRole('status').find(region => region.tagName === 'SPAN')!

const mockAggregatedRetry = vi.fn()
const mockPortfolioRetry = vi.fn()

const mockAggregatedHookValue: AggregatedSummaryData = {
  summary: null,
  isLoading: false,
  error: null,
  retry: mockAggregatedRetry,
}

const mockPortfolioHookValue: PortfolioAssetSummaryData = {
  items: null,
  rowPrices: [],
  isLoading: false,
  error: null,
  retry: mockPortfolioRetry,
}

vi.mock('../../hooks/useAggregatedSummary', () => ({
  useAggregatedSummary: () => mockAggregatedHookValue,
}))

vi.mock('../../hooks/usePortfolioAssetSummary', () => ({
  usePortfolioAssetSummary: () => mockPortfolioHookValue,
}))

const SUMMARY: AggregatedSummaryDto = {
  totalBought: 15420.5,
  totalSold: 3200.0,
  totalCredits: 842.3,
  totalInvested: 12220.5,
  marketValue: 18000.0,
  holdingCount: 3,
  unvaluedHoldingCount: 0,
  priceOnlyReturn: 0.08,
  totalReturn: 0.1,
  totalReturnNetOfTax: 0.09,
  reportingCurrency: 'GBP',
  isReportingCurrencyEnabled: true,
  convertedMarketValue: null,
  convertedInvested: null,
  convertedUnrealisedGainLoss: null,
  convertedTotalReturn: null,
  convertedTotalReturnNetOfTax: null,
  isPartial: false,
  isReportingCurrencyUnavailable: false,
}

const ITEM_1: PortfolioAssetSummaryItemDto = {
  assetName: 'ALZR11',
  ticker: 'ALZR11',
  exchange: 'BVMF',
  currencies: ['BRL'],
  class: 'RealEstate',
  segment: null,
  pickSource: null,
  firstInvestmentDate: '2021-03-01T00:00:00',
  currentQuantity: 25,
  averagePrice: 100,
  averageSellPrice: null,
  totalBought: 2500,
  totalSold: 0,
  totalInvested: 2500,
  realisedGainLoss: 0,
  realisedGainLossSharesOnly: 0,
  portfolioWeight: 23.4,
  marketValue: null,
  costOfUnitsHeld: 2500,
  unrealisedGain: null,
  resultPercent: null,
  resultWithCreditsPercent: null,
  priceAsOfDate: null,
  marketStatus: 'Current',
  isTrackedByBalance: false,
  priceOnlyReturn: null,
  totalReturn: null,
  totalReturnNetOfTax: null,
  totalCredits: 0,
  lastMonthCredits: 0,
  lastCreditMonth: null,
  lastMonthCreditsPercent: null,
  creditFrequencyPerYear: null,
  estimatedAnnualCredits: null,
  estimatedAnnualPercent: null,
  currentMonthCredits: 0,
  investedWeight: null,
  creditsPercentOfInvested: null,
  monthlyYieldPercent: null,
  aprPercent: null,
  lastCreditPercentOfMarketValue: null,
}

const LOADING_ROW_PRICE: RowPriceState = { isLoading: true, currentPrice: null, fetchFailed: false, isManual: false }
const FAILED_ROW_PRICE: RowPriceState = { isLoading: false, currentPrice: null, fetchFailed: true, isManual: false }
const IDLE_ROW_PRICE: RowPriceState = { isLoading: false, currentPrice: null, fetchFailed: false, isManual: false }

function setAggregatedMock(overrides: Partial<AggregatedSummaryData>) {
  Object.assign(mockAggregatedHookValue, overrides)
}

function setPortfolioMock(overrides: Partial<PortfolioAssetSummaryData>) {
  Object.assign(mockPortfolioHookValue, overrides)
}

const firstCellOf = (row: HTMLElement) => within(row).getAllByRole('cell')[0].textContent?.replace('Asset name:', '')
const dataRowNames = () => within(screen.getByRole('table', { name: 'Holdings, amounts in BRL' }).querySelector('tbody')!).getAllByRole('row').map(firstCellOf)

const LATER: PortfolioAssetSummaryItemDto = {
  ...ITEM_1,
  assetName: 'ZZZ11',
  firstInvestmentDate: '2022-01-01T00:00:00',
  currentQuantity: 20,
  portfolioWeight: 50,
  totalInvested: 2000,
  marketValue: 200,
  totalCredits: 20,
  averagePrice: 20,
  averageSellPrice: 20,
  realisedGainLoss: 50,
  resultPercent: 5,
  resultWithCreditsPercent: 5,
  priceOnlyReturn: 0.2,
  lastMonthCredits: 20,
  lastCreditMonth: '2026-05',
  lastMonthCreditsPercent: 2,
  estimatedAnnualCredits: 200,
  estimatedAnnualPercent: 4,
  investedWeight: 60,
  unrealisedGain: 30,
  creditsPercentOfInvested: 6,
  monthlyYieldPercent: 0.6,
  aprPercent: 7.2,
  lastCreditPercentOfMarketValue: 3,
}
const EARLIER: PortfolioAssetSummaryItemDto = {
  ...LATER,
  assetName: 'AAA11',
  firstInvestmentDate: '2021-01-01T00:00:00',
  currentQuantity: 10,
  portfolioWeight: 10,
  totalInvested: 1000,
  marketValue: 100,
  totalCredits: 10,
  averagePrice: 10,
  averageSellPrice: 10,
  realisedGainLoss: 10,
  resultPercent: 1,
  resultWithCreditsPercent: 1,
  priceOnlyReturn: 0.1,
  lastMonthCredits: 10,
  lastCreditMonth: '2026-01',
  lastMonthCreditsPercent: 1,
  estimatedAnnualCredits: 100,
  estimatedAnnualPercent: 2,
  investedWeight: 40,
  unrealisedGain: -10,
  creditsPercentOfInvested: 3,
  monthlyYieldPercent: 0.3,
  aprPercent: 3.6,
  lastCreditPercentOfMarketValue: 1,
}
const pricedAt = (currentPrice: number): RowPriceState => ({ isLoading: false, currentPrice, fetchFailed: false, isManual: false })

const header = (label: string, index = 0) => screen.getAllByRole('columnheader', { name: label })[index]
const firstRowCell = (label: string) =>
  within(screen.getAllByRole('row')[2]).getAllByRole('cell').find(cell => cell.textContent?.startsWith(`${label}:`))!
const firstRowCellText = (label: string) => firstRowCell(label).textContent?.replace(`${label}:`, '')

describe('PortfolioHoldingsTab', () => {
  beforeEach(() => {
    mockAggregatedRetry.mockReset()
    mockPortfolioRetry.mockReset()
    Object.assign(mockAggregatedHookValue, {
      summary: null,
      isLoading: false,
      error: null,
    })
    Object.assign(mockPortfolioHookValue, {
      items: null,
      rowPrices: [],
      isLoading: false,
      error: null,
    })
  })

  it('renders_loading_state_in_table_section_while_items_load', () => {
    setPortfolioMock({ isLoading: true })
    renderComponent()
    expect(screen.getByText('Loading…')).toBeInTheDocument()
  })

  it('names_the_grid_after_the_one_currency_its_holdings_are_in', () => {
    setPortfolioMock({ items: [ITEM_1, { ...LATER, currencies: [] }], rowPrices: [IDLE_ROW_PRICE, IDLE_ROW_PRICE] })
    renderComponent()

    expect(screen.getByText('Holdings, amounts in BRL')).toBeInTheDocument()
    expect(screen.getByRole('table', { name: 'Holdings, amounts in BRL' })).toBeInTheDocument()
  })

  it('names_the_grid_without_a_currency_when_no_holding_has_a_transaction_yet', () => {
    setPortfolioMock({ items: [{ ...ITEM_1, currencies: [] }], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent()

    expect(screen.getByRole('table')).toHaveAccessibleName('Holdings')
  })

  it('says_the_amounts_are_unconverted_when_holdings_are_in_several_currencies', () => {
    setPortfolioMock({
      items: [{ ...ITEM_1, currencies: ['USD'] }, { ...LATER, currencies: ['GBP', 'USD'] }],
      rowPrices: [IDLE_ROW_PRICE, IDLE_ROW_PRICE],
    })
    renderComponent()

    expect(screen.getByRole('table')).toHaveAccessibleName(
      "Holdings, amounts in each holding's own currency (GBP, USD); subtotals and totals add them without conversion",
    )
  })

  it('renders_error_state_in_table_section_on_items_fetch_failure', () => {
    setPortfolioMock({ error: 'Unable to load portfolio assets.' })
    renderComponent()
    expect(screen.getByText('Unable to load portfolio assets.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Try again' })).toBeInTheDocument()
  })

  it('renders_table_with_correct_column_headers_for_active_scope', () => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [LOADING_ROW_PRICE] })
    renderComponent('active')
    expect(screen.getByText('Asset name')).toBeInTheDocument()
    expect(screen.getByText('First investment')).toBeInTheDocument()
    expect(screen.getByText('Quantity')).toBeInTheDocument()
    expect(screen.getAllByText('Total invested').length).toBeGreaterThanOrEqual(1)
    expect(screen.queryByText('Realised gain/loss')).not.toBeInTheDocument()
    expect(screen.getByText('Market % of portfolio')).toBeInTheDocument()
    expect(screen.getByText('Invested % of portfolio')).toBeInTheDocument()
    expect(screen.getByText('Credits % of invested')).toBeInTheDocument()
    expect(screen.getByText('Monthly yield')).toBeInTheDocument()
    expect(screen.getByText('APR')).toBeInTheDocument()
    expect(screen.getByText('Amount')).toBeInTheDocument()
    expect(screen.getByText('% of market value')).toBeInTheDocument()
    expect(screen.getAllByText('Total credits').length).toBeGreaterThanOrEqual(1)
    expect(within(screen.getByRole('table')).getByText('Current value')).toBeInTheDocument()
    expect(screen.getByText('Average price')).toBeInTheDocument()
    expect(screen.getByText('Current price')).toBeInTheDocument()
    expect(screen.getByText('Profit')).toBeInTheDocument()
    expect(screen.getAllByText('%').length).toBeGreaterThanOrEqual(1)
    expect(screen.getByText('w/ credits')).toBeInTheDocument()
    expect(screen.getByText('XIRR')).toBeInTheDocument()
  })

  it('renders_table_with_correct_column_headers_for_historic_scope', () => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent('historic')
    expect(within(screen.getByRole('table')).getByText('Realised gain/loss')).toBeInTheDocument()
    expect(within(screen.getByRole('table')).getByText('Realised (shares only)')).toBeInTheDocument()
    expect(screen.getByText('Sold price')).toBeInTheDocument()
    expect(screen.queryByText('Current value')).not.toBeInTheDocument()
    expect(screen.queryByText('Current price')).not.toBeInTheDocument()
  })

  it('renders_realised_gain_loss_shares_only_column_header_immediately_after_realised_gain_loss_in_historic_scope', () => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent('historic')
    const headers = screen.getAllByRole('columnheader')
    const realisedIndex = headers.findIndex(h => h.textContent === 'Realised gain/loss')
    const sharesOnlyIndex = headers.findIndex(h => h.textContent === 'Realised (shares only)')
    expect(realisedIndex).toBeGreaterThanOrEqual(0)
    expect(sharesOnlyIndex).toBe(realisedIndex + 1)
  })

  it('does_not_render_realised_gain_loss_shares_only_column_in_active_scope', () => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [LOADING_ROW_PRICE] })
    renderComponent('active')
    expect(screen.queryByText('Realised (shares only)')).not.toBeInTheDocument()
  })

  it('renders_asset_row_with_correctly_formatted_values', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, totalCredits: 75.5 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent()
    expect(screen.getByText('ALZR11')).toBeInTheDocument()
    expect(screen.getByText('01/03/2021')).toBeInTheDocument()
    expect(screen.getByText(/23\.40%/)).toBeInTheDocument()
    expect(screen.getByText(/75[.,]50/)).toBeInTheDocument()
  })

  it('defaults to sorting by first investment date descending, with the header showing the active sort', () => {
    const older: PortfolioAssetSummaryItemDto = { ...ITEM_1, assetName: 'ALZR11', firstInvestmentDate: '2021-03-01T00:00:00' }
    const newer: PortfolioAssetSummaryItemDto = { ...ITEM_1, assetName: 'BTLG11', firstInvestmentDate: '2022-05-01T00:00:00' }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [older, newer], rowPrices: [IDLE_ROW_PRICE, IDLE_ROW_PRICE] })
    renderComponent()

    const table = screen.getByRole('table')
    const header = within(table).getByRole('button', { name: 'First investment' })
    expect(header.closest('th')).toHaveAttribute('aria-sort', 'descending')

    const rows = within(table.querySelector('tbody')!).getAllByRole('row')
    expect(within(rows[0]).getByText('BTLG11')).toBeInTheDocument()
    expect(within(rows[1]).getByText('ALZR11')).toBeInTheDocument()
  })

  it('renders_dash_for_null_portfolio_weight', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, portfolioWeight: null }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent()
    const row = screen.getByText('ALZR11').closest('tr')!
    const weightCell = within(row).getAllByRole('cell')[3]
    expect(weightCell).toHaveTextContent('—')
  })

  it('renders_portfolio_weight_at_rounding_boundary_to_two_decimals', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, portfolioWeight: 23.995 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent()
    expect(screen.getByText(/24\.00%/)).toBeInTheDocument()
  })

  it('renders_realised_gain_loss_for_historic_asset', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, realisedGainLoss: -50, totalBought: 300, totalSold: 250 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [IDLE_ROW_PRICE] })
    const { container } = renderComponent('historic')
    expect(container.textContent).toContain('-50')
  })

  it('renders_footer_realised_gain_loss_sum', () => {
    const item1: PortfolioAssetSummaryItemDto = { ...ITEM_1, realisedGainLoss: -50 }
    const item2: PortfolioAssetSummaryItemDto = { ...ITEM_1, assetName: 'MXRF11', realisedGainLoss: -20 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item1, item2], rowPrices: [IDLE_ROW_PRICE, IDLE_ROW_PRICE] })
    renderComponent('historic')
    expect(footerTotal('Realised gain/loss')).toBe(formatN2(-70))
  })

  it('renders_realised_gain_loss_shares_only_value_from_dto_field_for_historic_asset', () => {
    const item: PortfolioAssetSummaryItemDto = {
      ...ITEM_1,
      realisedGainLoss: 280,
      totalCredits: 30,
      realisedGainLossSharesOnly: 999,
    }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent('historic')
    const cell = screen.getByText('ALZR11').closest('tr')!
    expect(within(cell).getByText(formatN2(999))).toBeInTheDocument()
  })

  it('renders_footer_realised_gain_loss_shares_only_sum', () => {
    const item1: PortfolioAssetSummaryItemDto = { ...ITEM_1, realisedGainLossSharesOnly: 250 }
    const item2: PortfolioAssetSummaryItemDto = { ...ITEM_1, assetName: 'MXRF11', realisedGainLossSharesOnly: -25 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item1, item2], rowPrices: [IDLE_ROW_PRICE, IDLE_ROW_PRICE] })
    renderComponent('historic')
    expect(footerTotal('Realised (shares only)')).toBe(formatN2(225))
  })

  it('applies_positive_or_negative_color_class_to_realised_gain_loss_shares_only_independent_of_realised_gain_loss_sign', () => {
    const positiveItem: PortfolioAssetSummaryItemDto = { ...ITEM_1, realisedGainLoss: -10, realisedGainLossSharesOnly: 40 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [positiveItem], rowPrices: [IDLE_ROW_PRICE] })
    const { container, unmount } = renderComponent('historic')
    expect(container.querySelector('.portfolio-holdings__profit--green')?.textContent).toBe(formatN2(40))
    unmount()

    const negativeItem: PortfolioAssetSummaryItemDto = { ...ITEM_1, assetName: 'MXRF11', realisedGainLoss: 10, realisedGainLossSharesOnly: -40 }
    setPortfolioMock({ items: [negativeItem], rowPrices: [IDLE_ROW_PRICE] })
    const { container: container2 } = renderComponent('historic')
    expect(container2.querySelector('.portfolio-holdings__profit--red')?.textContent).toBe(formatN2(-40))
  })

  it('renders_sold_price_for_historic_asset', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, averageSellPrice: 115.5 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent('historic')
    expect(screen.getByText(/115[.,]50/)).toBeInTheDocument()
  })

  it('renders_dash_for_sold_price_when_never_sold', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, averageSellPrice: null }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent('historic')
    // rows[0]/[1] are the two header rows; rows[2] is the single data row.
    const dataRow = screen.getAllByRole('row')[2]
    const cell = within(dataRow).getAllByRole('cell')[9] // "Sold price" column
    expect(cell.textContent?.replace('Sold price:', '')).toBe('—')
  })

  it('renders_the_server_computed_historic_profit_percents', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, resultPercent: 10, resultWithCreditsPercent: 11.2 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent('historic')
    const table = within(screen.getByRole('table'))
    expect(table.getByText(/10[.,]00%/)).toBeInTheDocument()
    expect(table.getByText(/11[.,]20%/)).toBeInTheDocument()
  })

  it('renders_dash_for_historic_profit_when_total_bought_is_zero', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, totalBought: 0, realisedGainLoss: 0 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent('historic')
    // rows[0]/[1] are the two header rows; rows[2] is the single data row.
    const cells = within(screen.getAllByRole('row')[2]).getAllByRole('cell')
    expect(cells[10].textContent?.replace('Profit %:', '')).toBe('—') // "Profit %" column
    expect(cells[11].textContent?.replace('Profit % w/ credits:', '')).toBe('—') // "Profit % w/ credits" column
  })

  it('renders_historic_xirr_from_the_resolved_row_rate', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, priceOnlyReturn: 0.15 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent('historic')
    expect(screen.getByText(/15[.,]00%/)).toBeInTheDocument()
  })

  it('renders_dash_for_footer_current_value_when_no_row_has_price_data', () => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent()
    expect(footerTotal('Current value')).toContain('—')
    expect(screen.queryByText('excludes assets with pending prices')).not.toBeInTheDocument()
  })

  it('renders_average_price_with_formatted_value', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, averagePrice: 123.456 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent()
    expect(screen.getByText(/123[.,]46/)).toBeInTheDocument()
  })

  it('renders_total_credits_immediately_before_price_resolves', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, totalCredits: 75.5 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [LOADING_ROW_PRICE] })
    renderComponent()
    expect(screen.getByText(/75[.,]50/)).toBeInTheDocument()
    const loadingCells = screen.getAllByText('…')
    expect(loadingCells.length).toBeGreaterThanOrEqual(1)
  })

  it('renders_per_cell_loading_indicator_while_price_loads', () => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [LOADING_ROW_PRICE] })
    renderComponent()
    const loadingCells = screen.getAllByText('…')
    expect(loadingCells).toHaveLength(6)
    expect(screen.getAllByRole('img', { name: 'Loading' })).toHaveLength(1)
    expect(screen.getAllByRole('row')[2]).toHaveAttribute('aria-busy', 'true')
  })

  it('clears_the_row_busy_state_once_its_price_settles', () => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [FAILED_ROW_PRICE] })
    renderComponent()
    expect(screen.getAllByRole('row')[2]).not.toHaveAttribute('aria-busy')
  })

  it('names_an_unavailable_price_cell_for_screen_readers', () => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [FAILED_ROW_PRICE] })
    renderComponent()
    const priceCell = firstRowCell('Current price')
    expect(within(priceCell).getByRole('img', { name: 'Not available' })).toHaveTextContent('—')
  })

  it('names_a_missing_last_credit_month_for_screen_readers', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, lastCreditMonth: null }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent()
    expect(within(firstRowCell('Last month credits')).getByRole('img', { name: 'None' })).toBeInTheDocument()
    expect(within(firstRowCell('Last credit month')).getByRole('img', { name: 'None' })).toBeInTheDocument()
    expect(screen.getByText('In Last month credits and month: no credit received yet.')).toBeInTheDocument()
  })

  it.each([
    ['explains_a_missing_credit_month_when_any_row_has_one', [ITEM_1, LATER], true],
    ['does_not_explain_a_missing_credit_month_when_every_row_has_one', [LATER, EARLIER], false],
  ] as const)('%s', (_, items, explains) => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [...items], rowPrices: items.map(() => IDLE_ROW_PRICE) })
    renderComponent()

    expect(screen.queryByText('In Last month credits and month: no credit received yet.') !== null).toBe(explains)
  })

  it('renders_current_value_when_price_resolves', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, marketValue: 262.5 }
    const rowPrice: RowPriceState = { isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: false }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [rowPrice] })
    renderComponent()
    expect(within(screen.getAllByRole('row')[2]).getByText(/262[.,]50/)).toBeInTheDocument()
  })

  it('spells out what the manual badge means for screen readers, hiding the abbreviation', () => {
    const rowPrice: RowPriceState = { isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: true }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [rowPrice] })
    renderComponent()

    const badge = screen.getByText('(M)')
    expect(badge).toHaveAttribute('aria-hidden', 'true')
    expect(badge.nextElementSibling).toHaveTextContent('This value came from a manually-entered price, not a live fetch.')
  })

  it('shows the totals in a footer row under their own columns', () => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent()

    const row = totalsRow()
    const columnLabels = (cells: HTMLElement[]) => cells.map(cell => cell.querySelector('.data-table__cell-label')?.textContent)
    const totalCells = within(row).getAllByRole('cell')
    const dataCellsAfterName = within(screen.getAllByRole('row')[2]).getAllByRole('cell').slice(1)
    expect(row.parentElement?.tagName).toBe('TFOOT')
    expect(columnLabels(totalCells)).toEqual(columnLabels(dataCellsAfterName))
    expect(footerTotal('Total invested')).toBe(formatN2(SUMMARY.totalInvested))
    expect(within(row).queryAllByRole('textbox')).toHaveLength(0)
  })

  it('renders_manual_badge_when_row_price_is_manual', () => {
    const rowPrice: RowPriceState = { isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: true }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [rowPrice] })
    renderComponent()
    expect(screen.getByText('(M)')).toBeInTheDocument()
  })

  it('does_not_render_manual_badge_when_row_price_is_not_manual', () => {
    const rowPrice: RowPriceState = { isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: false }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [rowPrice] })
    renderComponent()
    expect(screen.queryByText('(M)')).not.toBeInTheDocument()
  })

  it('renders_stale_badge_when_row_price_is_stale', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, marketStatus: 'Stale' }
    const rowPrice: RowPriceState = { isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: false }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [rowPrice] })
    renderComponent()
    expect(screen.getByText('(S)')).toBeInTheDocument()
  })

  it('explains a stale balance holding with its balance date and age', () => {
    pinDate('2026-11-30T12:00:00Z')
    try {
      const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, marketStatus: 'Stale', isTrackedByBalance: true, priceAsOfDate: '2026-10-25' }
      setAggregatedMock({ summary: SUMMARY })
      setPortfolioMock({ items: [item], rowPrices: [{ isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: false }] })
      renderComponent()
      expect(screen.getByText('Balance as of 25/10/2026 (36 days ago)')).toBeInTheDocument()
    } finally {
      vi.useRealTimers()
    }
  })

  describe('balance-tracked rows', () => {
    const NOT_APPLICABLE = 'Not applicable, tracked by balance'
    const BALANCE: PortfolioAssetSummaryItemDto = {
      ...ITEM_1,
      currentQuantity: null,
      averagePrice: null,
      isTrackedByBalance: true,
      marketValue: 11500,
      priceAsOfDate: '2026-11-01',
    }

    it('[AC P69-F04-balance-holding-valuation-and-performance-05] renders — with Not applicable, tracked by balance in the quantity and price cells', () => {
      setAggregatedMock({ summary: SUMMARY })
      setPortfolioMock({ items: [BALANCE], rowPrices: [IDLE_ROW_PRICE] })
      renderComponent()

      for (const label of ['Quantity', 'Average price', 'Current price']) {
        expect(within(firstRowCell(label)).getByRole('img', { name: NOT_APPLICABLE })).toHaveTextContent('—')
      }
      expect(firstRowCellText('Current value')).toBe('11,500.00')
    })

    it('explains the dash once above the grid when any row is tracked by balance', () => {
      setAggregatedMock({ summary: SUMMARY })
      setPortfolioMock({ items: [ITEM_1, BALANCE], rowPrices: [IDLE_ROW_PRICE, IDLE_ROW_PRICE] })
      renderComponent()

      expect(screen.getByText('Not applicable: a holding tracked by balance has no quantity or unit price.')).toBeInTheDocument()
    })

    it('shows no legend when no row is tracked by balance', () => {
      setAggregatedMock({ summary: SUMMARY })
      setPortfolioMock({ items: [ITEM_1], rowPrices: [IDLE_ROW_PRICE] })
      renderComponent()

      expect(screen.queryByText(/Not applicable: a holding tracked by balance/)).not.toBeInTheDocument()
    })

    it('renders Not applicable in the sold price cell of a historic balance row', () => {
      setAggregatedMock({ summary: SUMMARY })
      setPortfolioMock({ items: [BALANCE], rowPrices: [FAILED_ROW_PRICE] })
      renderComponent('historic')

      expect(within(firstRowCell('Sold price')).getByRole('img', { name: NOT_APPLICABLE })).toBeInTheDocument()
    })

    it('[AC P69-F04-balance-holding-valuation-and-performance-10] puts the balance status badge on the current value cell', () => {
      pinDate('2026-11-30T12:00:00Z')
      try {
        setAggregatedMock({ summary: SUMMARY })
        setPortfolioMock({ items: [{ ...BALANCE, marketStatus: 'Stale', priceAsOfDate: '2026-10-25' }], rowPrices: [IDLE_ROW_PRICE] })
        renderComponent()

        expect(within(firstRowCell('Current value')).getByText('(S)')).toBeInTheDocument()
        expect(within(firstRowCell('Current value')).getByText('Balance as of 25/10/2026 (36 days ago)')).toBeInTheDocument()
        expect(within(firstRowCell('Current price')).queryByText('(S)')).not.toBeInTheDocument()
      } finally {
        vi.useRealTimers()
      }
    })

    it('says No balance recorded on the value cell of a balance row without a balance', () => {
      setAggregatedMock({ summary: SUMMARY })
      setPortfolioMock({ items: [{ ...BALANCE, marketValue: null, marketStatus: 'Unavailable' }], rowPrices: [IDLE_ROW_PRICE] })
      renderComponent()

      const value = firstRowCell('Current value')
      expect(within(value).getByRole('img', { name: 'Not available' })).toBeInTheDocument()
      expect(within(value).getByText('(U)')).toBeInTheDocument()
      expect(within(value).getByText('No balance recorded.')).toBeInTheDocument()
    })

    it('stars the current value total and says how many holdings have no value', () => {
      setAggregatedMock({ summary: SUMMARY })
      setPortfolioMock({
        items: [{ ...ITEM_1, marketValue: 50 }, { ...BALANCE, assetName: 'GRAO', marketValue: null, marketStatus: 'Unavailable' }],
        rowPrices: [pricedAt(10), IDLE_ROW_PRICE],
      })
      renderComponent()

      expect(footerTotal('Current value')).toBe(`${formatN2(50)} *1 of 2 holdings could not be valued; the total is incomplete.`)
      expect(totalAnnouncement()).toHaveTextContent(
        `Current value total ${formatN2(50)}. 1 of 2 holdings could not be valued; the total is incomplete.`,
      )
    })

    it('sorts the balance row last by quantity in either direction', () => {
      setAggregatedMock({ summary: SUMMARY })
      setPortfolioMock({ items: [{ ...BALANCE, assetName: 'GRAO' }, ITEM_1], rowPrices: [IDLE_ROW_PRICE, pricedAt(10)] })
      renderComponent()

      fireEvent.click(within(header('Quantity')).getByRole('button'))
      expect(dataRowNames()).toEqual([ITEM_1.assetName, 'GRAO'])
      fireEvent.click(within(header('Quantity')).getByRole('button'))
      expect(dataRowNames()).toEqual([ITEM_1.assetName, 'GRAO'])
    })
  })

  it('does_not_render_stale_badge_when_row_price_is_not_stale', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, marketStatus: 'Current' }
    const rowPrice: RowPriceState = { isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: false }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [rowPrice] })
    renderComponent()
    expect(screen.queryByText('(S)')).not.toBeInTheDocument()
  })

  it('renders_unavailable_badge_when_row_price_is_unavailable', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, marketStatus: 'Unavailable' }
    const rowPrice: RowPriceState = { isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: false }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [rowPrice] })
    renderComponent()
    expect(screen.getByText('(U)')).toBeInTheDocument()
  })

  it('does_not_render_unavailable_badge_when_row_price_is_current', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, marketStatus: 'Current' }
    const rowPrice: RowPriceState = { isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: false }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [rowPrice] })
    renderComponent()
    expect(screen.queryByText('(U)')).not.toBeInTheDocument()
  })

  it('does_not_render_stale_badge_in_historic_scope_even_when_flagged_stale', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, marketStatus: 'Stale' }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent('historic')
    expect(screen.queryByText('(S)')).not.toBeInTheDocument()
  })

  it('renders_current_price_when_price_resolves', () => {
    const rowPrice: RowPriceState = { isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: false }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [rowPrice] })
    renderComponent()
    expect(screen.getByText(/10[.,]50/)).toBeInTheDocument()
  })

  it('renders_the_server_computed_profit_percents', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, resultPercent: 5, resultWithCreditsPercent: 10 }
    const rowPrice: RowPriceState = { isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: false }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [rowPrice] })
    renderComponent()
    const table = within(screen.getByRole('table'))
    expect(table.getByText(/^5[.,]00%$/)).toHaveClass('portfolio-holdings__profit--green')
    expect(table.getByText(/10[.,]00%/)).toBeInTheDocument()
  })

  it('renders_xirr_when_the_row_rate_resolves', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, priceOnlyReturn: 0.1234 }
    const rowPrice: RowPriceState = { isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: false }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [rowPrice] })
    renderComponent()
    expect(screen.getByText(/12[.,]34%/)).toBeInTheDocument()
  })

  it('renders_loading_in_xirr_while_the_row_price_is_outstanding', () => {
    const rowPrice: RowPriceState = { isLoading: true, currentPrice: null, fetchFailed: false, isManual: false }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [rowPrice] })
    renderComponent()
    expect(firstRowCellText('XIRR')).toBe('…')
  })

  it('renders_dash_in_profit_when_the_server_reports_no_result', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, marketValue: 262.5, resultPercent: null, resultWithCreditsPercent: null }
    const rowPrice: RowPriceState = { isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: false }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [rowPrice] })
    renderComponent()
    expect(firstRowCellText('Profit %')).toBe('—')
    expect(firstRowCellText('Profit % w/ credits')).toBe('—')
    expect(within(screen.getAllByRole('row')[2]).getByText(/262[.,]50/)).toBeInTheDocument()
  })

  it('renders_dash_in_xirr_when_the_series_admits_no_rate', () => {
    const rowPrice: RowPriceState = { isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: false }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [rowPrice] })
    renderComponent()
    expect(firstRowCellText('XIRR')).toBe('—')
  })

  const PROFIT_CLASS_CASES: {
    name: string
    setup: () => void
    expectedPercent: number
    expectedClass: 'portfolio-holdings__profit--green' | 'portfolio-holdings__profit--red'
  }[] = [
    {
      name: 'positive profit',
      setup: () => {
        const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, resultPercent: 31.25, resultWithCreditsPercent: 36.25 }
        setPortfolioMock({ items: [item], rowPrices: [{ isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: false }] })
      },
      expectedPercent: 31.25,
      expectedClass: 'portfolio-holdings__profit--green',
    },
    {
      name: 'negative profit',
      setup: () => {
        const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, resultPercent: -12.5, resultWithCreditsPercent: -9.17 }
        setPortfolioMock({ items: [item], rowPrices: [{ isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: false }] })
      },
      expectedPercent: -12.5,
      expectedClass: 'portfolio-holdings__profit--red',
    },
    {
      name: 'positive profit with credits',
      setup: () => {
        const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, resultPercent: -12.5, resultWithCreditsPercent: 4.17 }
        setPortfolioMock({ items: [item], rowPrices: [{ isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: false }] })
      },
      expectedPercent: 4.17,
      expectedClass: 'portfolio-holdings__profit--green',
    },
    {
      name: 'negative profit with credits',
      setup: () => {
        const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, resultPercent: -89.5, resultWithCreditsPercent: -89.1 }
        setPortfolioMock({ items: [item], rowPrices: [{ isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: false }] })
      },
      expectedPercent: -89.1,
      expectedClass: 'portfolio-holdings__profit--red',
    },
    {
      name: 'positive xirr',
      setup: () => {
        const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, priceOnlyReturn: 0.1234 }
        setPortfolioMock({ items: [item], rowPrices: [{ isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: false }] })
      },
      expectedPercent: 12.34,
      expectedClass: 'portfolio-holdings__profit--green',
    },
    {
      name: 'negative xirr',
      setup: () => {
        const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, priceOnlyReturn: -0.05 }
        setPortfolioMock({ items: [item], rowPrices: [{ isLoading: false, currentPrice: 10.5, fetchFailed: false, isManual: false }] })
      },
      expectedPercent: -5,
      expectedClass: 'portfolio-holdings__profit--red',
    },
  ]

  it.each(PROFIT_CLASS_CASES)('applies the correct color class to $name', ({ setup, expectedPercent, expectedClass }) => {
    setAggregatedMock({ summary: SUMMARY })
    setup()
    renderComponent()
    const percentEl = screen.getByText(`${formatN2(expectedPercent)}%`)
    expect(percentEl).toHaveClass(expectedClass)
  })

  it('renders_empty_string_for_null_first_investment_date', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, firstInvestmentDate: null }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent()
    expect(screen.queryByText('01/03/2021')).not.toBeInTheDocument()
  })

  it('renders_grouped_credits_analysis_column_headers_after_xirr', () => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [LOADING_ROW_PRICE] })
    renderComponent()
    expect(screen.getByText('Last month')).toBeInTheDocument()
    expect(screen.getByText('Month')).toBeInTheDocument()
    expect(screen.getByText('Est. annual')).toBeInTheDocument()
    // "Credits" sub-header appears under both the Last month and Est. annual groups
    expect(screen.getAllByText('Credits').length).toBeGreaterThanOrEqual(2)
    // "%" sub-header appears under Profit, Last month, and Est. annual groups
    expect(screen.getAllByText('%').length).toBeGreaterThanOrEqual(3)
  })

  it('renders_last_month_credits_with_formatted_value', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, lastMonthCredits: 12.50, lastCreditMonth: '2026-06' }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [LOADING_ROW_PRICE] })
    renderComponent()
    expect(screen.getByText(/12[.,]50/)).toBeInTheDocument()
  })

  it('renders_last_credit_month_in_mmm_yyyy_format', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, lastMonthCredits: 12.50, lastCreditMonth: '2026-06' }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [LOADING_ROW_PRICE] })
    renderComponent()
    expect(screen.getByText('Jun 2026')).toBeInTheDocument()
  })

  it('renders_last_month_percent_with_percent_suffix', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, lastMonthCredits: 12.50, lastCreditMonth: '2026-06', lastMonthCreditsPercent: 1.25 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [LOADING_ROW_PRICE] })
    renderComponent()
    expect(screen.getByText(/1[.,]25%/)).toBeInTheDocument()
  })

  it('renders_estimated_annual_credits_with_formatted_value', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, lastMonthCredits: 12.50, lastCreditMonth: '2026-06', estimatedAnnualCredits: 150.00 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [LOADING_ROW_PRICE] })
    renderComponent()
    expect(within(screen.getAllByRole('row')[2]).getByText(/150[.,]00/)).toBeInTheDocument()
  })

  it('renders_estimated_annual_percent_with_percent_suffix', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, lastMonthCredits: 12.50, lastCreditMonth: '2026-06', estimatedAnnualCredits: 150.00, estimatedAnnualPercent: 6.00 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [LOADING_ROW_PRICE] })
    renderComponent()
    expect(screen.getByText(/6[.,]00%/)).toBeInTheDocument()
  })

  it('renders_footer_total_invested_from_the_server_summary_not_a_client_sum', () => {
    const item1: PortfolioAssetSummaryItemDto = { ...ITEM_1, totalInvested: 1000 }
    const item2: PortfolioAssetSummaryItemDto = { ...ITEM_1, assetName: 'MXRF11', totalInvested: 2000, totalCredits: 0 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item1, item2], rowPrices: [LOADING_ROW_PRICE, LOADING_ROW_PRICE] })
    renderComponent()
    expect(footerTotals().getByText(formatN2(SUMMARY.totalInvested))).toBeInTheDocument()
    expect(footerTotals().queryByText(/3[,.]000[.,]00/)).not.toBeInTheDocument()
  })

  it('renders_footer_total_credits_from_the_server_summary_not_a_client_sum', () => {
    const item1: PortfolioAssetSummaryItemDto = { ...ITEM_1, totalCredits: 50, totalInvested: 1000 }
    const item2: PortfolioAssetSummaryItemDto = { ...ITEM_1, assetName: 'MXRF11', totalCredits: 75, totalInvested: 2000 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item1, item2], rowPrices: [LOADING_ROW_PRICE, LOADING_ROW_PRICE] })
    renderComponent()
    expect(footerTotals().getByText(formatN2(SUMMARY.totalCredits))).toBeInTheDocument()
    expect(footerTotals().queryByText(/125[.,]00/)).not.toBeInTheDocument()
  })

  it('renders_footer_credits_label_with_current_month_and_year', () => {
    pinDate('2026-07-15')
    try {
      setAggregatedMock({ summary: SUMMARY })
      setPortfolioMock({ items: [ITEM_1], rowPrices: [LOADING_ROW_PRICE] })
      renderComponent()
      expect(screen.getByText('Credits Jul 2026:')).toBeInTheDocument()
    } finally {
      vi.useRealTimers()
    }
  })

  it('renders_footer_current_month_credits_sum', () => {
    const item1: PortfolioAssetSummaryItemDto = { ...ITEM_1, currentMonthCredits: 10, totalInvested: 1000 }
    const item2: PortfolioAssetSummaryItemDto = { ...ITEM_1, assetName: 'MXRF11', currentMonthCredits: 20, totalInvested: 2000 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item1, item2], rowPrices: [LOADING_ROW_PRICE, LOADING_ROW_PRICE] })
    renderComponent()
    expect(within(screen.getByRole('group', { name: 'Totals for Holdings' })).getByText(/^Credits \w+ \d{4}:$/).nextElementSibling?.textContent).toBe(formatN2(30))
  })

  it('renders_footer_estimated_annual_credits_sum_of_non_null', () => {
    const item1: PortfolioAssetSummaryItemDto = { ...ITEM_1, estimatedAnnualCredits: 600, totalInvested: 1000 }
    const item2: PortfolioAssetSummaryItemDto = { ...ITEM_1, assetName: 'MXRF11', estimatedAnnualCredits: null, totalInvested: 2000 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item1, item2], rowPrices: [LOADING_ROW_PRICE, LOADING_ROW_PRICE] })
    renderComponent()
    expect(footerTotal('Est. annual credits')).toBe(formatN2(600))
  })

  it('renders_footer_estimated_annual_credits_as_dash_when_all_null', () => {
    const item: PortfolioAssetSummaryItemDto = { ...ITEM_1, estimatedAnnualCredits: null }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item], rowPrices: [LOADING_ROW_PRICE] })
    renderComponent()
    expect(footerTotal('Est. annual credits')).toContain('—')
  })

  it('renders_footer_current_value_as_calculating_when_all_prices_pending', () => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [LOADING_ROW_PRICE] })
    renderComponent()
    expect(footerTotals().getByText('Calculating…')).toBeInTheDocument()
    expect(screen.queryByText('excludes assets with pending prices')).not.toBeInTheDocument()
  })

  it('renders_footer_current_value_as_partial_sum_with_asterisk_while_prices_loading', () => {
    const item1: PortfolioAssetSummaryItemDto = { ...ITEM_1, currentQuantity: 5, marketValue: 50 }
    const item2: PortfolioAssetSummaryItemDto = { ...ITEM_1, assetName: 'MXRF11', marketValue: 70 }
    const resolvedPrice: RowPriceState = { isLoading: false, currentPrice: 10, fetchFailed: false, isManual: false }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item1, item2], rowPrices: [resolvedPrice, LOADING_ROW_PRICE] })
    renderComponent()
    expect(footerTotal('Current value')).toBe(`${formatN2(50)} *excludes assets with pending prices`)
  })

  it('renders_footer_current_value_as_clean_sum_when_all_prices_resolved', () => {
    const item1: PortfolioAssetSummaryItemDto = { ...ITEM_1, currentQuantity: 5, marketValue: 50 }
    const item2: PortfolioAssetSummaryItemDto = { ...ITEM_1, assetName: 'MXRF11', currentQuantity: 10, marketValue: 50 }
    const price1: RowPriceState = { isLoading: false, currentPrice: 10, fetchFailed: false, isManual: false }
    const price2: RowPriceState = { isLoading: false, currentPrice: 5, fetchFailed: false, isManual: false }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item1, item2], rowPrices: [price1, price2] })
    renderComponent()
    expect(footerTotal('Current value')).toBe(formatN2(100))
    expect(screen.queryByText('excludes assets with pending prices')).not.toBeInTheDocument()
  })

  it('renders_footer_current_value_including_manually_priced_rows', () => {
    const item1: PortfolioAssetSummaryItemDto = { ...ITEM_1, currentQuantity: 5, marketValue: 50 }
    const item2: PortfolioAssetSummaryItemDto = { ...ITEM_1, assetName: 'MXRF11', currentQuantity: 10, marketValue: 50 }
    const livePrice: RowPriceState = { isLoading: false, currentPrice: 10, fetchFailed: false, isManual: false }
    const manualPrice: RowPriceState = { isLoading: false, currentPrice: 5, fetchFailed: false, isManual: true }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item1, item2], rowPrices: [livePrice, manualPrice] })
    renderComponent()
    expect(footerTotal('Current value')).toBe(formatN2(100))
    expect(screen.queryByText('excludes assets with pending prices')).not.toBeInTheDocument()
  })

  it('sorts_rows_by_quantity_descending_on_a_second_click_of_the_same_header', () => {
    const item1: PortfolioAssetSummaryItemDto = { ...ITEM_1, assetName: 'AAA11', currentQuantity: 25 }
    const item2: PortfolioAssetSummaryItemDto = { ...ITEM_1, assetName: 'BBB11', currentQuantity: 5 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item1, item2], rowPrices: [IDLE_ROW_PRICE, IDLE_ROW_PRICE] })
    renderComponent()

    const quantityHeaderButton = screen.getByRole('button', { name: 'Quantity' })
    fireEvent.click(quantityHeaderButton)
    fireEvent.click(quantityHeaderButton)

    expect(dataRowNames()).toEqual(['AAA11', 'BBB11'])
  })

  it('sorts_rows_by_a_derived_column_using_the_underlying_current_value_not_display_text', () => {
    // currentValue = item.marketValue: item1 = 50; item2 = 200.
    // Sorting ascending by Current value must put item1 first even though its formatted
    // string ("50.00") would sort after item2's ("200.00") under a naive string compare.
    const item1: PortfolioAssetSummaryItemDto = { ...ITEM_1, assetName: 'AAA11', currentQuantity: 5, marketValue: 50 }
    const item2: PortfolioAssetSummaryItemDto = { ...ITEM_1, assetName: 'BBB11', currentQuantity: 100, marketValue: 200 }
    const price1: RowPriceState = { isLoading: false, currentPrice: 10, fetchFailed: false, isManual: false }
    const price2: RowPriceState = { isLoading: false, currentPrice: 2, fetchFailed: false, isManual: false }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item1, item2], rowPrices: [price1, price2] })
    renderComponent()

    fireEvent.click(screen.getByRole('button', { name: 'Current value' }))

    expect(dataRowNames()).toEqual(['AAA11', 'BBB11'])
  })

  it('sorts_rows_by_realised_gain_loss_shares_only_ascending_then_descending_independently_of_realised_gain_loss', () => {
    const item1: PortfolioAssetSummaryItemDto = { ...ITEM_1, assetName: 'AAA11', realisedGainLossSharesOnly: 50 }
    const item2: PortfolioAssetSummaryItemDto = { ...ITEM_1, assetName: 'BBB11', realisedGainLossSharesOnly: -20 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [item1, item2], rowPrices: [IDLE_ROW_PRICE, IDLE_ROW_PRICE] })
    renderComponent('historic')

    fireEvent.click(screen.getByRole('button', { name: 'Realised (shares only)' }))
    expect(screen.getByRole('columnheader', { name: 'Realised (shares only)' })).toHaveAttribute('aria-sort', 'ascending')
    expect(screen.getByRole('columnheader', { name: 'Realised gain/loss' })).toHaveAttribute('aria-sort', 'none')

    expect(dataRowNames()).toEqual(['BBB11', 'AAA11'])

    fireEvent.click(screen.getByRole('button', { name: 'Realised (shares only)' }))
    expect(screen.getByRole('columnheader', { name: 'Realised (shares only)' })).toHaveAttribute('aria-sort', 'descending')

    expect(dataRowNames()).toEqual(['AAA11', 'BBB11'])
  })

  it.each([
    ['Asset name', 0, 'active'],
    ['Quantity', 0, 'active'],
    ['Market % of portfolio', 0, 'active'],
    ['Total invested', 0, 'active'],
    ['Invested % of portfolio', 0, 'active'],
    ['Credits % of invested', 0, 'active'],
    ['Monthly yield', 0, 'active'],
    ['APR', 0, 'active'],
    ['Amount', 0, 'active'],
    ['% of market value', 0, 'active'],
    ['Current value', 0, 'active'],
    ['Total credits', 0, 'active'],
    ['Average price', 0, 'active'],
    ['Current price', 0, 'active'],
    ['%', 0, 'active'],
    ['w/ credits', 0, 'active'],
    ['XIRR', 0, 'active'],
    ['Credits', 0, 'active'],
    ['Month', 0, 'active'],
    ['%', 1, 'active'],
    ['Credits', 1, 'active'],
    ['%', 2, 'active'],
    ['Realised gain/loss', 0, 'historic'],
    ['Sold price', 0, 'historic'],
  ] as const)('sorts_rows_by_the_%s_header_number_%s_ascending_and_marks_it_in_%s_scope', (label, index, scope) => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [LATER, EARLIER], rowPrices: [pricedAt(20), pricedAt(10)] })
    renderComponent(scope)
    expect(dataRowNames()).toEqual(['ZZZ11', 'AAA11'])

    fireEvent.click(within(header(label, index)).getByRole('button'))

    expect(dataRowNames()).toEqual(['AAA11', 'ZZZ11'])
    expect(header(label, index)).toHaveAttribute('aria-sort', 'ascending')
  })

  it('sorts_a_holding_with_no_credit_month_last_by_last_month_credits_whatever_its_stale_amount', () => {
    const neverCredited: PortfolioAssetSummaryItemDto = { ...EARLIER, assetName: 'MMM11', lastCreditMonth: null, lastMonthCredits: 999 }
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [LATER, EARLIER, neverCredited], rowPrices: [pricedAt(20), pricedAt(10), pricedAt(10)] })
    renderComponent()

    fireEvent.click(within(header('Credits', 0)).getByRole('button'))
    fireEvent.click(within(header('Credits', 0)).getByRole('button'))

    expect(dataRowNames()).toEqual(['ZZZ11', 'AAA11', 'MMM11'])
  })

  it('renders_dash_in_the_price_dependent_cells_of_a_failed_price_even_with_stored_figures', () => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({
      items: [{ ...ITEM_1, marketValue: 50, resultPercent: 5 }],
      rowPrices: [{ isLoading: false, currentPrice: 12, fetchFailed: true, isManual: false }],
    })
    renderComponent()

    const cells = within(screen.getAllByRole('row')[2]).getAllByRole('cell')
    const cell = (label: string) => cells.find((c) => c.textContent?.startsWith(`${label}:`))
    expect(cell('Current value')?.textContent).toBe('Current value:—')
    expect(cell('Current price')?.textContent).toBe('Current price:—')
    expect(cell('Profit %')?.textContent).toBe('Profit %:—')
    expect(cell('Profit % w/ credits')?.textContent).toBe('Profit % w/ credits:—')
  })

  it.each([
    ['still_loading', { isLoading: true, currentPrice: null, fetchFailed: false, isManual: true }],
    ['failed', { isLoading: false, currentPrice: null, fetchFailed: true, isManual: true }],
  ] as const)('does_not_render_the_manual_badge_for_a_manual_price_that_is_%s', (_, rowPrice) => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [{ ...ITEM_1, marketValue: 50 }], rowPrices: [rowPrice] })
    renderComponent()

    expect(screen.queryByText('(M)')).not.toBeInTheDocument()
  })

  it('shows_no_totals_without_holdings', () => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [], rowPrices: [] })
    renderComponent()

    expect(screen.queryByRole('rowheader', { name: /^Total/ })).not.toBeInTheDocument()
  })

  it.each([
    ['active', 'This portfolio has no holdings.'],
    ['historic', 'This portfolio has no closed holdings.'],
  ] as const)('says_the_%s_portfolio_has_no_holdings_instead_of_an_empty_table', (scope, message) => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [], rowPrices: [] })
    renderComponent(scope)

    expect(screen.getByText(message)).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    expect(screen.queryByText('Holdings')).not.toBeInTheDocument()
  })

  it.each([
    ['loading', { isLoading: true }],
    ['failed', { error: 'Unable to load portfolio assets.' }],
  ] as const)('shows_no_holdings_table_while_the_list_is_%s', (_, state) => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [IDLE_ROW_PRICE], ...state })
    renderComponent()

    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('shows_a_missing_first_investment_date_as_no_purchase', () => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [{ ...ITEM_1, firstInvestmentDate: null }], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent()

    expect(within(firstRowCell('First investment')).getByRole('img', { name: 'No purchase' })).toBeInTheDocument()
  })

  it('announces_the_current_value_total_once_when_calculating_and_once_when_done', () => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [{ ...ITEM_1, marketValue: 50 }, { ...ITEM_1, assetName: 'MXRF11', marketValue: 70 }], rowPrices: [pricedAt(10), LOADING_ROW_PRICE] })
    const { rerender } = renderComponent()
    const status = totalAnnouncement()

    expect(status).toHaveTextContent('Calculating the current value total.')

    setPortfolioMock({ items: [{ ...ITEM_1, marketValue: 50 }, { ...ITEM_1, assetName: 'MXRF11', marketValue: 70 }], rowPrices: [pricedAt(10), pricedAt(7)] })
    rerender(
      <SelectedNodeProvider scope="active">
        <PortfolioHoldingsTab />
      </SelectedNodeProvider>,
    )

    expect(status).toHaveTextContent(`Current value total ${formatN2(120)}.`)
  })

  it('announces_that_the_current_value_total_is_not_available_when_no_price_resolves', () => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [{ ...ITEM_1, marketValue: null }], rowPrices: [FAILED_ROW_PRICE] })
    renderComponent()

    expect(totalAnnouncement()).toHaveTextContent('Current value total not available.')
  })

  it('announces_no_total_for_a_portfolio_without_holdings', () => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [], rowPrices: [] })
    renderComponent()

    expect(totalAnnouncement()).toBeEmptyDOMElement()
  })

  it('does_not_say_the_portfolio_is_empty_while_it_lists_holdings', () => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [IDLE_ROW_PRICE] })
    renderComponent()

    expect(screen.getByRole('table', { name: 'Holdings, amounts in BRL' })).toBeInTheDocument()
    expect(screen.queryByText('This portfolio has no holdings.')).not.toBeInTheDocument()
  })

  it('says_nothing_while_the_total_is_unchanged_in_the_historic_scope', () => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [FAILED_ROW_PRICE] })
    renderComponent('historic')

    expect(totalAnnouncement()).toBeEmptyDOMElement()
  })

  it.each([
    ['reloading', { isLoading: true }],
    ['failing', { error: 'Network down' }],
  ] as const)('shows_no_table_while_%s_even_with_items_from_before', (_, state) => {
    setAggregatedMock({ summary: SUMMARY })
    setPortfolioMock({ items: [ITEM_1], rowPrices: [IDLE_ROW_PRICE], ...state })
    renderComponent()

    expect(screen.queryByRole('table', { name: 'Holdings, amounts in BRL' })).not.toBeInTheDocument()
  })
})
