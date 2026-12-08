import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AssetPriceDto, PortfolioAssetSummaryItemDto, SelectedNode } from '../../api/types'
import { createPreselectedNodeWrapper, createSelectedNodeWrapper } from '../../test-utils/selectedNodeTestWrapper'
import { deferred, never } from '../../test-utils/deferred'
import { usePortfolioAssetSummary } from '../usePortfolioAssetSummary'

const { getPortfolioAssetsSummaryMock, getCurrentPriceMock } = vi.hoisted(() => ({
  getPortfolioAssetsSummaryMock: vi.fn<FinancialApiClient['getPortfolioAssetsSummary']>(),
  getCurrentPriceMock: vi.fn<FinancialApiClient['getCurrentPrice']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getPortfolioAssetsSummary: getPortfolioAssetsSummaryMock,
    getCurrentPrice: getCurrentPriceMock,
  } as Partial<FinancialApiClient>,
}))

const BROKER_NODE: SelectedNode = {
  nodeType: 'Broker',
  brokerName: 'XPI',
  currency: 'BRL',
}

const PORTFOLIO_NODE: SelectedNode = {
  nodeType: 'Portfolio',
  brokerName: 'XPI',
  portfolioName: 'Acoes',
}

const ASSET_NODE: SelectedNode = {
  nodeType: 'Asset',
  brokerName: 'XPI',
  portfolioName: 'Acoes',
  assetName: 'KLBN4',
  ticker: 'KLBN4',
  exchange: 'BVMF',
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
  portfolioWeight: 71.4,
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
  totalCredits: 125,
  lastMonthCredits: 50,
  lastCreditMonth: '2022-09',
  lastMonthCreditsPercent: 2.0,
  creditFrequencyPerYear: 12,
  estimatedAnnualCredits: 600,
  estimatedAnnualPercent: 24.0,
  currentMonthCredits: 0,
  investedWeight: null,
  creditsPercentOfInvested: null,
  monthlyYieldPercent: null,
  aprPercent: null,
  lastCreditPercentOfMarketValue: null,
}

