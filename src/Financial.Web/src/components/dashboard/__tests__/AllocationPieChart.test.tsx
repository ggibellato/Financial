import { render, screen, within } from '../../../test/renderWithFluent'
import { describe, expect, it, vi } from 'vitest'
import AllocationPieChart, { type AllocationChartEntry } from '../AllocationPieChart'

vi.mock('recharts', () => import('../../../test/rechartsPieMock'))

const ENTRIES: AllocationChartEntry[] = [
  { label: 'Equity', marketValue: 12000, percentage: 60 },
  { label: 'Bond', marketValue: 5000, percentage: 25 },
  { label: 'Cash', marketValue: 3000, percentage: 15 },
]

function renderChart(entries: AllocationChartEntry[] = ENTRIES) {
  return render(<AllocationPieChart title="Allocation by asset class" entries={entries} />)
}

describe('AllocationPieChart', () => {
  it('renders_the_legend_table_with_label_market_value_and_percentage_columns', () => {
    renderChart()

    const headers = screen.getAllByRole('columnheader').map((header) => header.textContent)
    expect(headers).toEqual(['Label', 'Market value', 'Percentage'])
  })

  it('renders_the_chart_title_as_a_heading_labelling_the_graphic_and_the_table', () => {
    renderChart()

    const heading = screen.getByRole('heading', { name: 'Allocation by asset class', level: 4 })
    expect(screen.getByRole('img')).toHaveAccessibleName('Allocation by asset class')
    expect(screen.getByRole('table')).toHaveAccessibleName('Allocation by asset class')
    expect(heading).toBeInTheDocument()
  })

  it('renders_legend_rows_in_the_order_the_props_provide_without_re_sorting', () => {
    renderChart([
      { label: 'Cash', marketValue: 3000, percentage: 15 },
      { label: 'Equity', marketValue: 12000, percentage: 60 },
    ])

    const rows = screen.getAllByRole('row').slice(1)
    expect(rows.map((row) => within(row).getAllByRole('cell')[0].textContent!.replace('Label:', ''))).toEqual([
      'Cash',
      'Equity',
    ])
  })

  it('right_aligns_the_numeric_legend_columns', () => {
    renderChart()

    const rows = screen.getAllByRole('row').slice(1)
    const cells = within(rows[0]).getAllByRole('cell')
    expect(cells[0]).not.toHaveClass('data-table__col--numeric')
    expect(cells[1]).toHaveClass('data-table__col--numeric')
    expect(cells[2]).toHaveClass('data-table__col--numeric')

    const headers = screen.getAllByRole('columnheader')
    expect(headers[1]).toHaveClass('data-table__col--numeric')
    expect(headers[2]).toHaveClass('data-table__col--numeric')
  })

  it('formats_market_value_and_percentage_in_the_legend_rows', () => {
    renderChart()

    const rows = screen.getAllByRole('row').slice(1)
    const cells = within(rows[0]).getAllByRole('cell')
    expect(cells[1].textContent).toMatch(/12[.,]000[.,]00/)
    expect(cells[2].textContent).toBe('Percentage:60.0%')
  })

  it('renders_tooltip_content_with_name_value_and_formatted_percentage', () => {
    renderChart()

    const tooltip = screen.getByTestId('tooltip')
    expect(within(tooltip).getByText('Equity')).toBeInTheDocument()
    expect(within(tooltip).getByText(/^Market value: 1[.,]234[.,]50$/)).toBeInTheDocument()
    expect(within(tooltip).getByText('Percentage: 25.6%')).toBeInTheDocument()
  })

  it('adds_right_aligned_invested_columns_when_the_entries_carry_invested_amounts', () => {
    renderChart([
      { label: 'Equity', marketValue: 12000, percentage: 60, invested: { value: 9000, percentage: 75 } },
      { label: 'Bond', marketValue: 8000, percentage: 40, invested: { value: 3000, percentage: 25 } },
    ])

    const headers = screen.getAllByRole('columnheader')
    expect(headers.map((header) => header.textContent)).toEqual([
      'Label',
      'Market value',
      '% of market value',
      'Invested value',
      '% of invested',
    ])
    expect(headers[3]).toHaveClass('data-table__col--numeric')
    expect(headers[4]).toHaveClass('data-table__col--numeric')

    const bondCells = within(screen.getAllByRole('row')[2]).getAllByRole('cell')
    expect(bondCells[2].textContent).toBe('% of market value:40.0%')
    expect(bondCells[3].textContent).toMatch(/^Invested value:3[.,]000[.,]00$/)
    expect(bondCells[3]).toHaveClass('data-table__col--numeric')
    expect(bondCells[4].textContent).toBe('% of invested:25.0%')
    expect(bondCells[4]).toHaveClass('data-table__col--numeric')
  })

  it('totals_the_market_and_invested_values_in_the_footer_when_invested_amounts_are_shown', () => {
    renderChart([
      { label: 'Equity', marketValue: 12000, percentage: 60, invested: { value: 9000.25, percentage: 75 } },
      { label: 'Bond', marketValue: 8000.5, percentage: 40, invested: { value: 3000, percentage: 25 } },
    ])

    const totalCells = within(screen.getAllByRole('row')[3]).getAllByRole('cell')
    expect(totalCells[0].closest('tfoot')).not.toBeNull()
    expect(totalCells[0].textContent).toBe('Total:Total (priced holdings)')
    expect(totalCells[1].textContent).toMatch(/^Market value:20[.,]000[.,]50$/)
    expect(totalCells[1]).toHaveClass('data-table__col--numeric')
    expect(totalCells[2].textContent).toBe('% of market value:')
    expect(totalCells[3].textContent).toMatch(/^Invested value:12[.,]000[.,]25$/)
    expect(totalCells[3]).toHaveClass('data-table__col--numeric')
    expect(totalCells[4].textContent).toBe('% of invested:')
  })

  it('shows_no_total_row_without_invested_amounts', () => {
    const { container } = renderChart()

    expect(container.querySelector('tfoot')).toBeNull()
  })

  it('stacks_the_table_under_the_pie_only_when_the_invested_columns_are_shown', () => {
    const { container, unmount } = renderChart()
    expect(container.querySelector('.allocation-chart')).not.toHaveClass('allocation-chart--wide')
    expect(screen.queryByRole('region')).not.toBeInTheDocument()
    unmount()

    const withInvested = renderChart([
      { label: 'Equity', marketValue: 12000, percentage: 100, invested: { value: 9000, percentage: 100 } },
    ])
    expect(withInvested.container.querySelector('.allocation-chart')).toHaveClass('allocation-chart--wide')
    const scrollArea = screen.getByRole('region', { name: 'Allocation by asset class' })
    expect(scrollArea).toHaveAttribute('tabindex', '0')
    expect(within(scrollArea).getByRole('table')).toHaveClass('data-table--fit-content')
  })

  it('renders_an_empty_legend_body_when_there_are_no_entries', () => {
    renderChart([])

    expect(screen.getAllByRole('row')).toHaveLength(1)
  })

  it('names_the_invested_amounts_in_the_tooltip_when_the_pie_is_sized_by_them', () => {
    render(<AllocationPieChart title="By portfolio" entries={ENTRIES.map((entry) => ({ ...entry, invested: { value: 10, percentage: 5 } }))} basis="invested" />)

    const tooltip = screen.getByTestId('tooltip')
    expect(within(tooltip).getByText('Invested value: 1,234.50')).toBeInTheDocument()
    expect(within(tooltip).getByText('% of invested: 25.6%')).toBeInTheDocument()
  })

  it('leaves_the_legend_out_when_it_is_turned_off', () => {
    const { unmount } = renderChart()
    expect(screen.getByTestId('legend')).toBeInTheDocument()
    unmount()

    render(<AllocationPieChart title="By portfolio" entries={ENTRIES} showsLegend={false} />)
    expect(screen.queryByTestId('legend')).not.toBeInTheDocument()
  })
})
