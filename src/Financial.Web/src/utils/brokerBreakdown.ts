import type { PortfolioBreakdownItemDto } from '../api/types'
import type { AllocationChartEntry } from '../components/dashboard/AllocationPieChart'
import { ARCA_BUCKET_ORDER, type ArcaBucket } from './arcaBucket'
import { sumKnown } from './sumKnown'

export interface BreakdownAmounts {
  totalInvested: number
  marketValue: number | null
}

export interface BreakdownItem extends BreakdownAmounts {
  name: string
  tag?: string
}

export interface ArcaPortfolioGroup {
  bucket: ArcaBucket | null
  portfolios: PortfolioBreakdownItemDto[]
}

export function sumAmounts(items: readonly BreakdownAmounts[]): BreakdownAmounts {
  return {
    totalInvested: items.reduce((sum, item) => sum + item.totalInvested, 0),
    marketValue: sumKnown(items.map((item) => item.marketValue)),
  }
}

function shareOf(value: number | null, total: number | null): number | null {
  if (value === null || total === null) return null
  return total > 0 ? (value / total) * 100 : 0
}

export function toChartEntries(items: readonly BreakdownItem[]): AllocationChartEntry[] {
  const total = sumAmounts(items)
  return items.map((item) => ({
    label: item.name,
    tag: item.tag,
    marketValue: item.marketValue,
    percentage: shareOf(item.marketValue, total.marketValue),
    invested: { value: item.totalInvested, percentage: shareOf(item.totalInvested, total.totalInvested) ?? 0 },
  }))
}

export function groupByArcaBucket(portfolios: readonly PortfolioBreakdownItemDto[]): ArcaPortfolioGroup[] {
  return [...ARCA_BUCKET_ORDER, null]
    .map((bucket) => ({ bucket, portfolios: portfolios.filter((portfolio) => portfolio.arcaBucket === bucket) }))
    .filter((group) => group.portfolios.length > 0)
}