const ITEM_2: PortfolioAssetSummaryItemDto = {
  assetName: 'MXRF11',
  ticker: 'MXRF11',
  exchange: 'BVMF',
  currencies: ['BRL'],
  class: 'RealEstate',
  segment: null,
  pickSource: null,
  firstInvestmentDate: '2021-05-15T00:00:00',
  currentQuantity: 10,
  averagePrice: 100,
  averageSellPrice: null,
  totalBought: 1000,
  totalSold: 0,
  totalInvested: 1000,
  realisedGainLoss: 0,
  realisedGainLossSharesOnly: 0,
  portfolioWeight: 28.6,
  marketValue: null,
  costOfUnitsHeld: 1000,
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

const PRICE_DTO: AssetPriceDto = {
  exchange: 'BVMF',
  ticker: 'ALZR11',
  name: 'ALZR11',
  price: 100.5,
  asOf: '2024-01-01T10:00:00',
  asOfDate: null,
  isManual: false,
  marketStatus: 'Current',
  source: 'Unknown',
  sourceReference: null,
  fetchIssue: null,
  fetchIssueSource: null,
}

describe('usePortfolioAssetSummary', () => {
  beforeEach(() => {
    getPortfolioAssetsSummaryMock.mockReset()
    getCurrentPriceMock.mockReset()
  })

  it('calls_getPortfolioAssetsSummary_on_portfolio_node_selection', async () => {
    getPortfolioAssetsSummaryMock.mockResolvedValue([ITEM_1])
    getCurrentPriceMock.mockReturnValue(never())
    const { wrapper, setNode } = createSelectedNodeWrapper()
    renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)
    await waitFor(() => {
      expect(getPortfolioAssetsSummaryMock).toHaveBeenCalledWith('XPI', 'Acoes', 'active')
    })
  })

  it('forwards_historic_scope_from_context', async () => {
    getPortfolioAssetsSummaryMock.mockResolvedValue([{ ...ITEM_1, realisedGainLoss: -50 }])
    const { wrapper, setNode } = createSelectedNodeWrapper('historic')
    renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)
    await waitFor(() => {
      expect(getPortfolioAssetsSummaryMock).toHaveBeenCalledWith('XPI', 'Acoes', 'historic')
    })
  })

  it('skips_current_price_fetch_for_historic_scope', async () => {
    getPortfolioAssetsSummaryMock.mockResolvedValue([{ ...ITEM_1, realisedGainLoss: -50 }])
    const { wrapper, setNode } = createSelectedNodeWrapper('historic')
    const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)
    await waitFor(() => expect(result.current.items).not.toBeNull())
    expect(getCurrentPriceMock).not.toHaveBeenCalled()
    expect(result.current.rowPrices[0].isLoading).toBe(false)
    expect(result.current.rowPrices[0].currentPrice).toBeNull()
  })

  it('does_not_fetch_when_broker_node_selected', async () => {
    const { wrapper, setNode } = createSelectedNodeWrapper()
    renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(BROKER_NODE)
    await act(async () => {})
    expect(getPortfolioAssetsSummaryMock).not.toHaveBeenCalled()
  })

  it('does_not_fetch_when_asset_node_selected', async () => {
    const { wrapper, setNode } = createSelectedNodeWrapper()
    renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(ASSET_NODE)
    await act(async () => {})
    expect(getPortfolioAssetsSummaryMock).not.toHaveBeenCalled()
  })

  it('is_loading_from_the_first_render_when_mounted_on_a_selected_portfolio', () => {
    getPortfolioAssetsSummaryMock.mockReturnValue(never())
    const wrapper = createPreselectedNodeWrapper(PORTFOLIO_NODE)
    const loadingByRender: boolean[] = []

    renderHook(
      () => {
        const summary = usePortfolioAssetSummary()
        loadingByRender.push(summary.isLoading)
        return summary
      },
      { wrapper },
    )

    expect(loadingByRender[0]).toBe(true)
  })

  it('sets_isLoading_true_while_fetch_in_progress', async () => {
    getPortfolioAssetsSummaryMock.mockReturnValue(never())
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)
    await waitFor(() => expect(result.current.isLoading).toBe(true))
  })

  it('populates_items_on_successful_fetch', async () => {
    getPortfolioAssetsSummaryMock.mockResolvedValue([ITEM_1, ITEM_2])
    getCurrentPriceMock.mockReturnValue(never())
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)
    await waitFor(() => expect(result.current.items).not.toBeNull())
    expect(result.current.items).toHaveLength(2)
    expect(result.current.items![0].assetName).toBe('ALZR11')
    expect(result.current.items![0].totalCredits).toBe(125)
  })

  it('sets_error_on_fetch_failure', async () => {
    getPortfolioAssetsSummaryMock.mockRejectedValue(new Error('Network error'))
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)
    await waitFor(() => expect(result.current.error).toBe('Network error'))
    expect(result.current.items).toBeNull()
    expect(result.current.isLoading).toBe(false)
  })

  it('resets_state_on_node_change', async () => {
    getPortfolioAssetsSummaryMock.mockResolvedValue([ITEM_1])
    getCurrentPriceMock.mockReturnValue(never())
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)
    await waitFor(() => expect(result.current.items).not.toBeNull())

    setNode(BROKER_NODE)
    await waitFor(() => {
      expect(result.current.items).toBeNull()
      expect(result.current.isLoading).toBe(false)
    })
  })

  it('retry_re_triggers_fetch', async () => {
    getPortfolioAssetsSummaryMock.mockRejectedValueOnce(new Error('Fail'))
    getPortfolioAssetsSummaryMock.mockResolvedValue([ITEM_1])
    getCurrentPriceMock.mockReturnValue(never())
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)
    await waitFor(() => expect(result.current.error).toBe('Fail'))

    act(() => result.current.retry())
    await waitFor(() => expect(result.current.items).not.toBeNull())
    expect(getPortfolioAssetsSummaryMock).toHaveBeenCalledTimes(2)
  })

  it('fires_getCurrentPrice_for_each_item_after_fetch', async () => {
    getPortfolioAssetsSummaryMock.mockResolvedValue([ITEM_1, ITEM_2])
    getCurrentPriceMock.mockReturnValue(never())
    const { wrapper, setNode } = createSelectedNodeWrapper()
    renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)
    await waitFor(() => expect(getCurrentPriceMock).toHaveBeenCalledTimes(2))
    expect(getCurrentPriceMock).toHaveBeenCalledWith('BVMF', 'ALZR11', 'RealEstate', 'XPI', 'ALZR11', 'Acoes', 'ALZR11')
    expect(getCurrentPriceMock).toHaveBeenCalledWith('BVMF', 'MXRF11', 'RealEstate', 'XPI', 'MXRF11', 'Acoes', 'MXRF11')
  })

  it('fires_getCurrentPrice_for_cryptocurrency_item_with_blank_exchange', async () => {
    const cryptoItem: PortfolioAssetSummaryItemDto = { ...ITEM_1, assetName: 'Bitcoin', ticker: 'BTC', exchange: '', class: 'Cryptocurrency' }
    const coinbaseNode: SelectedNode = { nodeType: 'Portfolio', brokerName: 'Coinbase', portfolioName: 'Cryptocurrency' }
    getPortfolioAssetsSummaryMock.mockResolvedValue([cryptoItem])
    getCurrentPriceMock.mockResolvedValue(PRICE_DTO)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(coinbaseNode)
    await waitFor(() =>
      expect(getCurrentPriceMock).toHaveBeenCalledWith('', 'BTC', 'Cryptocurrency', 'Coinbase', 'Bitcoin', 'Cryptocurrency', 'Bitcoin'),
    )
  })

  it('fires_getCurrentPrice_with_name_for_bond_item_with_blank_exchange', async () => {
    const bondItem: PortfolioAssetSummaryItemDto = {
      ...ITEM_1,
      assetName: 'TESOURO IPCA+ 2029',
      ticker: 'TESOURO IPCA+ 2029',
      exchange: '',
      class: 'Bond',
    }
    const reservaNode: SelectedNode = { nodeType: 'Portfolio', brokerName: 'XPI', portfolioName: 'Reserva' }
    getPortfolioAssetsSummaryMock.mockResolvedValue([bondItem])
    getCurrentPriceMock.mockResolvedValue({ ...PRICE_DTO, ticker: 'TESOURO IPCA+ 2029', exchange: '', price: 3775.97 })
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(reservaNode)
    await waitFor(() =>
      expect(getCurrentPriceMock).toHaveBeenCalledWith('', 'TESOURO IPCA+ 2029', 'Bond', 'XPI', 'TESOURO IPCA+ 2029', 'Reserva', 'TESOURO IPCA+ 2029'),
    )
    await waitFor(() => expect(result.current.rowPrices[0]?.isLoading).toBe(false))
    expect(result.current.rowPrices[0].currentPrice).toBe(3775.97)
    expect(result.current.rowPrices[0].fetchFailed).toBe(false)
  })

  it('sets_row_price_isManual_true_when_price_falls_back_to_a_manual_entry', async () => {
    getPortfolioAssetsSummaryMock.mockResolvedValue([ITEM_1])
    getCurrentPriceMock.mockResolvedValue({ ...PRICE_DTO, isManual: true })
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)

    await waitFor(() => expect(result.current.rowPrices[0]?.isLoading).toBe(false))
    expect(result.current.rowPrices[0].isManual).toBe(true)
  })

  it('sets_row_price_isManual_false_when_price_comes_from_a_live_fetch', async () => {
    getPortfolioAssetsSummaryMock.mockResolvedValue([ITEM_1])
    getCurrentPriceMock.mockResolvedValue(PRICE_DTO)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)

    await waitFor(() => expect(result.current.rowPrices[0]?.isLoading).toBe(false))
    expect(result.current.rowPrices[0].isManual).toBe(false)
  })

  it('sets_row_price_loading_true_after_items_arrive', async () => {
    getPortfolioAssetsSummaryMock.mockResolvedValue([ITEM_1])
    getCurrentPriceMock.mockReturnValue(never())
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)
    await waitFor(() => expect(result.current.items).not.toBeNull())
    expect(result.current.rowPrices).toEqual([{ isLoading: true, currentPrice: null, fetchFailed: false, isManual: false }])
  })

  it('populates_row_price_on_price_success', async () => {
    getPortfolioAssetsSummaryMock.mockResolvedValue([ITEM_1])
    getCurrentPriceMock.mockResolvedValue(PRICE_DTO)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)
    await waitFor(() => expect(result.current.rowPrices[0]?.isLoading).toBe(false))
    expect(result.current.rowPrices[0].currentPrice).toBe(100.5)
    expect(result.current.rowPrices[0].fetchFailed).toBe(false)
  })

  it('sets_row_fetch_failed_on_price_error', async () => {
    getPortfolioAssetsSummaryMock.mockResolvedValue([ITEM_1])
    getCurrentPriceMock.mockRejectedValue(new Error('Price fetch failed'))
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)
    await waitFor(() => expect(result.current.rowPrices[0]?.fetchFailed).toBe(true))
    expect(result.current.rowPrices).toEqual([{ isLoading: false, currentPrice: null, fetchFailed: true, isManual: false }])
  })

  it('failed_price_for_one_row_does_not_affect_other_rows', async () => {
    const failing = deferred<AssetPriceDto>()
    getPortfolioAssetsSummaryMock.mockResolvedValue([ITEM_1, ITEM_2])
    getCurrentPriceMock.mockReturnValueOnce(failing.promise).mockResolvedValueOnce(PRICE_DTO)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)
    await waitFor(() => expect(result.current.rowPrices[1]?.isLoading).toBe(false))

    await act(async () => failing.reject(new Error('Price fetch failed')))

    expect(result.current.rowPrices[0].fetchFailed).toBe(true)
    expect(result.current.rowPrices[1].currentPrice).toBe(100.5)
    expect(result.current.rowPrices[1].fetchFailed).toBe(false)
  })

  it('does_not_request_a_current_price_for_a_balance_row', async () => {
    const balance: PortfolioAssetSummaryItemDto = { ...ITEM_2, assetName: 'GRAO', currentQuantity: null, averagePrice: null, isTrackedByBalance: true }
    getPortfolioAssetsSummaryMock.mockResolvedValue([ITEM_1, balance])
    getCurrentPriceMock.mockReturnValue(never())
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)

    await waitFor(() => expect(getCurrentPriceMock).toHaveBeenCalledTimes(1))
    expect(getCurrentPriceMock).toHaveBeenCalledWith('BVMF', 'ALZR11', 'RealEstate', 'XPI', 'ALZR11', 'Acoes', 'ALZR11')
    expect(result.current.rowPrices).toEqual([
      { isLoading: true, currentPrice: null, fetchFailed: false, isManual: false },
      { isLoading: false, currentPrice: null, fetchFailed: false, isManual: false },
    ])
  })

  it('still_refreshes_the_summary_once_the_fetched_rows_settle_beside_a_balance_row', async () => {
    const balance: PortfolioAssetSummaryItemDto = { ...ITEM_2, assetName: 'GRAO', currentQuantity: null, averagePrice: null, isTrackedByBalance: true }
    getPortfolioAssetsSummaryMock.mockResolvedValue([ITEM_1, balance])
    getCurrentPriceMock.mockResolvedValue(PRICE_DTO)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)

    await waitFor(() => expect(getPortfolioAssetsSummaryMock).toHaveBeenCalledTimes(2))
  })

  it('does_not_reread_the_summary_when_every_row_is_tracked_by_balance', async () => {
    const balance: PortfolioAssetSummaryItemDto = { ...ITEM_2, assetName: 'GRAO', currentQuantity: null, averagePrice: null, isTrackedByBalance: true }
    getPortfolioAssetsSummaryMock.mockResolvedValue([balance])
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)

    await waitFor(() => expect(result.current.items).not.toBeNull())
    await act(async () => {})
    expect(getCurrentPriceMock).not.toHaveBeenCalled()
    expect(getPortfolioAssetsSummaryMock).toHaveBeenCalledTimes(1)
  })

  it('refreshes_the_summary_after_all_row_price_fetches_settle', async () => {
    const refreshedItem: PortfolioAssetSummaryItemDto = {
      ...ITEM_1,
      marketValue: 2512.5,
      unrealisedGain: 12.5,
      resultPercent: null,
      resultWithCreditsPercent: null,
      priceOnlyReturn: 0.05,
      totalReturn: 0.07,
    }
    getPortfolioAssetsSummaryMock.mockResolvedValueOnce([ITEM_1]).mockResolvedValueOnce([refreshedItem])
    getCurrentPriceMock.mockResolvedValue(PRICE_DTO)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)

    await waitFor(() => expect(result.current.items?.[0].marketValue).toBe(2512.5))
    expect(result.current.items?.[0].priceOnlyReturn).toBe(0.05)
    expect(getPortfolioAssetsSummaryMock).toHaveBeenCalledTimes(2)
  })

  it('refreshes_the_summary_even_when_a_row_price_fetch_fails', async () => {
    const refreshedItems: PortfolioAssetSummaryItemDto[] = [ITEM_1, ITEM_2]
    getPortfolioAssetsSummaryMock.mockResolvedValueOnce([ITEM_1, ITEM_2]).mockResolvedValueOnce(refreshedItems)
    getCurrentPriceMock.mockRejectedValueOnce(new Error('boom')).mockResolvedValueOnce(PRICE_DTO)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)

    await waitFor(() => expect(getPortfolioAssetsSummaryMock).toHaveBeenCalledTimes(2))
    expect(result.current.rowPrices[0].fetchFailed).toBe(true)
    expect(result.current.rowPrices[1].currentPrice).toBe(100.5)
  })

  it('does_not_refresh_the_summary_for_historic_scope', async () => {
    getPortfolioAssetsSummaryMock.mockResolvedValue([ITEM_1])
    const { wrapper, setNode } = createSelectedNodeWrapper('historic')
    const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
    setNode(PORTFOLIO_NODE)

    await waitFor(() => expect(result.current.items).not.toBeNull())
    expect(getCurrentPriceMock).not.toHaveBeenCalled()
    await act(async () => {})
    expect(getPortfolioAssetsSummaryMock).toHaveBeenCalledTimes(1)
  })

  describe('responses for a portfolio the user has already left', () => {
    const OTHER_PORTFOLIO_NODE: SelectedNode = { ...PORTFOLIO_NODE, portfolioName: 'FIIs' }
    const OTHER_PRICE: AssetPriceDto = { ...PRICE_DTO, ticker: 'MXRF11', price: 9.75 }
    type HookResult = { current: ReturnType<typeof usePortfolioAssetSummary> }

    function answerOnlyFor(portfolio: string, items: PortfolioAssetSummaryItemDto[]) {
      return (_broker: string, portfolioName: string) =>
        portfolioName === portfolio ? Promise.resolve(items) : never<PortfolioAssetSummaryItemDto[]>()
    }

    async function moveToOtherPortfolio(setNode: (node: SelectedNode) => void, result: HookResult) {
      getPortfolioAssetsSummaryMock.mockImplementation(answerOnlyFor('FIIs', [ITEM_2]))
      getCurrentPriceMock.mockResolvedValue(OTHER_PRICE)
      setNode(OTHER_PORTFOLIO_NODE)
      await waitFor(() => expect(result.current.rowPrices[0]?.currentPrice).toBe(9.75))
    }

    function expectOtherPortfolioUntouched(result: HookResult) {
      expect(result.current.items).toEqual([ITEM_2])
      expect(result.current.rowPrices).toEqual([{ isLoading: false, currentPrice: 9.75, fetchFailed: false, isManual: false }])
      expect(result.current.error).toBeNull()
    }

    async function startPendingSummary() {
      const pending = deferred<PortfolioAssetSummaryItemDto[]>()
      getPortfolioAssetsSummaryMock.mockReturnValueOnce(pending.promise)
      const { wrapper, setNode } = createSelectedNodeWrapper()
      const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
      setNode(PORTFOLIO_NODE)
      await waitFor(() => expect(getPortfolioAssetsSummaryMock).toHaveBeenCalledOnce())
      await moveToOtherPortfolio(setNode, result)
      return { result, pending }
    }

    async function startPendingRowPrice() {
      const pending = deferred<AssetPriceDto>()
      getPortfolioAssetsSummaryMock.mockImplementation(answerOnlyFor('Acoes', [ITEM_1]))
      getCurrentPriceMock.mockReturnValueOnce(pending.promise)
      const { wrapper, setNode } = createSelectedNodeWrapper()
      const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
      setNode(PORTFOLIO_NODE)
      await waitFor(() => expect(getCurrentPriceMock).toHaveBeenCalledOnce())
      await moveToOtherPortfolio(setNode, result)
      return { result, pending }
    }

    it('ignores_a_late_summary_success_for_the_previous_portfolio', async () => {
      const { result, pending } = await startPendingSummary()

      await act(async () => pending.resolve([ITEM_1]))

      expectOtherPortfolioUntouched(result)
      expect(getCurrentPriceMock).toHaveBeenCalledOnce()
    })

    it('ignores_a_late_summary_failure_for_the_previous_portfolio', async () => {
      const { result, pending } = await startPendingSummary()

      await act(async () => pending.reject(new Error('Load failed')))

      expectOtherPortfolioUntouched(result)
    })

    it('ignores_a_late_row_price_written_to_the_same_row_index_of_the_previous_portfolio', async () => {
      const { result, pending } = await startPendingRowPrice()

      await act(async () => pending.resolve({ ...PRICE_DTO, price: 999, isManual: true }))

      expectOtherPortfolioUntouched(result)
      expect(getPortfolioAssetsSummaryMock.mock.calls.filter(([, portfolioName]) => portfolioName === 'Acoes')).toHaveLength(1)
    })

    it('does_not_reread_the_valuation_of_a_portfolio_left_while_its_prices_were_loading', async () => {
      const secondRow = deferred<AssetPriceDto>()
      getPortfolioAssetsSummaryMock.mockImplementation(answerOnlyFor('Acoes', [ITEM_1, ITEM_2]))
      getCurrentPriceMock.mockResolvedValueOnce(PRICE_DTO).mockReturnValueOnce(secondRow.promise)
      const { wrapper, setNode } = createSelectedNodeWrapper()
      const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
      setNode(PORTFOLIO_NODE)
      await waitFor(() => expect(result.current.rowPrices[0]?.currentPrice).toBe(100.5))
      await moveToOtherPortfolio(setNode, result)

      await act(async () => secondRow.resolve(PRICE_DTO))

      expect(getPortfolioAssetsSummaryMock.mock.calls.filter(([, portfolioName]) => portfolioName === 'Acoes')).toHaveLength(1)
    })

    it('ignores_a_late_row_price_failure_for_the_previous_portfolio', async () => {
      const { result, pending } = await startPendingRowPrice()

      await act(async () => pending.reject(new Error('Price fetch failed')))

      expectOtherPortfolioUntouched(result)
    })

    it('ignores_a_late_valuation_refresh_for_the_previous_portfolio', async () => {
      const refresh = deferred<PortfolioAssetSummaryItemDto[]>()
      getPortfolioAssetsSummaryMock.mockResolvedValueOnce([ITEM_1]).mockReturnValueOnce(refresh.promise)
      getCurrentPriceMock.mockResolvedValueOnce(PRICE_DTO)
      const { wrapper, setNode } = createSelectedNodeWrapper()
      const { result } = renderHook(() => usePortfolioAssetSummary(), { wrapper })
      setNode(PORTFOLIO_NODE)
      await waitFor(() => expect(getPortfolioAssetsSummaryMock).toHaveBeenCalledTimes(2))
      await moveToOtherPortfolio(setNode, result)

      await act(async () => refresh.resolve([{ ...ITEM_1, marketValue: 1 }]))

      expectOtherPortfolioUntouched(result)
    })
  })
})
