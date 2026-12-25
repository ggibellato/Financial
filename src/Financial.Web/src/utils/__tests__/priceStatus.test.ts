import { describe, expect, it } from 'vitest'
import type { AssetPriceDto } from '../../api/types'
import {
  daysBetween,
  isLiveCvmPrice,
  isSavedPriceFallback,
  lastSavedMeaning,
  NO_PRICE_MEANING,
  priceFetchIssueMessage,
  STALE_PRICE_MEANING,
  staleMeaning,
  unavailableMeaning,
} from '../priceStatus'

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

describe('staleMeaning wording', () => {
  it('says 1 day ago in the singular', () => {
    expect(staleMeaning({ isTrackedByBalance: true, priceAsOfDate: '2026-11-29' }, '2026-11-30')).toBe('Balance as of 29/11/2026 (1 day ago)')
  })
})

describe('unavailableMeaning', () => {
  it('says no balance was recorded for a balance-tracked holding and no price otherwise', () => {
    expect(unavailableMeaning({ isTrackedByBalance: true })).toBe('No balance recorded.')
    expect(unavailableMeaning({ isTrackedByBalance: false })).toBe(NO_PRICE_MEANING)
  })
})

describe('priceFetchIssueMessage', () => {
  const CNPJ = '11222333000181'
  const cvm = (fetchIssue: AssetPriceDto['fetchIssue'], marketStatus: AssetPriceDto['marketStatus'] = 'Stale') => ({
    fetchIssue,
    fetchIssueSource: 'Cvm' as const,
    marketStatus,
  })

  it('says CVM could not be reached, with or without a saved value', () => {
    expect(priceFetchIssueMessage(cvm('SourceUnreachable'), CNPJ)).toBe(
      "Couldn't fetch the CVM quota value. Showing the last saved value.",
    )
    expect(priceFetchIssueMessage(cvm('SourceUnreachable', 'Unavailable'), CNPJ)).toBe(
      "Couldn't fetch the CVM quota value. No saved value yet.",
    )
  })

  it('names the masked CNPJ when CVM has no quota or only subclass quotas', () => {
    expect(priceFetchIssueMessage(cvm('NotFound'), CNPJ)).toBe(
      'CVM has no quota value for CNPJ 11.222.333/0001-81. Check the CNPJ on the asset.',
    )
    expect(priceFetchIssueMessage(cvm('FundHasSubclasses'), CNPJ)).toBe(
      'CVM has no class-level quota value for CNPJ 11.222.333/0001-81 because the fund has subclasses.',
    )
  })

  it('names the fund generically when the CNPJ is missing', () => {
    expect(priceFetchIssueMessage(cvm('NotFound'), null)).toBe('CVM has no quota value for this fund. Check the CNPJ on the asset.')
  })

  it('reports a price that was not saved for any source', () => {
    expect(
      priceFetchIssueMessage({ fetchIssue: 'NotSaved', fetchIssueSource: 'Google', marketStatus: 'Current' }, null),
    ).toBe("This price couldn't be saved to the price history. It is shown for now.")
  })

  it('says nothing without an issue or for another source', () => {
    expect(priceFetchIssueMessage({ fetchIssue: null, fetchIssueSource: null, marketStatus: 'Current' }, CNPJ)).toBeNull()
    expect(
      priceFetchIssueMessage({ fetchIssue: 'NotFound', fetchIssueSource: 'Google', marketStatus: 'Stale' }, CNPJ),
    ).toBeNull()
  })
})

describe('fallback and live CVM checks', () => {
  it('treats a fetch issue as a fallback, but not NotSaved', () => {
    expect(isSavedPriceFallback({ fetchIssue: 'NotFound' })).toBe(true)
    expect(isSavedPriceFallback({ fetchIssue: 'NotSaved' })).toBe(false)
    expect(isSavedPriceFallback({ fetchIssue: null })).toBe(false)
  })

  it('reads a CVM price without an issue as live', () => {
    expect(isLiveCvmPrice({ source: 'Cvm', fetchIssue: null })).toBe(true)
    expect(isLiveCvmPrice({ source: 'Cvm', fetchIssue: 'NotSaved' })).toBe(false)
    expect(isLiveCvmPrice({ source: 'Manual', fetchIssue: null })).toBe(false)
  })

  it('dates the last saved meaning', () => {
    expect(lastSavedMeaning('2026-11-24')).toBe('Last saved price, 24/11/2026.')
  })
})
