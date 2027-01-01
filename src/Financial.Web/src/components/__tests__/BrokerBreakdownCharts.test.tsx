import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { describe, expect, it, vi } from 'vitest'
import type { InvestmentScope, PortfolioBreakdownItemDto, SelectedNode } from '../../api/types'
import type { BrokerBreakdownData } from '../../hooks/useBrokerBreakdown'
import { assetBreakdown, portfolioBreakdown } from '../../test/portfolioBreakdown'
import { renderWithSelectedNode } from '../../test-utils/renderWithSelectedNode'
import BrokerBreakdownCharts, { type BreakdownTab } from '../BrokerBreakdownCharts'

vi.mock('recharts', () => import('../../test/rechartsPieMock'))

const BROKER_NODE: SelectedNode = { nodeType: 'Broker', brokerName: 'XPI', currency: 'BRL' }

const BREAKDOWN: PortfolioBreakdownItemDto[] = [
  portfolioBreakdown({
    portfolioName: 'Acoes',
    totalInvested: 400,
    marketValue: 300,
    assets: [
      assetBreakdown({ assetName: 'BBAS3', totalInvested: 300, marketValue: 75 }),
      assetBreakdown({ assetName: 'KLBN4', totalInvested: 100, marketValue: 225 }),
    ],
  }),
  portfolioBreakdown({
    portfolioName: 'FII',
    totalInvested: 100,
    marketValue: 700,
    assets: [assetBreakdown({ assetName: 'MXRF11', totalInvested: 100, marketValue: 700 })],
  }),
]

const withBuckets = ([shares, realEstate]: PortfolioBreakdownItemDto[]): PortfolioBreakdownItemDto[] => [
  { ...realEstate, arcaBucket: 'RealEstate' },
  { ...shares, arcaBucket: 'Shares' },
]

function ChartsWithTabState({ initialTab = 'overview', ...data }: BrokerBreakdownData & { initialTab?: BreakdownTab }) {
  const [chosenTab, setChosenTab] = useState(initialTab)
  return <BrokerBreakdownCharts {...data} chosenTab={chosenTab} onChooseTab={setChosenTab} />
}

function renderCharts(overrides: Partial<Parameters<typeof ChartsWithTabState>[0]> = {}, scope: InvestmentScope = 'active') {
  return renderWithSelectedNode(
    <ChartsWithTabState breakdown={BREAKDOWN} isLoading={false} error={null} retry={vi.fn()} {...overrides} />,
    BROKER_NODE,
    scope,
  )
}

const rowsOf = (tableName: string) =>
  within(screen.getByRole('table', { name: tableName }))
    .getAllByRole('row')
    .slice(1)
    .map((row) => within(row).getAllByRole('cell').map((cell) => cell.textContent?.replace(/^[^:]+:/, '')))

const tableNames = () => screen.getAllByRole('table').map((table) => table.getAttribute('aria-labelledby'))

const sliceValues = () => screen.getAllByTestId('pie')
  .map((pie) => within(pie).queryAllByTestId('pie-slice').map((slice) => [slice.textContent, slice.dataset.value]))

