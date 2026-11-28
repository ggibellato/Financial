import { describe, expect, it } from 'vitest'
import { daysBetween, STALE_PRICE_MEANING, staleMeaning } from '../priceStatus'

describe('daysBetween', () => {
  it('counts whole days between two dates, ignoring any time part', () => {
    expect(daysBetween('2026-10-25', '2026-11-30')).toBe(36)
    expect(daysBetween('2026-10-25T00:00:00', '2026-10-25')).toBe(0)
  })

  it('is not shifted by a clock change between the two dates', () => {
    expect(daysBetween('2026-10-24', '2026-10-26')).toBe(2)
  })
})

describe('staleMeaning', () => {
  it('[AC P69-F03-balance-entries-06] reads Balance as of DD/MM/YYYY (N days ago) for a balance holding', () => {
    expect(staleMeaning({ isTrackedByBalance: true, priceAsOfDate: '2026-10-25' }, '2026-11-30')).toBe(
      'Balance as of 25/10/2026 (36 days ago)',
    )
  })

  it('keeps the price meaning for a quantity holding', () => {
    expect(staleMeaning({ isTrackedByBalance: false, priceAsOfDate: '2026-10-25' }, '2026-11-30')).toBe(STALE_PRICE_MEANING)
  })

  it('keeps the price meaning when a balance holding has no date', () => {
    expect(staleMeaning({ isTrackedByBalance: true, priceAsOfDate: null }, '2026-11-30')).toBe(STALE_PRICE_MEANING)
  })
})
