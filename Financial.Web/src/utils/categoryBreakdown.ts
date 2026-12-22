import type { CategoryTotalDto } from '../api/types'

export const DIRECT_SUFFIX = ' (direct)'

interface CategorySource {
  categoryId: string
  parentId: string | null
  category: string
  path: string
}

export interface CategoryBreakdownRow<T extends CategorySource> {
  source: T
  depth: number
  isDirectLine: boolean
  canExpand: boolean
}

export function directKey(categoryId: string): string {
  return categoryId + DIRECT_SUFFIX
}

export function breakdownKey({ source, isDirectLine }: CategoryBreakdownRow<CategorySource>): string {
  return isDirectLine ? directKey(source.categoryId) : source.categoryId
}

export function breakdownName({ source, isDirectLine }: CategoryBreakdownRow<CategorySource>): string {
  return isDirectLine ? source.category + DIRECT_SUFFIX : source.category
}

export function breakdownPath({ source, isDirectLine }: CategoryBreakdownRow<CategorySource>): string {
  return isDirectLine ? source.path + DIRECT_SUFFIX : source.path
}

export function breakdownAmount({ source, isDirectLine }: CategoryBreakdownRow<CategoryTotalDto>): number {
  return isDirectLine ? source.directValue : source.totalValue
}

function categoryRows<T extends CategorySource>(totals: T[], parentId: string | null, depth: number): CategoryBreakdownRow<T>[] {
  return totals
    .filter((total) => total.parentId === parentId)
    .map((source) => ({
      source,
      depth,
      isDirectLine: false,
      canExpand: totals.some((total) => total.parentId === source.categoryId),
    }))
}

export function topLevelRows<T extends CategorySource>(totals: T[]): CategoryBreakdownRow<T>[] {
  return categoryRows(totals, null, 0)
}

export function rowsBelow<T extends CategorySource>(
  totals: T[],
  { source, depth, canExpand }: CategoryBreakdownRow<T>,
  expandedIds: ReadonlySet<string>,
  hasDirect: (source: T) => boolean,
): CategoryBreakdownRow<T>[] {
  if (!canExpand || !expandedIds.has(source.categoryId)) return []
  const directLine = { source, depth: depth + 1, isDirectLine: true, canExpand: false }
  const subLevels = categoryRows(totals, source.categoryId, depth + 1).flatMap((row) => [
    row,
    ...rowsBelow(totals, row, expandedIds, hasDirect),
  ])
  return hasDirect(source) ? [directLine, ...subLevels] : subLevels
}
