import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { SelectedNode } from '../../api/types'
import { isLoadingOnFirstRender } from '../../test-utils/selectedNodeTestWrapper'
import { never } from '../../test-utils/deferred'
import { useBrokerArca } from '../useBrokerArca'

const { getBrokerArcaMock } = vi.hoisted(() => ({
  getBrokerArcaMock: vi.fn<FinancialApiClient['getBrokerArca']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: { getBrokerArca: getBrokerArcaMock } as Partial<FinancialApiClient>,
}))

const BROKER_NODE: SelectedNode = { nodeType: 'Broker', brokerName: 'XPI', currency: 'BRL' }
const PORTFOLIO_NODE: SelectedNode = { nodeType: 'Portfolio', brokerName: 'XPI', portfolioName: 'Acoes' }

describe('useBrokerArca', () => {
  beforeEach(() => {
    getBrokerArcaMock.mockReset()
  })

  it('is_loading_from_the_first_render_when_mounted_on_a_selected_broker', () => {
    getBrokerArcaMock.mockReturnValue(never())
    expect(isLoadingOnFirstRender(() => useBrokerArca(), BROKER_NODE)).toBe(true)
  })

  it('is_idle_on_the_first_render_when_mounted_on_a_portfolio', () => {
    expect(isLoadingOnFirstRender(() => useBrokerArca(), PORTFOLIO_NODE)).toBe(false)
    expect(getBrokerArcaMock).not.toHaveBeenCalled()
  })
})
