export const INVALID_NUMBER_MESSAGE = 'Enter a number, for example 1,234.56.'

const INTEGER_PART = String.raw`(?:[1-9]\d{0,2}(?:,\d{3})+|\d+)`
const DOT_DECIMAL_PATTERN = new RegExp(String.raw`^(-?)(${INTEGER_PART})?(?:\.(\d*))?$`)
const COMMA_DECIMAL_PATTERN = /^(-?)(\d+),(\d{1,2})$/
const EXPONENT_PATTERN = /^-?(?:\d+\.?\d*|\.\d+)e[+-]?\d+$/i
export const MAX_FRACTION_DIGITS = 100
const PLAIN_DECIMAL_FORMAT = new Intl.NumberFormat('en-US', { useGrouping: false, maximumFractionDigits: MAX_FRACTION_DIGITS })

function toPlainDecimal(sign: string, integerDigits: string, fractionDigits: string): string {
  const integer = integerDigits.replace(/^0+(?=\d)/, '') || '0'
  const significantFraction = fractionDigits.replace(/0+$/, '')
  const fraction = significantFraction ? `.${significantFraction}` : ''
  const isZero = integer === '0' && !fraction
  return `${isZero ? '' : sign}${integer}${fraction}`
}

function exponentToPlainDecimal(text: string): string | null {
  const parsed = Number(text)
  return Number.isFinite(parsed) ? PLAIN_DECIMAL_FORMAT.format(parsed) : null
}

export function toPlainDecimalText(text: string): string | null {
  const trimmed = text.trim()
  if (EXPONENT_PATTERN.test(trimmed)) return exponentToPlainDecimal(trimmed)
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
