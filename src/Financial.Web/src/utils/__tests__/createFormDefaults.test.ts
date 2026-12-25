import { afterEach, describe, expect, it, vi } from 'vitest'
import { pinDate } from '../../test-utils/pinDate'
import { CASHFLOW_DATE_KEY, getCreateFormDate, getStoredDefault, setStoredDefault } from '../createFormDefaults'

describe('createFormDefaults', () => {
  afterEach(() => {
    sessionStorage.clear()
  })

  it('returns null when nothing is stored for a key', () => {
    expect(getStoredDefault(CASHFLOW_DATE_KEY)).toBeNull()
  })

  it('round-trips a stored value', () => {
    setStoredDefault(CASHFLOW_DATE_KEY, '2026-08-30')
    expect(getStoredDefault(CASHFLOW_DATE_KEY)).toBe('2026-08-30')

    setStoredDefault(CASHFLOW_DATE_KEY, '2026-09-01')
    expect(getStoredDefault(CASHFLOW_DATE_KEY)).toBe('2026-09-01')
  })

  it('keeps different keys independent', () => {
    setStoredDefault(CASHFLOW_DATE_KEY, '2026-08-30')
    setStoredDefault('other.key', '2026-08-01')

    expect(getStoredDefault(CASHFLOW_DATE_KEY)).toBe('2026-08-30')
    expect(getStoredDefault('other.key')).toBe('2026-08-01')
  })
})

describe('getCreateFormDate', () => {
  afterEach(() => {
    sessionStorage.clear()
    vi.useRealTimers()
    vi.restoreAllMocks()
  })

  it('keeps the last-used date, or today, when no month is being viewed', () => {
    pinDate('2026-10-15T12:00:00+01:00')
    expect(getCreateFormDate(CASHFLOW_DATE_KEY)).toBe('2026-10-15')

    setStoredDefault(CASHFLOW_DATE_KEY, '2026-08-30')
    expect(getCreateFormDate(CASHFLOW_DATE_KEY)).toBe('2026-08-30')
  })

  it('keeps the last-used date when it falls in the viewed month', () => {
    pinDate('2026-10-15T12:00:00+01:00')
    setStoredDefault(CASHFLOW_DATE_KEY, '2026-08-30')

    expect(getCreateFormDate(CASHFLOW_DATE_KEY, { year: 2026, month: 8 })).toBe('2026-08-30')
  })

  it('[AC P71-F01-shared-cashflow-form-date-03] uses today when viewing the current month and the last-used date is in another month', () => {
    pinDate('2026-10-15T12:00:00+01:00')
    setStoredDefault(CASHFLOW_DATE_KEY, '2026-08-30')

    expect(getCreateFormDate(CASHFLOW_DATE_KEY, { year: 2026, month: 10 })).toBe('2026-10-15')
  })

  it.each([
    [{ year: 2026, month: 9 }, '2026-09-30'],
    [{ year: 2026, month: 2 }, '2026-02-28'],
    [{ year: 2024, month: 2 }, '2024-02-29'],
    [{ year: 2025, month: 12 }, '2025-12-31'],
  ])('[AC P71-F01-shared-cashflow-form-date-02] uses the last day of a past viewed month %o', (viewedMonth, expected) => {
    pinDate('2026-10-15T12:00:00+01:00')
    setStoredDefault(CASHFLOW_DATE_KEY, '2026-10-01')

    expect(getCreateFormDate(CASHFLOW_DATE_KEY, viewedMonth)).toBe(expected)
  })

  it.each(['garbage', '2026-02-30', '2026-13-01', '2026-10-00', '2026-10-5'])(
    '[AC P71-F01-shared-cashflow-form-date-09] ignores a stored value %s that is not a calendar date',
    (stored) => {
      pinDate('2026-10-15T12:00:00+01:00')
      setStoredDefault(CASHFLOW_DATE_KEY, stored)

      expect(getCreateFormDate(CASHFLOW_DATE_KEY)).toBe('2026-10-15')
      expect(getCreateFormDate(CASHFLOW_DATE_KEY, { year: 2026, month: 9 })).toBe('2026-09-30')
    },
  )

  it('[AC P71-F01-shared-cashflow-form-date-09] falls back to the viewed-month rule when session storage is unavailable', () => {
    pinDate('2026-10-15T12:00:00+01:00')
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('SecurityError')
    })

    expect(getCreateFormDate(CASHFLOW_DATE_KEY, { year: 2026, month: 9 })).toBe('2026-09-30')
  })

  it('keeps a stored last day of the month', () => {
    pinDate('2026-10-15T12:00:00+01:00')
    setStoredDefault(CASHFLOW_DATE_KEY, '2024-02-29')

    expect(getCreateFormDate(CASHFLOW_DATE_KEY)).toBe('2024-02-29')
  })

  it('[AC P71-F01-shared-cashflow-form-date-03] uses today when viewing a future month, since future dates are rejected', () => {
    pinDate('2026-10-15T12:00:00+01:00')

    expect(getCreateFormDate(CASHFLOW_DATE_KEY, { year: 2027, month: 1 })).toBe('2026-10-15')
  })
})
