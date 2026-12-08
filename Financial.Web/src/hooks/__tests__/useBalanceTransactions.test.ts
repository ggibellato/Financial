import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { SelectedNode } from '../../api/types'
import { isLoadingOnFirstRender } from '../../test-utils/selectedNodeTestWrapper'
import { never } from '../../test-utils/deferred'
import { useBalanceTransactions } from '../useBalanceTransactions'

const { getAssetDetailsMock } = vi.hoisted(() => ({
  getAssetDetailsMock: vi.fn<FinancialApiClient['getAssetDetails']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: { getAssetDetails: getAssetDetailsMock } as Partial<FinancialApiClient>,
}))

const ASSET_NODE: SelectedNode = {
  nodeType: 'Asset',
  brokerName: 'XPI',
  portfolioName: 'Previdencia',
  assetName: 'Grao ARCA',
  isTrackedByBalance: true,
}
const PORTFOLIO_NODE: SelectedNode = { nodeType: 'Portfolio', brokerName: 'XPI', portfolioName: 'Previdencia' }

describe('useBalanceTransactions', () => {
  beforeEach(() => {
    getAssetDetailsMock.mockReset()
  })

  it('is_loading_from_the_first_render_when_mounted_on_a_selected_asset', () => {
    getAssetDetailsMock.mockReturnValue(never())
    expect(isLoadingOnFirstRender(() => useBalanceTransactions(), ASSET_NODE)).toBe(true)
  })

  it('is_idle_on_the_first_render_when_mounted_on_a_portfolio', () => {
    expect(isLoadingOnFirstRender(() => useBalanceTransactions(), PORTFOLIO_NODE)).toBe(false)
    expect(getAssetDetailsMock).not.toHaveBeenCalled()
  })
})
