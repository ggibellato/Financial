import type { PortfolioAssetSummaryItemDto } from '../api/types'
import PriceBadge from './PriceBadge'
import { staleMeaning, unavailableMeaning } from '../utils/priceStatus'

type Holding = Pick<PortfolioAssetSummaryItemDto, 'marketStatus' | 'isTrackedByBalance' | 'priceAsOfDate'>

export default function MarketStatusBadge({ holding, className }: { holding: Holding; className: string }) {
  if (holding.marketStatus === 'Stale') return <PriceBadge abbreviation="S" meaning={staleMeaning(holding)} className={className} />
  if (holding.marketStatus === 'Unavailable') return <PriceBadge abbreviation="U" meaning={unavailableMeaning(holding)} className={className} />
  return null
}
