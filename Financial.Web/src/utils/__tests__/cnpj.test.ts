import { describe, expect, it } from 'vitest'
import { acceptsCnpj, cnpjDigits, cnpjError, formatCnpj, isValidCnpj } from '../cnpj'

describe('cnpj', () => {
  it('accepts the masked and bare forms', () => {
    expect(isValidCnpj('11222333000181')).toBe(true)
    expect(isValidCnpj('11.222.333/0001-81')).toBe(true)
    expect(isValidCnpj(' 11.222.333/0001-81 ')).toBe(true)
    expect(isValidCnpj('11444777000161')).toBe(true)
  })

  it.each(['11222333000009', '11222333055407'])('accepts a check digit of 0 when the remainder is below 2 (%s)', (value) => {
    expect(isValidCnpj(value)).toBe(true)
  })

  it.each(['11222333000182', '11222333000191', '11222333000190', '1122233300018', '112223330001811', '00000000000000', '11111111111111', '1122233300018A'])(
    'rejects each invalid vector (%s)',
    (value) => {
      expect(isValidCnpj(value)).toBe(false)
    },
  )

  it('formats 14 digits with the mask', () => {
    expect(formatCnpj('11222333000181')).toBe('11.222.333/0001-81')
    expect(formatCnpj('1122233300018')).toBe('1122233300018')
    expect(formatCnpj('')).toBe('')
  })

  it.each(['x11222333000181', '11222333000181x'])('leaves a value with extra characters unformatted (%s)', (value) => {
    expect(formatCnpj(value)).toBe(value)
  })

  it('reports an error only for a typed CNPJ that is not valid', () => {
    expect(cnpjError('')).toBe('')
    expect(cnpjError('11222333000181')).toBe('')
    expect(cnpjError('11222333000182')).toBe('Enter a valid 14-digit CNPJ.')
  })

  it('strips punctuation', () => {
    expect(cnpjDigits(' 11.222.333/0001-81 ')).toBe('11222333000181')
  })

  it('applies the CNPJ to BR only', () => {
    expect(acceptsCnpj('BR')).toBe(true)
    expect(acceptsCnpj('UK')).toBe(false)
  })
})
