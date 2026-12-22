import { describe, expect, it } from 'vitest'
import type { CategoryAnnualAverageDto } from '../../api/types'
import { RESULTADO_LABEL, splitHistoricRows, TOTAL_DESPESAS_LABEL } from '../annualSummaryTotals'
import { topLevelRows } from '../categoryBreakdown'
import { historicAverage } from '../../test/category'

type Average = CategoryAnnualAverageDto['annualAverages'][number]

const year = (y: CategoryAnnualAverageDto['year'], averages: Average[]): CategoryAnnualAverageDto => ({ year: y, annualAverages: averages })
const income = (category: string, value: number): Average => historicAverage(category, value)
const category = (categoryId: string, path: string, value: number, directValue: number, parentId: string | null = null): Average =>
  historicAverage(path.split(' › ').at(-1)!, value, { categoryId, parentId, path, directValue })

describe('splitHistoricRows', () => {
  it('keeps the totals out of the category rows and lists them Resultado first', () => {
    const years = [year(2026, [category('c', 'Casa', 10, 10), income(TOTAL_DESPESAS_LABEL, 50), category('m', 'Mercado', 5, 5), income(RESULTADO_LABEL, 7)])]

    const { sources, totalRows } = splitHistoricRows(years)

    expect(sources.map((source) => source.category)).toEqual(['Casa', 'Mercado'])
    expect(totalRows.map((row) => row.source.category)).toEqual([RESULTADO_LABEL, TOTAL_DESPESAS_LABEL])
  })

  it('keys a category row by its id and an income row by its name, with no parent', () => {
    const years = [year(2026, [income('Salary', 900), category('g', 'Gleison', 30, 10), category('gc', 'Gleison › Clothes', 20, 20, 'g')])]

    const { sources } = splitHistoricRows(years)

    expect(sources).toEqual([
      { categoryId: 'Salary', parentId: null, category: 'Salary', path: 'Salary' },
      { categoryId: 'g', parentId: null, category: 'Gleison', path: 'Gleison' },
      { categoryId: 'gc', parentId: 'g', category: 'Clothes', path: 'Gleison › Clothes' },
    ])
  })

  it('looks up a row and its direct line per year, zero when the year has none', () => {
    const years = [year(2026, [category('g', 'Gleison', 30, 10)]), year(2025, [income('Salary', 3)])]
    const { sources, averageOf } = splitHistoricRows(years)
    const gleison = topLevelRows(sources)[0]
    const direct = { ...gleison, isDirectLine: true }

    expect(averageOf(gleison, 2026)).toBe(30)
    expect(averageOf(direct, 2026)).toBe(10)
    expect(averageOf(gleison, 2025)).toBe(0)
  })

  it('has a direct line only when the direct average is not zero in some year', () => {
    const years = [
      year(2026, [category('g', 'Gleison', 30, 0), category('c', 'Casa', 5, 0)]),
      year(2025, [category('g', 'Gleison', 12, 4), category('c', 'Casa', 5, 0)]),
    ]
    const { sources, hasDirect } = splitHistoricRows(years)

    expect(sources.map(hasDirect)).toEqual([true, false])
  })

  it('returns nothing when there are no years', () => {
    expect(splitHistoricRows([])).toMatchObject({ sources: [], totalRows: [] })
  })
})
