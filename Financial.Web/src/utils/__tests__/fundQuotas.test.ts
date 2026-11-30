import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { pinDate } from '../../test-utils/pinDate'
import {
  amountEntryFor,
  formatQuotaValue,
  quotaCountPrompt,
  quotaLookupText,
  quotasForAmount,
  roundQuotas,
  validateBuyByAmount,
} from '../fundQuotas'

describe('fundQuotas', () => {
  beforeEach(() => {
    pinDate('2026-11-27T12:00:00Z')
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('rounds quotas half up to 8 decimals', () => {
    expect(roundQuotas(1.000000005)).toBe(1.00000001)
    expect(roundQuotas(1.000000004)).toBe(1)
    expect(roundQuotas(1000 / 3)).toBe(333.33333333)
  })

  it('divides the amount less fees by the quota value', () => {
    expect(quotasForAmount(1000, 0, 2.5)).toBe(400)
    expect(quotasForAmount(1000, 10, 2.5)).toBe(396)
  })

  it('shows a quota value with 2 to 8 decimals', () => {
    expect(formatQuotaValue(2.5, '')).toBe('2.50')
    expect(formatQuotaValue(1.123456789, '')).toBe('1.12345679')
  })

  it.each([
    [{ formAmount: '', formQuotaDate: '2026-11-26', formFees: '' }, { formAmount: 'Enter an amount greater than 0.' }],
    [{ formAmount: '10.123', formQuotaDate: '2026-11-26', formFees: '' }, { formAmount: 'Enter an amount with up to 2 decimals.' }],
    [{ formAmount: '1000', formQuotaDate: '', formFees: '' }, { formQuotaDate: 'Quota date is required.' }],
    [{ formAmount: '1000', formQuotaDate: '2026-11-28', formFees: '' }, { formQuotaDate: 'Quota date must not be in the future.' }],
    [{ formAmount: '1000', formQuotaDate: '2026-11-26', formFees: '-1' }, { formFees: "Fees can't be negative." }],
    [{ formAmount: '1000', formQuotaDate: '2026-11-26', formFees: '1000' }, { formFees: 'Fees must be less than the amount.' }],
    [{ formAmount: '1000', formQuotaDate: '2026-11-26', formFees: '1.123' }, { formFees: 'Enter an amount with up to 2 decimals.' }],
    [{ formAmount: '1000', formQuotaDate: '2026-11-27', formFees: '999.99' }, {}],
  ])('validates %o', (input, expected) => {
    expect(validateBuyByAmount(input)).toEqual(expected)
  })

  it('gives the quotas and price only for a valid amount and fees with a found quote', () => {
    const found = { status: 'found', quote: { date: '2026-11-26', price: 2.5 } } as const
    expect(amountEntryFor({ formAmount: '1000', formFees: '10' }, found)).toEqual({ quotas: 396, price: 2.5 })
    expect(amountEntryFor({ formAmount: '', formFees: '' }, found)).toBeNull()
    expect(amountEntryFor({ formAmount: '1000', formFees: '' }, { status: 'loading' })).toBeNull()
  })

  it('describes each lookup state that is not a found quote', () => {
    expect(quotaLookupText({ status: 'idle' }, '2026-11-26', null)).toBeNull()
    expect(quotaLookupText({ status: 'loading' }, '2026-11-26', null)).toBe('Getting the quota value from CVM…')
    expect(quotaLookupText({ status: 'error' }, '2026-11-26', null)).toBe("Couldn't get the quota value from CVM. Try again or enter quantity and price.")
    expect(quotaLookupText({ status: 'unavailable', issue: 'NotFound' }, '2026-11-26', '11222333000181')).toBe(
      'CVM has no quota value for 26/11/2026. Pick another quota date or enter quantity and price.',
    )
    expect(quotaLookupText({ status: 'unavailable', issue: 'FundHasSubclasses' }, '2026-11-26', '11222333000181')).toBe(
      'CVM has no class-level quota value for CNPJ 11.222.333/0001-81 because the fund has subclasses. Enter quantity and price.',
    )
  })

  it('asks for an amount, or for a valid amount and fees, until the quotas can be worked out', () => {
    expect(quotaCountPrompt({ formAmount: '', formFees: '' }, null)).toBe('Enter an amount to see the quotas.')
    expect(quotaCountPrompt({ formAmount: '100', formFees: '100' }, null)).toBe('Enter a valid amount and fees to see the quotas.')
    expect(quotaCountPrompt({ formAmount: '100', formFees: '' }, { quotas: 40, price: 2.5 })).toBeNull()
  })
})
