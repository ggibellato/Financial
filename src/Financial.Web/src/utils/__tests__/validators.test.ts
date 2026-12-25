import { describe, expect, it } from 'vitest'
import { pinDate } from '../../test-utils/pinDate'
import { amountError, futureDateError, paymentDateError } from '../validators'

describe('futureDateError', () => {
  it('flags only a date after today', () => {
    pinDate('2026-09-17T12:00:00+01:00')

    expect(futureDateError('2026-09-18')).toBe('Date must not be in the future.')
    expect(futureDateError('2026-09-17')).toBeUndefined()
  })
})

describe('paymentDateError', () => {
  it('asks for a date when there is none', () => {
    expect(paymentDateError('')).toBe('Enter a date.')
  })

  it('rejects a date after today and accepts today or earlier', () => {
    pinDate('2026-09-17T12:00:00+01:00')

    expect(paymentDateError('2026-09-18')).toBe('Date must not be in the future.')
    expect(paymentDateError('2026-09-17')).toBeUndefined()
    expect(paymentDateError('2025-01-01')).toBeUndefined()
  })
})

describe('amountError', () => {
  it.each([
    ['', 'Enter an amount greater than 0.'],
    ['0', 'Enter an amount greater than 0.'],
    ['1.234', 'Enter an amount with up to 2 decimals.'],
    ['100.01', 'Enter an amount of 100 or less.'],
  ])('rejects %j with a maximum of 100', (value, message) => {
    expect(amountError(value, { max: 100 })).toBe(message)
  })

  it.each(['0.01', '100'])('accepts %s with a maximum of 100', (value) => {
    expect(amountError(value, { max: 100 })).toBeUndefined()
  })
})
