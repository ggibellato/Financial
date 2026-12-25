import { describe, expect, it } from 'vitest'
import type { AssetPriceSnapshotDto } from '../../api/types'
import { changesSincePrevious, HISTORY_COPY, historyModeOf, isReplacingAnotherEntry, validateHistoryEntry } from '../balanceHistory'

const TODAY = '2026-11-28'

function entry(date: string, price: number): AssetPriceSnapshotDto {
  return {
    date,
    price,
    isManual: true,
    currency: 'BRL',
    source: 'ProviderValuation',
    sourceReference: null,
    valuationMethod: 'ProviderValue',
    retrievedAt: `${date}T00:00:00Z`,
    netFlowsSincePrevious: null,
  }
}

describe('historyModeOf', () => {
  it('is balance only for a balance-tracked holding', () => {
    expect(historyModeOf(true)).toBe('balance')
    expect(historyModeOf(false)).toBe('price')
    expect(historyModeOf(undefined)).toBe('price')
  })
})

describe('HISTORY_COPY', () => {
  it('names the tab and its action per mode', () => {
    expect(HISTORY_COPY.balance.tabTitle).toBe('Balance history')
    expect(HISTORY_COPY.balance.addButton).toBe('Add balance')
    expect(HISTORY_COPY.price.tabTitle).toBe('Price history')
    expect(HISTORY_COPY.price.addButton).toBe('New price')
  })
})

describe('validateHistoryEntry', () => {
  const valid = { formDate: '2026-11-01', formPrice: '12000.50', formNote: 'XP app 01/11' }

  it('accepts a valid balance, including zero', () => {
    expect(validateHistoryEntry('balance', valid, TODAY)).toEqual({})
    expect(validateHistoryEntry('balance', { ...valid, formPrice: '0' }, TODAY)).toEqual({})
  })

  it('requires a date in both modes', () => {
    expect(validateHistoryEntry('balance', { ...valid, formDate: '' }, TODAY).formDate).toBe('Date is required.')
    expect(validateHistoryEntry('price', { ...valid, formDate: '' }, TODAY).formDate).toBe('Date is required.')
  })

  it('refuses a future date for a balance and accepts today', () => {
    expect(validateHistoryEntry('balance', { ...valid, formDate: '2026-11-29' }, TODAY).formDate).toBe("Date can't be in the future.")
    expect(validateHistoryEntry('balance', { ...valid, formDate: TODAY }, TODAY)).toEqual({})
  })

  it('refuses a negative or missing balance', () => {
    expect(validateHistoryEntry('balance', { ...valid, formPrice: '-1' }, TODAY).formPrice).toBe('Enter a balance of 0 or more.')
    expect(validateHistoryEntry('balance', { ...valid, formPrice: '' }, TODAY).formPrice).toBe('Enter a balance of 0 or more.')
  })

  it('refuses a balance with more than 2 decimals', () => {
    expect(validateHistoryEntry('balance', { ...valid, formPrice: '1.005' }, TODAY).formPrice).toBe('Enter a balance with up to 2 decimals.')
  })

  it('accepts a 100-character note and refuses 101', () => {
    expect(validateHistoryEntry('balance', { ...valid, formNote: 'x'.repeat(100) }, TODAY)).toEqual({})
    expect(validateHistoryEntry('balance', { ...valid, formNote: 'x'.repeat(101) }, TODAY).formNote).toBe(
      'Keep the note to 100 characters or fewer.',
    )
  })

  it('keeps the price rules unchanged: a positive price, no future-date or decimals check', () => {
    expect(validateHistoryEntry('price', { ...valid, formPrice: '0' }, TODAY).formPrice).toBe('Price must be a positive number.')
    expect(validateHistoryEntry('price', { ...valid, formDate: '2026-12-01', formPrice: '1.2345' }, TODAY)).toEqual({})
  })
})

describe('isReplacingAnotherEntry', () => {
  const entries = [entry('2026-11-01', 100), entry('2026-10-01', 90)]

  it('is true when another entry has the date', () => {
    expect(isReplacingAnotherEntry(entries, '2026-10-01', null)).toBe(true)
    expect(isReplacingAnotherEntry(entries, '2026-10-01', '2026-11-01')).toBe(true)
  })

  it('is false for a new date or for the entry being edited', () => {
    expect(isReplacingAnotherEntry(entries, '2026-09-01', null)).toBe(false)
    expect(isReplacingAnotherEntry(entries, '2026-11-01', '2026-11-01')).toBe(false)
  })
})

describe('changesSincePrevious', () => {
  it('computes change and percent from the previous entry by date, the oldest absent', () => {
    const changes = changesSincePrevious([entry('2026-11-01', 12000), entry('2026-09-01', 11000), entry('2026-10-01', 11550)])

    expect(changes.has('2026-09-01')).toBe(false)
    expect(changes.get('2026-10-01')?.change).toBe(550)
    expect(changes.get('2026-10-01')?.changePercent).toBeCloseTo(5)
    expect(changes.get('2026-11-01')?.change).toBe(450)
    expect(changes.get('2026-11-01')?.changePercent).toBeCloseTo(3.896, 3)
  })

  it('has no percent when the previous balance is 0', () => {
    const changes = changesSincePrevious([entry('2026-10-01', 0), entry('2026-11-01', 500)])

    expect(changes.get('2026-11-01')).toEqual({ change: 500, changePercent: null })
  })
})