describe('BrokerBreakdownCharts', () => {
  it('shows_that_it_is_loading', () => {
    renderCharts({ breakdown: null, isLoading: true })

    expect(screen.getByText('Loading…')).toBeInTheDocument()
  })

  it('offers_a_retry_when_loading_fails', async () => {
    const retry = vi.fn()
    renderCharts({ breakdown: null, error: 'Unable to load breakdown.', retry })

    expect(screen.getByText('Unable to load breakdown.')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Try again' }))
    expect(retry).toHaveBeenCalledOnce()
  })

  it('says_there_is_nothing_to_show_when_the_broker_has_no_portfolios', () => {
    renderCharts({ breakdown: [] })

    expect(screen.getByText('No portfolios to display.')).toBeInTheDocument()
    expect(screen.queryByRole('tab')).not.toBeInTheDocument()
  })

  it('renders_nothing_without_a_breakdown', () => {
    renderCharts({ breakdown: null })

    expect(screen.queryByRole('heading')).not.toBeInTheDocument()
  })

  it('opens_on_the_overview_with_current_value_share_invested_share_and_a_total', () => {
    renderCharts()

    expect(tableNames()).toHaveLength(2)
    const table = screen.getByRole('table', { name: 'Portfolio breakdown' })
    expect(within(table).getAllByRole('columnheader').map((header) => header.textContent)).toEqual([
      'Label', 'Current value', '%', 'Value invested', '%',
    ])
    expect(within(table).getByRole('columnheader', { name: '% of current value' })).toBeInTheDocument()
    expect(within(table).getByRole('columnheader', { name: '% of value invested' })).toBeInTheDocument()
    expect(rowsOf('Portfolio breakdown')).toEqual([
      ['Acoes', '300.00', '30.0%', '400.00', '80.0%'],
      ['FII', '700.00', '70.0%', '100.00', '20.0%'],
      ['Total', '1,000.00', '', '500.00', ''],
    ])
    expect(rowsOf('All assets').map(([name]) => name)).toEqual(['BBAS3', 'KLBN4', 'MXRF11', 'Total'])
  })

  it('draws_every_pie_by_current_value_until_value_invested_is_chosen_on_both_tabs', async () => {
    renderCharts()
    expect(sliceValues()[1]).toEqual([['Acoes', '300'], ['FII', '700']])

    await userEvent.click(screen.getByRole('tab', { name: 'Value invested' }))
    expect(sliceValues()[1]).toEqual([['Acoes', '400'], ['FII', '100']])

    await userEvent.click(screen.getByRole('tab', { name: 'By portfolio' }))
    expect(sliceValues()[0]).toEqual([['BBAS3', '300'], ['KLBN4', '100']])
  })

  it('merges_an_asset_held_in_two_portfolios_into_one_all_assets_row', () => {
    const same = (portfolioName: string, totalInvested: number, marketValue: number) =>
      portfolioBreakdown({ portfolioName, totalInvested, marketValue, assets: [assetBreakdown({ assetName: 'SAME11', totalInvested, marketValue })] })
    renderCharts({ breakdown: [same('A', 100, 110), same('B', 50, 60)] })

    expect(rowsOf('All assets')[0]).toEqual(['SAME11', '170.00', '100.0%', '150.00', '100.0%'])
  })

  it('adds_up_each_segment_only_when_a_holding_has_one', () => {
    const { unmount } = renderCharts()
    expect(screen.queryByRole('table', { name: 'By segment' })).not.toBeInTheDocument()
    unmount()

    renderCharts({
      breakdown: [portfolioBreakdown({
        assets: [
          assetBreakdown({ assetName: 'LOGA11', segment: 'Logistics', totalInvested: 100, marketValue: 200 }),
          assetBreakdown({ assetName: 'LOGB11', segment: 'logistics', totalInvested: 50, marketValue: 100 }),
          assetBreakdown({ assetName: 'NONE11', segment: null, totalInvested: 50, marketValue: 100 }),
        ],
      })],
    })

    expect(rowsOf('By segment')).toEqual([
      ['Logistics', '300.00', '75.0%', '150.00', '75.0%'],
      ['No segment', '100.00', '25.0%', '50.00', '25.0%'],
      ['Total', '400.00', '', '200.00', ''],
    ])
  })

  it('shows_one_arca_part_per_tab_with_only_its_portfolios_and_its_totals', async () => {
    renderCharts({ breakdown: [...withBuckets(BREAKDOWN), portfolioBreakdown({ portfolioName: 'Other' })] })
    const tabs = within(screen.getByRole('tablist', { name: 'Allocation charts' })).getAllByRole('tab')
    expect(tabs).toHaveLength(4)
    for (const [index, name] of ['Overview', 'Shares', 'Real estate', 'Not in ARCA'].entries()) {
      expect(tabs[index]).toHaveAccessibleName(name)
    }

    await userEvent.click(screen.getByRole('tab', { name: 'Shares' }))

    expect(tableNames()).toHaveLength(1)
    const shares = screen.getByRole('region', { name: 'A – Shares and businesses' })
    expect(shares).toHaveTextContent('Current value 300.00 · Value invested 400.00')
    expect(within(shares).getByRole('table', { name: 'Acoes' })).toBeInTheDocument()

    await userEvent.click(screen.getByRole('tab', { name: 'Not in ARCA' }))

    expect(tableNames()).toHaveLength(1)
    expect(screen.getByRole('table', { name: 'Other' })).toBeInTheDocument()
  })

  it('opens_on_the_overview_when_the_broker_has_no_portfolio_in_the_chosen_part', () => {
    renderCharts({ breakdown: withBuckets(BREAKDOWN), initialTab: 'Pension' })

    expect(screen.getByRole('tab', { name: 'Overview' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('table', { name: 'All assets' })).toBeInTheDocument()
  })

  it('tags_each_portfolio_of_the_portfolio_breakdown_with_its_arca_part', () => {
    renderCharts({ breakdown: [...withBuckets(BREAKDOWN), portfolioBreakdown({ portfolioName: 'Other' })] })

    expect(rowsOf('Portfolio breakdown').map(([name]) => name)).toEqual(['AcoesA', 'FIIR', 'OtherNot in ARCA', 'Total'])
  })

  it('shows_plain_portfolio_charts_without_tags_for_a_broker_that_does_not_use_arca', async () => {
    renderCharts()
    expect(rowsOf('Portfolio breakdown').map(([name]) => name)).toEqual(['Acoes', 'FII', 'Total'])

    await userEvent.click(screen.getByRole('tab', { name: 'By portfolio' }))

    expect(screen.queryByText('Not in ARCA')).not.toBeInTheDocument()
    expect(screen.getByRole('table', { name: 'Acoes' })).toBeInTheDocument()
    expect(screen.getByRole('table', { name: 'FII' })).toBeInTheDocument()
  })

  it('says_how_many_holdings_have_no_current_value_and_leaves_them_out_of_the_pie', () => {
    renderCharts({
      breakdown: [portfolioBreakdown({
        assets: [
          assetBreakdown({ assetName: 'BBAS3', totalInvested: 100, marketValue: 120 }),
          assetBreakdown({ assetName: 'NOPRICE', totalInvested: 50, marketValue: null }),
        ],
      })],
    })

    expect(screen.getByRole('status')).toHaveTextContent('1 of 2 holdings could not be valued; the total is incomplete.')
    expect(rowsOf('All assets')[1]).toEqual(['NOPRICE', '—', '—', '50.00', '33.3%'])
    expect(sliceValues()[0]).toEqual([['BBAS3', '120']])
  })

  it('says_there_is_nothing_to_chart_when_no_holding_has_a_current_value', () => {
    renderCharts({
      breakdown: [portfolioBreakdown({ marketValue: null, assets: [assetBreakdown({ marketValue: null })] })],
    })

    expect(screen.getAllByText('No current value to chart.')).toHaveLength(2)
    expect(screen.queryByTestId('pie')).not.toBeInTheDocument()
  })

  it('shows_only_the_value_invested_for_a_historic_broker', () => {
    renderCharts({
      breakdown: [portfolioBreakdown({
        arcaBucket: 'Shares', marketValue: null, assets: [assetBreakdown({ marketValue: null })],
      })],
    }, 'historic')

    expect(rowsOf('All assets')).toEqual([['BBAS3', '100.00', '100.0%'], ['Total', '100.00', '']])
    expect(sliceValues()[0]).toEqual([['BBAS3', '100']])
    expect(screen.getAllByRole('tab')).toHaveLength(2)
    expect(screen.getByRole('tab', { name: 'By portfolio' })).toBeInTheDocument()
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
  })
})
