import { useState } from 'react'
import { act, fireEvent, render, screen, within } from '../../test/renderWithFluent'
import { afterEach, describe, expect, it } from 'vitest'
import { mockMatchMedia } from '../../test/mockMatchMedia'
import { categoryTotal, GLEISON_TOTALS } from '../../test/category'
import CategoryTotalsGrid from '../CategoryTotalsGrid'
import type { CategoryTotalDto } from '../../api/types'

const CATEGORY_TOTALS: CategoryTotalDto[] = [
  categoryTotal('mercado', 'Mercado', { totalValue: 42.5 }),
  categoryTotal('casa', 'Casa', { totalValue: 100 }),
]

const AC = '[AC P75-F05-month-category-totals-breakdown'

const ARIANA_TOTALS: CategoryTotalDto[] = [
  categoryTotal('ariana', 'Ariana', { directValue: 0, totalValue: 60 }),
  categoryTotal('ariana-clothes', 'Clothes', { parentId: 'ariana', path: 'Ariana › Clothes', totalValue: 60 }),
]

const MERCADO_TOTAL = categoryTotal('mercado', 'Mercado', { totalValue: 250 })

function ExpandableGrid({ categoryTotals, categoryTotalsSum }: { categoryTotals: CategoryTotalDto[]; categoryTotalsSum: number }) {
  const [expandedIds, setExpandedIds] = useState<string[]>([])
  return (
    <CategoryTotalsGrid
      categoryTotals={categoryTotals}
      categoryTotalsSum={categoryTotalsSum}
      expandedIds={new Set(expandedIds)}
      onToggleExpanded={(id) => setExpandedIds((ids) => (ids.includes(id) ? ids.filter((other) => other !== id) : [...ids, id]))}
    />
  )
}

function renderGrid(categoryTotals = CATEGORY_TOTALS, categoryTotalsSum = 142.5) {
  return render(<ExpandableGrid categoryTotals={categoryTotals} categoryTotalsSum={categoryTotalsSum} />)
}

function expand(path: string) {
  fireEvent.click(screen.getByRole('button', { name: `Show sub-categories of ${path}` }))
}

function gridRows() {
  return screen
    .getAllByRole('row')
    .slice(1)
    .map((row) => `${row.getAttribute('aria-label')} ${within(row).getAllByRole('cell')[1].textContent?.replace('Total:', '')}`)
}

