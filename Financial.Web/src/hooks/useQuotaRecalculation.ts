import { useEffect, useMemo, useState } from 'react'
import { apiClient } from '../api/financialApiClient'
import type { AssetDetailsDto, AssetPricePointDto, PriceLookupIssue } from '../api/types'
import { useDialogSubmit } from './useDialogSubmit'
import { useEntityForm } from './useEntityForm'
import { todayIsoDate } from '../utils/formatters'
import {
  monthsForQuote,
  monthsNeeded,
  quotaDateError,
  quotasForAmount,
  quoteOnOrNearestBefore,
  recalculationErrorMessage,
} from '../utils/fundQuotas'

export type RowQuote =
  | { status: 'pending' | 'missing' }
  | { status: 'invalid'; message: string }
  | { status: 'found'; quote: AssetPricePointDto; newQuantity: number }

export interface RecalculationRow {
  id: string
  date: string
  amount: number
  fees: number
  quantity: number
  quotaDate: string
  quote: RowQuote
}

export type SeriesFailure = PriceLookupIssue | 'requestFailed'

export type CurrentValue = { amount: number; date: string } | 'noRecentQuote' | null

const MAX_MONTHS_PER_REQUEST = 24

function inChunks(months: string[]): string[][] {
  return Array.from({ length: Math.ceil(months.length / MAX_MONTHS_PER_REQUEST) }, (_, index) =>
    months.slice(index * MAX_MONTHS_PER_REQUEST, (index + 1) * MAX_MONTHS_PER_REQUEST),
  )
}

type Purchase = Omit<RecalculationRow, 'quotaDate' | 'quote'>

function purchasesOf(asset: AssetDetailsDto): Purchase[] {
  return asset.transactions
    .filter((transaction) => transaction.type === 'Buy')
    .map(({ id, date, quantity, unitPrice, fees }) => ({ id, date: date.slice(0, 10), amount: quantity * unitPrice + fees, fees, quantity }))
    .sort((a, b) => b.date.localeCompare(a.date))
}

function quoteFor(purchase: Purchase, quotaDate: string, prices: AssetPricePointDto[], isLoaded: (date: string) => boolean): RowQuote {
  const dateProblem = quotaDateError(quotaDate)
  if (dateProblem) return { status: 'invalid', message: dateProblem }
  if (!isLoaded(quotaDate)) return { status: 'pending' }
  const quote = quoteOnOrNearestBefore(prices, quotaDate)
  return quote ? { status: 'found', quote, newQuantity: quotasForAmount(purchase.amount, purchase.fees, quote.price) } : { status: 'missing' }
}

function currentValueAt(latestQuote: AssetPricePointDto | null, newQuantities: number[]): CurrentValue {
  if (!latestQuote) return 'noRecentQuote'
  return { amount: newQuantities.reduce((sum, quantity) => sum + quantity * latestQuote.price, 0), date: latestQuote.date }
}

