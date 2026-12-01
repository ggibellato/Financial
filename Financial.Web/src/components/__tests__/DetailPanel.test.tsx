import { act, fireEvent, render, screen, waitFor } from '../../test/renderWithFluent'
import { beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import DetailPanel from '../DetailPanel'
import { SelectedNodeProvider, useSelectedNode } from '../../context/SelectedNodeContext'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AssetDetailsDto, InvestmentScope, RealisedGainDto, SelectedNode } from '../../api/types'
import { ApiError } from '../../api/apiError'
import { never } from '../../test-utils/deferred'

const {
  getAssetDetailsMock,
  getCurrentPriceMock,
  getSummaryByBrokerMock,
  getSummaryByPortfolioMock,
  getPortfolioAssetsSummaryMock,
  getTransactionsByBrokerMock,
  getTransactionsByPortfolioMock,
  getTransactionTypeEffectsMock,
  deleteEmptyPortfolioMock,
} = vi.hoisted(() => ({
  getAssetDetailsMock: vi.fn(),
  getCurrentPriceMock: vi.fn(),
  getSummaryByBrokerMock: vi.fn(),
  getSummaryByPortfolioMock: vi.fn(),
  getPortfolioAssetsSummaryMock: vi.fn(),
  getTransactionsByBrokerMock: vi.fn().mockResolvedValue([]),
  getTransactionsByPortfolioMock: vi.fn().mockResolvedValue([]),
  getTransactionTypeEffectsMock: vi.fn().mockResolvedValue([]),
  deleteEmptyPortfolioMock: vi.fn(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAssetDetails: getAssetDetailsMock,
    getCurrentPrice: getCurrentPriceMock,
    getSummaryByBroker: getSummaryByBrokerMock,
    getSummaryByPortfolio: getSummaryByPortfolioMock,
    getPortfolioAssetsSummary: getPortfolioAssetsSummaryMock,
    getTransactionsByBroker: getTransactionsByBrokerMock,
    getTransactionsByPortfolio: getTransactionsByPortfolioMock,
    getTransactionTypeEffects: getTransactionTypeEffectsMock,
    deleteEmptyPortfolio: deleteEmptyPortfolioMock,
  } as Partial<FinancialApiClient>,
}))

vi.mock('../CorporateActionsTab', () => ({
  default: ({ focusRecordId }: { focusRecordId?: string | null }) => (
    <div data-testid="corporate-actions-tab-stub">focusRecordId:{focusRecordId ?? 'none'}</div>
  ),
}))

vi.mock('../BalanceTransactionsTab', () => ({
  default: () => <div data-testid="balance-transactions-tab-stub" />,
}))

vi.mock('../MoveAssetDialog', () => ({
  default: ({
    onCancel,
    onMoved,
  }: {
    onCancel: () => void
    onMoved: (moved: { assetName: string; portfolioName: string }, archived: boolean) => void
  }) => (
    <div data-testid="move-asset-dialog-stub">
      <button onClick={onCancel}>stub-cancel</button>
      <button onClick={() => onMoved({ assetName: 'KLBN4', portfolioName: 'NewPortfolio' }, false)}>
        stub-moved
      </button>
      <button onClick={() => onMoved({ assetName: 'KLBN4', portfolioName: 'NewPortfolio' }, true)}>
        stub-archived
      </button>
    </div>
  ),
}))

function NodeSetter({ node }: { node: SelectedNode | null }) {
  const { setSelectedNode } = useSelectedNode()
  return (
    <button data-testid="setter" onClick={() => setSelectedNode(node)}>
      set
    </button>
  )
}

function renderPanel(initial: SelectedNode | null = null, scope: InvestmentScope = 'active') {
  return render(
    <SelectedNodeProvider scope={scope}>
      <NodeSetter node={initial} />
      <DetailPanel />
    </SelectedNodeProvider>,
  )
}

