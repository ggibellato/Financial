import type { AssetPriceDto } from '../api/types'
import { formatCnpj } from './cnpj'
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
  const days = daysBetween(priceAsOfDate, today)
  return `Balance as of ${formatShortDateUtc(priceAsOfDate)} (${days} ${days === 1 ? 'day' : 'days'} ago)`
}

export function unavailableMeaning({ isTrackedByBalance }: Pick<StalePriceHolding, 'isTrackedByBalance'>): string {
  return isTrackedByBalance ? 'No balance recorded.' : NO_PRICE_MEANING
}

export const CVM_PRICE_MEANING = 'Daily quota value published by CVM.'

type FetchStatus = Pick<AssetPriceDto, 'fetchIssue' | 'fetchIssueSource' | 'marketStatus'>

export function lastSavedMeaning(asOfDate: string): string {
  return `Last saved price, ${formatShortDateUtc(asOfDate)}.`
}

export function isLiveCvmPrice({ source, fetchIssue }: Pick<AssetPriceDto, 'source' | 'fetchIssue'>): boolean {
  return source === 'Cvm' && !fetchIssue
}

export function isSavedPriceFallback({ fetchIssue }: Pick<AssetPriceDto, 'fetchIssue'>): boolean {
  return !!fetchIssue && fetchIssue !== 'NotSaved'
}

export function priceFetchIssueMessage(price: FetchStatus, cnpj: string | null): string | null {
  if (price.fetchIssue === 'NotSaved') return "This price couldn't be saved to the price history. It is shown for now."
  if (price.fetchIssueSource !== 'Cvm') return null
  const fund = cnpj ? `CNPJ ${formatCnpj(cnpj)}` : 'this fund'
  switch (price.fetchIssue) {
    case 'SourceUnreachable':
      return `Couldn't fetch the CVM quota value. ${price.marketStatus === 'Unavailable' ? 'No saved value yet.' : 'Showing the last saved value.'}`
    case 'NotFound':
      return `CVM has no quota value for ${fund}. Check the CNPJ on the asset.`
    case 'FundHasSubclasses':
      return `CVM has no class-level quota value for ${fund} because the fund has subclasses.`
    default:
      return null
  }
}
