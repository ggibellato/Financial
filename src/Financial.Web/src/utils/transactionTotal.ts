import { parseValidatedNumber, positiveAmount } from './formatters'

export type CashEffect = 'In' | 'Out' | 'None'

export interface CashPart {
  label: string
  value: number | null
  missing: string
}

export interface CashTotalLine {
  label: string
  value: number
}

export interface CashTotal {
  lines: CashTotalLine[]
  resultLabel: string
  net: number
}

export function isCashEffect(value: string | undefined): value is CashEffect {
  return value === 'In' || value === 'Out' || value === 'None'
}

export function optionalAmount(value: string, options: { min?: number } = { min: 0 }): number | null {
  return value.trim() === '' ? 0 : parseValidatedNumber(value, options)
}

export function positiveGross(quantity: string, unitPrice: string): number | null {
  const parsedQuantity = positiveAmount(quantity)
  const parsedUnitPrice = positiveAmount(unitPrice)
  return parsedQuantity === null || parsedUnitPrice === null ? null : parsedQuantity * parsedUnitPrice
}

export function firstMissingPart(parts: CashPart[]): CashPart | undefined {
  return parts.find((part) => part.value === null)
}

export function cashTotal(cashEffect: 'In' | 'Out', gross: CashPart | null, deductions: CashPart[]): CashTotal | null {
  const parts = gross ? [gross, ...deductions] : deductions
  if (firstMissingPart(parts)) return null

  const deductionSign = cashEffect === 'In' ? -1 : 1
  const lines = parts.map((part) => ({
    label: part.label,
    value: part === gross ? (part.value ?? 0) : deductionSign * (part.value ?? 0) || 0,
  }))
  return {
    lines,
    resultLabel: cashEffect === 'In' ? 'Net received' : 'Net paid',
    net: lines.reduce((sum, line) => sum + line.value, 0),
  }
}