describe('CategoryTotalsGrid', () => {
  it(`${AC}-02] ${AC}-03] shows one row for a category until it is expanded, then its direct line and sub-levels, level by level`, () => {
    renderGrid(GLEISON_TOTALS, 190)
    expect(gridRows()).toEqual(['Gleison 190.00'])

    expand('Gleison')
    expect(gridRows()).toEqual(['Gleison 190.00', 'Gleison (direct) 40.00', 'Gleison › Clothes 150.00'])

    expand('Gleison › Clothes')
    expect(gridRows()).toEqual([
      'Gleison 190.00',
      'Gleison (direct) 40.00',
      'Gleison › Clothes 150.00',
      'Gleison › Clothes (direct) 50.00',
      'Gleison › Clothes › Sportswear 100.00',
    ])
    expect(screen.getByText('Clothes (direct)')).toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: 'Hide sub-categories of Gleison' }))
    expect(gridRows()).toEqual(['Gleison 190.00'])
  })

  it(`${AC}-05] keeps two sub-levels with the same name apart, each under its parent with its own amount`, () => {
    renderGrid([...ARIANA_TOTALS, ...GLEISON_TOTALS], 250)

    expand('Ariana')
    expand('Gleison')

    expect(gridRows()).toEqual([
      'Ariana 60.00',
      'Ariana › Clothes 60.00',
      'Gleison 190.00',
      'Gleison (direct) 40.00',
      'Gleison › Clothes 150.00',
    ])
  })

  it(`${AC}-09] shows no arrow, and no space for one, in a month without sub-levels`, () => {
    renderGrid()

    const mercado = screen.getByRole('row', { name: 'Mercado' })
    expect(within(mercado).queryByRole('button')).not.toBeInTheDocument()
    expect(within(mercado).getByText('Mercado').previousElementSibling).toBeNull()
  })

  it('keeps names in line with the arrows when another category can expand', () => {
    renderGrid([...GLEISON_TOTALS, MERCADO_TOTAL], 440)

    const mercado = screen.getByRole('row', { name: 'Mercado' })
    expect(within(mercado).getByText('Mercado').previousElementSibling).not.toBeNull()
  })

  it(`${AC}-10] sorts the top-level rows only, each keeping its expanded rows below it in order`, () => {
    renderGrid([...ARIANA_TOTALS, ...GLEISON_TOTALS, MERCADO_TOTAL], 500)
    expand('Gleison')
    const gleison = ['Gleison 190.00', 'Gleison (direct) 40.00', 'Gleison › Clothes 150.00']

    fireEvent.click(screen.getByRole('button', { name: 'Total' }))
    fireEvent.click(screen.getByRole('button', { name: 'Total' }))
    expect(gridRows()).toEqual(['Mercado 250.00', ...gleison, 'Ariana 60.00'])

    fireEvent.click(screen.getByRole('button', { name: 'Category' }))
    expect(gridRows()).toEqual(['Ariana 60.00', ...gleison, 'Mercado 250.00'])
  })

  it(`${AC}-11] lists top-level categories in the Category filter, and hides a category with its expanded rows`, () => {
    renderGrid([...ARIANA_TOTALS, ...GLEISON_TOTALS], 250)
    expand('Gleison')

    fireEvent.click(screen.getByRole('button', { name: 'Filter by Category' }))
    expect(screen.queryByRole('checkbox', { name: 'Clothes' })).not.toBeInTheDocument()
    expect(screen.getByRole('checkbox', { name: 'Ariana' })).toBeInTheDocument()
    fireEvent.click(screen.getByRole('checkbox', { name: 'Gleison' }))

    expect(gridRows()).toEqual(['Ariana 60.00'])
  })

  it('renders a row per category with the footer total', () => {
    renderGrid()

    expect(screen.getByText('Mercado')).toBeInTheDocument()
    expect(screen.getByText('Casa')).toBeInTheDocument()
    expect(screen.getByText('42.50')).toBeInTheDocument()
    expect(screen.getByText('100.00')).toBeInTheDocument()
    expect(screen.getByText('142.50')).toBeInTheDocument()
  })

  it('labels the footer total as covering all categories while a Category filter is active, and plainly when none is', () => {
    renderGrid()

    const footer = () => document.querySelector('.monthly-page__section-total')!.textContent

    expect(footer()).toBe('Total: 142.50')

    fireEvent.click(screen.getByRole('button', { name: 'Filter by Category' }))
    fireEvent.click(screen.getByRole('checkbox', { name: 'Mercado' }))

    expect(footer()).toBe('Total (all categories): 142.50')

    fireEvent.click(screen.getByRole('checkbox', { name: 'Mercado' }))

    expect(footer()).toBe('Total: 142.50')
  })

  it('names its totals group once, not "Totals for Category totals"', () => {
    renderGrid()

    expect(screen.getByRole('group', { name: 'Totals for categories' })).toBeInTheDocument()
  })

  it('sorts rows by Category ascending when its header is clicked', () => {
    renderGrid()

    fireEvent.click(screen.getByRole('button', { name: 'Category' }))

    const dataRows = screen.getAllByRole('row').slice(1)
    expect(within(dataRows[0]).getByText('Casa')).toBeInTheDocument()
    expect(within(dataRows[1]).getByText('Mercado')).toBeInTheDocument()
  })

  it('filters rows by Category via the header checklist, and shows the empty message when nothing matches', () => {
    renderGrid()

    fireEvent.click(screen.getByRole('button', { name: 'Filter by Category' }))
    fireEvent.click(screen.getByRole('checkbox', { name: 'Mercado' }))

    // The header's own filter checklist keeps every category name in the DOM (as checkbox
    // labels) regardless of which rows are filtered out, so assertions must be scoped to tbody.
    const tbody = within(document.querySelector('tbody')!)
    expect(tbody.queryByText('Mercado')).not.toBeInTheDocument()
    expect(tbody.getByText('Casa')).toBeInTheDocument()

    fireEvent.click(screen.getByRole('checkbox', { name: 'Casa' }))

    expect(screen.getByText('No rows match the current filters.')).toBeInTheDocument()
  })

  it('shows its empty message when no expense was recorded in the month', () => {
    renderGrid([], 0)

    expect(screen.getByText('No expenses recorded for this month.')).toBeInTheDocument()
    expect(screen.getByText('0.00')).toBeInTheDocument()
  })

  describe('in the stacked narrow layout, where the header row is clipped', () => {
    const originalMatchMedia = window.matchMedia

    afterEach(() => {
      window.matchMedia = originalMatchMedia
    })

    function filterOutMercado() {
      fireEvent.click(screen.getByRole('button', { name: 'Filter by Category' }))
      fireEvent.click(screen.getByRole('checkbox', { name: 'Mercado' }))
    }

    it('shows an active filter above the grid, and Clear filters brings every row back', async () => {
      mockMatchMedia(true)
      renderGrid()
      expect(screen.getByRole('status')).toBeEmptyDOMElement()

      filterOutMercado()

      expect(await screen.findByText('Filtered: 1 of 2 rows')).toBeInTheDocument()
      fireEvent.click(screen.getByRole('button', { name: 'Clear filters' }))

      expect(screen.getByRole('status')).toHaveTextContent('Filters cleared: showing all 2 rows')
      expect(screen.queryByRole('button', { name: 'Clear filters' })).not.toBeInTheDocument()
      expect(within(document.querySelector('tbody')!).getByText('Mercado')).toBeInTheDocument()
      expect(screen.getByRole('table', { name: 'Category totals' })).toHaveFocus()
    })

    it('announces a filter set at desktop width, and adds Clear filters only once the window narrows', async () => {
      const media = mockMatchMedia(false)
      renderGrid()
      filterOutMercado()
      expect(await screen.findByRole('status')).toHaveTextContent('Filtered: 1 of 2 rows')
      expect(screen.queryByRole('button', { name: 'Clear filters' })).not.toBeInTheDocument()

      act(() => media.setMatches(true))
      expect(await screen.findByRole('button', { name: 'Clear filters' })).toBeInTheDocument()

      act(() => media.setMatches(false))
      expect(screen.getByRole('status')).toHaveTextContent('Filtered: 1 of 2 rows')
      expect(screen.queryByRole('button', { name: 'Clear filters' })).not.toBeInTheDocument()
    })
  })
})
