import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { pinDate } from '../../test-utils/pinDate'
import {
  formatQuotaValue,
  quotaLine,
  quotasForAmount,
  quotasForInput,
  roundQuotas,
  validateBuyByAmount,
  type QuotaLookup,
} from '../fundQuotas'

function lookup(overrides: Partial<QuotaLookup>): Pick<QuotaLookup, 'status' | 'quote' | 'issue'> {
  return { status: 'idle', quote: null, issue: null, ...overrides }
}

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
    [{ formAmount: '1000', formQuotaDate: '2026-11-27', formFees: '999.99' }, {}],
  ])('validates %o', (input, expected) => {
    expect(validateBuyByAmount(input)).toEqual(expected)
  })

  it('gives quotas only for a valid amount and fees with a quote', () => {
    const quote = { date: '2026-11-26', price: 2.5 }
    expect(quotasForInput({ formAmount: '1000', formFees: '10' }, quote)).toBe(396)
    expect(quotasForInput({ formAmount: '', formFees: '' }, quote)).toBeNull()
    expect(quotasForInput({ formAmount: '1000', formFees: '' }, null)).toBeNull()
  })

  it('describes each lookup state', () => {
    expect(quotaLine(lookup({}), null, '2026-11-26', 'BRL', null)).toEqual({ kind: 'none' })
    expect(quotaLine(lookup({ status: 'loading' }), null, '2026-11-26', 'BRL', null)).toEqual({ kind: 'text', text: 'Getting the quota value from CVM…' })
    expect(quotaLine(lookup({ status: 'error' }), null, '2026-11-26', 'BRL', null)).toEqual({
      kind: 'text',
      text: "Couldn't get the quota value from CVM. Try again or enter quantity and price.",
    })
    expect(quotaLine(lookup({ status: 'unavailable', issue: 'NotFound' }), null, '2026-11-26', 'BRL', '11222333000181')).toEqual({
      kind: 'text',
      text: 'CVM has no quota value for 26/11/2026. Pick another quota date or enter quantity and price.',
    })
    expect(quotaLine(lookup({ status: 'unavailable', issue: 'FundHasSubclasses' }), null, '2026-11-26', 'BRL', '11222333000181')).toEqual({
      kind: 'text',
      text: 'CVM has no class-level quota value for CNPJ 11.222.333/0001-81 because the fund has subclasses. Enter quantity and price.',
    })
    expect(quotaLine(lookup({ status: 'found', quote: { date: '2026-11-25', price: 2.5 } }), 400, '2026-11-26', '', null)).toEqual({
      kind: 'found',
      quotaValue: '2.50',
      date: '25/11/2026',
      quotas: '400.00000000',
    })
  })
})
