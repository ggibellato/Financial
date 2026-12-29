import AsViewer from '../../test/AsViewer'
import { expectReadOnlyGrid } from '../../test/expectReadOnlyGrid'
import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import React from 'react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AssetDetailsDto, CreditDto, SelectedNode } from '../../api/types'
import { confirmDelete as confirmDeleteOf, requestDelete as requestDeleteOf } from '../../test-utils/confirmDelete'
import { pinDate } from '../../test-utils/pinDate'
import { renderWithSelectedNode } from '../../test-utils/renderWithSelectedNode'
import CreditsTab from '../CreditsTab'
import { formatN2 } from '../../utils/formatters'
import { findErrorAlert } from '../../test-utils/errorAlert'
import { never } from '../../test-utils/deferred'
import { findDialog, queryDialog } from '../../test-utils/findDialog'

const { getAssetDetailsMock, getCreditsByBrokerMock, addCreditMock, updateCreditMock, deleteCreditMock } = vi.hoisted(() => ({
  getAssetDetailsMock: vi.fn<FinancialApiClient['getAssetDetails']>(),
  getCreditsByBrokerMock: vi.fn<FinancialApiClient['getCreditsByBroker']>(),
  addCreditMock: vi.fn<FinancialApiClient['addCredit']>(),
  updateCreditMock: vi.fn<FinancialApiClient['updateCredit']>(),
  deleteCreditMock: vi.fn<FinancialApiClient['deleteCredit']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAssetDetails: getAssetDetailsMock,
    getCreditsByBroker: getCreditsByBrokerMock,
    addCredit: addCreditMock,
    updateCredit: updateCreditMock,
    deleteCredit: deleteCreditMock,
  } as Partial<FinancialApiClient>,
}))

vi.mock('recharts', () => ({
  BarChart: ({ children, accessibilityLayer }: { children: React.ReactNode; accessibilityLayer?: boolean }) => (
    <div data-testid="bar-chart" data-accessibility-layer={String(accessibilityLayer)}>
      {children}
    </div>
  ),
  Bar: ({
    name,
    dataKey,
    children,
  }: {
    name?: string
    dataKey: BucketReader | string
    children?: React.ReactNode
  }) => (
    <div
      data-testid="bar"
      data-name={name}
      data-own={typeof dataKey === 'function' ? String(dataKey(bucketWith(name))) : dataKey}
      data-other={typeof dataKey === 'function' ? String(dataKey(bucketWith(undefined))) : dataKey}
    >
      {children}
    </div>
  ),
  LineChart: ({ children, accessibilityLayer }: { children: React.ReactNode; accessibilityLayer?: boolean }) => (
    <div data-testid="line-chart" data-accessibility-layer={String(accessibilityLayer)}>
      {children}
    </div>
  ),
  Line: ({ name, dataKey }: { name?: string; dataKey: BucketReader | string }) => (
    <div
      data-testid="line"
      data-name={name}
      data-own={typeof dataKey === 'function' ? String(dataKey(bucketWith(name))) : dataKey}
    />
  ),
  XAxis: () => null,
  YAxis: () => null,
  CartesianGrid: () => null,
  Tooltip: ({ formatter }: { formatter: (value: unknown) => unknown }) => (
    <div data-testid="tooltip" data-number={String(formatter(12.5))} data-text={String(formatter('n/a'))} />
  ),
  Legend: () => null,
  ResponsiveContainer: ({ children }: { children: React.ReactNode }) => (
    <div data-testid="responsive-container">{children}</div>
  ),
  LabelList: () => null,
}))

type BucketReader = (bucket: { byType: Record<string, number> }) => number

function bucketWith(type: string | undefined) {
  return { byType: type ? { [type]: 7 } : {} }
}

const ASSET_NODE: SelectedNode = {
  nodeType: 'Asset',
  brokerName: 'XPI',
  portfolioName: 'Acoes',
  assetName: 'KLBN4',
}

const BROKER_NODE: SelectedNode = { nodeType: 'Broker', brokerName: 'XPI' }

const NO_DIVIDEND_ATTRIBUTION = {
  sharesForDividend: null,
  attributedShares: null,
  averageCostPerShare: null,
  investedAmount: null,
  priceOnDate: null,
  marketValueOnDate: null,
  yieldOnInvested: null,
  yieldOnMarket: null,
}

const CREDIT_DIVIDEND: CreditDto = {
  id: 'aaa',
  date: '2024-03-15T00:00:00',
  type: 'Dividend',
  value: 120.5,
  withheld: 0,
  intermediationFee: 0,
  netAmount: 120.5,
  currency: 'GBP',
  fxRateSnapshot: null,
  ...NO_DIVIDEND_ATTRIBUTION,
}

const CREDIT_SECURITIES_LENDING_INCOME: CreditDto = {
  id: 'bbb',
  date: '2024-01-10T00:00:00',
  type: 'SecuritiesLendingIncome',
  value: 350.0,
  withheld: 0,
  intermediationFee: 0,
  netAmount: 350.0,
  currency: 'GBP',
  fxRateSnapshot: null,
  ...NO_DIVIDEND_ATTRIBUTION,
}

const CREDIT_JCP: CreditDto = {
  id: 'ccc',
  date: '2024-02-20T00:00:00',
  type: 'JCP',
  value: 75.0,
  withheld: 0,
  intermediationFee: 0,
  netAmount: 75.0,
  currency: 'GBP',
  fxRateSnapshot: null,
  ...NO_DIVIDEND_ATTRIBUTION,
}

function assetDetails(credits: CreditDto[]): AssetDetailsDto {
  return { credits } as AssetDetailsDto
}

