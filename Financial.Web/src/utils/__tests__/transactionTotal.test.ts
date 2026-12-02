import { describe, expect, it } from 'vitest'
import { cashTotal, firstMissingPart, isCashEffect, optionalAmount, positiveGross, type CashPart } from '../transactionTotal'

const part = (label: string, value: number | null): CashPart => ({ label, value, missing: label })

describe('cashTotal', () => {
  it('adds_each_deduction_to_the_gross_of_an_outflow', () => {
    expect(cashTotal('Out', part('Gross', 45), [part('Fees', 1.25), part('Withheld', 0.5)])).toEqual({
      lines: [
        { label: 'Gross', value: 45 },
        { label: 'Fees', value: 1.25 },
        { label: 'Withheld', value: 0.5 },
      ],
      resultLabel: 'Net paid',
      net: 46.75,
    })
  })

  it('takes_each_deduction_off_the_gross_of_an_inflow_as_a_negative_line', () => {
    expect(cashTotal('In', part('Gross', 45), [part('Fees', 1.25), part('Withheld', 0)])).toEqual({
      lines: [
        { label: 'Gross', value: 45 },
        { label: 'Fees', value: -1.25 },
        { label: 'Withheld', value: 0 },
      ],
      resultLabel: 'Net received',
      net: 43.75,
    })
  })

  it('totals_only_the_deductions_when_there_is_no_gross', () => {
    expect(cashTotal('Out', null, [part('Fees', 3)])?.net).toBe(3)
  })

  it('keeps_signed_deductions_of_a_negative_credit_correction', () => {
    expect(cashTotal('In', part('Value', -100), [part('Withheld', -15)])?.net).toBe(-85)
  })

  it('returns_null_when_any_part_is_missing', () => {
    expect(cashTotal('Out', part('Gross', 45), [part('Fees', null)])).toBeNull()
  })
})

describe('firstMissingPart', () => {
  it('names_the_first_part_without_a_value', () => {
    expect(firstMissingPart([part('Gross', 1), part('Fees', null), part('Withheld', null)])?.label).toBe('Fees')
  })
})

describe('optionalAmount', () => {
  it.each([
    ['', 0],
    [' ', 0],
    ['2.5', 2.5],
    ['-1', null],
    ['abc', null],
  ])('parses_%j_as_%j_by_default', (value, expected) => {
    expect(optionalAmount(value)).toBe(expected)
  })

  it('allows_a_negative_amount_without_a_minimum', () => {
    expect(optionalAmount('-1', {})).toBe(-1)
  })
})

describe('positiveGross', () => {
  it('multiplies_a_positive_quantity_by_a_positive_unit_price', () => {
    expect(positiveGross('10', '4.5')).toBe(45)
  })

  it.each([
    ['', '4.5'],
    ['0', '4.5'],
    ['10', '-1'],
  ])('returns_null_for_quantity_%j_and_unit_price_%j', (quantity, unitPrice) => {
    expect(positiveGross(quantity, unitPrice)).toBeNull()
  })
})

describe('isCashEffect', () => {
  it.each([
    ['In', true],
    ['Out', true],
    ['None', true],
    ['Outflow', false],
    [undefined, false],
  ])('recognises_%j_as_%j', (value, expected) => {
    expect(isCashEffect(value)).toBe(expected)
  })
})
