const INVALID_CNPJ_MESSAGE = 'Enter a valid 14-digit CNPJ.'

const ADMINISTRATOR_CNPJ_CLASSES: readonly string[] = ['Fund', 'RealEstate', 'ETF']

const CNPJ_LENGTH = 14
const FIRST_CHECK_DIGIT_WEIGHTS = [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2]
const SECOND_CHECK_DIGIT_WEIGHTS = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2]

export function cnpjDigits(value: string): string {
  return value.replace(/[./\-\s]/g, '')
}

export function isValidCnpj(value: string): boolean {
  const digits = cnpjDigits(value)
  return (
    digits.length === CNPJ_LENGTH &&
    /^\d+$/.test(digits) &&
    new Set(digits).size > 1 &&
    Number(digits[12]) === checkDigit(digits, FIRST_CHECK_DIGIT_WEIGHTS) &&
    Number(digits[13]) === checkDigit(digits, SECOND_CHECK_DIGIT_WEIGHTS)
  )
}

function checkDigit(digits: string, weights: number[]): number {
  const remainder = weights.reduce((sum, weight, index) => sum + Number(digits[index]) * weight, 0) % 11
  return remainder < 2 ? 0 : 11 - remainder
}

export function formatCnpj(digits: string): string {
  if (!/^\d{14}$/.test(digits)) return digits
  return `${digits.slice(0, 2)}.${digits.slice(2, 5)}.${digits.slice(5, 8)}/${digits.slice(8, 12)}-${digits.slice(12)}`
}

export function cnpjError(digits: string): string {
  return digits && !isValidCnpj(digits) ? INVALID_CNPJ_MESSAGE : ''
}

export function acceptsCnpj(country: string): boolean {
  return country === 'BR'
}

export function acceptsAdministratorCnpj(country: string, assetClass: string): boolean {
  return acceptsCnpj(country) && ADMINISTRATOR_CNPJ_CLASSES.includes(assetClass)
}
