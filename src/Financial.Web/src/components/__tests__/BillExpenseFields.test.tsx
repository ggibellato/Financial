import { describe, expect, it, vi } from 'vitest'
import { recurringBill } from '../../test/recurringBill'
import { optionNames } from '../../test-utils/optionNames'
import { fireEvent, render, screen } from '../../test/renderWithFluent'
import BillExpenseFields from '../BillExpenseFields'
import {
  billExpenseValuesFor,
  mapBillExpenseErrorToField,
  parseBillExpense,
  rememberedCategoryId,
  toBillPaymentExpense,
  type BillExpenseValues,
} from '../billExpenseValues'
import { INVALID_NUMBER_MESSAGE } from '../../utils/numberInput'
import { category } from '../../test/category'
import { chooseCategory } from '../../test-utils/categoryCombobox'

const BILL = recurringBill({ id: 'bill-1', dueDay: 5, description: 'Council Tax', value: 120 })

const VALID: BillExpenseValues = {
  date: '2026-10-05',
  description: ' Council Tax ',
  value: '120',
  bankId: 'bank-1',
  categoryId: 'cat-1',
}

const CATEGORIES = [category('cat-1', 'Home', { hasReferences: true })]

describe('billExpenseValuesFor', () => {
  it('pre-fills the description and value from the bill, with no category', () => {
    expect(billExpenseValuesFor(BILL, '2026-10-05', { bankId: 'bank-1' })).toEqual({
      date: '2026-10-05',
      description: 'Council Tax',
      value: '120',
      bankId: 'bank-1',
      categoryId: '',
    })
  })
})

describe('rememberedCategoryId', () => {
  it.each([
    ['the category it was last paid with', 'cat-1', 'cat-1'],
    ['nothing when the last category is not offered', 'cat-retired', undefined],
    ['nothing when the bill was never paid with an expense', null, undefined],
  ])('gives %s', (_, lastPaidCategoryId, expected) => {
    const bill = recurringBill({ ...BILL, lastPaidCategoryId })

    expect(rememberedCategoryId(bill, CATEGORIES)).toBe(expected)
  })
})

describe('toBillPaymentExpense', () => {
  it('sends the bank as the payment source', () => {
    expect(toBillPaymentExpense({ date: '2026-10-05', description: 'Council Tax', value: 120, bankId: 'bank-1', categoryId: 'cat-1' })).toEqual({
      date: '2026-10-05',
      description: 'Council Tax',
      value: 120,
      categoryId: 'cat-1',
      paymentSourceBankId: 'bank-1',
    })
  })
})

describe('mapBillExpenseErrorToField', () => {
  it.each([
    ['Date must not be in the future.', 'date'],
    ['Description must be 200 characters or fewer.', 'description'],
    ['Value must be greater than zero.', 'value'],
    ['Category is inactive.', 'categoryId'],
    ['Bank is inactive.', null],
  ])('maps "%s" to %s', (message, field) => {
    expect(mapBillExpenseErrorToField(message)).toBe(field)
  })
})

describe('parseBillExpense', () => {
  it('returns the trimmed expense values and no errors when every field is valid', () => {
    expect(parseBillExpense(VALID)).toEqual({
      errors: {},
      expense: {
        date: '2026-10-05',
        description: 'Council Tax',
        value: 120,
        bankId: 'bank-1',
        categoryId: 'cat-1',
      },
    })
  })

  it('names every invalid field, a missing date included', () => {
    expect(parseBillExpense({ date: '', description: ' ', value: '-1', bankId: '', categoryId: '' })).toEqual({
      errors: {
        date: 'Enter a payment date.',
        description: 'Enter a description.',
        value: 'Enter a value greater than 0.',
        bankId: 'Choose a bank.',
        categoryId: 'Choose a category.',
      },
      expense: null,
    })
  })

  it('asks for a readable number when the value cannot be read', () => {
    expect(parseBillExpense({ ...VALID, value: 'abc' }).errors.value).toBe(INVALID_NUMBER_MESSAGE)
  })

  it.each([
    ['an empty date', { date: '' }],
    ['an empty description', { description: '  ' }],
    ['a zero value', { value: '0' }],
    ['a non-numeric value', { value: 'abc' }],
    ['no bank', { bankId: '' }],
    ['no category', { categoryId: '' }],
  ])('returns no expense for %s', (_, change) => {
    expect(parseBillExpense({ ...VALID, ...change }).expense).toBeNull()
  })
})

const BARCLAYS = { id: 'bank-1', name: 'Barclays', roundUpEnabled: false, openingBalance: 0, openingBalanceDate: '2026-01-01', hasReferences: true, isActive: true }
const BANKS = [BARCLAYS, { ...BARCLAYS, id: 'bank-chase', name: 'Chase', isActive: false }]

describe('BillExpenseFields', () => {
  it('shows a locked bank as text instead of a bank dropdown', () => {
    render(
      <BillExpenseFields
        values={VALID}
        categories={CATEGORIES}
        lockedBank={{ id: 'bank-1', name: 'Barclays' }}
        onFieldChange={vi.fn()}
      />,
    )

    expect(screen.getByText('Barclays')).toBeInTheDocument()
    expect(screen.queryByRole('combobox', { name: /^Bank/ })).not.toBeInTheDocument()
  })

  it('orders the fields date, bank, category, description, value', () => {
    render(<BillExpenseFields values={VALID} banks={BANKS} categories={CATEGORIES} onFieldChange={vi.fn()} />)

    const fields = ['Date', 'Bank', 'Category', 'Description', 'Value'].map((label) => screen.getByLabelText(new RegExp(`^${label}`)))
    fields.slice(1).forEach((field, index) => {
      expect(fields[index].compareDocumentPosition(field) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
    })
  })

  it('[AC P75-F04-category-pickers-with-paths-01] reports each field change, with a sub-level chosen by its path', () => {
    const onFieldChange = vi.fn()
    const energy = category('cat-2', 'Energy', { parentId: 'cat-1', path: 'Home › Energy', depth: 1 })
    render(<BillExpenseFields values={VALID} categories={[...CATEGORIES, energy]} onFieldChange={onFieldChange} />)

    fireEvent.change(screen.getByLabelText(/^Value/), { target: { value: '95' } })
    chooseCategory('Home › Energy')

    expect(onFieldChange).toHaveBeenCalledWith('value', '95')
    expect(onFieldChange).toHaveBeenCalledWith('categoryId', 'cat-2')
  })

  it('[AC P60-F06-admin-accounts-page-05] leaves an inactive bank out of Bank', () => {
    render(<BillExpenseFields values={VALID} banks={BANKS} categories={CATEGORIES} onFieldChange={vi.fn()} />)

    expect(optionNames(screen.getByLabelText(/^Bank/))).toEqual(['Select bank…', 'Barclays'])
  })

  it('[AC P60-F06-admin-accounts-page-05] keeps an inactive bank that is already selected', () => {
    render(<BillExpenseFields values={{ ...VALID, bankId: 'bank-chase' }} banks={BANKS} categories={CATEGORIES} onFieldChange={vi.fn()} />)

    expect(screen.getByLabelText(/^Bank/)).toHaveValue('bank-chase')
  })
})
