import { describe, expect, it } from 'vitest'
import { acceptsAdministratorCnpj, acceptsCnpj, cnpjDigits, formatCnpj, isValidCnpj } from '../cnpj'

describe('cnpj', () => {
  it('accepts the masked and bare forms', () => {
    expect(isValidCnpj('11222333000181')).toBe(true)
    expect(isValidCnpj('11.222.333/0001-81')).toBe(true)
    expect(isValidCnpj(' 11.222.333/0001-81 ')).toBe(true)
    expect(isValidCnpj('11444777000161')).toBe(true)
  })

  it.each(['11222333000182', '11222333000191', '1122233300018', '112223330001811', '00000000000000', '11111111111111', '1122233300018A'])(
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

  it('strips punctuation', () => {
    expect(cnpjDigits(' 11.222.333/0001-81 ')).toBe('11222333000181')
  })

  it('applies the CNPJ to BR only and the Administrator CNPJ to BR funds, FIIs and ETFs only', () => {
    expect(acceptsCnpj('BR')).toBe(true)
    expect(acceptsCnpj('UK')).toBe(false)
    expect(acceptsAdministratorCnpj('BR', 'Fund')).toBe(true)
    expect(acceptsAdministratorCnpj('BR', 'RealEstate')).toBe(true)
    expect(acceptsAdministratorCnpj('BR', 'ETF')).toBe(true)
    expect(acceptsAdministratorCnpj('BR', 'Equity')).toBe(false)
    expect(acceptsAdministratorCnpj('BR', 'Pension')).toBe(false)
    expect(acceptsAdministratorCnpj('UK', 'Fund')).toBe(false)
  })
})
