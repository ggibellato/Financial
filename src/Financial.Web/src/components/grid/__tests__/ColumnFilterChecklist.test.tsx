import { fireEvent, render, screen } from '../../../test/renderWithFluent'
import { describe, expect, it, vi } from 'vitest'
import { matchesCategoryQuery } from '../../../utils/categoryTree'
import ColumnFilterChecklist, { type ColumnFilterOption } from '../ColumnFilterChecklist'

const GLEISON = 'Gleison'
const CLOTHES = 'Gleison › Clothes'
const SPORTSWEAR = 'Gleison › Clothes › Sportswear'

const OPTIONS: ColumnFilterOption[] = [
  { label: GLEISON, values: [GLEISON, CLOTHES, SPORTSWEAR] },
  { label: 'Gleison (direct)', values: [GLEISON] },
  { label: CLOTHES, values: [CLOTHES, SPORTSWEAR] },
  { label: SPORTSWEAR, values: [SPORTSWEAR] },
]

const MANY_OPTIONS: ColumnFilterOption[] = [
  ...OPTIONS,
  ...Array.from({ length: 7 }, (_, index) => ({ label: `Other ${index + 1}`, values: [`Other ${index + 1}`] })),
]

function renderChecklist(selected: string[] | undefined, options = OPTIONS) {
  const onSetValues = vi.fn()
  const onToggleAll = vi.fn()
  render(
    <ColumnFilterChecklist
      label="Category"
      options={options}
      selectedValues={selected && new Set(selected)}
      matchesSearch={matchesCategoryQuery}
      onSetValues={onSetValues}
      onToggleAll={onToggleAll}
      isFiltered={selected !== undefined}
    />,
  )
  fireEvent.click(screen.getByRole('button', { name: 'Filter by Category' }))
  return { onSetValues, onToggleAll }
}

const option = (name: string) => screen.getByRole('checkbox', { name })

const shownOptions = () => screen.getAllByRole('checkbox').map((checkbox) => (checkbox as HTMLInputElement).labels?.[0].textContent)

describe('ColumnFilterChecklist', () => {
  it('shows every option ticked while the column has no selection', () => {
    renderChecklist(undefined)

    for (const name of ['(All)', GLEISON, 'Gleison (direct)', CLOTHES, SPORTSWEAR]) expect(option(name)).toBeChecked()
  })

  it('[AC P75-F07-transaction-category-filters-06] shows an option as partly ticked when only some of its values are selected', () => {
    renderChecklist([GLEISON])

    expect(option(GLEISON)).toBePartiallyChecked()
    expect(option('Gleison (direct)')).toBeChecked()
    expect(option(CLOTHES)).not.toBeChecked()
    expect(option(CLOTHES)).not.toBePartiallyChecked()
    expect(option(SPORTSWEAR)).not.toBeChecked()
    expect(option('(All)')).toBePartiallyChecked()
  })

  it('shows (All) unticked when nothing is selected', () => {
    renderChecklist([])

    expect(option('(All)')).not.toBeChecked()
    expect(option('(All)')).not.toBePartiallyChecked()
  })

  it.each([
    ['ticks everything a partly ticked option covers', [GLEISON], GLEISON, OPTIONS[0].values, true],
    ['ticks everything an unticked option covers', [GLEISON], CLOTHES, OPTIONS[2].values, true],
    ['unticks everything a ticked option covers', [CLOTHES, SPORTSWEAR], CLOTHES, OPTIONS[2].values, false],
  ])('%s', (_, selected, clicked, values, isSelected) => {
    const { onSetValues } = renderChecklist(selected)

    fireEvent.click(option(clicked))

    expect(onSetValues).toHaveBeenCalledExactlyOnceWith(values, isSelected)
  })

  it('hands a click on (All) to its own handler', () => {
    const { onSetValues, onToggleAll } = renderChecklist([GLEISON])

    fireEvent.click(option('(All)'))

    expect(onToggleAll).toHaveBeenCalledOnce()
    expect(onSetValues).not.toHaveBeenCalled()
  })

  it('says when the search matches no option', () => {
    renderChecklist(undefined, MANY_OPTIONS)
    expect(screen.queryByText('No matches')).not.toBeInTheDocument()

    fireEvent.change(screen.getByPlaceholderText('Search Category'), { target: { value: 'zzz' } })

    expect(screen.getByRole('status')).toHaveTextContent('No matches')
    expect(shownOptions()).toEqual(['(All)'])
  })

  it('names its popover after the column', () => {
    renderChecklist(undefined)

    expect(screen.getByRole('group', { name: 'Filter by Category' })).toBeInTheDocument()
  })

  it('searches like the category pickers, and a shown category still covers its hidden sub-levels', () => {
    const { onSetValues } = renderChecklist(undefined, MANY_OPTIONS)

    fireEvent.change(screen.getByPlaceholderText('Search Category'), { target: { value: 'dir gle' } })

    expect(shownOptions()).toEqual(['(All)', 'Gleison (direct)'])

    fireEvent.change(screen.getByPlaceholderText('Search Category'), { target: { value: 'gle' } })
    fireEvent.click(option(GLEISON))

    expect(shownOptions()).toEqual(['(All)', GLEISON, 'Gleison (direct)', CLOTHES, SPORTSWEAR])
    expect(onSetValues).toHaveBeenCalledExactlyOnceWith([GLEISON, CLOTHES, SPORTSWEAR], false)
  })
})
