import type { CategoryAnnualAverageDto } from '../api/types'
import { breakdownKey, DIRECT_SUFFIX, topLevelRows, type CategoryBreakdownRow } from './categoryBreakdown'

export const RESULTADO_LABEL = 'Resultado (R-D-Inv)'
export const TOTAL_DESPESAS_LABEL = 'Total despesas'

const TOTAL_CATEGORIES = [RESULTADO_LABEL, TOTAL_DESPESAS_LABEL]

export type HistoricYear = CategoryAnnualAverageDto
type HistoricAverage = HistoricYear['annualAverages'][number]

export interface HistoricSource {
  categoryId: string
  parentId: string | null
  category: string
  path: string
}

export type HistoricBreakdownRow = CategoryBreakdownRow<HistoricSource>
export type HistoricAverageOf = (row: HistoricBreakdownRow, year: HistoricYear['year']) => number

function toSource(average: HistoricAverage): HistoricSource {
  return {
    categoryId: average.categoryId ?? average.category,
    parentId: average.parentId ?? null,
    category: average.category,
    path: average.path ?? average.category,
  }
}

function averagesByKey(averages: HistoricAverage[]): Map<string, number> {
  return new Map(
    averages.flatMap((average) => {
      const key = toSource(average).categoryId
      return [
        [key, average.value],
        [key + DIRECT_SUFFIX, average.directValue ?? 0],
      ]
    }),
  )
}

export function splitHistoricRows(years: HistoricYear[]) {
  const averages = new Map(years.map((y) => [y.year, averagesByKey(y.annualAverages)]))
  const rows = years[0]?.annualAverages ?? []
  const averageOf: HistoricAverageOf = (row, year) => averages.get(year)?.get(breakdownKey(row)) ?? 0
  const hasDirect = (source: HistoricSource) =>
    years.some((y) => averages.get(y.year)?.get(source.categoryId + DIRECT_SUFFIX))
  return {
    sources: rows.filter((row) => !TOTAL_CATEGORIES.includes(row.category)).map(toSource),
    totalRows: topLevelRows(TOTAL_CATEGORIES.flatMap((category) => rows.filter((row) => row.category === category)).map(toSource)),
    averageOf,
    hasDirect,
  }
}
