import { screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { SelectedNode } from '../../api/types'
import { holdingsTotals } from '../../test-utils/holdingsTotals'
import { renderWithSelectedNode } from '../../test-utils/renderWithSelectedNode'
import { portfolioBreakdown } from '../../test/portfolioBreakdown'
import BrokerAllocation from '../BrokerAllocation'

const { getBrokerArcaMock, getBrokerBreakdownMock } = vi.hoisted(() => ({
  getBrokerArcaMock: vi.fn<FinancialApiClient['getBrokerArca']>(),
  getBrokerBreakdownMock: vi.fn<FinancialApiClient['getBrokerBreakdown']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: { getBrokerArca: getBrokerArcaMock, getBrokerBreakdown: getBrokerBreakdownMock } as Partial<FinancialApiClient>,
}))

vi.mock('recharts', () => import('../../test/rechartsPieMock'))

const BROKER_NODE: SelectedNode = { nodeType: 'Broker', brokerName: 'XPI', currency: 'BRL' }

describe('BrokerAllocation', () => {
  beforeEach(() => {
    const totals = holdingsTotals({ holdingCount: 1, marketValue: 120, invested: 100, marketShareOfBase: 100, investedShareOfBase: 100 })
    getBrokerArcaMock.mockReset().mockResolvedValue({
      currencies: ['BRL'],
      arca: { buckets: [{ bucket: 'Shares', totals }], arcaTotal: totals, reserveFund: null, notInArca: null, arcaAndReserveFundTotal: totals },
    })
    getBrokerBreakdownMock.mockReset().mockResolvedValue([portfolioBreakdown({ arcaBucket: 'Shares' })])
  })

  it('names_the_portfolios_of_each_arca_part_from_the_breakdown', async () => {
    renderWithSelectedNode(<BrokerAllocation />, BROKER_NODE)

    expect(await screen.findByRole('row', { name: /A – Shares and businesses.*Acoes.*120\.00/ })).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Allocation charts' })).toBeInTheDocument()
  })

  it('leaves_arca_out_for_historic_investments', async () => {
    renderWithSelectedNode(<BrokerAllocation />, BROKER_NODE, 'historic')

    expect(await screen.findByRole('heading', { name: 'Allocation charts' })).toBeInTheDocument()
    expect(getBrokerArcaMock).not.toHaveBeenCalled()
  })
})
