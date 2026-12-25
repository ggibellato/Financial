import { formatMonthInputValue, lastDayOfMonthIsoDate, parseMonthInputValue, todayIsoDate } from './formatters'
import { readStorage, writeStorage } from './safeStorage'

const STORAGE_PREFIX = 'financial.createFormDefault.'
const DAY_SUFFIX_PATTERN = /^-(0[1-9]|[12]\d|3[01])$/

export const CASHFLOW_DATE_KEY = 'cashflow.date'
export const INVESTMENT_DATE_KEY = 'investment.date'

export function getStoredDefault(key: string): string | null {
  return readStorage('session', STORAGE_PREFIX + key)
}

export function setStoredDefault(key: string, value: string): void {
  writeStorage('session', STORAGE_PREFIX + key, value)
}

function isCalendarDate(value: string): boolean {
  const month = parseMonthInputValue(value.slice(0, 7))
  return month !== null && DAY_SUFFIX_PATTERN.test(value.slice(7)) && value <= lastDayOfMonthIsoDate(month.year, month.month)
}

export function getCreateFormDate(dateKey: string, viewedMonth?: { year: number; month: number }): string {
  const stored = getStoredDefault(dateKey)
  const lastUsed = stored !== null && isCalendarDate(stored) ? stored : null
  const today = todayIsoDate()
  if (!viewedMonth) return lastUsed ?? today

  const viewedMonthValue = formatMonthInputValue(viewedMonth.year, viewedMonth.month)
  if (lastUsed?.startsWith(`${viewedMonthValue}-`)) return lastUsed
  if (viewedMonthValue >= today.slice(0, 7)) return today
  return lastDayOfMonthIsoDate(viewedMonth.year, viewedMonth.month)
}

export function notAfterToday(date: string): string {
  const today = todayIsoDate()
  return date > today ? today : date
}
