import type { CheckedPriceDto, PriceCheckAssetDto, PriceCheckQuoteDto } from '../api/types'
import { hasAtMostTwoDecimals, parseValidatedNumber, positiveAmount } from './formatters'
import type { PriceSource } from './priceSource'

export type PriceCheckStatus = 'notChecked' | 'checking' | 'ready' | 'failed' | 'manual' | 'saved'

export interface PriceCheckEntry {
  isChecking: boolean
  quote: PriceCheckQuoteDto | null
  manualPrice: string
  isSaved: boolean
}

export interface PriceCheckRow extends PriceCheckEntry {
  key: string
  asset: PriceCheckAssetDto
}

export interface PriceCheckSelection {
  prices: CheckedPriceDto[]
  manualCount: number
  skippedCount: number
  invalidCount: number
  replacedManualCount: number
}

export const EMPTY_ENTRY: PriceCheckEntry = { isChecking: false, quote: null, manualPrice: '', isSaved: false }

export const STATUS_LABELS: Record<PriceCheckStatus, string> = {
  notChecked: 'Not checked',
  checking: 'Checking…',
  ready: 'Ready',
  failed: 'Failed',
  manual: 'Manual entry required',
  saved: 'Saved',
}

export function priceCheckKey({ brokerName, portfolioName, assetName }: Pick<PriceCheckAssetDto, 'brokerName' | 'portfolioName' | 'assetName'>): string {
  return JSON.stringify([brokerName, portfolioName, assetName])
}

export function statusOf(row: PriceCheckRow): PriceCheckStatus {
  if (row.isChecking) return 'checking'
  if (row.isSaved) return 'saved'
  if (validManualPrice(row) !== null) return 'ready'
  if (!row.asset.canReadAutomatically) return 'manual'
  if (!row.quote) return 'notChecked'
  return row.quote.price === null ? 'failed' : 'ready'
}

export function acceptsManualPrice(row: PriceCheckRow): boolean {
  if (!row.asset.canReadAutomatically) return true
  return !row.isChecking && row.quote !== null && row.quote.price === null
}

function parseManualPrice(row: PriceCheckRow): number | null {
  if (!row.asset.isTrackedByBalance) return positiveAmount(row.manualPrice)
  return hasAtMostTwoDecimals(row.manualPrice) ? parseValidatedNumber(row.manualPrice, { min: 0 }) : null
}

export function manualPriceError(row: PriceCheckRow): string | undefined {
  if (row.manualPrice.trim() === '' || parseManualPrice(row) !== null) return undefined
  return row.asset.isTrackedByBalance ? 'Enter a balance of 0 or more, with up to 2 decimals.' : 'Enter a price greater than 0.'
}

function validManualPrice(row: PriceCheckRow): number | null {
  return acceptsManualPrice(row) ? parseManualPrice(row) : null
}

export function sourceOf(row: PriceCheckRow): PriceSource | null {
  if (validManualPrice(row) !== null) return row.asset.isTrackedByBalance ? 'ProviderValuation' : 'Manual'
  return row.quote?.source ?? null
}

function toCheckedPrice(row: PriceCheckRow): CheckedPriceDto | null {
  const { brokerName, portfolioName, assetName } = row.asset
  const manualPrice = validManualPrice(row)
  if (manualPrice !== null) {
    return { brokerName, portfolioName, assetName, price: manualPrice, source: null, sourceReference: null, historyDate: null, readAt: null }
  }
  if (row.isChecking || !row.quote || row.quote.price === null) return null
  const { price, source, sourceReference, historyDate, readAt } = row.quote
  return { brokerName, portfolioName, assetName, price, source, sourceReference, historyDate, readAt }
}

export function selectPrices(rows: PriceCheckRow[]): PriceCheckSelection {
  const unsaved = rows.filter((row) => !row.isSaved)
  const prices = unsaved.map(toCheckedPrice).filter((price) => price !== null)
  return {
    prices,
    manualCount: prices.filter((price) => price.source === null).length,
    skippedCount: unsaved.length - prices.length,
    invalidCount: unsaved.filter((row) => acceptsManualPrice(row) && manualPriceError(row) !== undefined).length,
    replacedManualCount: unsaved.filter((row) => row.quote?.price != null && row.quote.replacesManualPrice).length,
  }
}

export function confirmationMessage({ prices, manualCount, skippedCount, invalidCount, replacedManualCount }: PriceCheckSelection): string {
  const summary = `Save ${prices.length} ${prices.length === 1 ? 'price' : 'prices'} (${manualCount} manual, ${skippedCount} skipped)?`
  const invalid = invalidCount > 0 && `The skipped ones include ${invalidCount} typed ${invalidCount === 1 ? 'price that is' : 'prices that are'} not valid.`
  const replaced = replacedManualCount > 0 && `This replaces ${replacedManualCount} ${replacedManualCount === 1 ? 'price' : 'prices'} you entered by hand for the same date.`
  return [summary, invalid, replaced].filter(Boolean).join(' ')
}

export interface PriceCheckPortfolio {
  key: string
  name: string
  rows: PriceCheckRow[]
}

export interface PriceCheckBroker {
  key: string
  name: string
  currency: string
  rows: PriceCheckRow[]
  portfolios: PriceCheckPortfolio[]
}

function groupBy(rows: PriceCheckRow[], nameOf: (row: PriceCheckRow) => string): [string, PriceCheckRow[]][] {
  const groups = new Map<string, PriceCheckRow[]>()
  for (const row of rows) groups.set(nameOf(row), [...(groups.get(nameOf(row)) ?? []), row])
  return [...groups].sort(([a], [b]) => a.localeCompare(b))
}

function withManualLast(rows: PriceCheckRow[]): PriceCheckRow[] {
  return [...rows.filter((row) => row.asset.canReadAutomatically), ...rows.filter((row) => !row.asset.canReadAutomatically)]
}

export function groupByBroker(rows: PriceCheckRow[]): PriceCheckBroker[] {
  return groupBy(rows, (row) => row.asset.brokerName).map(([broker, brokerRows]) => ({
    key: JSON.stringify([broker]),
    name: broker,
    currency: brokerRows[0].asset.currency,
    rows: brokerRows,
    portfolios: groupBy(brokerRows, (row) => row.asset.portfolioName).map(([portfolio, portfolioRows]) => ({
      key: JSON.stringify([broker, portfolio]),
      name: portfolio,
      rows: withManualLast(portfolioRows),
    })),
  }))
}

function needsPrice(row: PriceCheckRow): boolean {
  return !row.isSaved && acceptsManualPrice(row) && validManualPrice(row) === null
}

export function groupSummary(rows: PriceCheckRow[]): string {
  const missingCount = rows.filter(needsPrice).length
  const assets = `${rows.length} ${rows.length === 1 ? 'asset' : 'assets'}`
  return missingCount === 0 ? assets : `${assets}, ${missingCount} ${missingCount === 1 ? 'needs' : 'need'} a price`
}
