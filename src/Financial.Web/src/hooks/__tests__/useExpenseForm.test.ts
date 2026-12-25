import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { BankOption, CategoryDto, ExpenseDto } from '../../api/types'
import { useExpenseForm } from '../useExpenseForm'
import { ApiError } from '../../api/apiError'
import { pinDate } from '../../test-utils/pinDate'
import { getStoredDefault, setStoredDefault } from '../../utils/createFormDefaults'
import { category } from '../../test/category'

const { createExpenseMock, updateExpenseMock } = vi.hoisted(() => ({
  createExpenseMock: vi.fn<FinancialApiClient['createExpense']>(),
  updateExpenseMock: vi.fn<FinancialApiClient['updateExpense']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    createExpense: createExpenseMock,
    updateExpense: updateExpenseMock,
  } as Partial<FinancialApiClient>,
}))

const BANKS: BankOption[] = [
  { id: 'bank-barclays', name: 'Barclays', roundUpEnabled: false, isActive: true },
  { id: 'bank-trading212', name: 'Trading212', roundUpEnabled: true, isActive: true },
  { id: 'bank-chase', name: 'Chase', roundUpEnabled: true, isActive: true },
]

const CATEGORIES: CategoryDto[] = [
  category('category-mercado', 'Mercado'),
  category('category-extras', 'Extras'),
  category('category-reserva', 'Reserva', { active: false }),
  category('category-dizimo', 'Dizimo', { isTithe: true }),
]

const EXPENSE: ExpenseDto = {
  id: 'e1',
  date: '2026-07-05',
  description: 'Lidl',
  value: 42.5,
  categoryId: 'category-mercado',
  categoryName: 'Mercado',
  paymentSourceBankId: 'bank-barclays',
  paymentSourceBankName: 'Barclays',
  creditCardId: null,
  creditCardName: null,
  chargeDate: null,
  invoiceDate: null,
  paymentStatus: 'ImmediatePayment',
  roundUpAmount: null,
  suggestedRoundUpAmount: null,
  cashbackAmount: null,
  suggestedCashbackAmount: null,
  countsAsTithe: true,
  offerEndDate: null,
  isPending: false,
}

const CARD_CHARGE: ExpenseDto = {
  ...EXPENSE,
  paymentSourceBankId: null,
  paymentSourceBankName: null,
  creditCardId: 'card-baamex',
  creditCardName: 'BaAmex',
  paymentStatus: 'CreditCardCharge',
}

