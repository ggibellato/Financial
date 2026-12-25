import { isNetworkFailure } from '../api/apiError'
import { MAX_FRACTION_DIGITS, parseNumberInput, toPlainDecimalText } from './numberInput'

export const APP_LOCALE = 'en-GB'
export const QUANTITY_DECIMALS = 8

export function pad(value: number): string {
  return String(value).padStart(2, '0')
}

const n2Formatter = new Intl.NumberFormat(APP_LOCALE, { minimumFractionDigits: 2, maximumFractionDigits: 2 })
const n2To4Formatter = new Intl.NumberFormat(APP_LOCALE, { minimumFractionDigits: 2, maximumFractionDigits: 4 })
const n8Formatter = new Intl.NumberFormat(APP_LOCALE, { minimumFractionDigits: QUANTITY_DECIMALS, maximumFractionDigits: QUANTITY_DECIMALS })
const percentFractionFormatter = new Intl.NumberFormat(APP_LOCALE, {
  style: 'percent',
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
})
const alwaysSignedN2Formatter = new Intl.NumberFormat(APP_LOCALE, {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
  signDisplay: 'always',
})
const signedN2Formatter = new Intl.NumberFormat(APP_LOCALE, {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
  signDisplay: 'exceptZero',
})
const percent1Formatter = new Intl.NumberFormat(APP_LOCALE, { minimumFractionDigits: 1, maximumFractionDigits: 1 })

export function formatN2(value: number): string {
  return n2Formatter.format(value)
}

export function formatN2To4(value: number): string {
  return n2To4Formatter.format(value)
}

export function formatSignedN2(value: number): string {
  return signedN2Formatter.format(value)
}

export function formatN8(value: number): string {
  return n8Formatter.format(value)
}

export function formatPercentFraction(value: number): string {
  return percentFractionFormatter.format(value)
}

export function formatPercentN2(value: number): string {
  return `${formatN2(value)}%`
}

export function formatSignedPercentN2(value: number): string {
  return `${alwaysSignedN2Formatter.format(value)}%`
}

export function formatPercent1(value: number): string {
  return `${percent1Formatter.format(value)}%`
}

export const MISSING_VALUE_PLACEHOLDER = '—'

export function inCurrency(label: string, currency: string | null | undefined): string {
  return currency ? `${label} (${currency})` : label
}

export function formatShortDate(isoString: string | null | undefined): string {
  if (!isoString) return ''
  const d = new Date(isoString)
  if (Number.isNaN(d.getTime())) return isoString
  return `${pad(d.getDate())}/${pad(d.getMonth() + 1)}/${d.getFullYear()}`
}

/** Like {@link formatShortDate}, but reads UTC date parts (safe for date-only strings). */
export function formatShortDateUtc(isoString: string | null | undefined): string {
  if (!isoString) return ''
  const d = new Date(isoString)
  if (Number.isNaN(d.getTime())) return isoString
  return `${pad(d.getUTCDate())}/${pad(d.getUTCMonth() + 1)}/${d.getUTCFullYear()}`
}

export function formatDateTime(isoString: string | null | undefined): string {
  if (!isoString) return ''
  const d = new Date(isoString)
  if (Number.isNaN(d.getTime())) return isoString
  return `${pad(d.getDate())}/${pad(d.getMonth() + 1)}/${d.getFullYear()} ${pad(d.getHours())}:${pad(d.getMinutes())}`
}

export function toInputDate(isoString: string): string {
  return isoString.split('T')[0]
}

export function currentYearMonth(): { year: number; month: number } {
  const now = new Date()
  return { year: now.getFullYear(), month: now.getMonth() + 1 }
}

export function formatMonthInputValue(year: number, month: number): string {
  return `${year}-${pad(month)}`
}

const MONTH_INPUT_PATTERN = /^(\d{4})-(0[1-9]|1[0-2])$/

export function parseMonthInputValue(value: string): { year: number; month: number } | null {
  const match = MONTH_INPUT_PATTERN.exec(value)
  return match ? { year: Number(match[1]), month: Number(match[2]) } : null
}

export function lastDayOfMonthIsoDate(year: number, month: number): string {
  return `${formatMonthInputValue(year, month)}-${pad(new Date(year, month, 0).getDate())}`
}

export function todayIsoDate(): string {
  const now = new Date()
  return `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`
}

export function formatDayMonthUtc(isoString: string): string {
  return new Date(isoString).toLocaleDateString('en-GB', { day: 'numeric', month: 'short', timeZone: 'UTC' })
}

