import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { pinDate } from '../../test-utils/pinDate'
import { rememberCashFlowMonth, rememberedOrCurrentCashFlowMonth } from '../cashFlowMonth'

describe('cashFlowMonth', () => {
  beforeEach(() => {
    pinDate('2026-12-02T12:00:00Z')
  })

  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('reads back the remembered month', () => {
    rememberCashFlowMonth(2026, 10)

    expect(sessionStorage.getItem('financial.cashflow.month')).toBe('2026-10')
    expect(rememberedOrCurrentCashFlowMonth()).toEqual({ year: 2026, month: 10 })
  })

  it.each([null, '2026-13', 'oops'])('[AC P71-F03-remembered-cashflow-month-05] falls back to the current month when the remembered month is %s', (stored) => {
    if (stored !== null) sessionStorage.setItem('financial.cashflow.month', stored)

    expect(rememberedOrCurrentCashFlowMonth()).toEqual({ year: 2026, month: 12 })
  })

  it('[AC P71-F03-remembered-cashflow-month-05] falls back to the current month when session storage is unavailable', () => {
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('SecurityError')
    })

    expect(rememberedOrCurrentCashFlowMonth()).toEqual({ year: 2026, month: 12 })
  })
})
