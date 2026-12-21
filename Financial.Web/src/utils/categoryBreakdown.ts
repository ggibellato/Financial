import type { CategoryTotalDto } from '../api/types'

const DIRECT_SUFFIX = ' (direct)'

export interface CategoryBreakdownRow {
  source: CategoryTotalDto
  depth: number
  isDirectLine: boolean
  canExpand: boolean
}

export function breakdownKey({ source, isDirectLine }: CategoryBreakdownRow): string {
  return isDirectLine ? source.categoryId + DIRECT_SUFFIX : source.categoryId
}

export function breakdownName({ source, isDirectLine }: CategoryBreakdownRow): string {
  return isDirectLine ? source.category + DIRECT_SUFFIX : source.category
}

export function breakdownPath({ source, isDirectLine }: CategoryBreakdownRow): string {
  return isDirectLine ? source.path + DIRECT_SUFFIX : source.path
}

export function breakdownAmount({ source, isDirectLine }: CategoryBreakdownRow): number {
  return isDirectLine ? source.directValue : source.totalValue
}

function categoryRows(totals: CategoryTotalDto[], parentId: string | null, depth: number): CategoryBreakdownRow[] {
  return totals
    .filter((total) => total.parentId === parentId)
    .map((source) => ({
      source,
      depth,
      isDirectLine: false,
      canExpand: totals.some((total) => total.parentId === source.categoryId),
    }))
}

export function topLevelRows(totals: CategoryTotalDto[]): CategoryBreakdownRow[] {
  return categoryRows(totals, null, 0)
}

export function rowsBelow(
  totals: CategoryTotalDto[],
  { source, depth, canExpand }: CategoryBreakdownRow,
  expandedIds: ReadonlySet<string>,
): CategoryBreakdownRow[] {
  if (!canExpand || !expandedIds.has(source.categoryId)) return []
  const directLine = { source, depth: depth + 1, isDirectLine: true, canExpand: false }
  const subLevels = categoryRows(totals, source.categoryId, depth + 1).flatMap((row) => [row, ...rowsBelow(totals, row, expandedIds)])
  return source.directValue === 0 ? subLevels : [directLine, ...subLevels]
}