describe('useExpenseForm', () => {
  let onSaved: () => void

  beforeEach(() => {
    createExpenseMock.mockReset()
    updateExpenseMock.mockReset()
    onSaved = vi.fn<() => void>()
    sessionStorage.clear()
  })

  it('defaults the new-expense category field to the first active category once the form opens', () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showCreateForm('bank'))

    expect(result.current.categoryId).toBe('category-mercado')
  })

  it('creates an expense and calls onSaved on success', async () => {
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e2' })
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.setField('date', '2026-07-16'))
    act(() => result.current.setField('description', 'Waitrose'))
    act(() => result.current.setField('value', '15.5'))
    act(() => result.current.setField('categoryId', 'category-mercado'))
    await act(() => result.current.submit())

    expect(createExpenseMock).toHaveBeenCalledWith(
      expect.objectContaining({ description: 'Waitrose', value: 15.5, creditCardId: null, categoryId: 'category-mercado' }),
    )
    expect(onSaved).toHaveBeenCalledOnce()
  })

  it('creates an expense with countsAsTithe defaulting to true', async () => {
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e2' })
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.setField('date', '2026-07-16'))
    act(() => result.current.setField('description', 'Tithe payment'))
    act(() => result.current.setField('value', '200'))
    act(() => result.current.setField('categoryId', 'category-dizimo'))
    await act(() => result.current.submit())

    expect(createExpenseMock).toHaveBeenCalledWith(expect.objectContaining({ countsAsTithe: true }))
  })

  it('creates an expense with countsAsTithe unchecked', async () => {
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e2' })
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.setField('date', '2026-07-16'))
    act(() => result.current.setField('description', 'Charitable offer'))
    act(() => result.current.setField('value', '50'))
    act(() => result.current.setField('categoryId', 'category-dizimo'))
    act(() => result.current.setField('countsAsTithe', 'false'))
    await act(() => result.current.submit())

    expect(createExpenseMock).toHaveBeenCalledWith(expect.objectContaining({ countsAsTithe: false }))
  })

  it('populates countsAsTithe from the edited expense', () => {
    const offer: ExpenseDto = { ...EXPENSE, id: 'e5', categoryId: 'category-dizimo', countsAsTithe: false }
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showEditForm(offer))

    expect(result.current.countsAsTithe).toBe('false')
  })

  it('saves an edit toggling countsAsTithe to false', async () => {
    const dizimoExpense: ExpenseDto = { ...EXPENSE, id: 'e6', categoryId: 'category-dizimo' }
    updateExpenseMock.mockResolvedValue({ ...dizimoExpense, countsAsTithe: false })
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showEditForm(dizimoExpense))
    act(() => result.current.setField('countsAsTithe', 'false'))
    await act(() => result.current.submit())

    expect(updateExpenseMock).toHaveBeenCalledWith('e6', expect.objectContaining({ countsAsTithe: false }))
  })

  it('surfaces a backend validation error on create failure without crashing', async () => {
    createExpenseMock.mockRejectedValue(new Error('Unrecognized category.'))
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.setField('date', '2026-07-16'))
    act(() => result.current.setField('description', 'Waitrose'))
    act(() => result.current.setField('value', '15.5'))
    await act(() => result.current.submit())

    expect(result.current.saveError).toBe('Unrecognized category.')
    expect(onSaved).not.toHaveBeenCalled()
  })

  it('saves an edit and calls onSaved on success', async () => {
    updateExpenseMock.mockResolvedValue({ ...EXPENSE, value: 50 })
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showEditForm(EXPENSE))
    act(() => result.current.setField('value', '50'))
    await act(() => result.current.submit())

    expect(updateExpenseMock).toHaveBeenCalledWith(
      'e1',
      expect.objectContaining({ description: 'Lidl', value: 50, categoryId: 'category-mercado' }),
    )
    expect(onSaved).toHaveBeenCalledOnce()
  })

  it('[AC P71-F01-shared-cashflow-form-date-06] leaves the remembered date alone when an edit is saved', async () => {
    updateExpenseMock.mockResolvedValue(EXPENSE)
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showEditForm(EXPENSE))
    act(() => result.current.setField('date', '2026-09-01'))
    await act(() => result.current.submit())

    expect(updateExpenseMock).toHaveBeenCalledWith('e1', expect.objectContaining({ date: '2026-09-01' }))
    expect(getStoredDefault('cashflow.date')).toBeNull()
  })

  describe('cashback', () => {
    const CASHBACK_BANKS: BankOption[] = [
      ...BANKS,
      { id: 'bank-monzo', name: 'Monzo', roundUpEnabled: false, isActive: true, cashbackEnabled: true, cashbackRatePercent: 2 },
    ]

    const startCashbackExpense = () => {
      const hook = renderHook(() => useExpenseForm(CASHBACK_BANKS, CATEGORIES, onSaved))
      act(() => hook.result.current.setField('date', '2026-07-16'))
      act(() => hook.result.current.setField('description', 'Lunch'))
      act(() => hook.result.current.setField('paymentSource', 'bank-monzo'))
      act(() => hook.result.current.setField('value', '12.99'))
      return hook
    }

    it('[AC P65-F03-cashback-web-02] fills the suggestion from the bank rate and follows the value until edited', async () => {
      createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e3' })
      const { result } = startCashbackExpense()

      expect(result.current.cashbackAmount).toBe('0.26')
      act(() => result.current.setField('cashbackAmount', '0.10'))
      act(() => result.current.setField('value', '50'))
      expect(result.current.cashbackAmount).toBe('0.10')
      await act(() => result.current.submit())

      expect(createExpenseMock).toHaveBeenCalledWith(expect.objectContaining({ paymentSourceBankId: 'bank-monzo', cashbackAmount: 0.1 }))
    })

    it('saves no cashback once the field is cleared', async () => {
      createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e3' })
      const { result } = startCashbackExpense()

      act(() => result.current.setField('cashbackAmount', ''))
      await act(() => result.current.submit())

      expect(createExpenseMock).toHaveBeenCalledWith(expect.objectContaining({ cashbackAmount: null }))
    })

    it('suggests again for a new bank even after the amount was typed', () => {
      const { result } = startCashbackExpense()

      act(() => result.current.setField('cashbackAmount', '0.10'))
      act(() => result.current.setField('paymentSource', 'bank-monzo'))

      expect(result.current.cashbackAmount).toBe('0.26')
    })

    it('leaves a cleared cashback empty when an edit changes the value', () => {
      const { result } = renderHook(() => useExpenseForm(CASHBACK_BANKS, CATEGORIES, onSaved))

      act(() => result.current.showEditForm({ ...EXPENSE, paymentSourceBankId: 'bank-monzo', cashbackAmount: null }))
      act(() => result.current.setField('value', '80'))

      expect(result.current.cashbackAmount).toBe('')
      expect(result.current.showsCashbackField).toBe(true)
      expect(result.current.cashbackRate).toBe(2)
    })

    it('shows a saved cashback on a bank whose cashback is now off, and hides it once the bank changes', () => {
      const { result } = renderHook(() => useExpenseForm(CASHBACK_BANKS, CATEGORIES, onSaved))

      act(() => result.current.showEditForm({ ...EXPENSE, cashbackAmount: 0.85 }))
      expect(result.current.showsCashbackField).toBe(true)
      expect(result.current.cashbackRate).toBeNull()

      act(() => result.current.setField('paymentSource', 'bank-chase'))
      expect(result.current.showsCashbackField).toBe(false)
    })

    it('clears the suggestion when the bank changes to one without cashback', () => {
      const { result } = startCashbackExpense()

      act(() => result.current.setField('paymentSource', 'bank-barclays'))

      expect(result.current.cashbackAmount).toBe('')
    })

    it.each(['13', '-0.01', '0.255'])('[AC P65-F03-cashback-web-03] refuses a cashback of %s without saving', async (cashback) => {
      const { result } = startCashbackExpense()

      act(() => result.current.setField('cashbackAmount', cashback))
      await act(() => result.current.submit())

      expect(result.current.saveErrorFields.cashbackAmount).toBe(
        'Cashback must be between 0 and the expense value, with at most 2 decimal places.',
      )
      expect(createExpenseMock).not.toHaveBeenCalled()
    })
  })

  it('keeps the saved cashback when an edit leaves the bank unchanged', async () => {
    updateExpenseMock.mockResolvedValue(EXPENSE)
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showEditForm({ ...EXPENSE, cashbackAmount: 0.85 }))
    act(() => result.current.setField('description', 'Lidl weekly'))
    await act(() => result.current.submit())

    expect(updateExpenseMock).toHaveBeenCalledWith('e1', expect.objectContaining({ cashbackAmount: 0.85 }))
  })

  it('drops the saved cashback when an edit moves the expense to another bank', async () => {
    updateExpenseMock.mockResolvedValue(EXPENSE)
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showEditForm({ ...EXPENSE, cashbackAmount: 0.85 }))
    act(() => result.current.setField('paymentSource', 'bank-chase'))
    await act(() => result.current.submit())

    expect(updateExpenseMock).toHaveBeenCalledWith('e1', expect.objectContaining({ cashbackAmount: null }))
  })

  it('creates in bank mode with a null card tag by default', async () => {
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e2' })
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.setField('date', '2026-07-16'))
    act(() => result.current.setField('description', 'Waitrose'))
    act(() => result.current.setField('value', '15.5'))
    act(() => result.current.setField('paymentSource', 'bank-barclays'))
    await act(() => result.current.submit())

    expect(result.current.paymentMode).toBe('bank')
    expect(createExpenseMock).toHaveBeenCalledWith(
      expect.objectContaining({ paymentSourceBankId: 'bank-barclays', creditCardId: null }),
    )
  })

  it('creates in card mode with a null payment source', async () => {
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e2' })
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showCreateForm('card'))
    act(() => result.current.setField('date', '2026-07-16'))
    act(() => result.current.setField('description', 'Amazon'))
    act(() => result.current.setField('value', '9.99'))
    act(() => result.current.setField('creditCardId', 'card-chase'))
    await act(() => result.current.submit())

    expect(createExpenseMock).toHaveBeenCalledWith(
      expect.objectContaining({ paymentSourceBankId: null, creditCardId: 'card-chase' }),
    )
  })

  it('sends the date-derived invoice month when untouched', async () => {
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e2' })
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showCreateForm('card'))
    act(() => result.current.setField('date', '2026-07-16'))
    act(() => result.current.setField('description', 'Amazon'))
    act(() => result.current.setField('value', '9.99'))
    act(() => result.current.setField('creditCardId', 'card-chase'))
    await act(() => result.current.submit())

    expect(createExpenseMock).toHaveBeenCalledWith(expect.objectContaining({ invoiceDate: '2026-07-01' }))
  })

  it('sends the manually-typed invoice month instead of the date-derived one', async () => {
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e2' })
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showCreateForm('card'))
    act(() => result.current.setField('date', '2026-07-16'))
    act(() => result.current.setField('description', 'Amazon'))
    act(() => result.current.setField('value', '9.99'))
    act(() => result.current.setField('creditCardId', 'card-chase'))
    act(() => result.current.setField('invoiceDate', '2026-08'))
    await act(() => result.current.submit())

    expect(createExpenseMock).toHaveBeenCalledWith(expect.objectContaining({ invoiceDate: '2026-08-01' }))
  })

  it('rejects card-mode create without a card before calling the API', async () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showCreateForm('card'))
    act(() => result.current.setField('date', '2026-07-16'))
    act(() => result.current.setField('description', 'Amazon'))
    act(() => result.current.setField('value', '9.99'))
    await act(() => result.current.submit())

    expect(result.current.saveError).toBe("Add charges from the card's account screen.")
    expect(result.current.saveErrorFields).toEqual({})
    expect(createExpenseMock).not.toHaveBeenCalled()
  })

  it("showCreateForm('bank') defaults to the first bank and an empty card tag", () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showCreateForm('bank'))

    expect(result.current.paymentMode).toBe('bank')
    expect(result.current.paymentSource).toBe('bank-barclays')
    expect(result.current.creditCardId).toBe('')
  })

  it("[AC P60-F06-admin-accounts-page-05] showCreateForm('bank') skips an inactive bank, remembered or first", () => {
    setStoredDefault('expense.paymentSource', 'bank-barclays')
    const banks = [{ ...BANKS[0], isActive: false }, ...BANKS.slice(1)]
    const { result } = renderHook(() => useExpenseForm(banks, CATEGORIES, onSaved))

    act(() => result.current.showCreateForm('bank'))

    expect(result.current.paymentSource).toBe(BANKS[1].id)
  })

  it("showCreateForm('card') defaults to an empty payment source and card tag", () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showCreateForm('card'))

    expect(result.current.paymentMode).toBe('card')
    expect(result.current.paymentSource).toBe('')
    expect(result.current.creditCardId).toBe('')
  })

  it('opens edit in card mode for a credit card charge', () => {
    const charge: ExpenseDto = { ...CARD_CHARGE, id: 'e3', invoiceDate: '2026-08-01' }
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showEditForm(charge))

    expect(result.current.paymentMode).toBe('card')
    expect(result.current.isSettled).toBe(false)
    expect(result.current).toMatchObject({ creditCardId: 'card-baamex', creditCardName: 'BaAmex', invoiceDate: '2026-08', roundUpAmount: '', paymentSource: '' })
  })

  it('editing the date of an unsettled card charge moves the invoice month along with it', async () => {
    const charge: ExpenseDto = { ...CARD_CHARGE, id: 'e7', date: '2026-10-24', chargeDate: '2026-10-24', invoiceDate: '2026-10-01' }
    updateExpenseMock.mockResolvedValue(charge)
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showEditForm(charge))
    act(() => result.current.setField('date', '2026-08-24'))
    expect(result.current.invoiceDate).toBe('2026-08')
    await act(() => result.current.submit())

    expect(updateExpenseMock).toHaveBeenCalledWith('e7', expect.objectContaining({ invoiceDate: '2026-08-01' }))
  })

  it("editing the date of an unsettled card charge preserves a manually-pinned invoice month", async () => {
    const charge: ExpenseDto = {
      ...EXPENSE,
      id: 'e8',
      date: '2026-10-24',
      paymentSourceBankId: null,
      paymentSourceBankName: null,
      creditCardId: 'card-baamex',
      creditCardName: 'BaAmex',
      chargeDate: '2026-10-24',
      invoiceDate: '2026-10-01',
      paymentStatus: 'CreditCardCharge',
    }
    updateExpenseMock.mockResolvedValue(charge)
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showEditForm(charge))
    act(() => result.current.setField('invoiceDate', '2026-11'))
    act(() => result.current.setField('date', '2026-08-24'))
    await act(() => result.current.submit())

    expect(updateExpenseMock).toHaveBeenCalledWith('e8', expect.objectContaining({ invoiceDate: '2026-11-01' }))
  })

  const LATER_STATEMENT_CHARGE: ExpenseDto = {
    ...EXPENSE,
    id: 'e9',
    date: '2026-11-20',
    paymentSourceBankId: null,
    paymentSourceBankName: null,
    creditCardId: 'card-baamex',
    creditCardName: 'BaAmex',
    chargeDate: '2026-11-20',
    invoiceDate: '2026-12-01',
    paymentStatus: 'CreditCardCharge',
  }

  describe('a charge on a later statement than its date', () => {
    it.each([
      ['within the same month', '2026-11-25'],
      ['to another month', '2026-10-05'],
    ])('keeps its statement month when the date moves %s', async (_, newDate) => {
      updateExpenseMock.mockResolvedValue(LATER_STATEMENT_CHARGE)
      const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

      act(() => result.current.showEditForm(LATER_STATEMENT_CHARGE))
      act(() => result.current.setField('date', newDate))
      await act(() => result.current.submit())

      expect(result.current.invoiceMonthMovedFrom).toBeNull()
      expect(updateExpenseMock).toHaveBeenCalledWith('e9', expect.objectContaining({ date: newDate, invoiceDate: '2026-12-01' }))
    })
  })

  it('reports the statement month a date change moved a charge away from', () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showEditForm({ ...LATER_STATEMENT_CHARGE, invoiceDate: '2026-11-01' }))
    expect(result.current.invoiceMonthMovedFrom).toBeNull()

    act(() => result.current.setField('date', '2026-10-05'))
    expect(result.current.invoiceDate).toBe('2026-10')
    expect(result.current.invoiceMonthMovedFrom).toBe('2026-11')

    act(() => result.current.setField('date', '2026-11-05'))
    expect(result.current.invoiceMonthMovedFrom).toBeNull()

    act(() => result.current.setField('date', '2026-10-05'))
    act(() => result.current.setField('invoiceDate', '2026-12'))
    expect(result.current.invoiceMonthMovedFrom).toBeNull()
  })

  it('reports no moved statement month and refuses to save while the date of an edited charge is cleared', async () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showEditForm({ ...LATER_STATEMENT_CHARGE, invoiceDate: '2026-11-01' }))
    act(() => result.current.setField('date', ''))
    expect(result.current.invoiceMonthMovedFrom).toBeNull()

    await act(() => result.current.submit())

    expect(result.current.saveErrorFields.date).toBe('Date is required.')
    expect(updateExpenseMock).not.toHaveBeenCalled()
  })

  it('saves a settled expense with its payment fields unchanged', async () => {
    const settled: ExpenseDto = {
      ...EXPENSE,
      id: 'e4',
      paymentSourceBankId: 'bank-trading212',
      paymentSourceBankName: 'Trading212',
      creditCardId: 'card-baamex',
      creditCardName: 'BaAmex',
      chargeDate: EXPENSE.date,
      invoiceDate: `${EXPENSE.date.slice(0, 7)}-01`,
      paymentStatus: 'CreditCardSettled',
    }
    updateExpenseMock.mockResolvedValue(settled)
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showEditForm(settled))
    expect(result.current.isSettled).toBe(true)

    act(() => result.current.setField('description', 'Renamed'))
    await act(() => result.current.submit())

    expect(updateExpenseMock).toHaveBeenCalledWith(
      'e4',
      expect.objectContaining({ description: 'Renamed', paymentSourceBankId: 'bank-trading212', creditCardId: 'card-baamex' }),
    )
  })

  it('treats a charge paid through its statement as a settled card charge and saves only its description and category', async () => {
    const statementPaid: ExpenseDto = {
      ...EXPENSE,
      id: 'e5',
      paymentSourceBankId: null,
      paymentSourceBankName: null,
      creditCardId: 'card-baamex',
      creditCardName: 'BaAmex',
      chargeDate: EXPENSE.date,
      invoiceDate: `${EXPENSE.date.slice(0, 7)}-01`,
      paymentStatus: 'CreditCardStatementPaid',
    }
    updateExpenseMock.mockResolvedValue(statementPaid)
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showEditForm(statementPaid))
    expect(result.current.isSettled).toBe(true)
    expect(result.current.paymentMode).toBe('card')

    act(() => result.current.setField('description', 'Renamed'))
    act(() => result.current.setField('categoryId', 'category-extras'))
    await act(() => result.current.submit())

    expect(updateExpenseMock).toHaveBeenCalledWith(
      'e5',
      expect.objectContaining({
        description: 'Renamed',
        categoryId: 'category-extras',
        value: EXPENSE.value,
        date: EXPENSE.date,
        paymentSourceBankId: null,
        creditCardId: 'card-baamex',
        invoiceDate: `${EXPENSE.date.slice(0, 7)}-01`,
      }),
    )
  })

  it('picking a round-up-enabled bank auto-suggests when the field is blank', () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.setField('value', '9.40'))
    act(() => result.current.setField('paymentSource', 'bank-trading212'))

    expect(result.current.roundUpAmount).toBe('0.60')
  })

  it('picking a round-up-enabled bank does not overwrite an amount the user already typed', () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.setField('value', '9.40'))
    act(() => result.current.setField('roundUpAmount', '0.10'))
    act(() => result.current.setField('paymentSource', 'bank-chase'))

    expect(result.current.roundUpAmount).toBe('0.10')
  })

  it('typing a value auto-suggests when the round-up-enabled bank was already pre-selected', () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showCreateForm('bank'))
    act(() => result.current.setField('paymentSource', 'bank-trading212'))
    act(() => result.current.setField('value', '9.40'))

    expect(result.current.roundUpAmount).toBe('0.60')
  })

  it('typing a value does not overwrite an amount the user already typed', () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.setField('paymentSource', 'bank-trading212'))
    act(() => result.current.setField('roundUpAmount', '0.10'))
    act(() => result.current.setField('value', '9.40'))

    expect(result.current.roundUpAmount).toBe('0.10')
  })

  it('keeps recalculating as typed until manually edited', () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.setField('paymentSource', 'bank-trading212'))

    act(() => result.current.setField('value', '9'))
    expect(result.current.roundUpAmount).toBe('0.00')

    act(() => result.current.setField('value', '9.40'))
    expect(result.current.roundUpAmount).toBe('0.60')

    act(() => result.current.setField('roundUpAmount', '0.10'))
    act(() => result.current.setField('value', '9.80'))
    expect(result.current.roundUpAmount).toBe('0.10')
  })

  it('picking a non-round-up bank does not fill a suggestion', () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.setField('value', '9.40'))
    act(() => result.current.setField('paymentSource', 'bank-barclays'))

    expect(result.current.roundUpAmount).toBe('')
  })

  it('a negative (reimbursement) value does not fill a round-up suggestion', () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.setField('value', '-9.40'))
    act(() => result.current.setField('paymentSource', 'bank-trading212'))

    expect(result.current.roundUpAmount).toBe('')
  })

  it('sends the round-up amount on create for a round-up-enabled bank', async () => {
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e2' })
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.setField('date', '2026-07-16'))
    act(() => result.current.setField('description', 'TfL'))
    act(() => result.current.setField('value', '9.40'))
    act(() => result.current.setField('paymentSource', 'bank-trading212'))
    await act(() => result.current.submit())

    expect(createExpenseMock).toHaveBeenCalledWith(expect.objectContaining({ roundUpAmount: 0.6 }))
  })

  it('sends a null round-up amount when charging to card', async () => {
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e2' })
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showCreateForm('card'))
    act(() => result.current.setField('date', '2026-07-16'))
    act(() => result.current.setField('description', 'Amazon'))
    act(() => result.current.setField('value', '9.99'))
    act(() => result.current.setField('creditCardId', 'card-chase'))
    await act(() => result.current.submit())

    expect(createExpenseMock).toHaveBeenCalledWith(expect.objectContaining({ roundUpAmount: null }))
  })

  it('rejects a round-up amount outside £0.00-£0.99 before calling the API', async () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.setField('date', '2026-07-16'))
    act(() => result.current.setField('description', 'TfL'))
    act(() => result.current.setField('value', '9.40'))
    act(() => result.current.setField('paymentSource', 'bank-trading212'))
    act(() => result.current.setField('roundUpAmount', '1.50'))
    await act(() => result.current.submit())

    expect(result.current.saveError).toContain('between £0.00 and £0.99')
    expect(createExpenseMock).not.toHaveBeenCalled()
  })

  it('pre-fills the edit round-up field from the saved amount, not the suggestion', () => {
    const expense: ExpenseDto = {
      ...EXPENSE,
      id: 'e7',
      value: 9.4,
      paymentSourceBankId: 'bank-trading212',
      paymentSourceBankName: 'Trading212',
      roundUpAmount: 0.1,
      suggestedRoundUpAmount: null,
    }
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showEditForm(expense))

    expect(result.current.roundUpAmount).toBe('0.1')
  })

  it('leaves a saved round-up amount unchanged when only Value is edited', async () => {
    const expense: ExpenseDto = {
      ...EXPENSE,
      id: 'e8',
      value: 9.4,
      paymentSourceBankId: 'bank-trading212',
      paymentSourceBankName: 'Trading212',
      roundUpAmount: 0.1,
      suggestedRoundUpAmount: null,
    }
    updateExpenseMock.mockResolvedValue(expense)
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showEditForm(expense))
    act(() => result.current.setField('value', '20'))
    await act(() => result.current.submit())

    expect(updateExpenseMock).toHaveBeenCalledWith('e8', expect.objectContaining({ value: 20, roundUpAmount: 0.1 }))
  })

  it('clears a saved round-up amount when the edit field is emptied', async () => {
    const expense: ExpenseDto = {
      ...EXPENSE,
      id: 'e9',
      paymentSourceBankId: 'bank-trading212',
      paymentSourceBankName: 'Trading212',
      roundUpAmount: 0.1,
      suggestedRoundUpAmount: null,
    }
    updateExpenseMock.mockResolvedValue(expense)
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showEditForm(expense))
    act(() => result.current.setField('roundUpAmount', ''))
    await act(() => result.current.submit())

    expect(updateExpenseMock).toHaveBeenCalledWith('e9', expect.objectContaining({ roundUpAmount: null }))
  })

  it('defaults a first-ever create form to the local date just after midnight BST, with no persisted date yet', () => {
    pinDate('2026-07-01T00:30:00+01:00')
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showCreateForm('bank'))

    expect(result.current.date).toBe('2026-07-01')
  })

  it('persists date, payment source, and category after a successful create, for the next create form', async () => {
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e10' })
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showCreateForm('bank'))
    act(() => result.current.setField('date', '2026-03-15'))
    act(() => result.current.setField('paymentSource', 'bank-chase'))
    act(() => result.current.setField('categoryId', 'category-extras'))
    act(() => result.current.setField('description', 'Groceries'))
    act(() => result.current.setField('value', '25'))
    await act(() => result.current.submit())

    act(() => result.current.showCreateForm('bank'))

    expect(result.current.date).toBe('2026-03-15')
    expect(result.current.paymentSource).toBe('bank-chase')
    expect(result.current.categoryId).toBe('category-extras')
  })

  it('always starts amount and description blank on a new create form, even after a persisted save', async () => {
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e11' })
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showCreateForm('bank'))
    act(() => result.current.setField('description', 'Groceries'))
    act(() => result.current.setField('value', '25'))
    await act(() => result.current.submit())

    act(() => result.current.showCreateForm('bank'))

    expect(result.current.description).toBe('')
    expect(result.current.value).toBe('')
  })

  it('remembers neither the card nor the payment source after a successful card-mode create', async () => {
    setStoredDefault('expense.paymentSource', 'bank-trading212')
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e12' })
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showCreateForm('card'))
    act(() => result.current.setField('creditCardId', 'card-chase'))
    act(() => result.current.setField('description', 'Flight'))
    act(() => result.current.setField('value', '300'))
    await act(() => result.current.submit())

    act(() => result.current.showCreateForm('card'))
    expect(result.current.creditCardId).toBe('')
    act(() => result.current.showCreateForm('bank'))
    expect(result.current.paymentSource).toBe('bank-trading212')
  })

  it.each(['abc', '0'])('does not suggest a round-up for a value of %s', (value) => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))
    act(() => result.current.showCreateForm('bank'))
    act(() => result.current.setField('paymentSource', 'bank-chase'))

    act(() => result.current.setField('value', value))

    expect(result.current.roundUpAmount).toBe('')
  })

  it('refuses a zero value and a whitespace-only date without calling the API', () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))
    act(() => result.current.showCreateForm('bank'))
    act(() => result.current.setField('date', '  '))
    act(() => result.current.setField('description', 'Waitrose'))
    act(() => result.current.setField('value', '0'))

    act(() => result.current.submit())

    expect(result.current.saveErrorFields).toMatchObject({ date: 'Date is required.', value: 'Value must be a non-zero number.' })
    expect(createExpenseMock).not.toHaveBeenCalled()
  })

  it('loads a bank expense being edited with blank card fields', () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showEditForm(EXPENSE))

    expect(result.current).toMatchObject({ creditCardId: '', creditCardName: '', invoiceDate: '' })
  })

  it('keeps suggesting a round-up while editing an expense saved without one', () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))
    act(() => result.current.showEditForm({ ...EXPENSE, paymentSourceBankId: 'bank-chase' }))

    act(() => result.current.setField('value', '2.30'))

    expect(result.current.roundUpAmount).toBe('0.70')
  })

  it.each(['cancelForm', 'submit'] as const)('closes and leaves edit mode after %s on an edit', async (close) => {
    updateExpenseMock.mockResolvedValue(EXPENSE)
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))
    act(() => result.current.showEditForm(EXPENSE))

    await act(async () => result.current[close]())

    expect(result.current).toMatchObject({ isOpen: false, isEditing: false })
  })

  it('[AC P75-F04-category-pickers-with-paths-06] preselects the remembered sub-level', () => {
    const clothes = category('category-clothes', 'Clothes', { parentId: 'category-extras', path: 'Extras › Clothes', depth: 1 })
    setStoredDefault('expense.categoryId', clothes.id)
    const { result } = renderHook(() => useExpenseForm(BANKS, [...CATEGORIES, clothes], onSaved))

    act(() => result.current.showCreateForm('bank'))

    expect(result.current.categoryId).toBe(clothes.id)
  })

  it('[AC P75-F04-category-pickers-with-paths-08] names a saved category it no longer offers and sends it back on save', async () => {
    updateExpenseMock.mockResolvedValue(EXPENSE)
    const offered = CATEGORIES.filter((candidate) => candidate.active)
    const { result } = renderHook(() => useExpenseForm(BANKS, offered, onSaved, {}, CATEGORIES))

    act(() => result.current.showEditForm({ ...EXPENSE, categoryId: 'category-reserva' }))
    act(() => result.current.setField('categoryId', 'category-mercado'))
    expect(result.current.savedCategory?.name).toBe('Reserva')
    act(() => result.current.setField('categoryId', 'category-reserva'))
    act(() => result.current.submit())

    await waitFor(() => expect(updateExpenseMock).toHaveBeenCalledWith('e1', expect.objectContaining({ categoryId: 'category-reserva' })))
  })

  it('names no saved category while the chosen one is offered', () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showEditForm(EXPENSE))

    expect(result.current.savedCategory).toBeUndefined()
  })

  it('defaults to the first offered category when the remembered one no longer exists', () => {
    setStoredDefault('expense.categoryId', 'category-gone')
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    act(() => result.current.showCreateForm('bank'))

    expect(result.current.categoryId).toBe('category-mercado')
  })

  it('opens a create form with no round-up after editing an expense on a round-up bank', () => {
    setStoredDefault('expense.paymentSource', 'bank-chase')
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))
    act(() => result.current.showEditForm({ ...EXPENSE, paymentSourceBankId: 'bank-chase', value: 12.3 }))

    act(() => result.current.showCreateForm('bank'))

    expect(result.current).toMatchObject({ paymentSource: 'bank-chase', value: '', roundUpAmount: '' })
  })

  it('opens with no bank or category when none is active', () => {
    const { result } = renderHook(() =>
      useExpenseForm(
        BANKS.map((bank) => ({ ...bank, isActive: false })),
        [],
        onSaved,
      ),
    )

    act(() => result.current.showCreateForm('bank'))

    expect(result.current).toMatchObject({ paymentSource: '', categoryId: '' })
  })

  it('saves an edit with the description cleared', async () => {
    updateExpenseMock.mockResolvedValue(EXPENSE)
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))
    act(() => result.current.showEditForm(EXPENSE))
    act(() => result.current.setField('description', ''))

    await act(() => result.current.submit())

    expect(updateExpenseMock).toHaveBeenCalledWith('e1', expect.objectContaining({ description: '' }))
  })

  it.each([
    ['a bank without round-up', 'bank-barclays', '0.70'],
    ['a whitespace-only amount', 'bank-chase', '  '],
  ])('sends no round-up and no invoice date for %s', async (_, paymentSource, roundUpAmount) => {
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e2' })
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))
    act(() => result.current.showCreateForm('bank'))
    act(() => result.current.setField('paymentSource', paymentSource))
    act(() => result.current.setField('description', 'Waitrose'))
    act(() => result.current.setField('value', '2.30'))
    act(() => result.current.setField('roundUpAmount', roundUpAmount))

    await act(() => result.current.submit())

    expect(createExpenseMock).toHaveBeenCalledWith(expect.objectContaining({ roundUpAmount: null, invoiceDate: null }))
  })
})

