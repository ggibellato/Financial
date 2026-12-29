import AsViewer from '../../test/AsViewer'
import { expectReadOnlyGrid } from '../../test/expectReadOnlyGrid'
import { act, fireEvent, screen, waitFor, within } from '@testing-library/react'
import React from 'react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AssetDetailsDto, AssetPriceSnapshotDto, SelectedNode } from '../../api/types'
import { confirmDelete as confirmDeleteOf, requestDelete as requestDeleteOf } from '../../test-utils/confirmDelete'
import { pinDate } from '../../test-utils/pinDate'
import { renderWithSelectedNode } from '../../test-utils/renderWithSelectedNode'
import PriceHistoryTab from '../PriceHistoryTab'
import { findErrorAlert } from '../../test-utils/errorAlert'
import { deferred, never } from '../../test-utils/deferred'
import { findDialog } from '../../test-utils/findDialog'
import { WithAppToaster } from '../../test/withAppToaster'
import { ApiError } from '../../api/apiError'
import { formatSignedN2, formatSignedPercentN2 } from '../../utils/formatters'

const { getAssetDetailsMock, setAssetPriceMock, deleteAssetPriceMock } = vi.hoisted(() => ({
  getAssetDetailsMock: vi.fn<FinancialApiClient['getAssetDetails']>(),
  setAssetPriceMock: vi.fn<FinancialApiClient['setAssetPrice']>(),
  deleteAssetPriceMock: vi.fn<FinancialApiClient['deleteAssetPrice']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAssetDetails: getAssetDetailsMock,
    setAssetPrice: setAssetPriceMock,
    deleteAssetPrice: deleteAssetPriceMock,
  } as Partial<FinancialApiClient>,
}))

type MockDotProps = {
  payload?: { kind: 'automatic' | 'manual' | 'buy' | 'sell'; date: string; value: number }
}

type MockDot = (props: Required<MockDotProps> & { key: string; cx: number; cy: number }) => React.ReactNode

function mockDots(children: React.ReactNode, points: Required<MockDotProps>['payload'][]) {
  const line = React.Children.toArray(children).find((child) => React.isValidElement<{ dot?: MockDot }>(child) && child.props.dot)
  const renderDot = (line as React.ReactElement<{ dot: MockDot }>).props.dot
  return points.map((payload, index) => (
    <g key={index} data-testid={`dot-${payload.kind}`}>
      {renderDot({ key: String(index), cx: 10, cy: 20, payload })}
    </g>
  ))
}

