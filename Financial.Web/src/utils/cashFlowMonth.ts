import { currentYearMonth, formatMonthInputValue, parseMonthInputValue } from './formatters'
import { readStorage, writeStorage } from './safeStorage'

const STORAGE_KEY = 'financial.cashflow.month'

export function rememberedOrCurrentCashFlowMonth(): { year: number; month: number } {
  return parseMonthInputValue(readStorage('session', STORAGE_KEY) ?? '') ?? currentYearMonth()
}

export function rememberCashFlowMonth(year: number, month: number): void {
  writeStorage('session', STORAGE_KEY, formatMonthInputValue(year, month))
}
