import { isBadRequest, isConflict, isPriceSourceUnavailable } from '../api/apiError'
import type { AssetPricePointDto, PriceLookupIssue } from '../api/types'
import { formatCnpj } from './cnpj'
import { APP_LOCALE, formatShortDateUtc } from './formatters'
import { MAX_AMOUNT, amountError, futureDateError, optionalMoneyError } from './validators'

export const QUOTA_DECIMALS = 8
export const CVM_MAX_LOOKBACK_DAYS = 5
const NEXT_MONTH_REACH_DAYS = 7

export interface QuotaQuote {
  date: string
  price: number
}

export type QuotaLookupState =
  | { status: 'idle' | 'loading' | 'error' }
  | { status: 'found'; quote: QuotaQuote }
  | { status: 'unavailable'; issue: PriceLookupIssue }

export type QuotaLookup = QuotaLookupState & { retry: () => void }

export const QUOTA_LOOKUP_LOADING = 'Getting the quota value from CVM…'

export function fundHasSubclassesText(cnpj: string): string {
  return `CVM has no class-level quota value for CNPJ ${formatCnpj(cnpj)} because the fund has subclasses.`
}

export const QUOTA_LOOKUP_FAILED = "Couldn't get the quota value from CVM. Try again or enter quantity and price."

export function roundQuotas(value: number): number {
  if (String(value).includes('e')) return Math.round(value * 10 ** QUOTA_DECIMALS) / 10 ** QUOTA_DECIMALS
  return Number(`${Math.round(Number(`${value}e${QUOTA_DECIMALS}`))}e-${QUOTA_DECIMALS}`)
}

export function quotasForAmount(amount: number, fees: number, quotaValue: number): number {
  return roundQuotas((amount - fees) / quotaValue)
}

export function formatQuotaValue(value: number, currency: string | null | undefined): string {
  const digits = { minimumFractionDigits: 2, maximumFractionDigits: QUOTA_DECIMALS }
  return currency
    ? new Intl.NumberFormat(APP_LOCALE, { style: 'currency', currency, ...digits }).format(value)
    : new Intl.NumberFormat(APP_LOCALE, digits).format(value)
}

export function quotaDateError(date: string): string | undefined {
  return date ? futureDateError(date, 'Quota date') : 'Quota date is required.'
}

export interface AmountAndFees {
  formAmount: string
  formFees: string
}

export function amountAndFeesErrors({ formAmount, formFees }: AmountAndFees): Partial<Record<keyof AmountAndFees, string>> {
  const errors: Partial<Record<keyof AmountAndFees, string>> = {}
  const amountProblem = amountError(formAmount, { max: MAX_AMOUNT })
  if (amountProblem) errors.formAmount = amountProblem

  const feesProblem = optionalMoneyError(formFees, "Fees can't be negative.")
  if (feesProblem) {
    errors.formFees = feesProblem
  } else if (!amountProblem && formFees.trim() && Number(formFees) >= Number(formAmount)) {
    errors.formFees = 'Fees must be less than the amount.'
  }

  return errors
}

export function validateBuyByAmount(input: AmountAndFees & { formQuotaDate: string }): Partial<Record<keyof AmountAndFees | 'formQuotaDate', string>> {
  const dateProblem = quotaDateError(input.formQuotaDate)
  return { ...amountAndFeesErrors(input), ...(dateProblem ? { formQuotaDate: dateProblem } : {}) }
}

export interface AmountEntry {
  quotas: number
  price: number
}

export function amountEntryFor(input: AmountAndFees, lookup: QuotaLookupState): AmountEntry | null {
  if (lookup.status !== 'found' || Object.keys(amountAndFeesErrors(input)).length > 0) return null
  const fees = input.formFees.trim() ? Number(input.formFees) : 0
  return { quotas: quotasForAmount(Number(input.formAmount), fees, lookup.quote.price), price: lookup.quote.price }
}

export function quotaLookupText(lookup: QuotaLookupState, quotaDate: string, cnpj: string | null | undefined): string | null {
  switch (lookup.status) {
    case 'loading':
      return QUOTA_LOOKUP_LOADING
    case 'error':
      return QUOTA_LOOKUP_FAILED
    case 'unavailable':
      return lookup.issue === 'FundHasSubclasses' && cnpj
        ? `${fundHasSubclassesText(cnpj)} Enter quantity and price.`
        : `CVM has no quota value for ${formatShortDateUtc(quotaDate)}. Pick another quota date or enter quantity and price.`
    default:
      return null
  }
}

function shiftIsoDate(date: string, days: number): string {
  const shifted = new Date(`${date}T00:00:00Z`)
  shifted.setUTCDate(shifted.getUTCDate() + days)
  return shifted.toISOString().slice(0, 10)
}

function monthOf(date: string): string {
  return date.slice(0, 7)
}

export function monthsForQuote(date: string): string[] {
  return [...new Set([monthOf(shiftIsoDate(date, -CVM_MAX_LOOKBACK_DAYS)), monthOf(date)])]
}

export function monthsNeeded(quotaDates: string[], otherDates: string[], today: string): string[] {
  const currentMonth = monthOf(today)
  const months = [...quotaDates, ...otherDates, today].flatMap(monthsForQuote)
  const reachedMonths = quotaDates.map((date) => monthOf(shiftIsoDate(date, NEXT_MONTH_REACH_DAYS)))
  return [...new Set([...months, ...reachedMonths])].filter((month) => month <= currentMonth).sort()
}

export function quoteOnOrNearestBefore(prices: AssetPricePointDto[], date: string): AssetPricePointDto | null {
  const earliest = shiftIsoDate(date, -CVM_MAX_LOOKBACK_DAYS)
  return prices.reduce<AssetPricePointDto | null>(
    (best, point) => (point.date <= date && point.date >= earliest && (!best || point.date > best.date) ? point : best),
    null,
  )
}

export const QUOTA_VALUES_UNAVAILABLE = "Couldn't get quota values from CVM. Try again later."

export function recalculationErrorMessage(err: unknown): string {
  if (isPriceSourceUnavailable(err)) return QUOTA_VALUES_UNAVAILABLE
  if ((isConflict(err) || isBadRequest(err)) && err.message) return err.message
  return "Couldn't save the recalculated quotas. Nothing was changed."
}

export function quotaCountPrompt(input: AmountAndFees, entry: AmountEntry | null): string | null {
  if (entry) return null
  return input.formAmount.trim() ? 'Enter a valid amount and fees to see the quotas.' : 'Enter an amount to see the quotas.'
}

