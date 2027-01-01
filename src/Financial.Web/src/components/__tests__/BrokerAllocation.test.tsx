import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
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

const scrollIntoView = vi.fn()

describe('BrokerAllocation', () => {
  beforeEach(() => {
    scrollIntoView.mockReset()
    Element.prototype.scrollIntoView = scrollIntoView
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

  it('opens_the_tab_of_an_arca_part_from_its_row_and_marks_the_row', async () => {
    renderWithSelectedNode(<BrokerAllocation />, BROKER_NODE)
    const row = await screen.findByRole('row', { name: /A – Shares and businesses.*Acoes/ })
    expect(row).not.toHaveAttribute('aria-current')

    await userEvent.click(within(row).getByRole('button', { name: 'A – Shares and businesses' }))

    expect(screen.getByRole('tab', { name: 'Shares' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('region', { name: 'A – Shares and businesses' })).toBeInTheDocument()
    expect(row).toHaveAttribute('aria-current', 'true')
    expect(screen.getByRole('heading', { name: 'Allocation charts' })).toHaveFocus()
    expect(scrollIntoView).toHaveBeenCalledOnce()

    await userEvent.click(screen.getByRole('tab', { name: 'Overview' }))

    expect(row).not.toHaveAttribute('aria-current')
  })

  it('scrolls_to_the_charts_only_once_the_chosen_part_is_drawn', async () => {
    const regionsWhenScrolling: number[] = []
    scrollIntoView.mockImplementation(() => {
      regionsWhenScrolling.push(screen.queryAllByRole('region', { name: 'A – Shares and businesses' }).length)
    })
    renderWithSelectedNode(<BrokerAllocation />, BROKER_NODE)

    await userEvent.click(await screen.findByRole('button', { name: 'A – Shares and businesses' }))

    expect(regionsWhenScrolling).toEqual([1])
  })

  it('opens_the_tab_from_anywhere_on_the_row', async () => {
    renderWithSelectedNode(<BrokerAllocation />, BROKER_NODE)
    const row = await screen.findByRole('row', { name: /A – Shares and businesses.*Acoes/ })

    await userEvent.click(within(row).getAllByRole('cell')[1])

    expect(screen.getByRole('tab', { name: 'Shares' })).toHaveAttribute('aria-selected', 'true')
  })

  it('leaves_arca_out_for_historic_investments', async () => {
    renderWithSelectedNode(<BrokerAllocation />, BROKER_NODE, 'historic')

    expect(await screen.findByRole('heading', { name: 'Allocation charts' })).toBeInTheDocument()
    expect(getBrokerArcaMock).not.toHaveBeenCalled()
  })
})
