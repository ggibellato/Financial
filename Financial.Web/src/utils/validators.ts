import { hasAtMostTwoDecimals, parseValidatedNumber, positiveAmount, todayIsoDate } from './formatters'

/** ISO 6166 shape: 2-letter country code + 9 alphanumeric + 1 check digit. */
const ISIN_PATTERN = /^[A-Z]{2}[A-Z0-9]{9}[0-9]$/

export function isValidIsin(value: string): boolean {
  return ISIN_PATTERN.test(value)
}

export const MAX_AMOUNT = 1_000_000_000

export function futureDateError(date: string, label = 'Date'): string | undefined {
  return date > todayIsoDate() ? `${label} must not be in the future.` : undefined
}

export function paymentDateError(date: string): string | undefined {
  return date ? futureDateError(date) : 'Enter a date.'
}

export function optionalMoneyError(value: string, negativeMessage: string): string | undefined {
  if (!value.trim()) return undefined
  if (parseValidatedNumber(value, { min: 0 }) === null) return negativeMessage
  if (!hasAtMostTwoDecimals(value)) return 'Enter an amount with up to 2 decimals.'
  return undefined
}

export function amountError(value: string, { max }: { max: number }): string | undefined {
  if (positiveAmount(value) === null) return 'Enter an amount greater than 0.'
  if (!hasAtMostTwoDecimals(value)) return 'Enter an amount with up to 2 decimals.'
  if (parseValidatedNumber(value, { max }) === null) return `Enter an amount of ${max.toLocaleString('en-GB')} or less.`
  return undefined
}