describe('useExpenseForm account settings', () => {
  const LOCKED_CHASE = { id: 'bank-chase', name: 'Chase' }
  let onSaved: () => void

  beforeEach(() => {
    createExpenseMock.mockReset()
    updateExpenseMock.mockReset()
    onSaved = vi.fn<() => void>()
    sessionStorage.clear()
  })

  async function addExpense(result: { current: ReturnType<typeof useExpenseForm> }) {
    act(() => result.current.showCreateForm('bank'))
    act(() => result.current.setField('date', '2026-10-14'))
    act(() => result.current.setField('description', 'Tesco'))
    act(() => result.current.setField('value', '42.10'))
    act(() => result.current.setField('categoryId', 'category-extras'))
    act(() => result.current.setField('countsAsTithe', 'false'))
    await act(() => result.current.submit())
  }

  it('fixes the locked bank as the payment source in the request', async () => {
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e2' })
    const { result } = renderHook(() =>
      useExpenseForm(BANKS, CATEGORIES, onSaved, { lockedBank: LOCKED_CHASE }),
    )

    act(() => result.current.showCreateForm('card'))

    expect(result.current.paymentMode).toBe('bank')
    expect(result.current.paymentSource).toBe('bank-chase')

    await addExpense(result)

    expect(createExpenseMock).toHaveBeenCalledWith(
      expect.objectContaining({ paymentSourceBankId: 'bank-chase', creditCardId: null, roundUpAmount: 0.9 }),
    )
  })

  it('[AC P71-F01-shared-cashflow-form-date-07] does not remember the locked bank as the default payment source', async () => {
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e2' })
    const locked = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved, { lockedBank: LOCKED_CHASE }))
    await addExpense(locked.result)

    const monthly = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))
    act(() => monthly.result.current.showCreateForm('bank'))

    expect(monthly.result.current.paymentSource).toBe('bank-barclays')
  })

  it('keeps the form open after a create with the same date and category, clearing the rest', async () => {
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e2' })
    const { result } = renderHook(() =>
      useExpenseForm(BANKS, CATEGORIES, onSaved, { lockedBank: LOCKED_CHASE, keepOpenAfterSave: true }),
    )

    await addExpense(result)

    expect(onSaved).toHaveBeenCalledOnce()
    expect(result.current.isOpen).toBe(true)
    expect(result.current.date).toBe('2026-10-14')
    expect(result.current.categoryId).toBe('category-extras')
    expect(result.current.paymentSource).toBe('bank-chase')
    expect(result.current.description).toBe('')
    expect(result.current.value).toBe('')
    expect(result.current.roundUpAmount).toBe('')
    expect(result.current.countsAsTithe).toBe('true')
    expect(result.current.isDirty).toBe(false)
  })

  it('closes the form after a create when keep-open is not set', async () => {
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e2' })
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    await addExpense(result)

    expect(result.current.isOpen).toBe(false)
  })

  it('opens on the last day of a past viewed month when the last-used date is in another month', () => {
    pinDate('2026-10-15T12:00:00+01:00')
    setStoredDefault('cashflow.date', '2026-08-30')
    const { result } = renderHook(() =>
      useExpenseForm(BANKS, CATEGORIES, onSaved, { lockedBank: LOCKED_CHASE, viewedMonth: { year: 2026, month: 9 } }),
    )

    act(() => result.current.showCreateForm('bank'))

    expect(result.current.date).toBe('2026-09-30')
  })

  it('keeps the date just used after a keep-open save in a past viewed month', async () => {
    pinDate('2026-10-15T12:00:00+01:00')
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e2' })
    const { result } = renderHook(() =>
      useExpenseForm(BANKS, CATEGORIES, onSaved, {
        lockedBank: LOCKED_CHASE,
        keepOpenAfterSave: true,
        viewedMonth: { year: 2026, month: 9 },
      }),
    )

    act(() => result.current.showCreateForm('bank'))
    act(() => result.current.setField('date', '2026-09-12'))
    act(() => result.current.setField('description', 'Tesco'))
    act(() => result.current.setField('value', '42.10'))
    await act(async () => result.current.submit())

    expect(result.current.isOpen).toBe(true)
    expect(result.current.date).toBe('2026-09-12')
  })

  it('closes the form after an edit even when keep-open is set', async () => {
    updateExpenseMock.mockResolvedValue(EXPENSE)
    const { result } = renderHook(() =>
      useExpenseForm(BANKS, CATEGORIES, onSaved, { keepOpenAfterSave: true }),
    )

    act(() => result.current.showEditForm(EXPENSE))
    await act(() => result.current.submit())

    expect(result.current.isOpen).toBe(false)
  })

  it('reports dirty only while the values differ from those the form opened with', () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    expect(result.current.isDirty).toBe(false)
    act(() => result.current.showCreateForm('bank'))
    expect(result.current.isDirty).toBe(false)

    act(() => result.current.setField('description', 'Tesco'))
    expect(result.current.isDirty).toBe(true)

    act(() => result.current.setField('description', ''))
    expect(result.current.isDirty).toBe(false)
  })

  it('keeps the values and shows the connection message when the save cannot reach the server', async () => {
    createExpenseMock.mockRejectedValue(new ApiError('Failed to fetch.', 0))
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

    await addExpense(result)

    expect(result.current.saveError).toBe('Could not save. Check the connection and try again.')
    expect(result.current.description).toBe('Tesco')
    expect(result.current.isOpen).toBe(true)
  })
})