async function renderAssetTab(credits: CreditDto[] = []) {
  getAssetDetailsMock.mockResolvedValue(assetDetails(credits))
  const result = renderWithSelectedNode(<CreditsTab />, ASSET_NODE)
  await screen.findByRole('button', { name: 'New credit' })
  return result
}

async function renderBrokerTab(credits: CreditDto[] = []) {
  getCreditsByBrokerMock.mockResolvedValue(credits)
  const result = renderWithSelectedNode(<CreditsTab />, BROKER_NODE)
  await screen.findByTestId('responsive-container')
  return result
}

async function creditTotalRows() {
  const table = await screen.findByRole('table', { name: 'Credit total' })
  return within(table).getAllByRole('row').map((row) => row.textContent)
}

async function openNewForm() {
  fireEvent.click(await screen.findByRole('button', { name: 'New credit' }))
  await screen.findByRole('heading', { name: 'New credit' })
}

const DIVIDEND_NAME = 'credit Dividend £120.50, 15/03/2024'
const JCP_NAME = 'credit JCP £75.00, 20/02/2024'
const requestDelete = (name: string) => requestDeleteOf(name, 'credit')
const confirmDelete = (name: string) => confirmDeleteOf(name, 'credit')
const rowButton = (name: string) => screen.getByRole('button', { name, hidden: true })

function dataRows() {
  return within(screen.getByRole('table')).getAllByRole('row').slice(1)
}