const brokerNode: SelectedNode = { nodeType: 'Broker', brokerName: 'XPI', currency: 'BRL' }
const portfolioNode: SelectedNode = {
  nodeType: 'Portfolio',
  brokerName: 'XPI',
  portfolioName: 'Acoes',
  assetCount: 2,
}

const emptyPortfolioNode: SelectedNode = {
  nodeType: 'Portfolio',
  brokerName: 'XPI',
  portfolioName: 'Stale',
  assetCount: 0,
}
const activeAssetNode: SelectedNode = {
  nodeType: 'Asset',
  brokerName: 'XPI',
  portfolioName: 'Acoes',
  assetName: 'KLBN4',
  ticker: 'KLBN4',
  exchange: 'BVMF',
  positionType: 'Long',
}
const SALE_REALISED_GAIN: RealisedGainDto = {
  id: 'd-new',
  transactionId: 't-new',
  date: '2024-05-01T00:00:00',
  method: 'AverageCost',
  lotsConsumed: [{ sourceTransactionId: null, quantity: 10, unitCost: 20 }],
  quantitySold: 10,
  proceeds: 45,
  costBasis: 200,
  gainLoss: -155,
  currency: 'BRL',
  taxYear: '2024',
  status: 'Active',
  supersededByRecordId: null,
  createdAt: '2024-05-01T09:00:00Z',
}

function assetDetails(realisedGains: RealisedGainDto[]): AssetDetailsDto {
  return {
    name: 'KLBN4',
    brokerName: 'XPI',
    portfolioName: 'Acoes',
    ticker: 'KLBN4',
    isin: 'BRKLBN',
    cnpj: null,
    administratorCnpj: null,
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
    realisedGains,
    corporateActions: [],
    costBasisMethod: 'AverageCost',
    taxJurisdictions: [],
    realisedGainGross: null,
    netFlowsSinceBalance: null,
  }
}

const flatAssetNode: SelectedNode = { ...activeAssetNode, positionType: 'Flat' }
const shortAssetNode: SelectedNode = { ...activeAssetNode, positionType: 'Short' }
const deepLinkedAssetNode: SelectedNode = { ...activeAssetNode, pendingCorporateActionId: 'ca-123' }

// DetailPanel lazy-loads every tab; resolving those chunks for the first time is what is slow, so do it
// before the tests rather than giving each waitFor a larger budget.
beforeAll(async () => {
  await Promise.all([
    import('../AggregatedSummaryTab'),
    import('../PortfolioSummaryTab'),
    import('../PortfolioHoldingsTab'),
    import('../CreditsTab'),
    import('../TransactionsTab'),
    import('../PriceHistoryTab'),
    import('../RealisedGainsTab'),
    import('../CorporateActionsTab'),
  ])
})

