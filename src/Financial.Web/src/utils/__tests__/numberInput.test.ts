import { describe, expect, it } from 'vitest'
import { formatNumberInput } from '../formatters'
import { parseNumberInput, toNumberInputValue } from '../numberInput'

describe('numberInput', () => {
  it.each([
    ['12', 12],
    ['12.5', 12.5],
    ['1234.56', 1234.56],
    ['1,234.56', 1234.56],
    ['1,234,567', 1234567],
    ['1234,5', 1234.5],
    ['12,34', 12.34],
    ['-1,234.5', -1234.5],
    ['.5', 0.5],
    ['12.', 12],
    ['  7  ', 7],
    ['5e-7', 0.0000005],
    ['1e3', 1000],
  ])('reads %s as %s', (text, expected) => {
    expect(parseNumberInput(text)).toBe(expected)
  })

  it.each(['', ' ', 'abc', '12a', '1.2.3', '1,23,4', '12,345,6', '1,5.2', '1e400', '-', '+5', '--1', '0,123', '1.234,56', '.'])('rejects %j', (text) => {
    expect(parseNumberInput(text)).toBeNull()
  })

  it('reads a comma followed by three digits as a thousands separator', () => {
    expect(parseNumberInput('1,234')).toBe(1234)
  })

  it('turns readable text into a plain number string and keeps unreadable text as typed', () => {
    expect(toNumberInputValue('1,234.50')).toBe('1234.5')
    expect(toNumberInputValue('007.10')).toBe('7.1')
    expect(toNumberInputValue('-0.00')).toBe('0')
    expect(toNumberInputValue('-12')).toBe('-12')
    expect(toNumberInputValue('-0.5')).toBe('-0.5')
    expect(toNumberInputValue('.5')).toBe('0.5')
    expect(toNumberInputValue('0.0000005')).toBe('0.0000005')
    expect(toNumberInputValue('5e-7')).toBe('0.0000005')
    expect(toNumberInputValue('123456789012.12345678')).toBe('123456789012.12345678')
    expect(toNumberInputValue('1234,5')).toBe('1234.5')
    expect(toNumberInputValue('abc')).toBe('abc')
    expect(toNumberInputValue('')).toBe('')
  })

  it('shows the fixed decimals with thousands separators', () => {
    expect(formatNumberInput('12', 2)).toBe('12.00')
    expect(formatNumberInput('12.5', 2)).toBe('12.50')
    expect(formatNumberInput('1234.5', 2)).toBe('1,234.50')
    expect(formatNumberInput('-1234.5', 2)).toBe('-1,234.50')
    expect(formatNumberInput('400', 8)).toBe('400.00000000')
    expect(formatNumberInput('3', 0)).toBe('3')
  })

  it('never hides or rounds digits beyond the fixed decimals', () => {
    expect(formatNumberInput('12.345', 2)).toBe('12.345')
    expect(formatNumberInput('0.0000005', 2)).toBe('0.0000005')
    expect(formatNumberInput('123456789012.12345678', 8)).toBe('123,456,789,012.12345678')
  })

  it('leaves empty and unreadable text unchanged', () => {
    expect(formatNumberInput('', 2)).toBe('')
    expect(formatNumberInput('abc', 2)).toBe('abc')
  })
})