export function useQuotaRecalculation(asset: AssetDetailsDto, onRecalculated: (details: AssetDetailsDto, purchaseCount: number) => void) {
  const [today] = useState(todayIsoDate)
  const [purchases] = useState(() => purchasesOf(asset))
  const [quotaDates, setQuotaDates] = useState<Record<string, string>>(() =>
    Object.fromEntries(purchases.map((purchase) => [purchase.id, purchase.date])),
  )
  const [replaceManualPrices, setReplaceManualPrices] = useState(true)
  const [prices, setPrices] = useState<AssetPricePointDto[]>([])
  const [loadedMonths, setLoadedMonths] = useState<ReadonlySet<string>>(() => new Set())
  const [failure, setFailure] = useState<{ months: string; reason: SeriesFailure } | null>(null)
  const form = useEntityForm({ quotaDates, replaceManualPrices })
  const { isSaving, failure: applyFailure, submit } = useDialogSubmit('')

  const manualPriceDates = useMemo(
    () => asset.priceSnapshots.filter((snapshot) => snapshot.isManual && snapshot.date < today).map((snapshot) => snapshot.date.slice(0, 10)),
    [asset.priceSnapshots, today],
  )

  const lookupDates = Object.values(quotaDates).filter((date) => !quotaDateError(date))
  const missingMonths = monthsNeeded(lookupDates, manualPriceDates, today)
    .filter((month) => !loadedMonths.has(month))
    .join(',')
  const isFailedFetch = failure?.months === missingMonths

  useEffect(() => {
    if (!missingMonths || isFailedFetch) return
    const months = missingMonths.split(',')
    let isCurrent = true
    Promise.all(inChunks(months).map((chunk) => apiClient.getPriceSeries(asset.brokerName, asset.portfolioName, asset.name, chunk)))
      .then((series) => {
        if (!isCurrent) return
        const issue = series.find((part) => part.issue)?.issue
        if (issue) {
          setFailure({ months: missingMonths, reason: issue })
          return
        }
        setPrices((current) => [...current, ...series.flatMap((part) => part.prices)])
        setLoadedMonths((current) => new Set([...current, ...months]))
      })
      .catch(() => {
        if (isCurrent) setFailure({ months: missingMonths, reason: 'requestFailed' })
      })
    return () => {
      isCurrent = false
    }
  }, [asset.brokerName, asset.portfolioName, asset.name, missingMonths, isFailedFetch])

  const preview = useMemo(() => {
    const isLoaded = (date: string) => monthsForQuote(date).every((month) => loadedMonths.has(month))
    const rows: RecalculationRow[] = purchases.map((purchase) => {
      const quotaDate = quotaDates[purchase.id]
      return { ...purchase, quotaDate, quote: quoteFor(purchase, quotaDate, prices, isLoaded) }
    })
    const newQuantities = rows.flatMap((row) => (row.quote.status === 'found' ? [row.quote.newQuantity] : []))
    const allFound = newQuantities.length === rows.length
    const latestQuote = isLoaded(today) ? quoteOnOrNearestBefore(prices, today) : null
    const currentValue = allFound ? currentValueAt(latestQuote, newQuantities) : null
    const pricesToDelete = replaceManualPrices
      ? manualPriceDates.filter((date) => isLoaded(date) && !quoteOnOrNearestBefore(prices, date))
      : []
    return { rows, allFound, currentValue, pricesToDelete }
  }, [purchases, quotaDates, prices, loadedMonths, today, replaceManualPrices, manualPriceDates])

  const { rows, allFound } = preview
  const isFetching = missingMonths !== '' && !isFailedFetch
  const status = loadedMonths.size > 0 ? 'ready' : isFailedFetch ? 'loadError' : 'loading'

  const apply = () =>
    void submit(async () => {
      const details = await apiClient.recalculateQuotas({
        brokerName: asset.brokerName,
        portfolioName: asset.portfolioName,
        assetName: asset.name,
        purchases: rows.map((row) => ({ transactionId: row.id, quotaDate: row.quotaDate })),
        replaceManualPrices: manualPriceDates.length > 0 && replaceManualPrices,
      })
      onRecalculated(details, rows.length)
    })

  return {
    status,
    loadFailure: failure?.reason ?? null,
    monthsFailed: isFailedFetch,
    retryLoad: () => setFailure(null),
    rows,
    setQuotaDate: (id: string, date: string) => {
      setFailure(null)
      setQuotaDates((current) => ({ ...current, [id]: date }))
    },
    manualPriceCount: manualPriceDates.length,
    replaceManualPrices,
    setReplaceManualPrices,
    pricesToDelete: preview.pricesToDelete,
    currentValue: preview.currentValue,
    missingCount: rows.filter((row) => row.quote.status === 'missing').length,
    canApply: status === 'ready' && !isFetching && allFound,
    isDirty: form.isDirty,
    isApplying: isSaving,
    applyError: applyFailure ? recalculationErrorMessage(applyFailure) : null,
    apply,
  }
}