export function formatDayMonthYearUtc(isoString: string): string {
  return new Date(isoString).toLocaleDateString('en-GB', { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' })
}

export function formatMonthYear(date: Date): string {
  return date.toLocaleDateString('en-GB', { month: 'short', year: 'numeric' })
}

export function formatLongMonthYear(year: number, month: number): string {
  return new Date(year, month - 1, 1).toLocaleDateString('en-GB', { month: 'long', year: 'numeric' })
}

export function formatStatementMonthLabel(invoiceDate: string | null | undefined): string {
  const month = invoiceDate ? parseMonthInputValue(invoiceDate.slice(0, 7)) : null
  return month ? formatLongMonthYear(month.year, month.month) : ''
}

// Monthly chart axis label, shared by every "value by month" chart
// (Transactions/Credits) — docs/ui/forms-data-and-visualisations.md's
// "Month-axis labels" rule: MM/yyyy everywhere, not a short month name.
export function formatMonthKey(date: Date): string {
  return `${pad(date.getMonth() + 1)}/${date.getFullYear()}`
}

export function signClass(value: number, basePrefix: string, displayScale = 1): string {
  if (toPence(Math.abs(value * displayScale)) === 0) return ''
  return `${basePrefix}--${value > 0 ? 'green' : 'red'}`
}

export function getErrorMessage(err: unknown, fallback: string): string {
  return err instanceof Error ? err.message : fallback
}

export const SAVING_LABEL = 'Saving…'
export const DELETING_LABEL = 'Deleting…'
export const NETWORK_SAVE_ERROR = 'Could not save. Check the connection and try again.'
export const NETWORK_DELETE_ERROR = 'Could not delete. Check the connection and try again.'

export function getSaveErrorMessage(err: unknown, fallback: string): string {
  return isNetworkFailure(err) ? NETWORK_SAVE_ERROR : getErrorMessage(err, fallback)
}

export function deleteFailedMessage(noun: string): string {
  return `The ${noun} could not be deleted. Try again.`
}

export function getDeleteErrorMessage(err: unknown, fallback: string): string {
  return isNetworkFailure(err) ? NETWORK_DELETE_ERROR : getErrorMessage(err, fallback)
}

export function formatCurrency(value: number, currency: string): string {
  return new Intl.NumberFormat(APP_LOCALE, { style: 'currency', currency }).format(value)
}

const brazilianCurrencyFormatter = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' })
const brazilianNumberFormatter = new Intl.NumberFormat('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 })

export function formatBrazilianCurrency(value: number): string {
  return brazilianCurrencyFormatter.format(value)
}

export function formatBrazilianNumber(value: number): string {
  return brazilianNumberFormatter.format(value)
}

export function formatAmount(value: number, currency: string | null | undefined): string {
  return currency ? formatCurrency(value, currency) : formatN2(value)
}

export function formatSignedAmount(value: number, currency: string | null | undefined): string {
  return currency
    ? new Intl.NumberFormat(APP_LOCALE, { style: 'currency', currency, signDisplay: 'exceptZero' }).format(value)
    : formatSignedN2(value)
}

export function toPence(value: number): number {
  return Math.round(value * 100)
}

export function sumPence<T>(items: readonly T[], amountOf: (item: T) => number): number {
  return items.reduce((total, item) => total + toPence(amountOf(item)), 0)
}

export function positiveAmount(value: string): number | null {
  const amount = parseValidatedNumber(value)
  return amount !== null && amount > 0 ? amount : null
}

export function hasAtMostTwoDecimals(value: string): boolean {
  return (value.trim().split('.')[1] ?? '').replace(/0+$/, '').length <= 2
}

export function parseIntegerInRange(value: string, min: number, max: number): number | null {
  const parsed = parseValidatedNumber(value, { min, max })
  return parsed !== null && Number.isInteger(parsed) ? parsed : null
}

export function parseValidatedNumber(value: string, options: { min?: number; max?: number } = {}): number | null {
  const parsed = parseNumberInput(value)
  if (parsed === null) return null
  if (options.min !== undefined && parsed < options.min) return null
  if (options.max !== undefined && parsed > options.max) return null
  return parsed
}

const numberInputFormatters = new Map<number, Intl.NumberFormat>()

function numberInputFormatter(minimumFractionDigits: number, maximumFractionDigits: number): Intl.NumberFormat {
  const key = minimumFractionDigits * (MAX_FRACTION_DIGITS + 1) + maximumFractionDigits
  let formatter = numberInputFormatters.get(key)
  if (!formatter) {
    formatter = new Intl.NumberFormat(APP_LOCALE, { minimumFractionDigits, maximumFractionDigits })
    numberInputFormatters.set(key, formatter)
  }
  return formatter
}

export function formatNumberInput(value: string, decimals: number): string {
  const plain = toPlainDecimalText(value)
  if (plain === null) return value
  const fractionLength = plain.split('.')[1]?.length ?? 0
  const maximumFractionDigits = Math.min(Math.max(decimals, fractionLength), MAX_FRACTION_DIGITS)
  return numberInputFormatter(decimals, maximumFractionDigits).format(plain as Intl.StringNumericLiteral)
}
