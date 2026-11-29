import type { PriceLookupIssue } from '../api/types'
import { formatCnpj } from './cnpj'
import { formatShortDateUtc } from './formatters'
import { MAX_AMOUNT, amountError, futureDateError, optionalMoneyError } from './validators'

export const QUOTA_DECIMALS = 8

export interface QuotaQuote {
  date: string
  price: number
}

export type QuotaLookupState =
  | { status: 'idle' | 'loading' | 'error' }
  | { status: 'found'; quote: QuotaQuote }
  | { status: 'unavailable'; issue: PriceLookupIssue }

export type QuotaLookup = QuotaLookupState & { retry: () => void }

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
    ? new Intl.NumberFormat(undefined, { style: 'currency', currency, ...digits }).format(value)
    : new Intl.NumberFormat(undefined, digits).format(value)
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
      return 'Getting the quota value from CVM…'
    case 'error':
      return QUOTA_LOOKUP_FAILED
    case 'unavailable':
      return lookup.issue === 'FundHasSubclasses' && cnpj
        ? `CVM has no class-level quota value for CNPJ ${formatCnpj(cnpj)} because the fund has subclasses. Enter quantity and price.`
        : `CVM has no quota value for ${formatShortDateUtc(quotaDate)}. Pick another quota date or enter quantity and price.`
    default:
      return null
  }
}

export function quotaCountPrompt(input: AmountAndFees, entry: AmountEntry | null): string | null {
  if (entry) return null
  return input.formAmount.trim() ? 'Enter a valid amount and fees to see the quotas.' : 'Enter an amount to see the quotas.'
}

