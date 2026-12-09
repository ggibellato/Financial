import type { CategoryDto, RecurringBillDto, RecurringBillPaymentExpenseDto } from '../api/types'
import { formatCurrency, parseValidatedNumber } from '../utils/formatters'
import { INVALID_NUMBER_MESSAGE } from '../utils/numberInput'

export interface BillExpenseValues {
  date: string
  description: string
  value: string
  bankId: string
  categoryId: string
}

export interface BillExpense {
  date: string
  description: string
  value: number
  bankId: string
  categoryId: string
}

export type BillExpenseField = keyof BillExpenseValues

export const BILL_EXPENSE_FIELDS: readonly BillExpenseField[] = ['date', 'description', 'value', 'bankId', 'categoryId']

export const BILL_CURRENCY = 'GBP'

export type BillExpenseErrors = Partial<Record<BillExpenseField, string>>

const SERVER_MESSAGE_FIELDS: [RegExp, BillExpenseField][] = [
  [/\bdate\b/i, 'date'],
  [/\bdescription\b/i, 'description'],
  [/\bvalue\b/i, 'value'],
  [/\bcategory\b/i, 'categoryId'],
]

export function billExpenseValuesFor(
  bill: RecurringBillDto,
  date: string,
  { bankId = '', categoryId = '' }: { bankId?: string; categoryId?: string } = {},
): BillExpenseValues {
  return { date, description: bill.description, value: String(bill.value), bankId, categoryId }
}

export function rememberedCategoryId(bill: RecurringBillDto, categories: readonly CategoryDto[]): string | undefined {
  return categories.find((category) => category.id === bill.lastPaidCategoryId)?.id
}

export function billLabel(bill: RecurringBillDto): string {
  return `Due ${bill.dueDay} · ${bill.description} · ${formatCurrency(bill.value, BILL_CURRENCY)}`
}

export function parseBillExpense(values: BillExpenseValues): { errors: BillExpenseErrors; expense: BillExpense | null } {
  const errors: BillExpenseErrors = {}
  const value = parseValidatedNumber(values.value)
  if (!values.date) errors.date = 'Enter a payment date.'
  if (!values.description.trim()) errors.description = 'Enter a description.'
  if (value === null && values.value.trim()) errors.value = INVALID_NUMBER_MESSAGE
  else if (value === null || value <= 0) errors.value = 'Enter a value greater than 0.'
  if (!values.bankId) errors.bankId = 'Choose a bank.'
  if (!values.categoryId) errors.categoryId = 'Choose a category.'
  if (Object.keys(errors).length > 0 || value === null) return { errors, expense: null }
  return {
    errors,
    expense: {
      date: values.date,
      description: values.description.trim(),
      value,
      bankId: values.bankId,
      categoryId: values.categoryId,
    },
  }
}

export function toBillPaymentExpense({ bankId, ...expense }: BillExpense): RecurringBillPaymentExpenseDto {
  return { ...expense, paymentSourceBankId: bankId }
}

export function mapBillExpenseErrorToField(message: string): BillExpenseField | null {
  return SERVER_MESSAGE_FIELDS.find(([pattern]) => pattern.test(message))?.[1] ?? null
}
