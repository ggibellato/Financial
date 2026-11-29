import { formatShortDateUtc, todayIsoDate } from './formatters'

export const STALE_PRICE_MEANING = 'This price is older than the most recent weekday.'
export const NO_PRICE_MEANING = 'No price or value has been recorded for this holding yet.'

const MILLISECONDS_PER_DAY = 24 * 60 * 60 * 1000

export function daysBetween(isoDate: string, today: string): number {
  return Math.round((Date.parse(today.slice(0, 10)) - Date.parse(isoDate.slice(0, 10))) / MILLISECONDS_PER_DAY)
}

interface StalePriceHolding {
  isTrackedByBalance: boolean
  priceAsOfDate?: string | null
}

export function staleMeaning({ isTrackedByBalance, priceAsOfDate }: StalePriceHolding, today = todayIsoDate()): string {
  if (!isTrackedByBalance || !priceAsOfDate) return STALE_PRICE_MEANING
  return `Balance as of ${formatShortDateUtc(priceAsOfDate)} (${daysBetween(priceAsOfDate, today)} days ago)`
}
