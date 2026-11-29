import type { PriceLookupIssue } from '../api/types'
import { MAX_AMOUNT } from './balanceTransactions'
import { formatCnpj } from './cnpj'
import { formatN8, formatShortDateUtc, parseValidatedNumber, todayIsoDate } from './formatters'
import { amountError } from './validators'

export const QUOTA_DECIMALS = 8

export type QuotaLookupStatus = 'idle' | 'loading' | 'found' | 'unavailable' | 'error'

export interface QuotaQuote {
  date: string
  price: number
}

export interface QuotaLookup {
  status: QuotaLookupStatus
  quote: QuotaQuote | null
  issue: PriceLookupIssue | null
  retry: () => void
}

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
  if (!date) return 'Quota date is required.'
  return date > todayIsoDate() ? 'Quota date must not be in the future.' : undefined
}

export interface BuyByAmountInput {
  formAmount: string
  formQuotaDate: string
  formFees: string
}

export type BuyByAmountField = keyof BuyByAmountInput

export function validateBuyByAmount({ formAmount, formQuotaDate, formFees }: BuyByAmountInput): Partial<Record<BuyByAmountField, string>> {
  const errors: Partial<Record<BuyByAmountField, string>> = {}
  const amountProblem = amountError(formAmount, { max: MAX_AMOUNT })
  if (amountProblem) errors.formAmount = amountProblem

  const dateProblem = quotaDateError(formQuotaDate)
  if (dateProblem) errors.formQuotaDate = dateProblem

  if (formFees.trim()) {
    const fees = parseValidatedNumber(formFees)
    if (fees === null || fees < 0) {
      errors.formFees = "Fees can't be negative."
    } else if (!amountProblem && fees >= Number(formAmount)) {
      errors.formFees = 'Fees must be less than the amount.'
    }
  }

  return errors
}

export function quotasForInput({ formAmount, formFees }: Pick<BuyByAmountInput, 'formAmount' | 'formFees'>, quote: QuotaQuote | null): number | null {
  if (!quote) return null
  const errors = validateBuyByAmount({ formAmount, formFees, formQuotaDate: quote.date })
  if (errors.formAmount || errors.formFees) return null
  return quotasForAmount(Number(formAmount), formFees.trim() ? Number(formFees) : 0, quote.price)
}

export type QuotaLine =
  | { kind: 'none' }
  | { kind: 'text'; text: string }
  | { kind: 'found'; quotaValue: string; date: string; quotas: string | null }

export const QUOTA_LINE_COPY = {
  loading: 'Getting the quota value from CVM…',
  error: "Couldn't get the quota value from CVM. Try again or enter quantity and price.",
  enterAmount: 'Enter an amount to see the quotas.',
} as const

export function quotaLine(
  lookup: Pick<QuotaLookup, 'status' | 'quote' | 'issue'>,
  quotas: number | null,
  quotaDate: string,
  currency: string | null | undefined,
  cnpj: string | null | undefined,
): QuotaLine {
  switch (lookup.status) {
    case 'idle':
      return { kind: 'none' }
    case 'loading':
      return { kind: 'text', text: QUOTA_LINE_COPY.loading }
    case 'error':
      return { kind: 'text', text: QUOTA_LINE_COPY.error }
    case 'unavailable':
      return {
        kind: 'text',
        text:
          lookup.issue === 'FundHasSubclasses' && cnpj
            ? `CVM has no class-level quota value for CNPJ ${formatCnpj(cnpj)} because the fund has subclasses. Enter quantity and price.`
            : `CVM has no quota value for ${formatShortDateUtc(quotaDate)}. Pick another quota date or enter quantity and price.`,
      }
    case 'found':
      return lookup.quote
        ? {
            kind: 'found',
            quotaValue: formatQuotaValue(lookup.quote.price, currency),
            date: formatShortDateUtc(lookup.quote.date),
            quotas: quotas === null ? null : formatN8(quotas),
          }
        : { kind: 'none' }
  }
}
