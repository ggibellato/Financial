import { APP_LOCALE } from './formatters'

const INTEGER_PART = String.raw`(?:[1-9]\d{0,2}(?:,\d{3})+|\d+)`
const DOT_DECIMAL_PATTERN = new RegExp(String.raw`^(-?)(${INTEGER_PART})?(?:\.(\d*))?$`)
const COMMA_DECIMAL_PATTERN = /^(-?)(\d+),(\d{1,2})$/
const MAX_FRACTION_DIGITS = 100

function toPlainDecimal(sign: string, integerDigits: string, fractionDigits: string): string {
  const integer = integerDigits.replace(/^0+(?=\d)/, '') || '0'
  const significantFraction = fractionDigits.replace(/0+$/, '')
  const fraction = significantFraction ? `.${significantFraction}` : ''
  const isZero = integer === '0' && !fraction
  return `${isZero ? '' : sign}${integer}${fraction}`
}

export function toPlainDecimalText(text: string): string | null {
  const trimmed = text.trim()
  const comma = COMMA_DECIMAL_PATTERN.exec(trimmed)
  if (comma) return toPlainDecimal(comma[1], comma[2], comma[3])
  const dot = DOT_DECIMAL_PATTERN.exec(trimmed)
  if (!dot || (!dot[2] && !dot[3])) return null
  return toPlainDecimal(dot[1], (dot[2] ?? '').replaceAll(',', ''), dot[3] ?? '')
}

export function parseNumberInput(text: string): number | null {
  const plain = toPlainDecimalText(text)
  return plain === null ? null : Number(plain)
}

export function toNumberInputValue(text: string): string {
  return toPlainDecimalText(text) ?? text
}

export function formatNumberInput(value: string, decimals: number): string {
  const plain = toPlainDecimalText(value)
  if (plain === null) return value
  const fractionLength = plain.split('.')[1]?.length ?? 0
  return new Intl.NumberFormat(APP_LOCALE, {
    minimumFractionDigits: decimals,
    maximumFractionDigits: Math.min(Math.max(decimals, fractionLength), MAX_FRACTION_DIGITS),
  }).format(plain as Intl.StringNumericLiteral)
}
