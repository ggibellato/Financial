import { formatMonthInputValue, lastDayOfMonthIsoDate, todayIsoDate } from './formatters'
import { readStorage, writeStorage } from './safeStorage'

const STORAGE_PREFIX = 'financial.createFormDefault.'
const ISO_DATE_PATTERN = /^(\d{4})-(0[1-9]|1[0-2])-(0[1-9]|[12]\d|3[01])$/

export const CASHFLOW_DATE_KEY = 'cashflow.date'

export function getStoredDefault(key: string): string | null {
  return readStorage('session', STORAGE_PREFIX + key)
}

export function setStoredDefault(key: string, value: string): void {
  writeStorage('session', STORAGE_PREFIX + key, value)
}

function isCalendarDate(value: string): boolean {
  const match = ISO_DATE_PATTERN.exec(value)
  return match !== null && value <= lastDayOfMonthIsoDate(Number(match[1]), Number(match[2]))
}

function getStoredDate(dateKey: string): string | null {
  const stored = getStoredDefault(dateKey)
  return stored !== null && isCalendarDate(stored) ? stored : null
}

export function getCreateFormDate(dateKey: string, viewedMonth?: { year: number; month: number }): string {
  const lastUsed = getStoredDate(dateKey)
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
