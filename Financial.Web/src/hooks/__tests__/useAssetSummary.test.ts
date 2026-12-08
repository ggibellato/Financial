import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AssetDetailsDto, AssetPriceDto, PortfolioAssetSummaryItemDto, SelectedNode } from '../../api/types'
import { createPreselectedNodeWrapper, createSelectedNodeWrapper } from '../../test-utils/selectedNodeTestWrapper'
import { deferred, never } from '../../test-utils/deferred'
import { useAssetSummary } from '../useAssetSummary'

const { getAssetDetailsMock, getCurrentPriceMock, getPortfolioAssetsSummaryMock } = vi.hoisted(() => ({
  getAssetDetailsMock: vi.fn<FinancialApiClient['getAssetDetails']>(),
  getCurrentPriceMock: vi.fn<FinancialApiClient['getCurrentPrice']>(),
  getPortfolioAssetsSummaryMock: vi.fn<FinancialApiClient['getPortfolioAssetsSummary']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAssetDetails: getAssetDetailsMock,
    getCurrentPrice: getCurrentPriceMock,
    getPortfolioAssetsSummary: getPortfolioAssetsSummaryMock,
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

const OTHER_ASSET_NODE: SelectedNode = {
  ...ASSET_NODE,
  assetName: 'TRPL4',
  ticker: 'TRPL4',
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
  totalCredits: 50,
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

const PRICE: AssetPriceDto = {
  exchange: 'BVMF',
  ticker: 'KLBN4',
  name: 'Klabin',
  price: 25,
  asOf: '2026-06-26T10:00:00',
  asOfDate: null,
  isManual: false,
  marketStatus: 'Current',
  source: 'Unknown',
  sourceReference: null,
  fetchIssue: null,
  fetchIssueSource: null,
}

const REFRESHED_ASSET_DETAILS: AssetDetailsDto = {
  ...ASSET_DETAILS,
  marketValue: 2500,
  costOfUnitsHeld: 2000,
  unrealisedGain: 500,
  resultPercent: null,
  resultWithCreditsPercent: null,
  priceAsOfDate: '2026-06-26',
  marketStatus: 'Current',
  priceOnlyReturn: 0.12,
  totalReturn: 0.15,
}

describe('useAssetSummary', () => {
  beforeEach(() => {
    getAssetDetailsMock.mockReset()
    getCurrentPriceMock.mockReset()
    getPortfolioAssetsSummaryMock.mockReset()
  })

  it('is_loading_from_the_first_render_when_mounted_on_a_selected_asset', () => {
    getAssetDetailsMock.mockReturnValue(never())
    getCurrentPriceMock.mockReturnValue(never())
    getPortfolioAssetsSummaryMock.mockReturnValue(never())
    const loadingByRender: boolean[] = []

    renderHook(
      () => {
        const summary = useAssetSummary()
        loadingByRender.push(summary.isLoadingAsset)
        return summary
      },
      { wrapper: createPreselectedNodeWrapper(ASSET_NODE) },
    )

    expect(loadingByRender[0]).toBe(true)
  })

  it('fetches_asset_details_on_asset_selection', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    getCurrentPriceMock.mockResolvedValue(PRICE)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useAssetSummary(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    expect(getAssetDetailsMock).toHaveBeenCalledWith('XPI', 'Acoes', 'KLBN4', 'active')
    expect(result.current.isLoadingAsset).toBe(false)
  })

  it('clears the asset when a node that is not an asset is chosen', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    getCurrentPriceMock.mockResolvedValue(PRICE)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useAssetSummary(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())

    setNode({ nodeType: 'Portfolio', brokerName: 'XPI', portfolioName: 'Acoes' })

    await waitFor(() => expect(result.current.asset).toBeNull())
    expect(result.current.isLoadingAsset).toBe(false)
  })

  it('loads the asset again on retry after a failed load', async () => {
    getAssetDetailsMock.mockRejectedValueOnce(new Error('Network error')).mockResolvedValue(ASSET_DETAILS)
    getCurrentPriceMock.mockReturnValue(never())
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useAssetSummary(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.assetError).toBe('Network error'))

    act(() => result.current.retryAsset())

    await waitFor(() => expect(result.current.asset).toEqual(ASSET_DETAILS))
    expect(result.current.assetError).toBeNull()
  })

  it('fetches_asset_details_with_historic_scope_when_context_scope_is_historic', async () => {
    const historicAsset = { ...ASSET_DETAILS, quantity: 0, totalSold: 250 }
    getAssetDetailsMock.mockResolvedValue(historicAsset)
    getPortfolioAssetsSummaryMock.mockResolvedValue([])
    const { wrapper, setNode } = createSelectedNodeWrapper('historic')
    renderHook(() => useAssetSummary(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => {
      expect(getAssetDetailsMock).toHaveBeenCalledWith('XPI', 'Acoes', 'KLBN4', 'historic')
    })
  })

  it('fetches_portfolio_weight_from_portfolio_summary_for_historic_asset', async () => {
    const historicAsset = { ...ASSET_DETAILS, quantity: 0, totalSold: 250, realisedGainLoss: -1750 }
    getAssetDetailsMock.mockResolvedValue(historicAsset)
    const summaryItem: PortfolioAssetSummaryItemDto = {
      assetName: 'KLBN4',
      ticker: 'KLBN4',
      exchange: 'BVMF',
      currencies: ['BRL'],
      class: 'Equity',
      segment: null,
      pickSource: null,
      firstInvestmentDate: '2024-01-01T00:00:00',
      currentQuantity: 0,
      averagePrice: 20,
      averageSellPrice: 21,
      totalBought: 2000,
      totalSold: 250,
      totalInvested: 1750,
      realisedGainLoss: -1750,
      realisedGainLossSharesOnly: -1750,
      portfolioWeight: 100,
      marketValue: null,
      costOfUnitsHeld: 0,
      unrealisedGain: null,
      resultPercent: null,
      resultWithCreditsPercent: null,
      priceAsOfDate: null,
      marketStatus: 'Current',
      isTrackedByBalance: false,
      priceOnlyReturn: null,
      totalReturn: null,
      totalReturnNetOfTax: null,
      totalCredits: 50,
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
    getPortfolioAssetsSummaryMock.mockResolvedValue([{ ...summaryItem, assetName: 'OTHER', portfolioWeight: 40 }, summaryItem])
    const { wrapper, setNode } = createSelectedNodeWrapper('historic')
    const { result } = renderHook(() => useAssetSummary(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.portfolioWeight).not.toBeNull())
    expect(getPortfolioAssetsSummaryMock).toHaveBeenCalledWith('XPI', 'Acoes', 'historic')
    expect(result.current.portfolioWeight).toBe(100)
    // realisedGainLoss comes directly from the asset details response, not a second round-trip
    expect(result.current.asset?.realisedGainLoss).toBe(-1750)
  })

  describe('balance-tracked holding', () => {
    const BALANCE_NODE: SelectedNode = { ...ASSET_NODE, isTrackedByBalance: true }
    const BALANCE_DETAILS: AssetDetailsDto = { ...ASSET_DETAILS, isTrackedByBalance: true, quantity: null, averagePrice: null }

    it('fetches no current price and offers no refresh', async () => {
      getAssetDetailsMock.mockResolvedValue(BALANCE_DETAILS)
      const { wrapper, setNode } = createSelectedNodeWrapper()
      const { result } = renderHook(() => useAssetSummary(), { wrapper })
      setNode(BALANCE_NODE)

      await waitFor(() => expect(result.current.asset).not.toBeNull())
      expect(getCurrentPriceMock).not.toHaveBeenCalled()
      expect(result.current.canRefresh).toBe(false)
    })

    it.each([
      ['Long', true],
      ['Flat', false],
    ] as const)('shows the current section by position, %s', async (positionType, expected) => {
      getAssetDetailsMock.mockResolvedValue({ ...BALANCE_DETAILS, positionType })
      const { wrapper, setNode } = createSelectedNodeWrapper()
      const { result } = renderHook(() => useAssetSummary(), { wrapper })
      setNode(BALANCE_NODE)

      await waitFor(() => expect(result.current.asset).not.toBeNull())
      expect(result.current.showCurrentSection).toBe(expected)
    })
  })

  it('skips_current_price_fetch_for_historic_scope', async () => {
    const historicAsset = { ...ASSET_DETAILS, quantity: 0, totalSold: 250 }
    getAssetDetailsMock.mockResolvedValue(historicAsset)
    getPortfolioAssetsSummaryMock.mockResolvedValue([])
    const { wrapper, setNode } = createSelectedNodeWrapper('historic')
    const { result } = renderHook(() => useAssetSummary(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    expect(getCurrentPriceMock).not.toHaveBeenCalled()
  })

  it('reports_the_server_computed_return_for_historic_scope_without_a_price_fetch', async () => {
    const historicAsset = { ...ASSET_DETAILS, quantity: 0, totalSold: 250, priceOnlyReturn: 0.08, totalReturn: 0.08 }
    getAssetDetailsMock.mockResolvedValue(historicAsset)
    getPortfolioAssetsSummaryMock.mockResolvedValue([])
    const { wrapper, setNode } = createSelectedNodeWrapper('historic')
    const { result } = renderHook(() => useAssetSummary(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset?.priceOnlyReturn).toBe(0.08))
    expect(getCurrentPriceMock).not.toHaveBeenCalled()
  })

  it('fetches_current_price_simultaneously_with_asset_details', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    getCurrentPriceMock.mockResolvedValue(PRICE)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    renderHook(() => useAssetSummary(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => {
      expect(getCurrentPriceMock).toHaveBeenCalledWith('BVMF', 'KLBN4', undefined, 'XPI', undefined, 'Acoes', 'KLBN4')
      expect(getAssetDetailsMock).toHaveBeenCalledWith('XPI', 'Acoes', 'KLBN4', 'active')
    })
  })

  it.each([
    ['a blank', ''],
    ['no', undefined],
  ])('fetches_current_price_for_cryptocurrency_asset_with_%s_exchange', async (_, exchange) => {
    const cryptoNode: SelectedNode = {
      nodeType: 'Asset',
      brokerName: 'Coinbase',
      portfolioName: 'Cryptocurrency',
      assetName: 'Bitcoin',
      ticker: 'BTC',
      exchange,
      positionType: 'Long',
      assetClass: 'Cryptocurrency',
    }
    getAssetDetailsMock.mockResolvedValue({ ...ASSET_DETAILS, name: 'Bitcoin', ticker: 'BTC', class: 'Cryptocurrency' })
    getCurrentPriceMock.mockResolvedValue({ ...PRICE, ticker: 'BTC', exchange: '' })
    const { wrapper, setNode } = createSelectedNodeWrapper()
    renderHook(() => useAssetSummary(), { wrapper })
    setNode(cryptoNode)
    await waitFor(() => {
      expect(getCurrentPriceMock).toHaveBeenCalledWith('', 'BTC', 'Cryptocurrency', 'Coinbase', undefined, 'Cryptocurrency', 'Bitcoin')
    })
  })

  it('fetches_current_price_for_bond_asset_without_exchange', async () => {
    const bondNode: SelectedNode = {
      nodeType: 'Asset',
      brokerName: 'XPI',
      portfolioName: 'Reserva',
      assetName: 'TESOURO IPCA+ 2029',
      ticker: 'TESOURO IPCA+ 2029',
      exchange: '',
      positionType: 'Long',
      assetClass: 'Bond',
    }
    getAssetDetailsMock.mockResolvedValue({
      ...ASSET_DETAILS,
      name: 'TESOURO IPCA+ 2029',
      ticker: 'TESOURO IPCA+ 2029',
      class: 'Bond',
    })
    getCurrentPriceMock.mockResolvedValue({ ...PRICE, ticker: 'TESOURO IPCA+ 2029', exchange: '' })
    const { wrapper, setNode } = createSelectedNodeWrapper()
    renderHook(() => useAssetSummary(), { wrapper })
    setNode(bondNode)
    await waitFor(() => {
      expect(getCurrentPriceMock).toHaveBeenCalledWith(
        '',
        'TESOURO IPCA+ 2029',
        'Bond',
        'XPI',
        'TESOURO IPCA+ 2029',
        'Reserva',
        'TESOURO IPCA+ 2029',
      )
    })
  })

  it('does_not_fetch_a_price_for_an_equity_with_no_exchange', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useAssetSummary(), { wrapper })

    setNode({ ...ASSET_NODE, exchange: '' })

    await waitFor(() => expect(result.current.asset).not.toBeNull())
    expect(getCurrentPriceMock).not.toHaveBeenCalled()
  })

  it('returns_isLoadingAsset_true_while_fetching', async () => {
    getAssetDetailsMock.mockReturnValue(never())
    getCurrentPriceMock.mockReturnValue(never())
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useAssetSummary(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.isLoadingAsset).toBe(true))
  })

  it('refetches_asset_details_after_a_successful_price_fetch', async () => {
    getAssetDetailsMock.mockResolvedValueOnce(ASSET_DETAILS).mockResolvedValueOnce(REFRESHED_ASSET_DETAILS)
    getCurrentPriceMock.mockResolvedValue(PRICE)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useAssetSummary(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset?.marketValue).toBe(REFRESHED_ASSET_DETAILS.marketValue))
    expect(result.current.asset?.unrealisedGain).toBe(REFRESHED_ASSET_DETAILS.unrealisedGain)
    expect(result.current.asset?.priceOnlyReturn).toBe(REFRESHED_ASSET_DETAILS.priceOnlyReturn)
    expect(result.current.asset?.totalReturn).toBe(REFRESHED_ASSET_DETAILS.totalReturn)
    expect(getAssetDetailsMock).toHaveBeenCalledTimes(2)
    expect(getAssetDetailsMock).toHaveBeenNthCalledWith(2, 'XPI', 'Acoes', 'KLBN4', 'active')
  })

  it('sets_asset_error_on_load_failure', async () => {
    getAssetDetailsMock.mockRejectedValue(new Error('Network error'))
    getCurrentPriceMock.mockReturnValue(never())
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useAssetSummary(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.assetError).toBe('Network error'))
    expect(result.current.asset).toBeNull()
    expect(result.current.isLoadingAsset).toBe(false)
  })

  it('sets_price_error_on_price_fetch_failure', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    getCurrentPriceMock.mockRejectedValue(new Error('Price unavailable'))
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useAssetSummary(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    await waitFor(() => expect(result.current.priceError).toBe('Price unavailable'))
    expect(result.current.isLoadingPrice).toBe(false)
    expect(result.current.assetError).toBeNull()
    expect(getAssetDetailsMock).toHaveBeenCalledTimes(1)
  })

  it('refresh_triggers_new_price_fetch', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    getCurrentPriceMock.mockResolvedValue(PRICE)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useAssetSummary(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.price).not.toBeNull())
    expect(getCurrentPriceMock).toHaveBeenCalledTimes(1)
    act(() => result.current.refresh())
    await waitFor(() => expect(getCurrentPriceMock).toHaveBeenCalledTimes(2))
  })

  it('disables_refresh_while_price_is_loading', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    getCurrentPriceMock.mockReturnValue(never())
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useAssetSummary(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.isLoadingPrice).toBe(true))
    expect(result.current.canRefresh).toBe(false)
  })

  it('resets_state_on_node_change', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    getCurrentPriceMock.mockResolvedValue(PRICE)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useAssetSummary(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset?.name).toBe('KLBN4'))
    getAssetDetailsMock.mockReturnValue(never())
    getCurrentPriceMock.mockReturnValue(never())
    setNode(OTHER_ASSET_NODE)
    await waitFor(() => expect(result.current.isLoadingAsset).toBe(true))
    expect(result.current.asset).toBeNull()
  })

  it('showCurrentSection_false_when_quantity_is_zero', async () => {
    const zeroQty = { ...ASSET_DETAILS, quantity: 0 }
    getAssetDetailsMock.mockResolvedValue(zeroQty)
    getCurrentPriceMock.mockResolvedValue(PRICE)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useAssetSummary(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    expect(result.current.showCurrentSection).toBe(false)
  })

  it('showCurrentSection_false_when_average_price_is_zero', async () => {
    const zeroPx = { ...ASSET_DETAILS, averagePrice: 0 }
    getAssetDetailsMock.mockResolvedValue(zeroPx)
    getCurrentPriceMock.mockResolvedValue(PRICE)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useAssetSummary(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    expect(result.current.showCurrentSection).toBe(false)
  })

  it('showCurrentSection_true_when_both_nonzero', async () => {
    getAssetDetailsMock.mockResolvedValue(ASSET_DETAILS)
    getCurrentPriceMock.mockResolvedValue(PRICE)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useAssetSummary(), { wrapper })
    setNode(ASSET_NODE)
    await waitFor(() => expect(result.current.asset).not.toBeNull())
    expect(result.current.showCurrentSection).toBe(true)
  })

  describe('responses for an asset the user has already left', () => {
    const OTHER_DETAILS: AssetDetailsDto = { ...ASSET_DETAILS, name: 'TRPL4' }
    const OTHER_PRICE: AssetPriceDto = { ...PRICE, ticker: 'TRPL4', price: 30 }
    type HookResult = { current: ReturnType<typeof useAssetSummary> }

    function answerOtherAssetOnly() {
      getAssetDetailsMock.mockImplementation((_broker, _portfolio, assetName) =>
        assetName === 'TRPL4' ? Promise.resolve(OTHER_DETAILS) : never<AssetDetailsDto>())
      getCurrentPriceMock.mockImplementation((_exchange, ticker) =>
        ticker === 'TRPL4' ? Promise.resolve(OTHER_PRICE) : never<AssetPriceDto>())
    }

    async function moveToOtherAsset(setNode: (node: SelectedNode) => void, result: HookResult) {
      answerOtherAssetOnly()
      setNode(OTHER_ASSET_NODE)
      await waitFor(() => {
        expect(result.current.asset?.name).toBe('TRPL4')
        expect(result.current.price?.price).toBe(30)
      })
    }

    function expectOtherAssetUntouched(result: HookResult) {
      expect(result.current.asset).toEqual(OTHER_DETAILS)
      expect(result.current.price).toEqual(OTHER_PRICE)
      expect(result.current.assetError).toBeNull()
      expect(result.current.priceError).toBeNull()
      expect(result.current.isLoadingPrice).toBe(false)
    }

    async function renderOnAssetThenLeave() {
      const { wrapper, setNode } = createSelectedNodeWrapper()
      const { result } = renderHook(() => useAssetSummary(), { wrapper })
      setNode(ASSET_NODE)
      await waitFor(() => expect(getCurrentPriceMock).toHaveBeenCalledOnce())
      await moveToOtherAsset(setNode, result)
      return result
    }

    async function startWithPendingDetails() {
      const pending = deferred<AssetDetailsDto>()
      getAssetDetailsMock.mockReturnValueOnce(pending.promise)
      getCurrentPriceMock.mockReturnValueOnce(never())
      return { result: await renderOnAssetThenLeave(), pending }
    }

    async function startWithPendingPrice() {
      const pending = deferred<AssetPriceDto>()
      getAssetDetailsMock.mockResolvedValueOnce(ASSET_DETAILS)
      getCurrentPriceMock.mockReturnValueOnce(pending.promise)
      return { result: await renderOnAssetThenLeave(), pending }
    }

    it('ignores_a_late_asset_details_success_for_the_previous_asset', async () => {
      const { result, pending } = await startWithPendingDetails()

      await act(async () => pending.resolve(ASSET_DETAILS))

      expectOtherAssetUntouched(result)
    })

    it('ignores_a_late_asset_details_failure_for_the_previous_asset', async () => {
      const { result, pending } = await startWithPendingDetails()

      await act(async () => pending.reject(new Error('Load failed')))

      expectOtherAssetUntouched(result)
    })

    it('ignores_a_late_price_and_skips_its_chained_refresh_for_the_previous_asset', async () => {
      const { result, pending } = await startWithPendingPrice()
      getAssetDetailsMock.mockResolvedValue(REFRESHED_ASSET_DETAILS)

      await act(async () => pending.resolve(PRICE))

      expectOtherAssetUntouched(result)
      expect(getAssetDetailsMock.mock.calls.filter(([, , assetName]) => assetName === 'KLBN4')).toHaveLength(1)
    })

    it('ignores_a_late_price_failure_for_the_previous_asset', async () => {
      const { result, pending } = await startWithPendingPrice()

      await act(async () => pending.reject(new Error('Price fetch failed')))

      expectOtherAssetUntouched(result)
    })

    it('clears_the_price_loading_state_when_the_next_asset_has_no_price_to_fetch', async () => {
      const pending = deferred<AssetPriceDto>()
      const unpricedNode: SelectedNode = { ...OTHER_ASSET_NODE, ticker: undefined, exchange: undefined }
      getAssetDetailsMock.mockImplementation((_broker, _portfolio, assetName) =>
        Promise.resolve(assetName === 'TRPL4' ? OTHER_DETAILS : ASSET_DETAILS))
      getCurrentPriceMock.mockReturnValueOnce(pending.promise)
      const { wrapper, setNode } = createSelectedNodeWrapper()
      const { result } = renderHook(() => useAssetSummary(), { wrapper })
      setNode(ASSET_NODE)
      await waitFor(() => expect(result.current.isLoadingPrice).toBe(true))

      setNode(unpricedNode)
      await waitFor(() => expect(result.current.asset?.name).toBe('TRPL4'))
      await act(async () => pending.resolve(PRICE))

      expect(getCurrentPriceMock).toHaveBeenCalledOnce()
      expect(result.current.isLoadingPrice).toBe(false)
      expect(result.current.canRefresh).toBe(true)
      expect(result.current.price).toBeNull()
    })

    it('ignores_a_late_chained_valuation_refresh_for_the_previous_asset', async () => {
      const refresh = deferred<AssetDetailsDto>()
      getAssetDetailsMock.mockResolvedValueOnce(ASSET_DETAILS).mockReturnValueOnce(refresh.promise)
      getCurrentPriceMock.mockResolvedValueOnce(PRICE)
      const { wrapper, setNode } = createSelectedNodeWrapper()
      const { result } = renderHook(() => useAssetSummary(), { wrapper })
      setNode(ASSET_NODE)
      await waitFor(() => expect(getAssetDetailsMock).toHaveBeenCalledTimes(2))
      await moveToOtherAsset(setNode, result)

      await act(async () => refresh.resolve(REFRESHED_ASSET_DETAILS))

      expectOtherAssetUntouched(result)
    })

    it('ignores_a_late_historic_portfolio_weight_for_the_previous_asset', async () => {
      const pending = deferred<PortfolioAssetSummaryItemDto[]>()
      getAssetDetailsMock.mockImplementation((_broker, _portfolio, assetName) =>
        Promise.resolve(assetName === 'TRPL4' ? OTHER_DETAILS : ASSET_DETAILS))
      getPortfolioAssetsSummaryMock.mockReturnValueOnce(pending.promise).mockResolvedValue([])
      const { wrapper, setNode } = createSelectedNodeWrapper('historic')
      const { result } = renderHook(() => useAssetSummary(), { wrapper })
      setNode(ASSET_NODE)
      await waitFor(() => expect(getPortfolioAssetsSummaryMock).toHaveBeenCalledOnce())
      setNode(OTHER_ASSET_NODE)
      await waitFor(() => expect(result.current.asset?.name).toBe('TRPL4'))
      await waitFor(() => expect(getPortfolioAssetsSummaryMock).toHaveBeenCalledTimes(2))

      await act(async () => pending.resolve([{ assetName: 'KLBN4', portfolioWeight: 55 } as PortfolioAssetSummaryItemDto]))

      expect(result.current.portfolioWeight).toBeNull()
    })
  })
})
