import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { PortfolioBreakdownItemDto, SelectedNode } from '../../api/types'
import { createSelectedNodeWrapper, isLoadingOnFirstRender } from '../../test-utils/selectedNodeTestWrapper'
import { never } from '../../test-utils/deferred'
import { useBrokerBreakdown } from '../useBrokerBreakdown'

const { getBrokerBreakdownMock } = vi.hoisted(() => ({
  getBrokerBreakdownMock: vi.fn<FinancialApiClient['getBrokerBreakdown']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getBrokerBreakdown: getBrokerBreakdownMock,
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

const BREAKDOWN_DTO: PortfolioBreakdownItemDto[] = [
  {
    portfolioName: 'Acoes',
    totalInvested: 38639.49,
    assets: [
      { assetName: 'BBAS3', totalInvested: 9850.4, segment: null },
      { assetName: 'KLBN4', totalInvested: 3737.48, segment: null },
    ],
  },
]

describe('useBrokerBreakdown', () => {
  beforeEach(() => {
    getBrokerBreakdownMock.mockReset()
  })

  it('is_loading_from_the_first_render_when_mounted_on_a_selected_broker', () => {
    getBrokerBreakdownMock.mockReturnValue(never())
    expect(isLoadingOnFirstRender(() => useBrokerBreakdown(), BROKER_NODE)).toBe(true)
  })

  it('calls_getBrokerBreakdown_on_broker_node_selection', async () => {
    getBrokerBreakdownMock.mockResolvedValue(BREAKDOWN_DTO)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    renderHook(() => useBrokerBreakdown(), { wrapper })
    setNode(BROKER_NODE)
    await waitFor(() => {
      expect(getBrokerBreakdownMock).toHaveBeenCalledWith('XPI', 'active')
    })
  })

  it('forwards_historic_scope_from_context', async () => {
    getBrokerBreakdownMock.mockResolvedValue(BREAKDOWN_DTO)
    const { wrapper, setNode } = createSelectedNodeWrapper('historic')
    renderHook(() => useBrokerBreakdown(), { wrapper })
    setNode(BROKER_NODE)
    await waitFor(() => {
      expect(getBrokerBreakdownMock).toHaveBeenCalledWith('XPI', 'historic')
    })
  })

  it('does_not_fetch_on_portfolio_node_selection', async () => {
    const { wrapper, setNode } = createSelectedNodeWrapper()
    renderHook(() => useBrokerBreakdown(), { wrapper })
    setNode(PORTFOLIO_NODE)
    await act(async () => {})
    expect(getBrokerBreakdownMock).not.toHaveBeenCalled()
  })

  it('does_not_fetch_on_asset_node_selection', async () => {
    const { wrapper, setNode } = createSelectedNodeWrapper()
    renderHook(() => useBrokerBreakdown(), { wrapper })
    setNode(ASSET_NODE)
    await act(async () => {})
    expect(getBrokerBreakdownMock).not.toHaveBeenCalled()
  })

  it('populates_breakdown_on_successful_fetch', async () => {
    getBrokerBreakdownMock.mockResolvedValue(BREAKDOWN_DTO)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useBrokerBreakdown(), { wrapper })
    setNode(BROKER_NODE)
    await waitFor(() => expect(result.current.breakdown).not.toBeNull())
    expect(result.current.breakdown).toEqual(BREAKDOWN_DTO)
  })

  it('sets_error_on_fetch_failure', async () => {
    getBrokerBreakdownMock.mockRejectedValue(new Error('Network error'))
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useBrokerBreakdown(), { wrapper })
    setNode(BROKER_NODE)
    await waitFor(() => expect(result.current.error).toBe('Network error'))
    expect(result.current.breakdown).toBeNull()
  })

  it('resets_state_on_node_change_to_non_broker', async () => {
    getBrokerBreakdownMock.mockResolvedValue(BREAKDOWN_DTO)
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useBrokerBreakdown(), { wrapper })
    setNode(BROKER_NODE)
    await waitFor(() => expect(result.current.breakdown).not.toBeNull())

    setNode(PORTFOLIO_NODE)
    await waitFor(() => expect(result.current.breakdown).toBeNull())
  })

  it('does_not_fetch_when_no_node_selected', async () => {
    const { wrapper, setNode } = createSelectedNodeWrapper()
    const { result } = renderHook(() => useBrokerBreakdown(), { wrapper })
    setNode(null)
    await act(async () => {})
    expect(getBrokerBreakdownMock).not.toHaveBeenCalled()
    expect(result.current.breakdown).toBeNull()
  })
})