describe('useExpenseForm with a locked card', () => {
  const LOCKED_AMEX = { id: 'card-baamex', name: 'BaAmex' }
  let onSaved: () => void

  beforeEach(() => {
    createExpenseMock.mockReset()
    updateExpenseMock.mockReset()
    onSaved = vi.fn<() => void>()
    sessionStorage.clear()
  })

  it('opens in card mode on the locked card whatever mode is asked for', () => {
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved, { lockedCard: LOCKED_AMEX }))

    act(() => result.current.showCreateForm('bank'))

    expect(result.current.paymentMode).toBe('card')
    expect(result.current.creditCardId).toBe('card-baamex')
    expect(result.current.paymentSource).toBe('')
  })

  it('sends the locked card with the invoice month of the date and does not remember it as the default card', async () => {
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e2' })
    const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved, { lockedCard: LOCKED_AMEX }))
    act(() => result.current.showCreateForm('card'))
    act(() => result.current.setField('date', '2026-10-14'))
    act(() => result.current.setField('description', 'Taxi'))
    act(() => result.current.setField('value', '30'))
    await act(() => result.current.submit())

    expect(createExpenseMock).toHaveBeenCalledWith(
      expect.objectContaining({ creditCardId: 'card-baamex', paymentSourceBankId: null, invoiceDate: '2026-10-01', roundUpAmount: null }),
    )
    const monthly = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))
    act(() => monthly.result.current.showCreateForm('card'))
    expect(monthly.result.current.creditCardId).toBe('')
  })

  describe('statement month default after a due-dated statement', () => {
    const AMEX_OPEN_FROM_NOVEMBER = { ...LOCKED_AMEX, firstOpenStatementMonth: '2026-11-01' }
    const lockedCardForm = () => renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved, { lockedCard: AMEX_OPEN_FROM_NOVEMBER }))

    it('defaults a new charge bought before the first open statement to that statement and saves it there', async () => {
      createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e2' })
      const { result } = lockedCardForm()
      act(() => result.current.showCreateForm('card'))
      act(() => result.current.setField('date', '2026-10-14'))
      act(() => result.current.setField('description', 'Taxi'))
      act(() => result.current.setField('value', '30'))

      expect(result.current.invoiceDate).toBe('2026-11')
      await act(() => result.current.submit())

      expect(createExpenseMock).toHaveBeenCalledWith(expect.objectContaining({ date: '2026-10-14', invoiceDate: '2026-11-01' }))
    })

    it('defaults a new charge bought in or after the first open statement month to its purchase month', () => {
      const { result } = lockedCardForm()
      act(() => result.current.showCreateForm('card'))

      act(() => result.current.setField('date', '2026-12-03'))

      expect(result.current.invoiceDate).toBe('2026-12')
    })

    it('keeps a statement month the user picked when the date changes', () => {
      const { result } = lockedCardForm()
      act(() => result.current.showCreateForm('card'))
      act(() => result.current.setField('invoiceDate', '2026-10'))

      act(() => result.current.setField('date', '2026-10-14'))

      expect(result.current.invoiceDate).toBe('2026-10')
    })

    it('moves an edited charge with its date by the purchase month, not to the first open statement', () => {
      const { result } = lockedCardForm()
      act(() => result.current.showEditForm({ ...CARD_CHARGE, id: 'e5', date: '2026-09-10', chargeDate: '2026-09-10', invoiceDate: '2026-09-01' }))

      act(() => result.current.setField('date', '2026-08-20'))

      expect(result.current.invoiceDate).toBe('2026-08')
    })
  })

  describe('statement month default on a card closing on day 5', () => {
    const AMEX_CLOSING_5 = { ...LOCKED_AMEX, statementClosingDay: 5 }
    const lockedCardForm = () => renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved, { lockedCard: AMEX_CLOSING_5 }))

    it.each([
      ['2026-11-08', '2026-12'],
      ['2026-11-05', '2026-11'],
      ['2026-12-31', '2027-01'],
    ])('defaults a charge dated %s to the %s statement', (date, statement) => {
      const { result } = lockedCardForm()
      act(() => result.current.showCreateForm('card'))

      act(() => result.current.setField('date', date))

      expect(result.current.invoiceDate).toBe(statement)
    })

    it('keeps a statement picked by hand when the date changes', () => {
      const { result } = lockedCardForm()
      act(() => result.current.showCreateForm('card'))
      act(() => result.current.setField('invoiceDate', '2026-11'))

      act(() => result.current.setField('date', '2026-11-08'))

      expect(result.current.invoiceDate).toBe('2026-11')
    })

    it('moves an edited charge that followed the closing day with its new date', () => {
      const { result } = lockedCardForm()
      act(() => result.current.showEditForm({ ...CARD_CHARGE, id: 'e6', date: '2026-11-08', chargeDate: '2026-11-08', invoiceDate: '2026-12-01' }))

      act(() => result.current.setField('date', '2026-12-08'))

      expect(result.current.invoiceDate).toBe('2027-01')
    })

    it('keeps an edited charge on a statement that follows neither its date nor the closing day', () => {
      const { result } = lockedCardForm()
      act(() => result.current.showEditForm({ ...CARD_CHARGE, id: 'e7', date: '2026-11-08', chargeDate: '2026-11-08', invoiceDate: '2027-02-01' }))

      act(() => result.current.setField('date', '2026-12-08'))

      expect(result.current.invoiceDate).toBe('2027-02')
    })
  })

  describe('refund mode', () => {
    const REFUND = { ...EXPENSE, id: 'r1', value: -40, date: '2026-10-08', creditCardId: 'card-baamex', paymentSourceBankId: null, invoiceDate: '2026-11-01', paymentStatus: 'CreditCardCharge' }
    const lockedCardForm = () => renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved, { lockedCard: LOCKED_AMEX, keepOpenAfterSave: true }))

    beforeEach(() => {
      pinDate('2026-10-15T12:00:00+01:00')
    })

    it('[AC P60-F15-card-refunds-and-credit-01] saves the positive amount as a negative charge on the statement of its date', async () => {
      createExpenseMock.mockResolvedValue({ ...REFUND, id: 'r2' })
      const { result } = lockedCardForm()

      act(() => result.current.showCreateRefundForm())
      act(() => result.current.setField('date', '2026-10-14'))
      act(() => result.current.setField('description', 'Shoes returned'))
      act(() => result.current.setField('value', '40'))
      await act(() => result.current.submit())

      expect(result.current.isRefund).toBe(true)
      expect(createExpenseMock).toHaveBeenCalledWith(
        expect.objectContaining({ date: '2026-10-14', value: -40, creditCardId: 'card-baamex', paymentSourceBankId: null, invoiceDate: '2026-10-01', roundUpAmount: null }),
      )
      expect(onSaved).toHaveBeenCalledWith(false, true, { ...REFUND, id: 'r2' })
    })

    it.each(['', '0', '-5', 'abc'])('refuses the amount %j without saving', async (amount) => {
      const { result } = lockedCardForm()
      act(() => result.current.showCreateRefundForm())
      act(() => result.current.setField('description', 'Shoes returned'))
      act(() => result.current.setField('value', amount))

      await act(async () => result.current.submit())

      expect(result.current.saveErrorFields.value).toBe('Amount must be greater than zero.')
      expect(createExpenseMock).not.toHaveBeenCalled()
    })

    it('refuses a date after today and a missing date without saving', async () => {
      const { result } = lockedCardForm()
      act(() => result.current.showCreateRefundForm())
      act(() => result.current.setField('description', 'Shoes returned'))
      act(() => result.current.setField('value', '40'))

      act(() => result.current.setField('date', '2026-10-16'))
      await act(async () => result.current.submit())
      expect(result.current.saveErrorFields.date).toBe('Date must not be in the future.')

      act(() => result.current.setField('date', ''))
      await act(async () => result.current.submit())
      expect(result.current.saveErrorFields.date).toBe('Date is required.')
      expect(createExpenseMock).not.toHaveBeenCalled()
    })

    it('accepts today as the date', async () => {
      createExpenseMock.mockResolvedValue({ ...REFUND, id: 'r2' })
      const { result } = lockedCardForm()
      act(() => result.current.showCreateRefundForm())
      act(() => result.current.setField('date', '2026-10-15'))
      act(() => result.current.setField('description', 'Shoes returned'))
      act(() => result.current.setField('value', '40'))

      await act(() => result.current.submit())

      expect(createExpenseMock).toHaveBeenCalledWith(expect.objectContaining({ date: '2026-10-15' }))
    })

    it.each([
      ['a past viewed month', 9, null, '2026-09-30'],
      ['the current month', 10, null, '2026-10-15'],
      ['a future viewed month', 12, null, '2026-10-15'],
      ['a last-used date after today in the viewed month', 10, '2026-10-20', '2026-10-15'],
      ['a last-used past date in the viewed month', 10, '2026-10-03', '2026-10-03'],
    ])('[AC P71-F01-shared-cashflow-form-date-04] opens on the viewed-month date capped at today for %s', (_, month, lastUsed, expected) => {
      if (lastUsed) setStoredDefault('cashflow.date', lastUsed)
      const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved, { lockedCard: LOCKED_AMEX, viewedMonth: { year: 2026, month } }))

      act(() => result.current.showCreateRefundForm())

      expect(result.current.date).toBe(expected)
    })

    it('leaves a charge opened on a later last-used date uncapped', () => {
      setStoredDefault('cashflow.date', '2026-10-20')
      const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved, { lockedCard: LOCKED_AMEX, viewedMonth: { year: 2026, month: 10 } }))

      act(() => result.current.showCreateForm('card'))

      expect(result.current.date).toBe('2026-10-20')
      expect(result.current.isRefund).toBe(false)
    })

    it('opens a negative charge in refund mode showing the amount positive, and saves it negative', async () => {
      updateExpenseMock.mockResolvedValue({ ...REFUND, value: -55 })
      const { result } = lockedCardForm()

      act(() => result.current.showEditForm(REFUND))
      expect(result.current.isRefund).toBe(true)
      expect(result.current.value).toBe('40')
      expect(result.current.isDirty).toBe(false)

      act(() => result.current.setField('value', '55'))
      await act(() => result.current.submit())

      expect(updateExpenseMock).toHaveBeenCalledWith('r1', expect.objectContaining({ value: -55, invoiceDate: '2026-11-01', creditCardId: 'card-baamex' }))
      expect(onSaved).toHaveBeenCalledWith(true, true, { ...REFUND, value: -55 })
      expect(result.current.isOpen).toBe(false)
    })

    it.each([
      ['date', '2026-10-09', true],
      ['value', '40.00', false],
      ['description', 'Boots returned', false],
      ['categoryId', 'category-extras', false],
    ] as const)('[AC P74-F05-refund-applications-12] after changing the %s to %s, passes on the refund as undecided: %s', async (field, value, isUndecided) => {
      updateExpenseMock.mockResolvedValue(REFUND)
      const { result } = lockedCardForm()
      act(() => result.current.showEditForm(REFUND))
      act(() => result.current.setField(field, value))

      await act(() => result.current.submit())

      expect(onSaved).toHaveBeenCalledWith(true, true, isUndecided ? REFUND : null)
    })

    it.each([
      ['-7', true],
      ['40', false],
    ])('after saving a new charge of %s, passes it on as an undecided refund: %s', async (value, isUndecided) => {
      const savedCharge = { ...REFUND, value: Number(value) }
      createExpenseMock.mockResolvedValue(savedCharge)
      const { result } = lockedCardForm()
      act(() => result.current.showCreateForm('card'))
      act(() => result.current.setField('description', 'Shoes'))
      act(() => result.current.setField('value', value))

      await act(() => result.current.submit())

      expect(onSaved).toHaveBeenCalledWith(false, false, isUndecided ? savedCharge : null)
    })

    it('passes on a charge edited to a negative amount as an undecided refund', async () => {
      updateExpenseMock.mockResolvedValue({ ...REFUND, value: -8.5 })
      const { result } = lockedCardForm()
      act(() => result.current.showEditForm({ ...REFUND, value: 8.5 }))
      act(() => result.current.setField('value', '-8.5'))

      await act(() => result.current.submit())

      expect(onSaved).toHaveBeenCalledWith(true, false, { ...REFUND, value: -8.5 })
    })

    it('passes on no refund for a negative expense on a bank screen', async () => {
      createExpenseMock.mockResolvedValue({ ...EXPENSE, value: -7 })
      const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved, { lockedBank: { id: 'bank-barclays', name: 'Barclays' } }))
      act(() => result.current.showCreateForm('bank'))
      act(() => result.current.setField('description', 'Returned'))
      act(() => result.current.setField('value', '-7'))

      await act(() => result.current.submit())

      expect(onSaved).toHaveBeenCalledWith(false, false, null)
    })

    it('refuses an edit with the description cleared without saving', async () => {
      const { result } = lockedCardForm()
      act(() => result.current.showEditForm(REFUND))
      act(() => result.current.setField('description', ' '))

      await act(async () => result.current.submit())

      expect(result.current.saveErrorFields.description).toBe('Description is required.')
      expect(updateExpenseMock).not.toHaveBeenCalled()
    })

    it('opens a positive charge on the card screen as a charge', () => {
      const { result } = lockedCardForm()

      act(() => result.current.showEditForm({ ...REFUND, value: 40 }))

      expect(result.current.isRefund).toBe(false)
      expect(result.current.value).toBe('40')
    })

    it('keeps signed values on Monthly, which has no locked card', () => {
      const { result } = renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved))

      act(() => result.current.showEditForm(REFUND))

      expect(result.current.isRefund).toBe(false)
      expect(result.current.value).toBe('-40')
    })

    it('stays in refund mode after a keep-open save and leaves it on cancel', async () => {
      createExpenseMock.mockResolvedValue({ ...REFUND, id: 'r2' })
      const { result } = lockedCardForm()
      act(() => result.current.showCreateRefundForm())
      act(() => result.current.setField('description', 'Shoes returned'))
      act(() => result.current.setField('value', '40'))
      await act(() => result.current.submit())

      expect(result.current.isOpen).toBe(true)
      expect(result.current.isRefund).toBe(true)
      expect(result.current.value).toBe('')

      act(() => result.current.cancelForm())
      expect(result.current.isRefund).toBe(false)
    })

    it('keeps the form and shows the server message when the statement is paid', async () => {
      createExpenseMock.mockRejectedValue(new ApiError("This charge's statement is paid; unmark it first.", 400))
      const { result } = lockedCardForm()
      act(() => result.current.showCreateRefundForm())
      act(() => result.current.setField('description', 'Shoes returned'))
      act(() => result.current.setField('value', '40'))

      await act(async () => result.current.submit())

      expect(result.current.saveError).toBe("This charge's statement is paid; unmark it first.")
      expect(result.current.isOpen).toBe(true)
      expect(result.current.value).toBe('40')
    })

    it('reports dirty once the amount is typed', () => {
      const { result } = lockedCardForm()
      act(() => result.current.showCreateRefundForm())
      expect(result.current.isDirty).toBe(false)

      act(() => result.current.setField('value', '40'))

      expect(result.current.isDirty).toBe(true)
    })
  })

  describe('pending charges', () => {
    const TRACKING_AMEX = { id: 'card-baamex', name: 'BaAmex', tracksPendingCharges: true }
    const PENDING_CHARGE: ExpenseDto = { ...CARD_CHARGE, invoiceDate: '2026-07-01', isPending: true }
    const renderCardForm = (tracksPendingCharges = true) =>
      renderHook(() =>
        useExpenseForm(BANKS, CATEGORIES, onSaved, { lockedCard: { ...TRACKING_AMEX, tracksPendingCharges }, keepOpenAfterSave: true }),
      )

    it('[AC P76-F02-pending-status-01] sends a ticked charge as pending and starts the next one unticked', async () => {
      createExpenseMock.mockResolvedValue(PENDING_CHARGE)
      const { result } = renderCardForm()
      act(() => result.current.showCreateForm('card'))
      act(() => result.current.setField('description', 'Train tickets'))
      act(() => result.current.setField('value', '50'))
      act(() => result.current.setField('isPending', 'true'))

      await act(async () => result.current.submit())

      expect(createExpenseMock).toHaveBeenCalledWith(expect.objectContaining({ description: 'Train tickets', isPending: true }))
      expect(result.current.isOpen).toBe(true)
      expect(result.current.isPending).toBe(false)
    })

    it('[AC P76-F02-pending-status-06] opens a pending charge ticked, and unticking it is a change that confirms it', async () => {
      updateExpenseMock.mockResolvedValue(CARD_CHARGE)
      const { result } = renderCardForm()
      act(() => result.current.showEditForm(PENDING_CHARGE))
      const opened = [result.current.isPending, result.current.isDirty]

      act(() => result.current.setField('isPending', 'false'))
      const isDirtyOnceUnticked = result.current.isDirty
      await act(async () => result.current.submit())

      expect(opened).toEqual([true, false])
      expect(isDirtyOnceUnticked).toBe(true)
      expect(updateExpenseMock).toHaveBeenCalledWith('e1', expect.objectContaining({ isPending: false }))
    })

    it('keeps a pending charge pending when it is edited while its statement is paid', async () => {
      updateExpenseMock.mockResolvedValue(PENDING_CHARGE)
      const { result } = renderCardForm()
      act(() => result.current.showEditForm({ ...PENDING_CHARGE, paymentStatus: 'CreditCardStatementPaid' }))
      act(() => result.current.setField('description', 'Renamed'))

      await act(async () => result.current.submit())

      expect(result.current.showsPendingCheckbox).toBe(false)
      expect(updateExpenseMock).toHaveBeenCalledWith('e1', expect.objectContaining({ description: 'Renamed', isPending: true }))
    })

    it('[AC P76-F02-pending-status-02] offers the checkbox only for a charge on a card that tracks pending charges', () => {
      const shownFor = (tracks: boolean, open: (form: ReturnType<typeof useExpenseForm>) => void) => {
        const { result } = renderCardForm(tracks)
        act(() => open(result.current))
        return result.current.showsPendingCheckbox
      }

      expect(shownFor(true, (form) => form.showCreateForm('card'))).toBe(true)
      expect(shownFor(false, (form) => form.showCreateForm('card'))).toBe(false)
      expect(shownFor(true, (form) => form.showCreateRefundForm())).toBe(false)
      expect(shownFor(true, (form) => form.showEditForm({ ...CARD_CHARGE, paymentStatus: 'CreditCardStatementPaid' }))).toBe(false)
    })
  })

  describe('0% offers on a tracked card', () => {
    const PAYPAL = { id: 'card-paypal', name: 'PayPal Credit', zeroPercentOffers: { minimumPurchase: 99, months: 4 } }
    const OFFER_CHARGE: ExpenseDto = {
      ...CARD_CHARGE,
      id: 'e9',
      date: '2026-10-04',
      chargeDate: '2026-10-04',
      invoiceDate: '2026-10-01',
      value: 102.94,
      creditCardId: 'card-paypal',
      offerEndDate: '2027-02-04',
    }
    const paypalForm = (card: typeof PAYPAL | Omit<typeof PAYPAL, 'zeroPercentOffers'> = PAYPAL) =>
      renderHook(() => useExpenseForm(BANKS, CATEGORIES, onSaved, { lockedCard: card }))

    function openCharge(value: string, card?: Parameters<typeof paypalForm>[0]) {
      const rendered = paypalForm(card)
      act(() => rendered.result.current.showCreateForm('card'))
      act(() => rendered.result.current.setField('date', '2026-10-04'))
      act(() => rendered.result.current.setField('description', 'Robert Dyas'))
      act(() => rendered.result.current.setField('value', value))
      return rendered
    }

    it('[P74-F02-zero-percent-offers-03] fills the end date with the charge date plus 4 months when ticked', () => {
      const { result } = openCharge('102.94')

      act(() => result.current.setField('hasOffer', 'true'))

      expect(result.current.offer.endDate).toBe('2027-02-04')
    })

    it("[P74-F02-zero-percent-offers-07] fills the end date with the card's 6-month length", () => {
      const { result } = openCharge('102.94', { ...PAYPAL, zeroPercentOffers: { minimumPurchase: 99, months: 6 } })

      act(() => result.current.setField('hasOffer', 'true'))

      expect(result.current.offer.endDate).toBe('2027-04-04')
    })

    it('ends an offer bought on the 31st on the last day of a shorter month', () => {
      const { result } = openCharge('102.94')
      act(() => result.current.setField('date', '2026-10-31'))

      act(() => result.current.setField('hasOffer', 'true'))

      expect(result.current.offer.endDate).toBe('2027-02-28')
    })

    it('moves the end date with the charge date until it is edited by hand', () => {
      const { result } = openCharge('102.94')
      act(() => result.current.setField('hasOffer', 'true'))
      act(() => result.current.setField('date', '2026-10-10'))
      const followed = result.current.offer.endDate
      act(() => result.current.setField('offerEndDate', '2027-03-01'))

      act(() => result.current.setField('date', '2026-10-12'))

      expect([followed, result.current.offer.endDate]).toEqual(['2027-02-10', '2027-03-01'])
    })

    it.each([
      ['98.99', false, '0% offers start at £99.00 on this card.'],
      ['99.00', true, null],
    ])('[P74-F02-zero-percent-offers-06] a charge of %s shows the checkbox: %s', (value, showsCheckbox, hint) => {
      const { result } = openCharge(value)

      expect([result.current.offer.showsCheckbox, result.current.offer.hint]).toEqual([showsCheckbox, hint])
    })

    it('[P74-F02-zero-percent-offers-06] keeps a ticked box with the minimum message when the value is lowered, and blocks saving', () => {
      const { result } = openCharge('102.94')
      act(() => result.current.setField('hasOffer', 'true'))
      act(() => result.current.setField('value', '98.99'))

      act(() => result.current.submit())

      expect(result.current.offer.showsCheckbox).toBe(true)
      expect(result.current.offer.minimumError).toBe('0% offers on this card need a purchase of at least £99.00.')
      expect(createExpenseMock).not.toHaveBeenCalled()
    })

    it('asks for the end date when the box is ticked and the date is cleared', () => {
      const { result } = openCharge('102.94')
      act(() => result.current.setField('hasOffer', 'true'))
      act(() => result.current.setField('offerEndDate', ''))

      act(() => result.current.submit())

      expect(result.current.saveErrorFields.offerEndDate).toBe('Offer end date is required.')
      expect(createExpenseMock).not.toHaveBeenCalled()
    })

    it('shows the end-date message when the offer ends on the charge date', () => {
      const { result } = openCharge('102.94')
      act(() => result.current.setField('hasOffer', 'true'))
      act(() => result.current.setField('offerEndDate', '2026-10-04'))

      act(() => result.current.submit())

      expect(result.current.saveErrorFields.offerEndDate).toBe('The offer must end after the purchase date.')
      expect(createExpenseMock).not.toHaveBeenCalled()
    })

    it('[P74-F02-zero-percent-offers-08] offers no checkbox and no hint on an untracked card', () => {
      const { result } = openCharge('102.94', { id: 'card-baamex', name: 'BaAmex' })

      expect([result.current.offer.showsCheckbox, result.current.offer.hint]).toEqual([false, null])
    })

    it('[P74-F02-zero-percent-offers-08] offers no checkbox on a refund', () => {
      const { result } = paypalForm()
      act(() => result.current.showCreateRefundForm())
      act(() => result.current.setField('value', '102.94'))

      expect([result.current.offer.showsCheckbox, result.current.offer.hint]).toEqual([false, null])
    })

    it.each([
      [true, '2027-02-04'],
      [false, null],
    ])('sends the offer end date when ticked is %s', async (ticked, offerEndDate) => {
      createExpenseMock.mockResolvedValue(OFFER_CHARGE)
      const { result } = openCharge('102.94')
      act(() => result.current.setField('hasOffer', 'true'))
      if (!ticked) act(() => result.current.setField('hasOffer', 'false'))

      await act(async () => result.current.submit())

      expect(createExpenseMock).toHaveBeenCalledWith(expect.objectContaining({ offerEndDate }))
    })

    it('is clean again after ticking and unticking on a new charge', () => {
      const { result } = paypalForm()
      act(() => result.current.showCreateForm('card'))
      act(() => result.current.setField('value', '102.94'))
      act(() => result.current.setField('value', ''))
      act(() => result.current.setField('hasOffer', 'true'))

      act(() => result.current.setField('hasOffer', 'false'))

      expect([result.current.offer.endDate, result.current.isDirty]).toEqual(['', false])
    })

    it('keeps the checkbox, unticked, when it is unticked below the minimum', () => {
      const { result } = openCharge('102.94')
      act(() => result.current.setField('hasOffer', 'true'))
      act(() => result.current.setField('value', '50'))

      act(() => result.current.setField('hasOffer', 'false'))

      expect(result.current.offer).toMatchObject({ isTicked: false, showsCheckbox: true, hint: null, minimumError: null })
    })

    it('shows no minimum message while the value is empty', () => {
      const { result } = openCharge('102.94')
      act(() => result.current.setField('hasOffer', 'true'))

      act(() => result.current.setField('value', ''))

      expect(result.current.offer.minimumError).toBeNull()
    })

    it('opens an edited 0% charge ticked with its end date, not dirty', () => {
      const { result } = paypalForm()

      act(() => result.current.showEditForm(OFFER_CHARGE))

      expect(result.current.offer).toMatchObject({ isTicked: true, endDate: '2027-02-04', showsCheckbox: true })
      expect(result.current.isDirty).toBe(false)
    })

    it('saves a kept offer below a minimum raised since, while its value is unchanged', async () => {
      updateExpenseMock.mockResolvedValue(OFFER_CHARGE)
      const { result } = paypalForm({ ...PAYPAL, zeroPercentOffers: { minimumPurchase: 150, months: 4 } })
      act(() => result.current.showEditForm(OFFER_CHARGE))
      act(() => result.current.setField('description', 'Robert Dyas Ltd'))

      await act(async () => result.current.submit())

      expect(result.current.offer.minimumError).toBeNull()
      expect(updateExpenseMock).toHaveBeenCalledWith('e9', expect.objectContaining({ offerEndDate: '2027-02-04' }))
    })

    it('marks the form dirty when the offer is unticked, and sends no end date', async () => {
      updateExpenseMock.mockResolvedValue({ ...OFFER_CHARGE, offerEndDate: null })
      const { result } = paypalForm()
      act(() => result.current.showEditForm(OFFER_CHARGE))

      act(() => result.current.setField('hasOffer', 'false'))
      const dirty = result.current.isDirty
      await act(async () => result.current.submit())

      expect(dirty).toBe(true)
      expect(updateExpenseMock).toHaveBeenCalledWith('e9', expect.objectContaining({ offerEndDate: null }))
    })

    it("shows \"The charge couldn't be saved. Try again.\" when saving a charge fails without an error message", async () => {
      createExpenseMock.mockRejectedValue({ status: 500 })
      const { result } = openCharge('20')

      await act(async () => result.current.submit())

      expect(result.current.saveError).toBe("The charge couldn't be saved. Try again.")
    })
  })
})