describe('DetailPanel', () => {
  beforeEach(() => {
    vi.stubGlobal('navigator', {
      clipboard: { writeText: vi.fn().mockResolvedValue(undefined) },
    })
    vi.stubGlobal('alert', vi.fn())
    getAssetDetailsMock.mockReset()
    getCurrentPriceMock.mockReset()
    getSummaryByBrokerMock.mockReset()
    getSummaryByPortfolioMock.mockReset()
    getPortfolioAssetsSummaryMock.mockReset()
    getTransactionsByBrokerMock.mockReset()
    getTransactionsByPortfolioMock.mockReset()
    getAssetDetailsMock.mockReturnValue(never())
    getCurrentPriceMock.mockReturnValue(never())
    getSummaryByBrokerMock.mockReturnValue(never())
    getSummaryByPortfolioMock.mockReturnValue(never())
    getPortfolioAssetsSummaryMock.mockReturnValue(never())
    getTransactionsByBrokerMock.mockResolvedValue([])
    getTransactionsByPortfolioMock.mockResolvedValue([])
  })

  it.each([
    [true, true],
    [undefined, false],
  ])('[AC P69-F01-balance-tracked-holding-option-07] shows the Balance badge only for a balance-tracked asset (%s)', (isTrackedByBalance, shown) => {
    renderPanel({ ...activeAssetNode, isTrackedByBalance })
    act(() => screen.getByTestId('setter').click())
    expect(screen.queryByText('Balance') !== null).toBe(shown)
  })

  it.each([
    [true, 'Balance history', 'Price history'],
    [false, 'Price history', 'Balance history'],
  ])('[AC P69-F03-balance-entries-01] titles the history tab by the tracking mode (balance: %s)', (isTrackedByBalance, shown, hidden) => {
    renderPanel({ ...activeAssetNode, isTrackedByBalance })
    act(() => screen.getByTestId('setter').click())
    expect(screen.getByRole('tab', { name: shown })).toBeInTheDocument()
    expect(screen.queryByRole('tab', { name: hidden })).not.toBeInTheDocument()
  })

  it.each([
    [true, ['Summary', 'Transactions', 'Balance history', 'Realised gains']],
    [false, ['Summary', 'Transactions', 'Credits', 'Price history', 'Realised gains', 'Corporate actions']],
  ])('offers no Credits or Corporate actions tab for a balance holding (balance: %s)', (isTrackedByBalance, expected) => {
    renderPanel({ ...activeAssetNode, isTrackedByBalance })
    act(() => screen.getByTestId('setter').click())

    expect(screen.getAllByRole('tab')).toHaveLength(expected.length)
    expected.forEach((name) => expect(screen.getByRole('tab', { name })).toBeInTheDocument())
  })

  it.each([
    [true, true],
    [false, false],
  ])('[AC P69-CF-cross-feature-01] renders the deposit form tab for a balance holding and the Buy/Sell tab otherwise (balance: %s)', async (isTrackedByBalance, balanceTab) => {
    renderPanel({ ...activeAssetNode, isTrackedByBalance })
    act(() => screen.getByTestId('setter').click())

    fireEvent.click(screen.getByRole('tab', { name: 'Transactions' }))

    if (balanceTab) {
      expect(await screen.findByTestId('balance-transactions-tab-stub')).toBeInTheDocument()
    } else {
      await waitFor(() => expect(getTransactionTypeEffectsMock).toHaveBeenCalled())
      expect(screen.queryByTestId('balance-transactions-tab-stub')).not.toBeInTheDocument()
    }
  })

  it('shows empty state when selectedNode is null', () => {
    renderPanel(null)
    expect(screen.getByText('Select an item to view details')).toBeInTheDocument()
  })

  it('shows broker name in header for broker node', () => {
    renderPanel(brokerNode)
    act(() => screen.getByTestId('setter').click())
    expect(screen.getByText('XPI')).toBeInTheDocument()
  })

  it('does not show status indicator for broker node', () => {
    renderPanel(brokerNode)
    act(() => screen.getByTestId('setter').click())
    expect(screen.queryByText(/Long/)).not.toBeInTheDocument()
    expect(screen.queryByText(/Flat/)).not.toBeInTheDocument()
    expect(screen.queryByText(/Short/)).not.toBeInTheDocument()
  })

  it('does not show copy icon for broker node', () => {
    renderPanel(brokerNode)
    act(() => screen.getByTestId('setter').click())
    expect(screen.queryByLabelText('Copy name')).not.toBeInTheDocument()
  })

  it('shows portfolio name and broker breadcrumb', () => {
    renderPanel(portfolioNode)
    act(() => screen.getByTestId('setter').click())
    expect(screen.getByText('Acoes')).toBeInTheDocument()
    expect(screen.getByText('XPI')).toBeInTheDocument()
  })

  it('shows asset name with full breadcrumb', () => {
    renderPanel(activeAssetNode)
    act(() => screen.getByTestId('setter').click())
    expect(screen.getByText('KLBN4')).toBeInTheDocument()
    expect(screen.getByText('KLBN4 · BVMF · XPI · Acoes')).toBeInTheDocument()
  })

  it('shows Long status indicator in green for a long position', () => {
    const { container } = renderPanel(activeAssetNode)
    act(() => screen.getByTestId('setter').click())
    const status = container.querySelector('.detail-panel__status')
    expect(status).toHaveTextContent('Long')
    expect(status).toHaveClass('detail-panel__status--long')
  })

  it('shows Flat status indicator in the neutral color for a flat position', () => {
    const { container } = renderPanel(flatAssetNode)
    act(() => screen.getByTestId('setter').click())
    const status = container.querySelector('.detail-panel__status')
    expect(status).toHaveTextContent('Flat')
    expect(status).toHaveClass('detail-panel__status--flat')
  })

  it('shows Short status indicator in red for a short position', () => {
    const { container } = renderPanel(shortAssetNode)
    act(() => screen.getByTestId('setter').click())
    const status = container.querySelector('.detail-panel__status')
    expect(status).toHaveTextContent('Short')
    expect(status).toHaveClass('detail-panel__status--short')
  })

  it('copy icon calls clipboard writeText with asset name', () => {
    renderPanel(activeAssetNode)
    act(() => screen.getByTestId('setter').click())
    fireEvent.click(screen.getByLabelText('Copy name'))
    expect(navigator.clipboard.writeText).toHaveBeenCalledWith('KLBN4')
  })

  it('copy icon does not show confirmation dialog', () => {
    renderPanel(activeAssetNode)
    act(() => screen.getByTestId('setter').click())
    fireEvent.click(screen.getByLabelText('Copy name'))
    expect(window.alert).not.toHaveBeenCalled()
    expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument()
  })

  it('tab bar renders three tabs', () => {
    renderPanel(brokerNode)
    act(() => screen.getByTestId('setter').click())
    expect(screen.getByRole('tab', { name: 'Summary' })).toBeInTheDocument()
    expect(screen.getByRole('tab', { name: 'Transactions' })).toBeInTheDocument()
    expect(screen.getByRole('tab', { name: 'Credits' })).toBeInTheDocument()
  })

  it('wires each tab to the panel it controls', () => {
    renderPanel(brokerNode)
    act(() => screen.getByTestId('setter').click())

    const panel = screen.getByRole('tabpanel', { name: 'Summary' })
    expect(screen.getByRole('tab', { name: 'Credits' })).toHaveAttribute('aria-controls', panel.id)

    fireEvent.click(screen.getByRole('tab', { name: 'Credits' }))
    expect(screen.getByRole('tabpanel', { name: 'Credits' })).toBe(panel)
  })

  it('does not show Price history tab for a broker node', () => {
    renderPanel(brokerNode)
    act(() => screen.getByTestId('setter').click())
    expect(screen.queryByRole('tab', { name: 'Price history' })).not.toBeInTheDocument()
  })

  it('does not show Price history tab for a portfolio node', () => {
    renderPanel(portfolioNode)
    act(() => screen.getByTestId('setter').click())
    expect(screen.queryByRole('tab', { name: 'Price history' })).not.toBeInTheDocument()
  })

  it('shows Holdings tab for a portfolio node right after Summary', () => {
    renderPanel(portfolioNode)
    act(() => screen.getByTestId('setter').click())
    const tabs = screen.getAllByRole('tab')
    const order = ['Summary', 'Holdings', 'Transactions', 'Credits']
    expect(tabs).toHaveLength(order.length)
    order.forEach((label, index) => {
      expect(tabs[index]).toHaveAccessibleName(label)
    })
  })

  it('shows Holdings tab for a broker node right after Summary in the active scope', () => {
    renderPanel(brokerNode)
    act(() => screen.getByTestId('setter').click())
    const tabs = screen.getAllByRole('tab')
    const order = ['Summary', 'Holdings', 'Transactions', 'Credits']
    expect(tabs).toHaveLength(order.length)
    order.forEach((label, index) => {
      expect(tabs[index]).toHaveAccessibleName(label)
    })
  })

  it('names the panel after Summary when the scope switches away from a broker Holdings tab', () => {
    const { rerender } = renderPanel(brokerNode)
    act(() => screen.getByTestId('setter').click())
    fireEvent.click(screen.getByRole('tab', { name: 'Holdings' }))
    rerender(
      <SelectedNodeProvider scope="historic">
        <NodeSetter node={brokerNode} />
        <DetailPanel />
      </SelectedNodeProvider>,
    )
    act(() => screen.getByTestId('setter').click())
    expect(screen.getByRole('tab', { name: 'Summary' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('tabpanel')).toHaveAccessibleName('Summary')
  })

  it('does not show Holdings tab for a broker node in the historic scope', () => {
    renderPanel(brokerNode, 'historic')
    act(() => screen.getByTestId('setter').click())
    expect(screen.queryByRole('tab', { name: 'Holdings' })).not.toBeInTheDocument()
  })

  it('does not show Holdings tab for an asset node', () => {
    renderPanel(activeAssetNode)
    act(() => screen.getByTestId('setter').click())
    expect(screen.queryByRole('tab', { name: 'Holdings' })).not.toBeInTheDocument()
  })

  it('clicking Holdings tab activates it and renders the assets grid', async () => {
    getPortfolioAssetsSummaryMock.mockResolvedValue([])
    renderPanel(portfolioNode)
    act(() => screen.getByTestId('setter').click())
    fireEvent.click(screen.getByRole('tab', { name: 'Holdings' }))
    expect(screen.getByRole('tab', { name: 'Holdings' })).toHaveAttribute('aria-selected', 'true')
    expect(await screen.findByText('This portfolio has no holdings.')).toBeInTheDocument()
  })

  it('shows Price history tab for an asset node', () => {
    renderPanel(activeAssetNode)
    act(() => screen.getByTestId('setter').click())
    expect(screen.getByRole('tab', { name: 'Price history' })).toBeInTheDocument()
  })

  it('shows Realised gains then Corporate actions as the last tabs for an asset node', () => {
    renderPanel(activeAssetNode)
    act(() => screen.getByTestId('setter').click())
    const tabs = screen.getAllByRole('tab')
    expect(tabs[tabs.length - 2]).toHaveAccessibleName('Realised gains')
    expect(tabs[tabs.length - 1]).toHaveAccessibleName('Corporate actions')
  })

  it('does not show Corporate actions tab for a broker node', () => {
    renderPanel(brokerNode)
    act(() => screen.getByTestId('setter').click())
    expect(screen.queryByRole('tab', { name: 'Corporate actions' })).not.toBeInTheDocument()
  })

  it('does not show Corporate actions tab for a portfolio node', () => {
    renderPanel(portfolioNode)
    act(() => screen.getByTestId('setter').click())
    expect(screen.queryByRole('tab', { name: 'Corporate actions' })).not.toBeInTheDocument()
  })

  it('clicking Corporate actions tab activates it', () => {
    renderPanel(activeAssetNode)
    act(() => screen.getByTestId('setter').click())
    fireEvent.click(screen.getByRole('tab', { name: 'Corporate actions' }))
    expect(screen.getByRole('tab', { name: 'Corporate actions' })).toHaveAttribute('aria-selected', 'true')
  })

  it('selects the Corporate actions tab instead of Summary when selectedNode carries pendingCorporateActionId', async () => {
    renderPanel(deepLinkedAssetNode)
    act(() => screen.getByTestId('setter').click())

    expect(screen.getByRole('tab', { name: 'Corporate actions' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('tab', { name: 'Summary' })).toHaveAttribute('aria-selected', 'false')
  })

  it('passes the pendingCorporateActionId down to CorporateActionsTab as focusRecordId', async () => {
    renderPanel(deepLinkedAssetNode)
    act(() => screen.getByTestId('setter').click())

    await waitFor(() =>
      expect(screen.getByTestId('corporate-actions-tab-stub')).toHaveTextContent('focusRecordId:ca-123'),
    )
  })

  it('Summary tab is active by default', () => {
    renderPanel(brokerNode)
    act(() => screen.getByTestId('setter').click())
    expect(screen.getByRole('tab', { name: 'Summary' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('tab', { name: 'Transactions' })).toHaveAttribute('aria-selected', 'false')
  })

  it('clicking Transactions tab activates it', () => {
    renderPanel(brokerNode)
    act(() => screen.getByTestId('setter').click())
    fireEvent.click(screen.getByRole('tab', { name: 'Transactions' }))
    expect(screen.getByRole('tab', { name: 'Transactions' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('tab', { name: 'Summary' })).toHaveAttribute('aria-selected', 'false')
  })

  it('renders_asset_summary_tab_when_asset_selected', () => {
    renderPanel(activeAssetNode)
    act(() => screen.getByTestId('setter').click())
    expect(screen.getByText('Loading…')).toBeInTheDocument()
  })

  it('renders_aggregated_summary_tab_for_broker_node', () => {
    renderPanel(brokerNode)
    act(() => screen.getByTestId('setter').click())
    expect(screen.getByText('Loading…')).toBeInTheDocument()
  })

  it('renders_portfolio_summary_tab_for_portfolio_node', () => {
    renderPanel(portfolioNode)
    act(() => screen.getByTestId('setter').click())
    const loadingItems = screen.getAllByText('Loading…')
    expect(loadingItems.length).toBeGreaterThanOrEqual(1)
  })

  it('renders_transactions_chart_for_broker_node', async () => {
    renderPanel(brokerNode)
    act(() => screen.getByTestId('setter').click())
    fireEvent.click(screen.getByRole('tab', { name: 'Transactions' }))
    await waitFor(() => expect(screen.getByText('Net invested by month')).toBeInTheDocument())
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('renders_transactions_chart_for_portfolio_node', async () => {
    renderPanel(portfolioNode)
    act(() => screen.getByTestId('setter').click())
    fireEvent.click(screen.getByRole('tab', { name: 'Transactions' }))
    await waitFor(() => expect(screen.getByText('Net invested by month')).toBeInTheDocument())
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('active tab resets to Summary on selectedNode change', () => {
    function MultiSetter() {
      const { setSelectedNode } = useSelectedNode()
      return (
        <>
          <button data-testid="set-broker" onClick={() => setSelectedNode(brokerNode)}>
            broker
          </button>
          <button data-testid="set-portfolio" onClick={() => setSelectedNode(portfolioNode)}>
            portfolio
          </button>
        </>
      )
    }
    render(
      <SelectedNodeProvider>
        <MultiSetter />
        <DetailPanel />
      </SelectedNodeProvider>,
    )
    fireEvent.click(screen.getByTestId('set-broker'))
    fireEvent.click(screen.getByRole('tab', { name: 'Transactions' }))
    expect(screen.getByRole('tab', { name: 'Transactions' })).toHaveAttribute('aria-selected', 'true')

    fireEvent.click(screen.getByTestId('set-portfolio'))
    expect(screen.getByRole('tab', { name: 'Summary' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('tab', { name: 'Transactions' })).toHaveAttribute('aria-selected', 'false')
  })

  it('offers to delete a portfolio that holds nothing', async () => {
    renderPanel(emptyPortfolioNode)
    fireEvent.click(screen.getByTestId('setter'))

    expect(screen.getByRole('button', { name: 'Delete portfolio' })).toBeInTheDocument()
  })

  it('does not offer to delete a portfolio that still holds assets', async () => {
    renderPanel(portfolioNode)
    fireEvent.click(screen.getByTestId('setter'))

    expect(screen.queryByRole('button', { name: 'Delete portfolio' })).not.toBeInTheDocument()
  })

  it('does not offer to delete when the asset count is unknown', async () => {
    // -1 is what the tree reports when the metadata is missing; it must not read as empty.
    renderPanel({ ...emptyPortfolioNode, assetCount: -1 })
    fireEvent.click(screen.getByTestId('setter'))

    expect(screen.queryByRole('button', { name: 'Delete portfolio' })).not.toBeInTheDocument()
  })

  it('deletes the portfolio and clears the selection', async () => {
    deleteEmptyPortfolioMock.mockResolvedValue(undefined)
    renderPanel(emptyPortfolioNode)
    fireEvent.click(screen.getByTestId('setter'))

    fireEvent.click(screen.getByRole('button', { name: 'Delete portfolio' }))

    await waitFor(() => expect(deleteEmptyPortfolioMock).toHaveBeenCalledWith('XPI', 'Stale', 'active'))
    // Nothing here describes anything once the portfolio is gone.
    await waitFor(() => expect(screen.getByText('Select an item to view details')).toBeInTheDocument())
  })

  it('[AC P50-F04-react-disposals-and-cost-basis-07] shows a newly recorded sale when Realised gains is opened again, without reloading the page', async () => {
    getAssetDetailsMock.mockResolvedValue(assetDetails([]))
    renderPanel(activeAssetNode)
    act(() => screen.getByTestId('setter').click())
    fireEvent.click(screen.getByRole('tab', { name: 'Realised gains' }))
    await waitFor(() => expect(screen.getByText(/nothing has been sold or withdrawn from this holding/)).toBeInTheDocument())

    fireEvent.click(screen.getByRole('tab', { name: 'Transactions' }))
    getAssetDetailsMock.mockResolvedValue(assetDetails([SALE_REALISED_GAIN]))
    fireEvent.click(screen.getByRole('tab', { name: 'Realised gains' }))

    await waitFor(() => expect(screen.getByText('01/05/2024')).toBeInTheDocument())
    expect(screen.getByText('-155.00')).toBeInTheDocument()
  })

  it('opens the Move asset dialog for an asset node', () => {
    renderPanel(activeAssetNode)
    act(() => screen.getByTestId('setter').click())

    fireEvent.click(screen.getByRole('button', { name: 'Move…' }))

    expect(screen.getByTestId('move-asset-dialog-stub')).toBeInTheDocument()
  })

  it('closes the Move asset dialog on cancel', () => {
    renderPanel(activeAssetNode)
    act(() => screen.getByTestId('setter').click())

    fireEvent.click(screen.getByRole('button', { name: 'Move…' }))
    fireEvent.click(screen.getByText('stub-cancel'))

    expect(screen.queryByTestId('move-asset-dialog-stub')).not.toBeInTheDocument()
  })

  it('closes the dialog and re-selects the asset under its new portfolio on a same-scope move', () => {
    renderPanel(activeAssetNode)
    act(() => screen.getByTestId('setter').click())

    fireEvent.click(screen.getByRole('button', { name: 'Move…' }))
    fireEvent.click(screen.getByText('stub-moved'))

    expect(screen.queryByTestId('move-asset-dialog-stub')).not.toBeInTheDocument()
    expect(screen.getByText(/NewPortfolio/)).toBeInTheDocument()
  })

  it('closes the dialog and clears the selection when the asset is archived out of this scope', () => {
    renderPanel(activeAssetNode)
    act(() => screen.getByTestId('setter').click())

    fireEvent.click(screen.getByRole('button', { name: 'Move…' }))
    fireEvent.click(screen.getByText('stub-archived'))

    expect(screen.queryByTestId('move-asset-dialog-stub')).not.toBeInTheDocument()
    expect(screen.getByText('Select an item to view details')).toBeInTheDocument()
  })

  it("shows the server's reason when a deletion is refused", async () => {
    deleteEmptyPortfolioMock.mockRejectedValue(new ApiError('Portfolio "Stale" still holds 1 asset(s).', 409))
    renderPanel(emptyPortfolioNode)
    fireEvent.click(screen.getByTestId('setter'))

    fireEvent.click(screen.getByRole('button', { name: 'Delete portfolio' }))

    await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('still holds'))
  })
})