describe('CreditsTab', () => {
  beforeEach(() => {
    pinDate('2024-06-01T12:00:00+01:00')
    sessionStorage.clear()
    getAssetDetailsMock.mockReset()
    getCreditsByBrokerMock.mockReset()
    addCreditMock.mockReset()
    updateCreditMock.mockReset()
    deleteCreditMock.mockReset()
  })

  afterEach(() => {
    vi.restoreAllMocks()
    vi.useRealTimers()
  })

  it('renders_loading_state', () => {
    getAssetDetailsMock.mockReturnValue(never())
    renderWithSelectedNode(<CreditsTab />, ASSET_NODE)
    expect(screen.getByText('Loading…')).toBeInTheDocument()
  })

  it('renders_error_state_with_retry', async () => {
    getAssetDetailsMock.mockRejectedValueOnce(new Error('Network error'))
    getAssetDetailsMock.mockResolvedValueOnce(assetDetails([CREDIT_DIVIDEND]))
    renderWithSelectedNode(<CreditsTab />, ASSET_NODE)

    expect(await screen.findByText('Network error')).toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('table')).toBeInTheDocument()
    expect(screen.queryByText('Network error')).not.toBeInTheDocument()
    expect(getAssetDetailsMock).toHaveBeenCalledTimes(2)
  })

  it('renders_chart_only_for_broker_node', async () => {
    await renderBrokerTab([CREDIT_DIVIDEND])
    expect(screen.getByTestId('responsive-container')).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'New credit' })).not.toBeInTheDocument()
  })

  it('renders_chart_above_the_grid_for_asset_node_matching_transactions_tab_layout', async () => {
    const { container } = await renderAssetTab([CREDIT_DIVIDEND])
    const chartPanel = container.querySelector('.credits-tab__chart-panel')
    const table = screen.getByRole('table')
    expect(chartPanel).toBeInTheDocument()
    expect(chartPanel?.compareDocumentPosition(table) ?? 0).toBeGreaterThanOrEqual(Node.DOCUMENT_POSITION_FOLLOWING)
    expect(chartPanel).toHaveClass('credits-tab__chart-panel--compact')
  })

  it('renders_table_columns_date_type_value', async () => {
    await renderAssetTab([CREDIT_DIVIDEND])
    expect(screen.getByText('Date')).toBeInTheDocument()
    expect(screen.getByText('Type')).toBeInTheDocument()
    expect(screen.getByText('Value')).toBeInTheDocument()
  })

  it('names_the_yield_details_and_actions_columns_for_assistive_technology', async () => {
    await renderAssetTab([CREDIT_DIVIDEND])
    expect(screen.getByRole('columnheader', { name: 'Yield details' })).toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: 'Actions' })).toBeInTheDocument()
  })

  it.each([
    [CREDIT_DIVIDEND, 'Dividend', 'credits-tab__type--dividend'],
    [CREDIT_SECURITIES_LENDING_INCOME, 'Securities lending income', 'credits-tab__type--securities-lending-income'],
    [CREDIT_JCP, 'JCP', 'credits-tab__type--jcp'],
  ])('renders_%#_credit_type_%s_with_its_class', async (credit, label, typeClass) => {
    await renderAssetTab([credit])
    expect(screen.getByText(label)).toHaveClass(typeClass)
  })

  it('new_button_shows_the_new_credit_form', async () => {
    await renderAssetTab()
    expect(screen.queryByRole('heading', { name: 'New credit' })).not.toBeInTheDocument()
    await openNewForm()
    expect(screen.getByRole('heading', { name: 'New credit' })).toBeInTheDocument()
  })

  it('renders_form_when_form_visible', async () => {
    await renderAssetTab()
    await openNewForm()
    expect(screen.getByLabelText(/^Date/)).toBeInTheDocument()
    expect(screen.getByLabelText('Type')).toBeInTheDocument()
    expect(screen.getByLabelText(/^Value/)).toBeInTheDocument()
    expect(screen.getByLabelText('Shares for this dividend')).toBeInTheDocument()
  })

  it('prompts_for_the_value_before_showing_the_total', async () => {
    await renderAssetTab()
    await openNewForm()
    expect(screen.getByText('Enter the value to see the total.')).toBeInTheDocument()
  })

  it('shows_the_net_received_as_the_value_less_withheld_and_intermediation_fee', async () => {
    await renderAssetTab()
    await openNewForm()
    fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: '100' } })
    fireEvent.change(screen.getByLabelText('Withheld'), { target: { value: '15' } })
    fireEvent.change(screen.getByLabelText(/^Intermediation fee/), { target: { value: '2.5' } })
    expect(await creditTotalRows()).toEqual([
      `Value${formatN2(100)}`,
      `Withheld${formatN2(-15)}`,
      `Intermediation fee${formatN2(-2.5)}`,
      `Net received${formatN2(82.5)}`,
    ])
  })

  it('totals_a_correction_whose_deductions_share_its_negative_sign', async () => {
    await renderAssetTab()
    await openNewForm()
    fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: '-100' } })
    fireEvent.change(screen.getByLabelText('Withheld'), { target: { value: '-15' } })
    expect(await creditTotalRows()).toEqual([
      `Value${formatN2(-100)}`,
      `Withheld${formatN2(15)}`,
      `Intermediation fee${formatN2(0)}`,
      `Net received${formatN2(-85)}`,
    ])
  })

  it('type_select_includes_jcp_option', async () => {
    await renderAssetTab()
    await openNewForm()
    const select = screen.getByLabelText('Type') as HTMLSelectElement
    const optionValues = Array.from(select.options).map((o) => o.value)
    expect(optionValues).toEqual(['Dividend', 'SecuritiesLendingIncome', 'JCP', 'Coupon'])
  })

  it('new_form_defaults_the_date_to_today', async () => {
    await renderAssetTab()
    await openNewForm()
    expect(screen.getByLabelText(/^Date/)).toHaveValue('2024-06-01')
    expect(screen.getByLabelText('Type')).toHaveValue('Dividend')
  })

  it('cancel_hides_the_form', async () => {
    await renderAssetTab()
    await openNewForm()
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(screen.queryByRole('heading', { name: 'New credit' })).not.toBeInTheDocument()
  })

  it('edit_icon_shows_the_edit_form_prefilled_with_the_credit', async () => {
    await renderAssetTab([CREDIT_DIVIDEND])
    fireEvent.click(screen.getByRole('button', { name: /^Edit credit\b/ }))

    expect(await screen.findByRole('heading', { name: 'Edit credit' })).toBeInTheDocument()
    expect(screen.getByLabelText(/^Date/)).toHaveValue('2024-03-15')
    expect(screen.getByLabelText('Type')).toHaveValue('Dividend')
    expect(screen.getByLabelText(/^Value/)).toHaveValue('120.50')
  })

  it('editing_each_form_field_shows_the_typed_value', async () => {
    await renderAssetTab()
    await openNewForm()

    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2024-05-01' } })
    fireEvent.change(screen.getByLabelText('Type'), { target: { value: 'SecuritiesLendingIncome' } })
    fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: '99.5' } })
    fireEvent.change(screen.getByLabelText('Shares for this dividend'), { target: { value: '800' } })

    expect(screen.getByLabelText(/^Date/)).toHaveValue('2024-05-01')
    expect(screen.getByLabelText('Type')).toHaveValue('SecuritiesLendingIncome')
    expect(screen.getByLabelText(/^Value/)).toHaveValue('99.5')
    expect(screen.getByLabelText('Shares for this dividend')).toHaveValue('800')
  })

  it('saving_a_new_credit_posts_the_payload_and_shows_the_new_row', async () => {
    const created: CreditDto = { ...CREDIT_JCP, id: 'new', date: '2024-05-01T00:00:00', value: 99.5, netAmount: 99.5 }
    await renderAssetTab([CREDIT_DIVIDEND])
    addCreditMock.mockResolvedValue(assetDetails([CREDIT_DIVIDEND, created]))
    await openNewForm()

    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2024-05-01' } })
    fireEvent.change(screen.getByLabelText('Type'), { target: { value: 'JCP' } })
    fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: '99.5' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add credit' }))

    expect(await screen.findByText('01/05/2024')).toBeInTheDocument()
    expect(addCreditMock).toHaveBeenCalledWith({
      brokerName: 'XPI',
      portfolioName: 'Acoes',
      assetName: 'KLBN4',
      scope: 'active',
      date: '2024-05-01',
      type: 'JCP',
      value: 99.5,
      withheld: 0,
      intermediationFee: 0,
      sharesForDividend: null,
    })
    expect(screen.queryByRole('heading', { name: 'New credit' })).not.toBeInTheDocument()
    expect(dataRows()).toHaveLength(2)
  })

  it('saving_a_new_credit_sends_the_withheld_amount_and_intermediation_fee_typed', async () => {
    await renderAssetTab([CREDIT_DIVIDEND])
    addCreditMock.mockResolvedValue(assetDetails([CREDIT_DIVIDEND]))
    await openNewForm()

    fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: '99.5' } })
    fireEvent.change(screen.getByLabelText('Withheld'), { target: { value: '3.5' } })
    fireEvent.change(screen.getByLabelText(/^Intermediation fee/), { target: { value: '1.25' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add credit' }))

    await waitFor(() => expect(addCreditMock).toHaveBeenCalledWith(expect.objectContaining({ withheld: 3.5, intermediationFee: 1.25 })))
  })

  it('saving_an_edited_credit_puts_the_payload_and_shows_the_updated_row', async () => {
    await renderAssetTab([CREDIT_DIVIDEND])
    updateCreditMock.mockResolvedValue(
      assetDetails([{ ...CREDIT_DIVIDEND, value: 130, netAmount: 130 }]),
    )
    fireEvent.click(screen.getByRole('button', { name: /^Edit credit\b/ }))
    await screen.findByRole('heading', { name: 'Edit credit' })

    fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: '130' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(screen.queryByRole('heading', { name: 'Edit credit' })).not.toBeInTheDocument())
    expect(within(screen.getByRole('table')).getAllByText('130.00')[0]).toBeInTheDocument()
    expect(updateCreditMock).toHaveBeenCalledWith({
      id: 'aaa',
      brokerName: 'XPI',
      portfolioName: 'Acoes',
      assetName: 'KLBN4',
      scope: 'active',
      date: '2024-03-15',
      type: 'Dividend',
      value: 130,
      withheld: 0,
      intermediationFee: 0,
      sharesForDividend: null,
    })
    expect(screen.queryByRole('heading', { name: 'Edit credit' })).not.toBeInTheDocument()
    expect(screen.queryByText('120.50')).not.toBeInTheDocument()
  })

  it('save_button_is_disabled_and_reads_saving_while_the_save_is_pending', async () => {
    await renderAssetTab()
    addCreditMock.mockReturnValue(never())
    await openNewForm()

    fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: '10' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add credit' }))

    expect(await screen.findByRole('button', { name: 'Saving…' })).toBeDisabled()
  })

  it('renders_save_error_below_form', async () => {
    await renderAssetTab()
    addCreditMock.mockRejectedValue(new Error('Failed'))
    await openNewForm()

    fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: '10' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add credit' }))

    expect(await screen.findByText('Failed')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'New credit' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Add credit' })).toBeEnabled()
  })

  it('saving_without_a_value_shows_the_validation_message_and_does_not_call_the_api', async () => {
    await renderAssetTab()
    await openNewForm()

    fireEvent.click(screen.getByRole('button', { name: 'Add credit' }))

    expect(await screen.findByText('Value must not be zero (negative is a correction).')).toBeInTheDocument()
    expect(addCreditMock).not.toHaveBeenCalled()
  })

  it('delete_icon_deletes_the_credit_and_removes_its_row_after_the_user_confirms', async () => {
    await renderAssetTab([CREDIT_DIVIDEND, CREDIT_JCP])
    deleteCreditMock.mockResolvedValue(assetDetails([CREDIT_JCP]))

    const dialog = await requestDelete(DIVIDEND_NAME)
    expect(dialog).toHaveAccessibleDescription(`Delete the ${DIVIDEND_NAME}? This cannot be undone.`)
    fireEvent.click(within(dialog).getByRole('button', { name: 'Delete', hidden: true }))

    await waitFor(() => expect(screen.queryByText('15/03/2024')).not.toBeInTheDocument())
    expect(deleteCreditMock).toHaveBeenCalledWith({
      brokerName: 'XPI',
      portfolioName: 'Acoes',
      assetName: 'KLBN4',
      scope: 'active',
      id: 'aaa',
    })
    expect(screen.getByText('20/02/2024')).toBeInTheDocument()
  })

  it('delete_icon_does_not_delete_when_the_user_cancels_the_confirmation', async () => {
    await renderAssetTab([CREDIT_DIVIDEND])

    const dialog = await requestDelete(DIVIDEND_NAME)
    fireEvent.click(within(dialog).getByRole('button', { name: 'Cancel', hidden: true }))

    await waitFor(() => expect(rowButton(`Delete ${DIVIDEND_NAME}`)).toHaveFocus())
    expect(deleteCreditMock).not.toHaveBeenCalled()
    expect(screen.getByText('15/03/2024')).toBeInTheDocument()
  })

  it('shows_the_row_as_deleting_and_keeps_focus_on_it_while_the_delete_is_in_progress', async () => {
    deleteCreditMock.mockReturnValue(never())
    await renderAssetTab([CREDIT_DIVIDEND, CREDIT_JCP])

    await confirmDelete(DIVIDEND_NAME)

    await waitFor(() => expect(rowButton(`Deleting ${DIVIDEND_NAME}`)).toHaveFocus())
    expect(rowButton(`Deleting ${DIVIDEND_NAME}`)).toHaveAttribute('aria-disabled', 'true')
  })

  it('blocks_a_second_delete_while_one_is_in_progress', async () => {
    deleteCreditMock.mockReturnValue(never())
    await renderAssetTab([CREDIT_DIVIDEND, CREDIT_JCP])
    await confirmDelete(DIVIDEND_NAME)

    const blocked = await screen.findByRole('button', { name: `Delete ${JCP_NAME}`, hidden: true })
    await waitFor(() => expect(blocked).toHaveAttribute('aria-disabled', 'true'))
    fireEvent.click(blocked)
    expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument()

    expect(deleteCreditMock).toHaveBeenCalledOnce()
  })

  it('moves_focus_to_the_next_row_delete_after_a_delete', async () => {
    deleteCreditMock.mockResolvedValue(assetDetails([CREDIT_JCP]))
    await renderAssetTab([CREDIT_DIVIDEND, CREDIT_JCP])

    await confirmDelete(DIVIDEND_NAME)

    await waitFor(() => expect(rowButton(`Delete ${JCP_NAME}`)).toHaveFocus())
  })

  it('moves_focus_to_new_credit_and_shows_the_empty_state_after_deleting_the_only_row', async () => {
    deleteCreditMock.mockResolvedValue(assetDetails([]))
    await renderAssetTab([CREDIT_DIVIDEND])

    await confirmDelete(DIVIDEND_NAME)

    await waitFor(() => expect(screen.getByRole('button', { name: 'New credit' })).toHaveFocus())
    expect(screen.getByText(/^No credits yet/)).toBeInTheDocument()
  })

  it('closes_the_edit_form_when_the_credit_being_edited_is_deleted', async () => {
    deleteCreditMock.mockResolvedValue(assetDetails([CREDIT_JCP]))
    await renderAssetTab([CREDIT_DIVIDEND, CREDIT_JCP])
    fireEvent.click(rowButton(`Edit ${DIVIDEND_NAME}`))
    await screen.findByRole('heading', { name: 'Edit credit' })

    await confirmDelete(DIVIDEND_NAME)

    await waitFor(() => expect(screen.queryByRole('heading', { name: 'Edit credit', hidden: true })).not.toBeInTheDocument())
  })

  it('keeps_the_edit_form_open_when_another_credit_is_deleted', async () => {
    deleteCreditMock.mockResolvedValue(assetDetails([CREDIT_DIVIDEND]))
    await renderAssetTab([CREDIT_DIVIDEND, CREDIT_JCP])
    fireEvent.click(rowButton(`Edit ${DIVIDEND_NAME}`))
    await screen.findByRole('heading', { name: 'Edit credit' })

    await confirmDelete(JCP_NAME)

    await waitFor(() => expect(screen.queryByText('20/02/2024')).not.toBeInTheDocument())
    expect(screen.getByRole('heading', { name: 'Edit credit', hidden: true })).toBeInTheDocument()
  })

  it('announces_a_failed_delete_and_moves_focus_to_it', async () => {
    deleteCreditMock.mockRejectedValue(new Error('Failed to delete'))
    await renderAssetTab([CREDIT_DIVIDEND])

    await confirmDelete(DIVIDEND_NAME)

    const alert = await findErrorAlert({ hidden: true })
    expect(alert).toHaveTextContent('Failed to delete')
    await waitFor(() => expect(alert).toHaveFocus())
    expect(rowButton(`Delete ${DIVIDEND_NAME}`)).toBeInTheDocument()
  })

  it('clicking_filter_selects_that_filter', async () => {
    await renderAssetTab()
    fireEvent.click(screen.getByRole('tab', { name: 'Last 3 months' }))
    expect(screen.getByRole('tab', { name: 'Last 3 months' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('tab', { name: 'Last 12 months' })).toHaveAttribute('aria-selected', 'false')
  })

  it('clicking_mode_selects_that_mode', async () => {
    await renderAssetTab()
    fireEvent.click(screen.getByRole('tab', { name: 'Grouped' }))
    expect(screen.getByRole('tab', { name: 'Grouped' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('tab', { name: 'Stacked' })).toHaveAttribute('aria-selected', 'false')
  })

  it('shows_an_empty_state_instead_of_the_table_when_the_holding_has_no_credits', async () => {
    await renderAssetTab([])
    expect(screen.getByText('No credits yet — no dividend, JCP, coupon or lending income has been recorded for this holding.')).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('renders_bar_line_toggle_defaulting_to_bar', async () => {
    await renderAssetTab()
    expect(screen.getByRole('tab', { name: 'Bar' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('tab', { name: 'Line' })).toHaveAttribute('aria-selected', 'false')
  })

  it('clicking_line_toggle_selects_line_and_renders_the_line_chart', async () => {
    await renderAssetTab([CREDIT_DIVIDEND])
    fireEvent.click(screen.getByRole('tab', { name: 'Line' }))
    expect(screen.getByRole('tab', { name: 'Line' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('tab', { name: 'Bar' })).toHaveAttribute('aria-selected', 'false')
    expect(screen.getByTestId('line-chart')).toBeInTheDocument()
  })

  it('the_table_view_lists_each_months_credits_by_type_and_total', async () => {
    await renderAssetTab([CREDIT_DIVIDEND, CREDIT_SECURITIES_LENDING_INCOME])

    fireEvent.click(screen.getByRole('tab', { name: 'Table' }))

    const table = await screen.findByRole('table', { name: 'Credits by month' })
    expect(screen.queryByRole('tab', { name: 'Stacked' })).not.toBeInTheDocument()
    expect(within(table).getAllByRole('columnheader').map((cell) => cell.textContent)).toEqual([
      'Month',
      'Dividend',
      'Securities lending income',
      'Total',
    ])
    const cells = within(table).getAllByRole('row').slice(1).map((row) => within(row).getAllByRole('cell').map((cell) => cell.textContent?.replace(/^[^:]+:/, '')))
    expect(cells).toEqual([
      ['01/2024', '0.00', '350.00', '350.00'],
      ['03/2024', '120.50', '0.00', '120.50'],
      ['Period total', '120.50', '350.00', '470.50'],
    ])
  })

  it('renders_bar_chart_unchanged_when_bar_selected', async () => {
    await renderAssetTab([CREDIT_DIVIDEND])
    expect(screen.getByTestId('bar-chart')).toBeInTheDocument()
    expect(screen.queryByTestId('line-chart')).not.toBeInTheDocument()
  })

  it.each(['Bar', 'Line', 'Table'])('the_%s_view_says_so_in_the_charts_place_when_no_month_in_the_period_has_a_credit', async (view) => {
    await renderAssetTab()

    fireEvent.click(screen.getByRole('tab', { name: view }))

    expect(screen.getByText('No values in this period.')).toBeInTheDocument()
    expect(screen.getByText('Credits by month')).toBeInTheDocument()
    expect(screen.queryByTestId('responsive-container')).not.toBeInTheDocument()
    expect(screen.queryByRole('table', { name: 'Credits by month' })).not.toBeInTheDocument()
  })

  it('renders_single_total_line_when_grouped_and_line', async () => {
    await renderAssetTab([CREDIT_DIVIDEND, CREDIT_SECURITIES_LENDING_INCOME])
    fireEvent.click(screen.getByRole('tab', { name: 'Line' }))
    fireEvent.click(screen.getByRole('tab', { name: 'Grouped' }))

    const lines = screen.getAllByTestId('line')
    expect(lines).toHaveLength(1)
    expect(lines[0]).toHaveAttribute('data-name', 'Total')
  })

  it('renders_one_line_per_type_when_stacked_and_line', async () => {
    await renderAssetTab([CREDIT_DIVIDEND, CREDIT_SECURITIES_LENDING_INCOME])
    fireEvent.click(screen.getByRole('tab', { name: 'Line' }))

    const lines = screen.getAllByTestId('line')
    expect(lines).toHaveLength(2)
    expect(lines.map((l) => l.getAttribute('data-name'))).toEqual(['Dividend', 'Securities lending income'])
  })

  it('clicking_value_header_sorts_rows_ascending_then_descending', async () => {
    await renderAssetTab([CREDIT_DIVIDEND, CREDIT_SECURITIES_LENDING_INCOME, CREDIT_JCP])

    fireEvent.click(screen.getByRole('button', { name: 'Value' }))
    let rows = dataRows()
    expect(within(rows[0]).getAllByText('75.00')[0]).toBeInTheDocument()
    expect(within(rows[1]).getAllByText('120.50')[0]).toBeInTheDocument()
    expect(within(rows[2]).getAllByText('350.00')[0]).toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: 'Value' }))
    rows = dataRows()
    expect(within(rows[0]).getAllByText('350.00')[0]).toBeInTheDocument()
    expect(within(rows[1]).getAllByText('120.50')[0]).toBeInTheDocument()
    expect(within(rows[2]).getAllByText('75.00')[0]).toBeInTheDocument()
  })

  it('clicking_type_header_sorts_rows_by_type_ascending', async () => {
    await renderAssetTab([CREDIT_SECURITIES_LENDING_INCOME, CREDIT_DIVIDEND, CREDIT_JCP])

    fireEvent.click(screen.getByRole('button', { name: 'Type' }))

    const rows = dataRows()
    expect(within(rows[0]).getByText('Dividend')).toBeInTheDocument()
    expect(within(rows[1]).getByText('JCP')).toBeInTheDocument()
    expect(within(rows[2]).getByText('Securities lending income')).toBeInTheDocument()
  })

  it('defaults to sorting by date descending, with the header showing the active sort', async () => {
    await renderAssetTab([CREDIT_SECURITIES_LENDING_INCOME, CREDIT_DIVIDEND, CREDIT_JCP])
    const table = screen.getByRole('table')
    const dateHeaderButton = within(table).getByRole('button', { name: 'Date' })
    const dateHeader = dateHeaderButton.closest('th')

    expect(dateHeader).toHaveAttribute('aria-sort', 'descending')
    let rows = dataRows()
    expect(within(rows[0]).getByText('15/03/2024')).toBeInTheDocument()
    expect(within(rows[1]).getByText('20/02/2024')).toBeInTheDocument()
    expect(within(rows[2]).getByText('10/01/2024')).toBeInTheDocument()

    fireEvent.click(dateHeaderButton)
    expect(dateHeader).toHaveAttribute('aria-sort', 'none')

    fireEvent.click(dateHeaderButton)
    expect(dateHeader).toHaveAttribute('aria-sort', 'ascending')
    rows = dataRows()
    expect(within(rows[0]).getByText('10/01/2024')).toBeInTheDocument()
    expect(within(rows[1]).getByText('20/02/2024')).toBeInTheDocument()
    expect(within(rows[2]).getByText('15/03/2024')).toBeInTheDocument()

    fireEvent.click(dateHeaderButton)
    expect(dateHeader).toHaveAttribute('aria-sort', 'descending')
  })

  it('shows_the_yield_affordance_for_a_credit_with_shares_attributed', async () => {
    await renderAssetTab([
      { ...CREDIT_DIVIDEND, sharesForDividend: 800, attributedShares: 800, investedAmount: 7200, yieldOnInvested: 5.5556 },
    ])
    expect(screen.getByRole('button', { name: 'Dividend yield details' })).toBeInTheDocument()
  })

  it('does_not_show_the_yield_affordance_for_a_credit_without_shares_attributed', async () => {
    await renderAssetTab([CREDIT_DIVIDEND])
    expect(screen.queryByRole('button', { name: 'Dividend yield details' })).not.toBeInTheDocument()
  })

  it('shows_the_yield_affordance_for_a_credit_with_no_shares_entered_but_attributed_to_the_entire_position', async () => {
    await renderAssetTab([
      { ...CREDIT_DIVIDEND, sharesForDividend: null, attributedShares: 1000, investedAmount: 9000, yieldOnInvested: 4.4444 },
    ])
    expect(screen.getByRole('button', { name: 'Dividend yield details' })).toBeInTheDocument()
  })

  it('shows_yield_bought_and_yield_current_columns_when_computed', async () => {
    await renderAssetTab([{ ...CREDIT_DIVIDEND, sharesForDividend: 800, yieldOnInvested: 5.5556, yieldOnMarket: 5 }])
    expect(screen.getByText('5.6%')).toBeInTheDocument()
    expect(screen.getByText('5.0%')).toBeInTheDocument()
  })

  it('shows_a_dash_for_yield_columns_when_not_computed', async () => {
    await renderAssetTab([CREDIT_DIVIDEND])
    expect(within(dataRows()[0]).getAllByText('—')).not.toHaveLength(0)
  })

  it('shows_the_fx_provenance_affordance_for_a_credit_with_a_captured_snapshot', async () => {
    await renderAssetTab([
      {
        ...CREDIT_DIVIDEND,
        currency: 'BRL',
        fxRateSnapshot: { toCurrency: 'GBP', rate: 0.146, source: 'Frankfurter', retrievedAt: '2026-07-01T08:00:00Z' },
      },
    ])
    expect(screen.getByRole('button', { name: 'FX conversion details' })).toBeInTheDocument()
  })

  it('does_not_show_the_fx_provenance_affordance_for_a_credit_without_a_captured_snapshot', async () => {
    await renderAssetTab([{ ...CREDIT_DIVIDEND, currency: 'GBP', fxRateSnapshot: null }])
    expect(screen.queryByRole('button', { name: 'FX conversion details' })).not.toBeInTheDocument()
  })

  it.each([
    ['Yield (Bought)', 'yieldOnInvested'],
    ['Yield (Current)', 'yieldOnMarket'],
  ] as const)('sorting_by_%s_ranks_credits_without_a_yield_below_those_with_one', async (header, field) => {
    const withYield: CreditDto = { ...CREDIT_DIVIDEND, id: 'y1', [field]: 5 }
    const withoutYield: CreditDto = { ...CREDIT_JCP, id: 'y2', [field]: null }
    const lowYield: CreditDto = { ...CREDIT_SECURITIES_LENDING_INCOME, id: 'y3', [field]: 1 }
    await renderAssetTab([withYield, withoutYield, lowYield])

    fireEvent.click(screen.getByRole('button', { name: header }))

    expect(screen.getByRole('button', { name: header }).closest('th')).toHaveAttribute('aria-sort', 'ascending')
    expect(dataRows().map((row) => row.textContent?.match(/JCP|Securities lending income|Dividend/)?.[0])).toEqual([
      'JCP',
      'Securities lending income',
      'Dividend',
    ])
  })

  it.each(['Type', 'Value', 'Withheld', 'Intermediation fee', 'Net'])(
    'clicking_the_%s_header_marks_it_as_the_active_sort',
    async (header) => {
      await renderAssetTab([CREDIT_DIVIDEND])

      fireEvent.click(screen.getByRole('button', { name: header }))

      expect(screen.getByRole('button', { name: header }).closest('th')).toHaveAttribute('aria-sort', 'ascending')
    },
  )

  it('shows_an_unknown_credit_type_as_its_raw_text_with_the_dividend_style', async () => {
    await renderAssetTab([{ ...CREDIT_DIVIDEND, type: 'Bonus' }])

    expect(screen.getByText('Bonus')).toHaveClass('credits-tab__type--dividend')
  })

  it('each_bar_series_reads_its_own_type_from_the_month_bucket_and_zero_for_other_types', async () => {
    await renderBrokerTab([CREDIT_DIVIDEND, CREDIT_JCP])

    const bars = screen.getAllByTestId('bar')
    expect(bars.map((b) => b.getAttribute('data-name'))).toEqual(['Dividend', 'JCP'])
    for (const bar of bars) {
      expect(bar).toHaveAttribute('data-own', '7')
      expect(bar).toHaveAttribute('data-other', '0')
    }
  })

  it.each(['Bar', 'Line'])('the_%s_chart_tooltip_formats_numbers_to_two_decimals_and_leaves_other_values_untouched', async (chart) => {
    await renderBrokerTab([CREDIT_DIVIDEND])

    fireEvent.click(screen.getByRole('tab', { name: chart }))

    const tooltip = screen.getByTestId('tooltip')
    expect(tooltip).toHaveAttribute('data-number', '12.50')
    expect(tooltip).toHaveAttribute('data-text', 'n/a')
  })

  it.each([
    ['Bar', 'bar-chart'],
    ['Line', 'line-chart'],
  ])('the_%s_chart_turns_off_the_recharts_keyboard_layer_so_the_chart_image_holds_no_focus_stop', async (chart, testId) => {
    await renderBrokerTab([CREDIT_DIVIDEND])

    fireEvent.click(screen.getByRole('tab', { name: chart }))

    expect(screen.getByTestId(testId)).toHaveAttribute('data-accessibility-layer', 'false')
  })

  it('pressing_enter_in_a_field_submits_the_credit_form', async () => {
    await renderAssetTab()
    addCreditMock.mockReturnValue(never())
    await openNewForm()

    const value = screen.getByLabelText(/^Value/)
    fireEvent.change(value, { target: { value: '10' } })
    const notPrevented = fireEvent.submit(value.closest('form') as HTMLFormElement)

    expect(notPrevented).toBe(false)
    await waitFor(() => expect(addCreditMock).toHaveBeenCalledWith(expect.objectContaining({ value: 10 })))
  })

  it('disables_every_field_and_cancel_while_the_credit_is_saving', async () => {
    await renderAssetTab()
    addCreditMock.mockReturnValue(never())
    await openNewForm()

    fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: '10' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add credit' }))

    await screen.findByRole('button', { name: 'Saving…' })
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()
    expect(screen.getByLabelText(/^Value/)).toBeDisabled()
    expect(screen.getByLabelText('Type')).toBeDisabled()
  })

  it('shows_the_value_help_as_a_hint_not_as_a_validation_message', async () => {
    await renderAssetTab()
    await openNewForm()

    const value = screen.getByLabelText(/^Value/)
    expect(value).not.toHaveAttribute('aria-invalid', 'true')
    expect(value).toHaveAccessibleDescription('A negative value records a correction to a previous payment.')
  })

  it('shows_no_error_summary_on_a_new_credit_form_before_any_save', async () => {
    await renderAssetTab()
    await openNewForm()

    expect(screen.queryByRole('group', { name: /^Fix \d+ fields before saving$/ })).not.toBeInTheDocument()
  })

  it('lists_every_invalid_field_in_a_summary_when_several_are_wrong_on_save', async () => {
    await renderAssetTab()
    await openNewForm()

    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add credit' }))

    const summary = await screen.findByRole('group', { name: 'Fix 2 fields before saving' })
    expect(within(summary).getAllByRole('button').map((link) => link.textContent)).toEqual([
      'Date is required.',
      'Value must not be zero (negative is a correction).',
    ])
    expect(addCreditMock).not.toHaveBeenCalled()
  })

  it('accepts_negative_deductions_on_a_correction_and_sends_them', async () => {
    await renderAssetTab()
    addCreditMock.mockReturnValue(never())
    await openNewForm()

    fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: '-50' } })
    fireEvent.change(screen.getByLabelText(/^Withheld/), { target: { value: '-7.5' } })
    fireEvent.change(screen.getByLabelText(/^Intermediation fee/), { target: { value: '-1' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add credit' }))

    await waitFor(() =>
      expect(addCreditMock).toHaveBeenCalledWith(expect.objectContaining({ value: -50, withheld: -7.5, intermediationFee: -1 })),
    )
    expect(screen.getByLabelText(/^Withheld/)).not.toHaveAttribute('min')
    expect(screen.getByLabelText(/^Intermediation fee/)).not.toHaveAttribute('min')
  })

  it('offers_a_keyboard_with_a_minus_sign_on_the_signed_fields', async () => {
    await renderAssetTab()
    await openNewForm()

    for (const label of [/^Value/, /^Withheld/, /^Intermediation fee/]) {
      expect(screen.getByLabelText(label)).toHaveAttribute('inputmode', 'text')
    }
  })

  it.each([
    ['their_sign_differs_from_the_value', '-50', '5', '1', [
      'Withheld must have the same sign as Value and not exceed it.',
      'Intermediation fee must have the same sign as Value and not exceed it.',
    ]],
    ['together_they_exceed_the_value', '10', '6', '5', ['Withheld and intermediation fee together must not exceed Value.']],
    ['they_are_not_numbers', '10', 'abc', '1.234,5', ['Enter a number, for example 1,234.56.']],
  ])('rejects_deductions_when_%s', async (_case, value, withheld, fee, messages) => {
    await renderAssetTab()
    await openNewForm()

    fireEvent.change(screen.getByLabelText(/^Value/), { target: { value } })
    fireEvent.change(screen.getByLabelText(/^Withheld/), { target: { value: withheld } })
    fireEvent.change(screen.getByLabelText(/^Intermediation fee/), { target: { value: fee } })
    fireEvent.click(screen.getByRole('button', { name: 'Add credit' }))

    for (const message of messages) {
      expect((await screen.findAllByText(message)).length).toBeGreaterThan(0)
    }
    expect(addCreditMock).not.toHaveBeenCalled()
  })

  it('asks_before_discarding_a_dirty_credit_form_and_closes_a_clean_one_at_once', async () => {
    await renderAssetTab()
    await openNewForm()
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(screen.queryByRole('heading', { name: 'New credit' })).not.toBeInTheDocument()

    await openNewForm()
    fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: '10' } })
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    const dialog = await findDialog('Discard unsaved changes?')
    fireEvent.click(within(dialog).getByRole('button', { name: 'Keep editing', hidden: true }))
    expect(screen.getByLabelText(/^Value/)).toHaveValue('10')

    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    fireEvent.click(await screen.findByRole('button', { name: 'Discard', hidden: true }))
    await waitFor(() => expect(screen.queryByRole('heading', { name: 'New credit' })).not.toBeInTheDocument())
  })

  it('asks_before_switching_to_another_credit_while_the_edit_has_unsaved_changes', async () => {
    await renderAssetTab([CREDIT_DIVIDEND, CREDIT_JCP])
    fireEvent.click(rowButton(`Edit ${DIVIDEND_NAME}`))
    fireEvent.change(await screen.findByLabelText(/^Value/), { target: { value: '200' } })

    fireEvent.click(rowButton(`Edit ${JCP_NAME}`))

    expect(await findDialog('Discard unsaved changes?')).toBeInTheDocument()
    expect(screen.getByLabelText(/^Value/)).toHaveValue('200')
  })

  it('asks_before_discarding_unsaved_edits_when_the_credit_being_edited_is_deleted', async () => {
    await renderAssetTab([CREDIT_DIVIDEND])
    fireEvent.click(rowButton(`Edit ${DIVIDEND_NAME}`))
    fireEvent.change(await screen.findByLabelText(/^Value/), { target: { value: '200' } })

    fireEvent.click(rowButton(`Delete ${DIVIDEND_NAME}`))

    expect(await findDialog('Discard unsaved changes?')).toBeInTheDocument()
    expect(queryDialog('Delete credit')).not.toBeInTheDocument()
  })
})

describe('CreditsTab as a viewer', () => {
  it('[AC P79-F03-read-only-screens-02] shows the credits with nothing to add or change', async () => {
    getAssetDetailsMock.mockResolvedValue(assetDetails([CREDIT_JCP]))
    renderWithSelectedNode(
      <AsViewer>
        <CreditsTab />
      </AsViewer>,
      ASSET_NODE,
    )

    expectReadOnlyGrid(await screen.findByRole('table', { name: 'Credits' }))
    expect(screen.queryByRole('button', { name: /new credit|edit|delete/i })).not.toBeInTheDocument()
  })
})