vi.mock('recharts', () => ({
  LineChart: ({ children, accessibilityLayer, data = [] }: { children: React.ReactNode; accessibilityLayer?: boolean; data?: Required<MockDotProps>['payload'][] }) => (
    <div data-testid="line-chart" data-accessibility-layer={String(accessibilityLayer)} data-points={String(data.length)}>
      {children}
      <svg>{mockDots(children, data)}</svg>
    </div>
  ),
  Line: () => null,
  XAxis: () => null,
  YAxis: () => null,
  CartesianGrid: () => null,
  Tooltip: ({
    content,
  }: {
    content?: React.ReactElement<{ active?: boolean; payload?: { payload: MockDotProps['payload'] }[] }>
  }) =>
    content ? (
      <div data-testid="chart-tooltip">
        {React.cloneElement(content, { active: false })}
        {React.cloneElement(content, { active: true, payload: [] })}
        {React.cloneElement(content, {
          active: true,
          payload: [{ payload: { kind: 'manual', date: '2024-01-02', value: 20.5 } }],
        })}
      </div>
    ) : null,
  Legend: ({ content: Content }: { content?: React.ComponentType }) => (Content ? <Content /> : null),
  DefaultLegendContent: ({ payload }: { payload?: { value?: string }[] }) => (
    <div data-testid="chart-legend">{payload?.map((entry) => entry.value).join(',')}</div>
  ),
  ResponsiveContainer: ({ children }: { children: React.ReactNode }) => (
    <div data-testid="responsive-container">{children}</div>
  ),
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

const MANUAL_ENTRY: AssetPriceSnapshotDto = {
  date: '2024-03-15T00:00:00',
  price: 120.5,
  isManual: true,
  currency: 'BRL',
  source: 'Manual',
  sourceReference: null,
  valuationMethod: 'MarketPrice',
  retrievedAt: '2024-03-15T00:00:00Z', netFlowsSincePrevious: null,
}

const AUTOMATIC_ENTRY: AssetPriceSnapshotDto = {
  date: '2024-01-10T00:00:00',
  price: 350.0,
  isManual: false,
  currency: 'BRL',
  source: 'Google',
  sourceReference: null,
  valuationMethod: 'MarketPrice',
  retrievedAt: '2024-01-10T00:00:00Z', netFlowsSincePrevious: null,
}

const ASSET_DETAILS: AssetDetailsDto = {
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
  transactions: [],
  credits: [],
  priceSnapshots: [],
  realisedGains: [],
  costBasisMethod: 'AverageCost',
  taxJurisdictions: [],
  realisedGainGross: null,
  netFlowsSinceBalance: null,
}

function detailsWith(...priceSnapshots: AssetPriceSnapshotDto[]): AssetDetailsDto {
  return { ...ASSET_DETAILS, priceSnapshots }
}

function buyOn(date: string): AssetDetailsDto['transactions'][number] {
  return {
    id: 'tx-1',
    date,
    type: 'Buy',
    quantity: 1,
    unitPrice: 110,
    fees: 0,
    withheld: 0,
    netCash: -110,
    currency: 'BRL',
    fxRateSnapshot: null,
    amount: null,
    balanceBefore: null,
    realisedGain: null,
  }
}

async function renderLoaded(...entries: AssetPriceSnapshotDto[]) {
  getAssetDetailsMock.mockResolvedValue(detailsWith(...entries))
  renderWithSelectedNode(<PriceHistoryTab />, ASSET_NODE)
  return screen.findByRole('table')
}

async function renderEmpty() {
  getAssetDetailsMock.mockResolvedValue(detailsWith())
  renderWithSelectedNode(<PriceHistoryTab />, ASSET_NODE)
  await screen.findByRole('button', { name: 'New price' })
}

const EARLIER_MANUAL_ENTRY: AssetPriceSnapshotDto = { ...MANUAL_ENTRY, date: '2024-02-10T00:00:00', price: 110 }
const MANUAL_NAME = 'price 15/03/2024'
const EARLIER_MANUAL_NAME = 'price 10/02/2024'
const requestDelete = (name: string) => requestDeleteOf(name, 'price')
const confirmDelete = (name: string) => confirmDeleteOf(name, 'price')
const rowButton = (name: string) => screen.getByRole('button', { name, hidden: true })

function dataRows(table: HTMLElement) {
  return within(table).getAllByRole('row').slice(1)
}

const priceInput = () => screen.getByRole('textbox', { name: /^Price/ })
const showAllTime = () => fireEvent.click(screen.getByRole('tab', { name: 'All time' }))

describe('PriceHistoryTab', () => {
  beforeEach(() => {
    pinDate('2026-08-20T12:00:00+01:00')
    sessionStorage.clear()
    getAssetDetailsMock.mockReset()
    setAssetPriceMock.mockReset()
    deleteAssetPriceMock.mockReset()
  })

  afterEach(() => {
    vi.restoreAllMocks()
    vi.unstubAllGlobals()
    vi.useRealTimers()
  })

  it('renders_loading_state', async () => {
    getAssetDetailsMock.mockReturnValue(never())
    renderWithSelectedNode(<PriceHistoryTab />, ASSET_NODE)
    expect(await screen.findByText('Loading…')).toBeInTheDocument()
  })

  it('renders_error_state_with_retry', async () => {
    getAssetDetailsMock.mockRejectedValueOnce(new Error('Network error'))
    getAssetDetailsMock.mockResolvedValue(detailsWith(MANUAL_ENTRY))
    renderWithSelectedNode(<PriceHistoryTab />, ASSET_NODE)

    expect(await screen.findByText('Network error')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByText('15/03/2024')).toBeInTheDocument()
    expect(screen.queryByText('Network error')).not.toBeInTheDocument()
    expect(getAssetDetailsMock).toHaveBeenCalledTimes(2)
  })

  it('requests_the_selected_asset_price_history', async () => {
    await renderLoaded(MANUAL_ENTRY)
    expect(getAssetDetailsMock).toHaveBeenCalledWith('XPI', 'Acoes', 'KLBN4', 'active')
  })

  it('renders_table_and_chart', async () => {
    await renderLoaded(MANUAL_ENTRY)
    showAllTime()
    expect(screen.getByRole('table', { name: 'Price history' })).toBeInTheDocument()
    expect(screen.getByRole('img', { name: 'Price over time (BRL)' })).toBeInTheDocument()
    expect(screen.getByTestId('responsive-container')).toBeInTheDocument()
  })

  it('shows_the_chart_empty_state_when_no_price_falls_in_the_chart_period', async () => {
    const table = await renderLoaded(MANUAL_ENTRY)

    expect(screen.getByText('No prices in this period.')).toBeInTheDocument()
    expect(screen.queryByRole('img', { name: /^Price over time/ })).not.toBeInTheDocument()
    expect(within(table).getByText('15/03/2024')).toBeInTheDocument()
  })

  it('plots_a_trade_in_the_period_even_with_no_price_in_it', async () => {
    getAssetDetailsMock.mockResolvedValue({
      ...detailsWith(MANUAL_ENTRY),
      transactions: [buyOn('2026-06-01T00:00:00')],
    })
    renderWithSelectedNode(<PriceHistoryTab />, ASSET_NODE)
    await screen.findByRole('table')

    expect(screen.getByTestId('line-chart')).toHaveAttribute('data-points', '1')
    expect(screen.queryByText('No prices in this period.')).not.toBeInTheDocument()
  })

  it('says_the_period_is_empty_when_the_only_trades_are_older_and_there_is_no_price', async () => {
    getAssetDetailsMock.mockResolvedValue({ ...detailsWith(), transactions: [buyOn('2020-06-01T00:00:00')] })
    renderWithSelectedNode(<PriceHistoryTab />, ASSET_NODE)

    expect(await screen.findByText('No prices in this period.')).toBeInTheDocument()
  })

  it('tells_automatic_manual_buy_and_sell_points_apart_by_shape_and_not_only_by_colour', async () => {
    getAssetDetailsMock.mockResolvedValue({
      ...detailsWith(MANUAL_ENTRY, AUTOMATIC_ENTRY),
      transactions: [buyOn('2024-01-05T00:00:00'), { ...buyOn('2024-02-05T00:00:00'), id: 'tx-2', type: 'Sell' }],
    })
    renderWithSelectedNode(<PriceHistoryTab />, ASSET_NODE)
    await screen.findByRole('table')
    showAllTime()

    const markerOf = (kind: string) => screen.getByTestId(`dot-${kind}`).firstElementChild
    expect(['automatic', 'manual', 'buy', 'sell'].map((kind) => markerOf(kind)?.tagName)).toEqual(['circle', 'rect', 'polygon', 'polygon'])
    expect(markerOf('buy')?.getAttribute('points')).not.toBe(markerOf('sell')?.getAttribute('points'))
  })

  it.each([
    ['400_pixels_in_a_wide_window', 1024, '400'],
    ['half_of_a_narrow_window', 600, '300'],
  ])('opens_the_price_grid_beside_the_chart_at_%s', async (_, windowWidth, gridWidth) => {
    vi.stubGlobal('innerWidth', windowWidth)

    await renderLoaded(MANUAL_ENTRY)

    expect(screen.getByRole('separator', { name: 'Resize panel' })).toHaveAttribute('aria-valuenow', gridWidth)
  })

  it('shows_the_chart_empty_state_when_there_is_no_price_at_all', async () => {
    await renderEmpty()
    showAllTime()

    expect(screen.getByText('The chart appears once there is a price.')).toBeInTheDocument()
    expect(screen.queryByTestId('line-chart')).not.toBeInTheDocument()
  })

  it('places_the_period_filter_in_the_chart_header_since_it_scopes_only_the_chart', async () => {
    await renderEmpty()

    const chartHeader = screen.getByText('Price over time (BRL)').parentElement as HTMLElement
    expect(within(chartHeader).getByRole('tablist', { name: 'Period' })).toBeInTheDocument()
  })

  it('renders_table_columns_date_price_source', async () => {
    await renderLoaded(MANUAL_ENTRY)
    expect(screen.getByText('Date')).toBeInTheDocument()
    expect(screen.getByText('Price (BRL)')).toBeInTheDocument()
    expect(screen.getByText('Source')).toBeInTheDocument()
  })

  it('renders_manual_source_label', async () => {
    const table = await renderLoaded(MANUAL_ENTRY)
    const sourceCell = within(dataRows(table)[0]).getByText('Manual').closest('td')
    expect(sourceCell).toHaveClass('price-history-tab__source--manual')
  })

  it('keeps_the_price_grid_at_the_full_panel_width', async () => {
    const table = await renderLoaded(MANUAL_ENTRY)
    expect(table).not.toHaveClass('data-table--fit-content')
  })

  it('pressing_enter_in_a_field_saves_the_price_without_leaving_the_page', async () => {
    setAssetPriceMock.mockReturnValue(never())
    await renderLoaded(AUTOMATIC_ENTRY)
    fireEvent.click(screen.getByRole('button', { name: 'New price' }))
    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2026-08-18' } })
    fireEvent.change(priceInput(), { target: { value: '125.75' } })

    const notPrevented = fireEvent.submit(priceInput().closest('form') as HTMLFormElement)

    expect(notPrevented).toBe(false)
    await waitFor(() => expect(setAssetPriceMock).toHaveBeenCalledWith(expect.objectContaining({ price: 125.75 })))
  })

  it('renders_named_provider_source_label', async () => {
    const table = await renderLoaded(AUTOMATIC_ENTRY)
    const sourceCell = within(dataRows(table)[0]).getByText('Google').closest('td')
    expect(sourceCell).toHaveClass('price-history-tab__source--automatic')
  })

  it('labels a CVM price CVM and shows its reference on hover', async () => {
    const cvmEntry: AssetPriceSnapshotDto = {
      ...AUTOMATIC_ENTRY,
      source: 'Cvm',
      sourceReference: 'CNPJ 11.222.333/0001-81 · competence 26/11/2026',
    }
    const table = await renderLoaded(cvmEntry)

    expect(within(dataRows(table)[0]).getByText('CVM')).toHaveAttribute('title', 'CNPJ 11.222.333/0001-81 · competence 26/11/2026')
  })

  it('edit_and_delete_buttons_shown_for_manual_entry', async () => {
    await renderLoaded(MANUAL_ENTRY)
    expect(screen.getByRole('button', { name: 'Edit price 15/03/2024' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Delete price 15/03/2024' })).toBeInTheDocument()
  })

  it('edit_and_delete_buttons_hidden_for_automatic_entry', async () => {
    await renderLoaded(AUTOMATIC_ENTRY)
    expect(screen.queryByRole('button', { name: /^Edit price\b/ })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^Delete price\b/ })).not.toBeInTheDocument()
  })

  it('shows_an_empty_state_instead_of_the_table_when_the_holding_has_no_prices', async () => {
    await renderEmpty()
    expect(screen.getByText('No prices yet — add the first price for this holding.')).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('form_is_hidden_until_new_price_is_clicked', async () => {
    await renderEmpty()
    expect(screen.queryByLabelText(/^Date/)).not.toBeInTheDocument()
    expect(screen.queryByRole('textbox', { name: /^Price/ })).not.toBeInTheDocument()
  })

  it('new_button_shows_blank_form_with_todays_date', async () => {
    await renderEmpty()
    fireEvent.click(screen.getByRole('button', { name: 'New price' }))

    expect(screen.getByLabelText(/^Date/)).toHaveValue('2026-08-20')
    expect(priceInput()).toHaveValue('')
    expect(screen.queryByRole('textbox', { name: /^Note/ })).not.toBeInTheDocument()
  })

  it('form_title_is_new_price_when_adding', async () => {
    await renderEmpty()
    fireEvent.click(screen.getByRole('button', { name: 'New price' }))

    expect(screen.getByRole('heading', { name: 'New price' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Add price' })).toBeInTheDocument()
  })

  it('edit_button_opens_form_populated_from_the_entry', async () => {
    await renderLoaded(MANUAL_ENTRY)
    fireEvent.click(screen.getByRole('button', { name: /^Edit price\b/ }))

    expect(screen.getByRole('heading', { name: 'Edit price' })).toBeInTheDocument()
    expect(screen.getByLabelText(/^Date/)).toHaveValue('2024-03-15')
    expect(priceInput()).toHaveValue('120.50')
    expect(screen.getByRole('button', { name: 'Save' })).toBeInTheDocument()
  })

  it('cancel_hides_the_form', async () => {
    await renderEmpty()
    fireEvent.click(screen.getByRole('button', { name: 'New price' }))
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(screen.queryByLabelText(/^Date/)).not.toBeInTheDocument()
  })

  it('editing_each_form_field_updates_its_displayed_value', async () => {
    await renderEmpty()
    fireEvent.click(screen.getByRole('button', { name: 'New price' }))

    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2024-05-01' } })
    expect(screen.getByLabelText(/^Date/)).toHaveValue('2024-05-01')

    fireEvent.change(priceInput(), { target: { value: '4.5' } })
    expect(priceInput()).toHaveValue('4.5')
  })

  it('saving_a_new_price_posts_the_payload_and_shows_the_new_row', async () => {
    const created: AssetPriceSnapshotDto = { ...MANUAL_ENTRY, date: '2026-08-18', price: 125.75 }
    const table = await renderLoaded(AUTOMATIC_ENTRY)
    fireEvent.click(screen.getByRole('tab', { name: 'All time' }))
    expect(screen.getByTestId('line-chart')).toHaveAttribute('data-points', '1')
    setAssetPriceMock.mockResolvedValue(detailsWith(created, AUTOMATIC_ENTRY))

    fireEvent.click(screen.getByRole('button', { name: 'New price' }))
    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2026-08-18' } })
    fireEvent.change(priceInput(), { target: { value: '125.75' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add price' }))

    expect(await within(table).findByText('18/08/2026')).toBeInTheDocument()
    expect(screen.getByTestId('line-chart')).toHaveAttribute('data-points', '2')
    expect(within(table).getByText('125.75')).toBeInTheDocument()
    expect(setAssetPriceMock).toHaveBeenCalledWith({
      brokerName: 'XPI',
      portfolioName: 'Acoes',
      assetName: 'KLBN4',
      date: '2026-08-18',
      price: 125.75,
      currency: null,
      sourceReference: null,
    })
    expect(screen.queryByLabelText(/^Date/)).not.toBeInTheDocument()
  })

  it('saving_an_edit_updates_the_row_price', async () => {
    const table = await renderLoaded(MANUAL_ENTRY)
    setAssetPriceMock.mockResolvedValue(detailsWith({ ...MANUAL_ENTRY, price: 130 }))

    fireEvent.click(screen.getByRole('button', { name: /^Edit price\b/ }))
    fireEvent.change(priceInput(), { target: { value: '130' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await within(table).findByText('130.00')).toBeInTheDocument()
    expect(within(table).queryByText('120.50')).not.toBeInTheDocument()
    expect(setAssetPriceMock).toHaveBeenCalledWith(expect.objectContaining({ date: '2024-03-15', price: 130 }))
  })

  it('save_button_disabled_while_saving', async () => {
    await renderEmpty()
    setAssetPriceMock.mockReturnValue(never())

    fireEvent.click(screen.getByRole('button', { name: 'New price' }))
    fireEvent.change(priceInput(), { target: { value: '50' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add price' }))

    expect(await screen.findByRole('button', { name: 'Saving…' })).toBeDisabled()
  })

  it('save_requires_a_date', async () => {
    await renderEmpty()
    fireEvent.click(screen.getByRole('button', { name: 'New price' }))
    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '' } })
    fireEvent.change(priceInput(), { target: { value: '50' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add price' }))

    expect(await screen.findByText('Date is required.')).toBeInTheDocument()
    expect(setAssetPriceMock).not.toHaveBeenCalled()
  })

  it('save_requires_a_positive_price', async () => {
    await renderEmpty()
    fireEvent.click(screen.getByRole('button', { name: 'New price' }))
    fireEvent.change(priceInput(), { target: { value: '0' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add price' }))

    expect(await screen.findByText('Price must be a positive number.')).toBeInTheDocument()
    expect(setAssetPriceMock).not.toHaveBeenCalled()
  })

  it('renders_save_error_below_form', async () => {
    await renderEmpty()
    setAssetPriceMock.mockRejectedValue(new Error('Failed'))

    fireEvent.click(screen.getByRole('button', { name: 'New price' }))
    fireEvent.change(priceInput(), { target: { value: '50' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add price' }))

    expect(await screen.findByText('Failed')).toBeInTheDocument()
    expect(priceInput()).toHaveValue('50')
  })

  it('delete_button_calls_the_api_and_removes_the_row_after_confirmation', async () => {
    const table = await renderLoaded(MANUAL_ENTRY, AUTOMATIC_ENTRY)
    deleteAssetPriceMock.mockResolvedValue(detailsWith(AUTOMATIC_ENTRY))

    const dialog = await requestDelete(MANUAL_NAME)
    expect(dialog).toHaveAccessibleDescription(`Delete the ${MANUAL_NAME}? This cannot be undone.`)
    fireEvent.click(within(dialog).getByRole('button', { name: 'Delete', hidden: true }))

    await waitFor(() => expect(within(table).queryByText('15/03/2024')).not.toBeInTheDocument())
    expect(within(table).getByText('10/01/2024')).toBeInTheDocument()
    expect(deleteAssetPriceMock).toHaveBeenCalledWith({
      brokerName: 'XPI',
      portfolioName: 'Acoes',
      assetName: 'KLBN4',
      date: '2024-03-15T00:00:00',
    })
  })

  it('delete_button_does_nothing_when_the_user_cancels', async () => {
    const table = await renderLoaded(MANUAL_ENTRY)

    const dialog = await requestDelete(MANUAL_NAME)
    fireEvent.click(within(dialog).getByRole('button', { name: 'Cancel', hidden: true }))

    await waitFor(() => expect(rowButton(`Delete ${MANUAL_NAME}`)).toHaveFocus())
    expect(deleteAssetPriceMock).not.toHaveBeenCalled()
    expect(within(table).getByText('15/03/2024')).toBeInTheDocument()
  })

  it('shows_the_row_as_deleting_and_keeps_focus_on_it_while_the_delete_is_in_progress', async () => {
    deleteAssetPriceMock.mockReturnValue(never())
    await renderLoaded(MANUAL_ENTRY, EARLIER_MANUAL_ENTRY)

    await confirmDelete(MANUAL_NAME)

    await waitFor(() => expect(rowButton(`Deleting ${MANUAL_NAME}`)).toHaveFocus())
    expect(rowButton(`Deleting ${MANUAL_NAME}`)).toHaveAttribute('aria-disabled', 'true')
  })

  it('blocks_a_second_delete_while_one_is_in_progress', async () => {
    deleteAssetPriceMock.mockReturnValue(never())
    await renderLoaded(MANUAL_ENTRY, EARLIER_MANUAL_ENTRY)
    await confirmDelete(MANUAL_NAME)

    const blocked = await screen.findByRole('button', { name: `Delete ${EARLIER_MANUAL_NAME}`, hidden: true })
    await waitFor(() => expect(blocked).toHaveAttribute('aria-disabled', 'true'))
    fireEvent.click(blocked)
    expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument()

    expect(deleteAssetPriceMock).toHaveBeenCalledOnce()
  })

  it('moves_focus_to_the_next_row_delete_after_a_delete', async () => {
    deleteAssetPriceMock.mockResolvedValue(detailsWith(EARLIER_MANUAL_ENTRY))
    await renderLoaded(MANUAL_ENTRY, EARLIER_MANUAL_ENTRY)

    await confirmDelete(MANUAL_NAME)

    await waitFor(() => expect(rowButton(`Delete ${EARLIER_MANUAL_NAME}`)).toHaveFocus())
  })

  it('moves_focus_to_new_price_and_shows_the_empty_state_after_deleting_the_only_row', async () => {
    deleteAssetPriceMock.mockResolvedValue(detailsWith())
    await renderLoaded(MANUAL_ENTRY)

    await confirmDelete(MANUAL_NAME)

    await waitFor(() => expect(screen.getByRole('button', { name: 'New price' })).toHaveFocus())
    expect(screen.getByText(/^No prices yet/)).toBeInTheDocument()
  })

  it('closes_the_edit_form_when_the_price_being_edited_is_deleted', async () => {
    deleteAssetPriceMock.mockResolvedValue(detailsWith(EARLIER_MANUAL_ENTRY))
    await renderLoaded(MANUAL_ENTRY, EARLIER_MANUAL_ENTRY)
    fireEvent.click(rowButton(`Edit ${MANUAL_NAME}`))
    await screen.findByRole('heading', { name: 'Edit price' })

    await confirmDelete(MANUAL_NAME)

    await waitFor(() => expect(screen.queryByRole('heading', { name: 'Edit price', hidden: true })).not.toBeInTheDocument())
  })

  it('announces_a_failed_delete_and_moves_focus_to_it', async () => {
    deleteAssetPriceMock.mockRejectedValue(new Error('Failed to delete'))
    const table = await renderLoaded(MANUAL_ENTRY)

    await confirmDelete(MANUAL_NAME)

    const alert = await findErrorAlert({ hidden: true })
    expect(alert).toHaveTextContent('Failed to delete')
    await waitFor(() => expect(alert).toHaveFocus())
    expect(within(table).getByText('15/03/2024')).toBeInTheDocument()
  })

  it('clicking_filter_selects_that_tab', async () => {
    await renderEmpty()
    fireEvent.click(screen.getByRole('tab', { name: 'Last 3 months' }))

    expect(screen.getByRole('tab', { name: 'Last 3 months' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('tab', { name: 'Last 12 months' })).toHaveAttribute('aria-selected', 'false')
  })

  it('renders_chart_legend_for_all_four_series', async () => {
    await renderLoaded(MANUAL_ENTRY)
    showAllTime()
    expect(screen.getByTestId('chart-legend')).toHaveTextContent('Automatic,Manual,Buy,Sell')
  })

  it('clicking_price_header_sorts_rows_ascending_then_descending', async () => {
    const table = await renderLoaded(MANUAL_ENTRY, AUTOMATIC_ENTRY)

    fireEvent.click(screen.getByRole('button', { name: 'Price (BRL)' }))
    let rows = dataRows(table)
    expect(within(rows[0]).getByText('120.50')).toBeInTheDocument()
    expect(within(rows[1]).getByText('350.00')).toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: 'Price (BRL)' }))
    rows = dataRows(table)
    expect(within(rows[0]).getByText('350.00')).toBeInTheDocument()
    expect(within(rows[1]).getByText('120.50')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Price (BRL)' }).closest('th')).toHaveAttribute('aria-sort', 'descending')
  })

  it('defaults_to_sorting_by_date_descending_with_the_header_showing_the_active_sort', async () => {
    const table = await renderLoaded(AUTOMATIC_ENTRY, MANUAL_ENTRY)
    const dateHeaderButton = within(table).getByRole('button', { name: 'Date' })
    const dateHeader = dateHeaderButton.closest('th')

    expect(dateHeader).toHaveAttribute('aria-sort', 'descending')
    let rows = dataRows(table)
    expect(within(rows[0]).getByText('15/03/2024')).toBeInTheDocument()
    expect(within(rows[1]).getByText('10/01/2024')).toBeInTheDocument()

    fireEvent.click(dateHeaderButton)
    expect(dateHeader).toHaveAttribute('aria-sort', 'none')

    fireEvent.click(dateHeaderButton)
    expect(dateHeader).toHaveAttribute('aria-sort', 'ascending')
    rows = dataRows(table)
    expect(within(rows[0]).getByText('10/01/2024')).toBeInTheDocument()
    expect(within(rows[1]).getByText('15/03/2024')).toBeInTheDocument()

    fireEvent.click(dateHeaderButton)
    expect(dateHeader).toHaveAttribute('aria-sort', 'descending')
  })

  it('clicking_source_header_sorts_rows_by_source', async () => {
    const table = await renderLoaded(MANUAL_ENTRY, AUTOMATIC_ENTRY)
    fireEvent.click(screen.getByRole('button', { name: 'Source' }))

    const rows = dataRows(table)
    expect(rows).toHaveLength(2)
    expect(within(rows[0]).getByText('Google')).toBeInTheDocument()
    expect(within(rows[1]).getByText('Manual')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Source' }).closest('th')).toHaveAttribute('aria-sort', 'ascending')
  })

  it('keeps_the_recharts_keyboard_layer_off_so_the_chart_image_holds_no_focus_stop', async () => {
    await renderLoaded(MANUAL_ENTRY)
    showAllTime()

    expect(screen.getByTestId('line-chart')).toHaveAttribute('data-accessibility-layer', 'false')
  })

  it('shows_the_hovered_points_kind_date_and_price_in_the_chart_tooltip', async () => {
    await renderLoaded(MANUAL_ENTRY)
    showAllTime()

    expect(screen.getByTestId('chart-tooltip').textContent).toBe('Manual2024-01-0220.50')
  })
})

describe('PriceHistoryTab for a balance-tracked holding', () => {
  const BALANCE_NODE: SelectedNode = { ...ASSET_NODE, isTrackedByBalance: true }
  const DEPOSIT = { ...buyOn('2026-06-01T00:00:00'), type: 'Deposit', quantity: 0, unitPrice: 0, netCash: -11000, amount: 11000 }
  const LATEST: AssetPriceSnapshotDto = {
    ...MANUAL_ENTRY,
    date: '2026-08-01',
    price: 12000,
    source: 'ProviderValuation',
    sourceReference: 'XP app 01/08 with a long note that does not fit',
    valuationMethod: 'ProviderValue',
    netFlowsSincePrevious: 0,
  }
  const OLDEST: AssetPriceSnapshotDto = { ...LATEST, date: '2026-07-01', price: 11550, sourceReference: null, netFlowsSincePrevious: null }

  function balanceDetails(...priceSnapshots: AssetPriceSnapshotDto[]): AssetDetailsDto {
    return { ...ASSET_DETAILS, valuationMethod: 'ProviderValue', isTrackedByBalance: true, transactions: [DEPOSIT], priceSnapshots }
  }

  async function renderBalance(...entries: AssetPriceSnapshotDto[]) {
    getAssetDetailsMock.mockResolvedValue(balanceDetails(...entries))
    renderWithSelectedNode(
      <WithAppToaster>
        <PriceHistoryTab />
      </WithAppToaster>,
      BALANCE_NODE,
    )
    await screen.findAllByRole('button', { name: 'Add balance' })
  }

  const shownMonths = () =>
    dataRows(screen.getByRole('table', { name: 'Balance history' })).map((row) => Number(/\d\d\/(\d\d)\/2026/.exec(row.textContent ?? '')?.[1]))

  const balanceInput = () => screen.getByRole('textbox', { name: /^Balance/ })
  const toolbarAdd = () => screen.getAllByRole('button', { name: 'Add balance' })[0]

  function openNewBalance(date: string, value: string, note = '') {
    fireEvent.click(toolbarAdd())
    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: date } })
    fireEvent.change(balanceInput(), { target: { value } })
    if (note) fireEvent.change(screen.getByRole('textbox', { name: /^Note/ }), { target: { value: note } })
  }

  const submit = () => {
    const button = within(screen.getByRole('heading', { name: /balance$/ }).parentElement as HTMLElement).getByRole('button', {
      name: /^(Add balance|Save)$/,
    })
    button.focus()
    fireEvent.click(button)
  }

  beforeEach(() => {
    pinDate('2026-08-20T12:00:00+01:00')
    sessionStorage.clear()
    getAssetDetailsMock.mockReset()
    setAssetPriceMock.mockReset()
    deleteAssetPriceMock.mockReset()
  })

  afterEach(() => {
    vi.restoreAllMocks()
    vi.useRealTimers()
  })

  it('[AC P69-F03-balance-entries-01] shows Add balance and the balance form with a Note field', async () => {
    await renderBalance(LATEST)

    fireEvent.click(toolbarAdd())

    expect(screen.getByRole('heading', { name: 'New balance' })).toBeInTheDocument()
    expect(balanceInput()).toBeInTheDocument()
    expect(screen.getByRole('textbox', { name: /^Note/ })).toHaveAttribute('maxlength', '100')
    expect(screen.getByText('For example, XP app 01/11.')).toBeInTheDocument()
    expect(screen.getByLabelText(/^Date/)).toHaveValue('2026-08-20')
    expect(screen.getByTestId('chart-legend')).toBeInTheDocument()
    expect(screen.getByRole('img', { name: /^Balance over time/ })).toBeInTheDocument()
  })

  it('[AC P69-F03-balance-entries-04] shows the change columns right-aligned, newest first', async () => {
    await renderBalance(OLDEST, LATEST)
    const table = screen.getByRole('table', { name: 'Balance history' })

    const headers = within(table).getAllByRole('columnheader').map((header) => header.textContent)
    expect(headers.slice(0, 6)).toEqual(['Date', 'Balance (BRL)', 'Change', 'Change %', 'Net deposits/withdrawals', 'Note'])
    expect(within(table).queryByText('Source')).not.toBeInTheDocument()

    const [newest, oldest] = dataRows(table)
    const newestCells = within(newest).getAllByRole('cell')
    expect(newestCells[0]).toHaveTextContent('01/08/2026')
    expect(newestCells[2]).toHaveTextContent(formatSignedN2(450))
    expect(newestCells[3]).toHaveTextContent(formatSignedPercentN2((450 / 11550) * 100))
    expect(newestCells[4]).toHaveTextContent(formatSignedN2(0))
    newestCells.slice(1, 5).forEach((cell) => expect(cell).toHaveClass('data-table__col--numeric'))

    const oldestCells = within(oldest).getAllByRole('cell')
    expect(oldestCells[2]).toHaveTextContent('—')
    expect(oldestCells[3]).toHaveTextContent('—')
    expect(oldestCells[4]).toHaveTextContent('—')
  })

  it('plots only the balances, with no buy or sell markers, in a chart above the grid', async () => {
    await renderBalance(OLDEST, LATEST)

    const chart = screen.getByTestId('line-chart')
    expect(chart).toHaveAttribute('data-points', '2')
    expect(screen.getByTestId('chart-legend')).toHaveTextContent(/^Automatic,Manual$/)
    expect(chart.compareDocumentPosition(screen.getByRole('table', { name: 'Balance history' }))).toBe(
      Node.DOCUMENT_POSITION_FOLLOWING,
    )
  })

  it('fits the balance grid to its content under a compact chart, in one scrolling page', async () => {
    await renderBalance(OLDEST, LATEST)

    const table = screen.getByRole('table', { name: 'Balance history' })
    expect(table).toHaveClass('data-table--fit-content')
    expect(table.closest('.price-history-tab__left')).toHaveClass('price-history-tab__left--stacked')
    expect(table.closest('.price-history-tab')).toHaveClass('price-history-tab--stacked')
    expect(screen.getByRole('img', { name: /^Balance over time/ }).closest('.price-history-tab__chart-panel')).toHaveClass(
      'price-history-tab__chart-panel--compact',
    )
    expect(screen.queryByRole('separator', { name: 'Resize panel' })).not.toBeInTheDocument()
  })

  describe('sorting', () => {
    const balanceIn = (month: number, price: number, netFlowsSincePrevious: number | null, sourceReference: string): AssetPriceSnapshotDto => ({
      ...LATEST,
      date: `2026-0${month}-01`,
      price,
      netFlowsSincePrevious,
      sourceReference,
    })
    const MAY = balanceIn(5, 100, null, 'b')
    const JUNE = balanceIn(6, 300, 30, 'd')
    const JULY = balanceIn(7, 600, 10, 'c')
    const AUGUST = balanceIn(8, 1500, 50, 'a')

    it.each([
      ['Change', [6, 7, 8, 5]],
      ['Change %', [7, 8, 6, 5]],
      ['Net deposits/withdrawals', [7, 6, 8, 5]],
      ['Note', [8, 5, 7, 6]],
    ])('sorts the balances by %s', async (header, months) => {
      await renderBalance(AUGUST, JULY, JUNE, MAY)

      fireEvent.click(screen.getByRole('button', { name: header }))

      expect(shownMonths()).toEqual(months)
      expect(screen.getByRole('columnheader', { name: header })).toHaveAttribute('aria-sort', 'ascending')
    })

    it('works out and sorts by the change of a balance saved in this visit', async () => {
      await renderBalance(JULY, JUNE, MAY)
      setAssetPriceMock.mockResolvedValue(balanceDetails(AUGUST, JULY, JUNE, MAY))
      openNewBalance('2026-08-01', '1500')
      submit()

      const table = screen.getByRole('table', { name: 'Balance history' })
      await waitFor(() => expect(dataRows(table)).toHaveLength(4))
      expect(within(dataRows(table)[0]).getAllByRole('cell')[2]).toHaveTextContent('+900.00')

      fireEvent.click(screen.getByRole('button', { name: 'Change %' }))
      expect(shownMonths()).toEqual([7, 8, 6, 5])
    })
  })

  it('opens a balance holding newest first even after a price holding was sorted by Source', async () => {
    getAssetDetailsMock.mockResolvedValueOnce(detailsWith(MANUAL_ENTRY, AUTOMATIC_ENTRY))
    const { setNode } = renderWithSelectedNode(<PriceHistoryTab />, ASSET_NODE)
    fireEvent.click(await screen.findByRole('button', { name: 'Source' }))

    getAssetDetailsMock.mockResolvedValue(balanceDetails(OLDEST, LATEST))
    await act(async () => setNode({ ...BALANCE_NODE, assetName: 'Other' }))

    const table = await screen.findByRole('table', { name: 'Balance history' })
    const [first, second] = dataRows(table)
    expect(within(first).getAllByRole('cell')[0]).toHaveTextContent('01/08/2026')
    expect(within(second).getAllByRole('cell')[0]).toHaveTextContent('01/07/2026')
  })

  it('shows the note truncated and reachable by keyboard', async () => {
    await renderBalance(LATEST)

    const note = screen.getByText(LATEST.sourceReference as string)
    expect(note).toHaveClass('truncated-text')
    expect(note).toHaveAttribute('tabindex', '0')
  })

  it('moves focus to the Date field when the form opens and back to Add balance when it closes', async () => {
    await renderBalance(LATEST)

    fireEvent.click(toolbarAdd())
    expect(screen.getByLabelText(/^Date/)).toHaveFocus()

    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    await waitFor(() => expect(toolbarAdd()).toHaveFocus())
  })

  it('leaves focus where the user moved it while the save was running', async () => {
    const saving = deferred<AssetDetailsDto>()
    setAssetPriceMock.mockReturnValue(saving.promise)
    await renderBalance(LATEST)
    openNewBalance('2026-08-10', '12100')
    submit()
    const noteHeader = screen.getByRole('button', { name: 'Note' })
    noteHeader.focus()

    await act(async () => saving.resolve(balanceDetails(LATEST)))

    expect(screen.queryByRole('heading', { name: 'New balance' })).not.toBeInTheDocument()
    expect(noteHeader).toHaveFocus()
  })

  it('asks Discard changes? before Edit or Add balance replaces a dirty form', async () => {
    await renderBalance(LATEST, OLDEST)
    openNewBalance('2026-08-10', '100')

    fireEvent.click(screen.getByRole('button', { name: 'Edit balance 01/07/2026' }))
    const dialog = await findDialog('Discard unsaved changes?')
    expect(screen.getByRole('heading', { name: 'New balance' })).toBeInTheDocument()

    fireEvent.click(within(dialog).getByRole('button', { name: 'Discard', hidden: true }))

    expect(await screen.findByRole('heading', { name: 'Edit balance' })).toBeInTheDocument()
    expect(balanceInput()).toHaveValue('11,550.00')
  })

  it('offers Edit and Delete on a balance entry', async () => {
    await renderBalance(LATEST)

    expect(screen.getByRole('button', { name: 'Edit balance 01/08/2026' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Delete balance 01/08/2026' })).toBeInTheDocument()
  })

  it('[AC P69-F03-balance-entries-05] shows the empty state with Add balance', async () => {
    await renderBalance()

    expect(screen.getByText("No balance recorded yet. Add the balance XP shows to see this holding's value.")).toBeInTheDocument()
    expect(screen.getByText('The chart appears once there is a balance.')).toBeInTheDocument()
    const buttons = screen.getAllByRole('button', { name: 'Add balance' })
    expect(buttons).toHaveLength(1)

    fireEvent.click(buttons[0])

    expect(screen.getByRole('heading', { name: 'New balance' })).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('[AC P69-F03-balance-entries-03] asks before replacing a balance on an existing date', async () => {
    await renderBalance(LATEST)
    setAssetPriceMock.mockResolvedValue(balanceDetails({ ...LATEST, price: 13000 }))
    openNewBalance('2026-08-01', '13000', 'second reading')

    submit()
    let dialog = await findDialog('Replace balance')
    expect(dialog).toHaveAccessibleDescription('A balance for 01/08/2026 already exists. Replace it?')

    fireEvent.click(within(dialog).getByRole('button', { name: 'Cancel', hidden: true }))
    await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
    expect(balanceInput()).toHaveValue('13000')
    expect(setAssetPriceMock).not.toHaveBeenCalled()

    submit()
    dialog = await findDialog('Replace balance')
    fireEvent.click(within(dialog).getByRole('button', { name: 'Replace', hidden: true }))

    await waitFor(() =>
      expect(setAssetPriceMock).toHaveBeenCalledWith(expect.objectContaining({ date: '2026-08-01', price: 13000, sourceReference: 'second reading' })),
    )
  })

  it('shows Balance saved after saving', async () => {
    await renderBalance(LATEST)
    setAssetPriceMock.mockResolvedValue(balanceDetails(LATEST, OLDEST))
    openNewBalance('2026-07-01', '11550')

    submit()

    expect(await screen.findByText('Balance saved')).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'New balance' })).not.toBeInTheDocument()
  })

  it('asks Discard changes? when cancelling a dirty form, and closes a clean one at once', async () => {
    await renderBalance(LATEST)

    fireEvent.click(toolbarAdd())
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(screen.queryByRole('heading', { name: 'New balance' })).not.toBeInTheDocument()
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()

    openNewBalance('2026-08-10', '100')
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    const dialog = await findDialog('Discard unsaved changes?')

    fireEvent.click(within(dialog).getByRole('button', { name: 'Keep editing', hidden: true }))
    await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
    expect(balanceInput()).toHaveValue('100')

    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    fireEvent.click(within(await findDialog('Discard unsaved changes?')).getByRole('button', { name: 'Discard', hidden: true }))
    await waitFor(() => expect(screen.queryByRole('heading', { name: 'New balance' })).not.toBeInTheDocument())
  })

  it('[AC P69-F03-balance-entries-08] rejects a negative balance and a future date and focuses the first invalid field', async () => {
    await renderBalance(LATEST)
    openNewBalance('2026-08-21', '-1')

    submit()

    expect(await screen.findByText("Date can't be in the future.")).toBeInTheDocument()
    expect(screen.getByText('Enter a balance of 0 or more.')).toBeInTheDocument()
    expect(screen.getByLabelText(/^Date/)).toHaveFocus()
    expect(setAssetPriceMock).not.toHaveBeenCalled()

    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2026-08-10' } })
    submit()

    await waitFor(() => expect(balanceInput()).toHaveFocus())
  })

  it('[AC P69-F03-balance-entries-09] keeps the input on a 503', async () => {
    await renderBalance(LATEST)
    setAssetPriceMock.mockRejectedValue(new ApiError('Storage is unavailable', 503))
    openNewBalance('2026-08-10', '12100', 'XP app 10/08')

    submit()

    expect(await screen.findByText("Couldn't save the balance. Try again.")).toBeInTheDocument()
    expect(balanceInput()).toHaveValue('12100')
    expect(screen.getByRole('textbox', { name: /^Note/ })).toHaveValue('XP app 10/08')
  })

  it('warns when deleting the only balance of a holding with transactions', async () => {
    await renderBalance(LATEST)

    const dialog = await requestDeleteOf('balance 01/08/2026', 'balance')

    expect(dialog).toHaveAccessibleDescription(
      'Delete the balance of 01/08/2026? This holding will have no current value until you add a balance. This cannot be undone.',
    )
  })

  it('does not warn when other balances remain', async () => {
    await renderBalance(LATEST, OLDEST)

    const dialog = await requestDeleteOf('balance 01/08/2026', 'balance')

    expect(dialog).toHaveAccessibleDescription('Delete the balance of 01/08/2026? This cannot be undone.')
  })
})

describe('PriceHistoryTab as a viewer', () => {
  const renderForViewer = (node: SelectedNode, details: AssetDetailsDto) => {
    getAssetDetailsMock.mockResolvedValue(details)
    renderWithSelectedNode(
      <AsViewer>
        <PriceHistoryTab />
      </AsViewer>,
      node,
    )
  }

  it('[AC P79-F03-read-only-screens-02] shows the prices with nothing to add or change', async () => {
    renderForViewer(ASSET_NODE, detailsWith(MANUAL_ENTRY))

    expectReadOnlyGrid(await screen.findByRole('table', { name: 'Price history' }))
    expect(screen.queryByRole('button', { name: /new price|edit|delete/i })).not.toBeInTheDocument()
  })

  it.each([
    ['No prices yet.', ASSET_NODE, detailsWith()],
    ['No balance recorded yet.', { ...ASSET_NODE, isTrackedByBalance: true }, { ...detailsWith(), isTrackedByBalance: true }],
  ])('[AC P79-F03-read-only-screens-02] says only "%s" when there is nothing', async (text, node, details) => {
    renderForViewer(node, details)

    expect(await screen.findByText(text)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /new price|add balance/i })).not.toBeInTheDocument()
  })
})
