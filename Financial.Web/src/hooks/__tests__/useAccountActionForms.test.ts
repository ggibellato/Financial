import { act, renderHook, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AccountDetailDto, BankOption, CategoryDto, ExpenseDto, IncomeDto, IncomeSourceDto, PotOperationDto } from '../../api/types'
import { accountDetail, cardAccount, potsAccount } from '../../test/account'
import { REFUND, refundApplication } from '../../test/refundApplication'
import { accountTransactionRow } from '../../test/accountTransactionRow'
import { pinDate } from '../../test-utils/pinDate'
import type { AccountFormOptions } from '../useAccountFormOptions'
import { useAccountActionForms } from '../useAccountActionForms'
import { deferred, never } from '../../test-utils/deferred'

const {
  createExpenseMock,
  updateExpenseMock,
  getRefundApplicationMock,
  createIncomeMock,
  getMensaisBillsMock,
  getAccountsMock,
  updateSettlementEntryMock,
  getPayableStatementsMock,
  getAccountStatementsMock,
  getCardsInCreditMock,
  getPotsMock,
} = vi.hoisted(() => ({
  getPayableStatementsMock: vi.fn<FinancialApiClient['getPayableStatements']>(),
  getAccountStatementsMock: vi.fn<FinancialApiClient['getAccountStatements']>(),
  getCardsInCreditMock: vi.fn<FinancialApiClient['getCardsInCredit']>(),
  getPotsMock: vi.fn<FinancialApiClient['getPots']>(),
  updateSettlementEntryMock: vi.fn<FinancialApiClient['updateSettlementEntry']>(),
  createExpenseMock: vi.fn<FinancialApiClient['createExpense']>(),
  updateExpenseMock: vi.fn<FinancialApiClient['updateExpense']>(),
  getRefundApplicationMock: vi.fn<FinancialApiClient['getRefundApplication']>(),
  createIncomeMock: vi.fn<FinancialApiClient['createIncome']>(),
  getMensaisBillsMock: vi.fn<FinancialApiClient['getMensaisBills']>(),
  getAccountsMock: vi.fn<FinancialApiClient['getAccounts']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    updateSettlementEntry: updateSettlementEntryMock,
    createExpense: createExpenseMock,
    updateExpense: updateExpenseMock,
    getRefundApplication: getRefundApplicationMock,
    createIncome: createIncomeMock,
    getMensaisBills: getMensaisBillsMock,
    getAccounts: getAccountsMock,
    getPayableStatements: getPayableStatementsMock,
    getAccountStatements: getAccountStatementsMock,
    getCardsInCredit: getCardsInCreditMock,
    getPots: getPotsMock,
  } as Partial<FinancialApiClient>,
}))

const BARCLAYS = accountDetail({
  id: 'bank-barclays',
  name: 'Barclays',
  balance: 1250,
  allowedActions: ['AddExpense', 'AddIncome', 'TransferTo', 'TransferFrom', 'PayRecurringBill', 'Reconcile'],
})

const BANKS: BankOption[] = [
  { id: 'bank-barclays', name: 'Barclays', roundUpEnabled: false, isActive: true },
]
const CATEGORIES: CategoryDto[] = [
  { id: 'category-extras', name: 'Extras', active: true, isInvestment: false, isTithe: false, hasReferences: false },
]
const INCOME_SOURCES: IncomeSourceDto[] = [
  { id: 'source-salary', name: 'Salary', isActive: true, group: 'Salary', potsAccountId: 'p1', hasReferences: false },
]
const OPTIONS: AccountFormOptions = {
  banks: BANKS,
  categories: CATEGORIES,
  incomeSources: INCOME_SOURCES,
  destinations: [{ id: 'bank-chase', name: 'Chase', currency: 'GBP' }],
  sources: [],
}

const EXPENSE: ExpenseDto = {
  id: 'e1',
  date: '2026-10-05',
  description: 'Lidl',
  value: 42.5,
  categoryId: 'category-extras',
  categoryName: 'Extras',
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

const INCOME: IncomeDto = {
  id: 'i1',
  date: '2026-10-01',
  incomeSourceId: 'source-salary',
  incomeSourceName: 'Salary',
  grossValue: null,
  netValue: 2450,
  bankId: 'bank-barclays',
  bankName: 'Barclays',
  description: null,
  potsAccountId: null,
  hasLinkedDeposit: false,
  fundingLines: [],
}

const DEPOSIT_OPERATION: PotOperationDto = {
  operationId: 'op-1',
  kind: 'Deposit',
  potsAccountId: 'p1',
  date: '2026-10-05',
  description: 'Bonus',
  amount: 30,
  into: 'ActivePots',
  incomeId: null,
  creditCardId: null,
  statementYear: null,
  statementMonth: null,
  investmentWithdrawal: null,
  investmentWithdrawalBankId: null,
  investmentWithdrawalDate: null,
  roundUpAmount: null,
  potId: null,
  bankId: null,
  categoryId: null,
  fundingLines: [],
}

const EXPENSE_ROW = accountTransactionRow({ id: 'e1', kind: 'Expense', date: '2026-10-05', amount: -42.5, expense: EXPENSE })
const INCOME_ROW = accountTransactionRow({ id: 'i1', kind: 'Income', date: '2026-10-01', amount: 2450, income: INCOME })

interface HookProps {
  routeAccountId: string
  account: AccountDetailDto | null
}

const ENTRY_FORM_HTML = '<input name="date" /><input name="description" /><button>Save</button>'

function renderActionForms(openedAccount = BARCLAYS, formAreaHtml = ENTRY_FORM_HTML) {
  const onSaved = vi.fn<(message: string) => void>()
  const rendered = renderHook(
    ({ routeAccountId, account }: HookProps) => useAccountActionForms(routeAccountId, account, OPTIONS, { year: 2026, month: 10 }, onSaved),
    { initialProps: { routeAccountId: openedAccount.id, account: openedAccount } as HookProps },
  )
  const formArea = document.createElement('div')
  formArea.innerHTML = formAreaHtml
  document.body.appendChild(formArea)
  rendered.result.current.formAreaRef.current = formArea
  return { ...rendered, formArea, onSaved }
}

function openerButton(): HTMLButtonElement {
  const button = document.createElement('button')
  document.body.appendChild(button)
  return button
}

describe('useAccountActionForms', () => {
  beforeEach(() => {
    pinDate('2026-10-15T12:00:00+01:00')
    createExpenseMock.mockReset()
    createIncomeMock.mockReset()
    getMensaisBillsMock.mockReset()
    getMensaisBillsMock.mockResolvedValue([])
    getAccountsMock.mockReset().mockResolvedValue([potsAccount({ id: 'p1', name: 'Reserva' })])
    getPayableStatementsMock.mockReset().mockReturnValue(never())
    getAccountStatementsMock.mockReset().mockReturnValue(never())
    getCardsInCreditMock.mockReset().mockReturnValue(never())
    getPotsMock.mockReset().mockReturnValue(never())
    updateExpenseMock.mockReset()
    getRefundApplicationMock.mockReset().mockResolvedValue(refundApplication())
    sessionStorage.clear()
  })

  afterEach(() => {
    vi.useRealTimers()
    document.body.innerHTML = ''
  })

  it('locks the forms to the route account, matching its id case-insensitively', () => {
    const { result } = renderHook(() =>
      useAccountActionForms('BANK-BARCLAYS', BARCLAYS, OPTIONS, { year: 2026, month: 10 }, vi.fn()),
    )

    expect(result.current.isAccountCurrent).toBe(true)
    expect(result.current.lockedBank).toEqual({ id: 'bank-barclays', name: 'Barclays', currency: 'GBP' })
  })

  it('locks nothing while the loaded account is still the previous route account', () => {
    const { result } = renderHook(() => useAccountActionForms('bank-chase', BARCLAYS, OPTIONS, { year: 2026, month: 10 }, vi.fn()))

    expect(result.current.isAccountCurrent).toBe(false)
    expect(result.current.lockedBank).toBeUndefined()
  })

  it('locks nothing before the account has loaded', () => {
    const { result } = renderHook(() => useAccountActionForms('bank-barclays', null, OPTIONS, { year: 2026, month: 10 }, vi.fn()))

    expect(result.current.isAccountCurrent).toBe(false)
    expect(result.current.lockedBank).toBeUndefined()
  })

  it.each([
    ['AddExpense', (r: ReturnType<typeof useAccountActionForms>) => r.expenseForm.isOpen],
    ['AddIncome', (r: ReturnType<typeof useAccountActionForms>) => r.incomeForm.isIncomeFormOpen],
    ['TransferTo', (r: ReturnType<typeof useAccountActionForms>) => r.transferForm.isOpen && r.transferForm.direction === 'to'],
    ['TransferFrom', (r: ReturnType<typeof useAccountActionForms>) => r.transferForm.isOpen && r.transferForm.direction === 'from'],
    ['Reconcile', (r: ReturnType<typeof useAccountActionForms>) => r.adjustmentForm.isOpen],
    ['PayRecurringBill', (r: ReturnType<typeof useAccountActionForms>) => r.payBillForm.isOpen],
  ] as const)('opens the %s form as the active action and focuses its first field', (action, isOpen) => {
    const { result, formArea } = renderActionForms()

    act(() => result.current.openAction(action, openerButton()))

    expect(isOpen(result.current)).toBe(true)
    expect(result.current.activeAction).toBe(action)
    expect(document.activeElement).toBe(formArea.querySelector('input[name="date"]'))
  })

  describe('on a Settlement account', () => {
    const MAE = accountDetail({
      id: 'mae',
      name: 'Mãe',
      currency: 'BRL',
      templateName: 'Settlement',
      allowedActions: ['AddEntry', 'Settle'],
      currentBalances: [{ currency: 'BRL', balance: 10 }, { currency: 'GBP', balance: 2 }],
      otherParticipant: 'Mãe',
    })
    const ENTRY_ROW = accountTransactionRow({
      id: 's1',
      kind: 'SettlementEntry',
      date: '2026-10-05',
      amount: 80,
      settlement: { id: 's1', accountId: 'mae', date: '2026-10-05', description: 'Taxa', note: '', paidBy: 'You', currency: 'GBP', amount: 80, convertedCurrency: 'BRL', convertedValue: null, warning: null },
    })
    const renderSettlementForms = () => renderHook(() => useAccountActionForms('mae', MAE, OPTIONS, { year: 2026, month: 10 }, vi.fn()))

    it('opens Add entry as the active action', () => {
      const { result } = renderSettlementForms()

      act(() => result.current.openAction('AddEntry', openerButton()))

      expect(result.current.settlementEntryForm.isOpen).toBe(true)
      expect(result.current.activeAction).toBe('AddEntry')
    })

    it('opens the Settle form as the active action', () => {
      const { result } = renderSettlementForms()

      act(() => result.current.openAction('Settle', openerButton()))

      expect(result.current.settlementEntryForm.isSettling).toBe(true)
      expect(result.current.activeAction).toBe('Settle')
      expect(result.current.settlementEntryForm.isDirty).toBe(false)
    })

    it('prompts before leaving an edited Settle form', () => {
      const { result } = renderSettlementForms()
      act(() => result.current.openAction('Settle', openerButton()))
      act(() => result.current.settlementEntryForm.setField('amount', '1'))
      const change = vi.fn()

      act(() => result.current.guardChange(change))

      expect(result.current.discardPrompt.isPromptOpen).toBe(true)
      expect(change).not.toHaveBeenCalled()
    })

    it('opens an entry row for editing without an active action', () => {
      const { result } = renderSettlementForms()

      act(() => result.current.openRowEdit(ENTRY_ROW, openerButton()))

      expect(result.current.settlementEntryForm.isEditing).toBe(true)
      expect(result.current.settlementEntryForm.values.description).toBe('Taxa')
      expect(result.current.activeAction).toBeNull()
    })

    it('prompts before leaving a dirty entry, then closes it on discard', () => {
      const { result } = renderSettlementForms()
      act(() => result.current.openAction('AddEntry', openerButton()))
      act(() => result.current.settlementEntryForm.setField('description', 'Mercado'))
      const change = vi.fn()

      act(() => result.current.guardChange(change))
      expect(result.current.discardPrompt.isPromptOpen).toBe(true)
      expect(change).not.toHaveBeenCalled()

      act(() => result.current.discardPrompt.discard())
      expect(change).toHaveBeenCalledTimes(1)
      expect(result.current.settlementEntryForm.isOpen).toBe(false)
    })

    it('keeps an edit showing a warning open when its row left the viewed month', async () => {
      updateSettlementEntryMock.mockResolvedValue({ ...ENTRY_ROW.settlement!, warning: 'The BRL value rounds to 0.00, so it was left empty.' })
      const { result } = renderSettlementForms()
      act(() => result.current.openRowEdit(ENTRY_ROW, openerButton()))

      act(() => {
        result.current.settlementEntryForm.submit()
      })
      await waitFor(() => expect(result.current.settlementEntryForm.warning).not.toBeNull())
      act(() => result.current.closeFormOfRemovedRow([]))

      expect(result.current.settlementEntryForm.isOpen).toBe(true)
    })

    it('closes the edit when its row disappears after a refresh', () => {
      const { result } = renderSettlementForms()
      act(() => result.current.openRowEdit(ENTRY_ROW, openerButton()))

      act(() => result.current.closeFormOfRemovedRow([]))

      expect(result.current.settlementEntryForm.isOpen).toBe(false)
    })
  })

  it('[AC P71-F01-shared-cashflow-form-date-01] opens Add income on the date the last expense was saved with', async () => {
    createExpenseMock.mockResolvedValue(EXPENSE)
    const { result } = renderActionForms()
    act(() => result.current.openAction('AddExpense', openerButton()))
    act(() => result.current.expenseForm.setField('description', 'Lidl'))
    act(() => result.current.expenseForm.setField('value', '42.5'))
    act(() => result.current.expenseForm.setField('categoryId', 'category-extras'))
    act(() => result.current.expenseForm.setField('date', '2026-10-03'))
    await act(async () => result.current.expenseForm.submit())
    await waitFor(() => expect(createExpenseMock).toHaveBeenCalledWith(expect.objectContaining({ date: '2026-10-03' })))

    act(() => result.current.openAction('AddIncome', openerButton()))

    expect(result.current.incomeForm.incomeDate).toBe('2026-10-03')
  })

  it('[AC P71-F03-remembered-cashflow-month-07] [AC P71-CF-cross-feature-01] leaves the remembered month and the Investment date alone when an expense dated in another month is saved', async () => {
    sessionStorage.setItem('financial.cashflow.month', '2026-10')
    sessionStorage.setItem('financial.createFormDefault.investment.date', '2026-08-01')
    createExpenseMock.mockResolvedValue(EXPENSE)
    const { result } = renderActionForms()
    act(() => result.current.openAction('AddExpense', openerButton()))
    act(() => result.current.expenseForm.setField('description', 'Lidl'))
    act(() => result.current.expenseForm.setField('value', '42.5'))
    act(() => result.current.expenseForm.setField('categoryId', 'category-extras'))
    act(() => result.current.expenseForm.setField('date', '2026-09-03'))

    await act(async () => result.current.expenseForm.submit())

    await waitFor(() => expect(createExpenseMock).toHaveBeenCalledWith(expect.objectContaining({ date: '2026-09-03' })))
    expect(sessionStorage.getItem('financial.cashflow.month')).toBe('2026-10')
    expect(sessionStorage.getItem('financial.createFormDefault.investment.date')).toBe('2026-08-01')
  })

  it('closes the open form when another action is opened', () => {
    const { result } = renderActionForms()
    act(() => result.current.openAction('AddExpense', openerButton()))

    act(() => result.current.openAction('AddIncome', openerButton()))

    expect(result.current.expenseForm.isOpen).toBe(false)
    expect(result.current.incomeForm.isIncomeFormOpen).toBe(true)
    expect(result.current.activeAction).toBe('AddIncome')
  })

  it('closes the form and returns focus to its button when the active action is opened again', () => {
    const { result } = renderActionForms()
    const button = openerButton()
    act(() => result.current.openAction('AddExpense', button))

    act(() => result.current.openAction('AddExpense', button))

    expect(result.current.expenseForm.isOpen).toBe(false)
    expect(result.current.activeAction).toBeNull()
    expect(document.activeElement).toBe(button)
  })

  it('asks before discarding unsaved changes and opens the next action only once discarded', () => {
    const { result } = renderActionForms()
    act(() => result.current.openAction('AddExpense', openerButton()))
    act(() => result.current.expenseForm.setField('description', 'Tesco'))

    act(() => result.current.openAction('AddIncome', openerButton()))

    expect(result.current.discardPrompt.isPromptOpen).toBe(true)
    expect(result.current.expenseForm.isOpen).toBe(true)
    expect(result.current.incomeForm.isIncomeFormOpen).toBe(false)

    act(() => result.current.discardPrompt.discard())

    expect(result.current.expenseForm.isOpen).toBe(false)
    expect(result.current.incomeForm.isIncomeFormOpen).toBe(true)
  })

  it('keeps the edited form when the discard prompt is answered with keep editing', () => {
    const { result } = renderActionForms()
    act(() => result.current.openAction('AddExpense', openerButton()))
    act(() => result.current.expenseForm.setField('description', 'Tesco'))
    act(() => result.current.openAction('AddIncome', openerButton()))

    act(() => result.current.discardPrompt.keepEditing())

    expect(result.current.discardPrompt.isPromptOpen).toBe(false)
    expect(result.current.expenseForm.description).toBe('Tesco')
    expect(result.current.incomeForm.isIncomeFormOpen).toBe(false)
  })

  it('closes every form when the route moves to another account', () => {
    const { result, rerender } = renderActionForms()
    act(() => result.current.openAction('AddExpense', openerButton()))

    rerender({ routeAccountId: 'bank-chase', account: BARCLAYS })

    expect(result.current.expenseForm.isOpen).toBe(false)
    expect(result.current.activeAction).toBeNull()
  })

  it('opens a row edit without making it a create action', () => {
    const { result } = renderActionForms()

    act(() => result.current.openRowEdit(EXPENSE_ROW, openerButton()))

    expect(result.current.expenseForm.isOpen).toBe(true)
    expect(result.current.expenseForm.isEditing).toBe(true)
    expect(result.current.expenseForm.description).toBe('Lidl')
    expect(result.current.activeAction).toBeNull()
  })

  it('opens the income form for an income row', () => {
    const { result } = renderActionForms()

    act(() => result.current.openRowEdit(INCOME_ROW, openerButton()))

    expect(result.current.incomeForm.isIncomeEditing).toBe(true)
    expect(result.current.expenseForm.isOpen).toBe(false)
  })

  it('closes the forms of the edited row only', () => {
    const { result } = renderActionForms()
    act(() => result.current.openRowEdit(EXPENSE_ROW, openerButton()))

    act(() => result.current.closeFormsOf(INCOME_ROW))
    expect(result.current.expenseForm.isOpen).toBe(true)

    act(() => result.current.closeFormsOf(EXPENSE_ROW))
    expect(result.current.expenseForm.isOpen).toBe(false)
  })

  it('closes the forms before running a guarded change', () => {
    const { result } = renderActionForms()
    const change = vi.fn(() => expect(result.current.expenseForm.isOpen).toBe(true))
    act(() => result.current.openAction('AddExpense', openerButton()))

    act(() => result.current.guardChange(change))

    expect(change).toHaveBeenCalledOnce()
    expect(result.current.expenseForm.isOpen).toBe(false)
  })

  it('returns focus to the opening button when the active form is closed', () => {
    const { result } = renderActionForms()
    const button = openerButton()
    act(() => result.current.openAction('Reconcile', button))

    act(() => result.current.closeActiveForm())

    expect(result.current.adjustmentForm.isOpen).toBe(false)
    expect(document.activeElement).toBe(button)
  })

  it('announces a saved expense and moves focus to the description for the next entry', async () => {
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e2' })
    const { result, formArea, onSaved } = renderActionForms()
    act(() => result.current.openAction('AddExpense', openerButton()))
    act(() => result.current.expenseForm.setField('date', '2026-10-14'))
    act(() => result.current.expenseForm.setField('description', 'Tesco'))
    act(() => result.current.expenseForm.setField('value', '42.10'))
    act(() => result.current.expenseForm.setField('categoryId', 'category-extras'))

    await act(() => result.current.expenseForm.submit())

    expect(onSaved).toHaveBeenCalledWith('Expense added')
    expect(result.current.expenseForm.isOpen).toBe(true)
    expect(document.activeElement).toBe(formArea.querySelector('input[name="description"]'))
  })

  it.each([
    ['p1', 'Income added and split to Reserva'],
    [null, 'Income added'],
  ])('announces a saved income whose Pots account is %s', async (potsAccountId, message) => {
    createIncomeMock.mockResolvedValue({ ...INCOME, id: 'i2', potsAccountId })
    const { result, onSaved } = renderActionForms()
    await waitFor(() => expect(result.current.incomeForm.potsAccountsStatus).toBe('ready'))
    act(() => result.current.openAction('AddIncome', openerButton()))
    act(() => result.current.incomeForm.setIncomeField('date', '2026-10-14'))
    act(() => result.current.incomeForm.setIncomeField('netValue', '2450'))

    await act(async () => {
      result.current.incomeForm.submitIncome()
    })

    expect(onSaved).toHaveBeenCalledWith(message)
  })

  it.each(['PayRecurringBill', 'PayCardStatement', 'ReceiveCardCredit'] as const)(
    'closes the %s form when another action is opened',
    (action) => {
      const { result } = renderActionForms()
      act(() => result.current.openAction(action, openerButton()))
      const openedAs = result.current.activeAction

      act(() => result.current.openAction('AddExpense', openerButton()))

      expect(openedAs).toBe(action)
      expect([result.current.payBillForm.isOpen, result.current.payStatementForm.isOpen, result.current.creditRefundForm.isOpen]).toEqual([false, false, false])
    },
  )

  it('names a credit refund on a card account as a refund to a bank', () => {
    const card: AccountDetailDto = { ...BARCLAYS, id: 'card-amex', name: 'Amex', templateName: 'CreditCard', hasStatements: true }
    const { result } = renderHook(() => useAccountActionForms('card-amex', card, OPTIONS, { year: 2026, month: 10 }, vi.fn()))

    act(() => result.current.openAction('RefundCreditToBank', openerButton()))

    expect(result.current.activeAction).toBe('RefundCreditToBank')
  })

  it.each([true, false])('tells the charge form whether the card tracks pending charges (%s)', (tracksPendingCharges) => {
    const card: AccountDetailDto = { ...BARCLAYS, id: 'card-amex', name: 'BA Amex', templateName: 'CreditCard', hasStatements: true }
    const accounts = [cardAccount({ id: 'card-amex', name: 'BA Amex', tracksPendingCharges })]
    const { result } = renderHook(() =>
      useAccountActionForms('card-amex', card, OPTIONS, { year: 2026, month: 10 }, vi.fn(), undefined, { accounts, hasPots: false }),
    )

    expect(result.current.lockedCard?.tracksPendingCharges).toBe(tracksPendingCharges)
  })

  it.each([
    [true, { minimumPurchase: 99, months: 4 }],
    [false, null],
  ])('gives the locked card its 0% offer terms when tracking is %s', (tracks, expected) => {
    const card: AccountDetailDto = { ...BARCLAYS, id: 'card-paypal', name: 'PayPal Credit', templateName: 'CreditCard', hasStatements: true }
    const accounts = [
      cardAccount({
        id: 'card-paypal',
        name: 'PayPal Credit',
        tracksZeroPercentOffers: tracks,
        zeroPercentOfferMinimumPurchase: tracks ? 99 : null,
        zeroPercentOfferMonths: tracks ? 4 : null,
      }),
    ]

    const { result } = renderHook(() =>
      useAccountActionForms('card-paypal', card, OPTIONS, { year: 2026, month: 10 }, vi.fn(), undefined, { accounts, hasPots: false }),
    )

    expect(result.current.lockedCard?.zeroPercentOffers).toEqual(expected)
  })

  describe('recorded card payments', () => {
    const PAYPAL: AccountDetailDto = { ...BARCLAYS, id: 'card-paypal', name: 'PayPal Credit', templateName: 'CreditCard', hasStatements: true }
    const PAYMENT_ROW = accountTransactionRow({
      id: 'pay1',
      kind: 'CardPartPayment',
      date: '2026-10-10',
      amount: 78.01,
      transfer: {
        id: 'pay1', date: '2026-10-10', sourceAccountId: 'bank-barclays', sourceAccountName: 'Barclays', sourceCurrency: 'GBP',
        destinationAccountId: 'card-paypal', destinationAccountName: 'PayPal Credit', destinationCurrency: 'GBP', amount: 78.01, destinationAmount: 78.01, note: null,
      },
    })
    const renderOn = (account: AccountDetailDto) =>
      renderHook(() => useAccountActionForms(account.id, account, OPTIONS, { year: 2026, month: 10 }, vi.fn()))

    it('opens Record payment as the active action, asks before leaving it changed, then closes it', () => {
      const { result } = renderOn(PAYPAL)
      act(() => result.current.openAction('RecordCardPayment', openerButton()))
      expect(result.current.activeAction).toBe('RecordCardPayment')
      act(() => result.current.recordPaymentForm.setField('amount', '5'))

      act(() => result.current.openAction('AddCharge', openerButton()))
      expect(result.current.discardPrompt.isPromptOpen).toBe(true)
      act(() => result.current.discardPrompt.discard())

      expect(result.current.recordPaymentForm.isOpen).toBe(false)
      expect(result.current.activeAction).toBe('AddCharge')
    })

    it.each([
      ['the card', PAYPAL],
      ['the bank', BARCLAYS],
    ])('edits a recorded payment from %s in the payment form, not the transfer form', (_, account) => {
      const { result } = renderOn(account)

      act(() => result.current.openRowEdit(PAYMENT_ROW, openerButton()))

      expect(result.current.recordPaymentForm.isEditing).toBe(true)
      expect(result.current.transferForm.isOpen).toBe(false)
      expect(result.current.activeAction).toBeNull()

      act(() => result.current.closeFormsOf(PAYMENT_ROW))
      expect(result.current.recordPaymentForm.isOpen).toBe(false)
    })
  })

  describe('applying a refund', () => {
    const PAYPAL: AccountDetailDto = { ...BARCLAYS, id: 'card-paypal', name: 'PayPal Credit', templateName: 'CreditCard', hasStatements: true, tracksPartPayments: true }
    const REFUND_ROW = accountTransactionRow({ id: 'r1', kind: 'CardRefund', date: REFUND.date, amount: 80, expense: REFUND })

    function renderCard(account = PAYPAL) {
      const rendered = renderActionForms(account, '<h2 tabindex="-1">Apply refund</h2><input name="description" />')
      return { ...rendered, heading: rendered.formArea.querySelector('h2') }
    }

    async function saveNewRefund(result: ReturnType<typeof renderCard>['result'], button = openerButton()) {
      act(() => result.current.openAction('AddRefund', button))
      act(() => result.current.expenseForm.setField('description', 'Wayfair'))
      act(() => result.current.expenseForm.setField('value', '80'))
      await act(async () => result.current.expenseForm.submit())
    }

    async function saveEditedRefund(result: ReturnType<typeof renderCard>['result'], field: 'value' | 'description', value: string) {
      act(() => result.current.openRowEdit({ ...REFUND_ROW, expense: { ...REFUND, date: '2026-10-10' } }, openerButton()))
      act(() => result.current.expenseForm.setField(field, value))
      await act(async () => result.current.expenseForm.submit())
    }

    it('[AC P74-F05-refund-applications-01] opens Apply refund after a new refund is saved, with focus on its heading and then back on New refund', async () => {
      createExpenseMock.mockResolvedValue(REFUND)
      const { result, onSaved, heading } = renderCard()
      const button = openerButton()

      await saveNewRefund(result, button)

      expect(onSaved.mock.calls).toEqual([['Refund added']])
      expect(result.current.refundApplication.refundId).toBe('r1')
      expect(result.current.expenseForm.isOpen).toBe(false)
      expect(document.activeElement).toBe(heading)
      act(() => result.current.closeActiveForm())
      expect(result.current.refundApplication.isOpen).toBe(false)
      expect(document.activeElement).toBe(button)
    })

    it.each([
      ['a tracked', 'r1', PAYPAL],
      ['an untracked', null, { ...PAYPAL, tracksPartPayments: false }],
    ])('after a new charge typed as a negative amount on %s card, opens Apply refund for: %s', async (_, openedRefundId, card) => {
      createExpenseMock.mockResolvedValue(REFUND)
      const { result } = renderCard(card)
      act(() => result.current.openAction('AddCharge', openerButton()))
      act(() => result.current.expenseForm.setField('description', 'Wayfair'))
      act(() => result.current.expenseForm.setField('value', '-80'))

      await act(async () => result.current.expenseForm.submit())

      expect(result.current.refundApplication.refundId).toBe(openedRefundId)
      expect(result.current.expenseForm.isOpen).toBe(openedRefundId === null)
    })

    it('opens Apply refund after a charge is edited to a negative amount', async () => {
      updateExpenseMock.mockResolvedValue(REFUND)
      const { result } = renderCard()
      act(() => result.current.openRowEdit({ ...REFUND_ROW, kind: 'CardCharge', expense: { ...REFUND, value: 80 } }, openerButton()))
      act(() => result.current.expenseForm.setField('value', '-80'))

      await act(async () => result.current.expenseForm.submit())

      expect(result.current.refundApplication.refundId).toBe('r1')
    })

    it.each([
      ['value', '90', 'r1'],
      ['description', 'Wayfair sofa', null],
    ] as const)('[AC P74-F05-refund-applications-12] opens Apply refund after the %s is changed to %s: %s', async (field, value, openedRefundId) => {
      updateExpenseMock.mockResolvedValue(REFUND)
      const { result } = renderCard()

      await saveEditedRefund(result, field, value)

      expect(result.current.refundApplication.refundId).toBe(openedRefundId)
    })

    it('[AC P74-F05-refund-applications-08] does not open Apply refund on an untracked card', async () => {
      createExpenseMock.mockResolvedValue(REFUND)
      const { result } = renderCard({ ...PAYPAL, tracksPartPayments: false })

      await saveNewRefund(result)

      expect(result.current.refundApplication.isOpen).toBe(false)
      expect(result.current.expenseForm.isOpen).toBe(true)
    })

    it('does not open Apply refund when the screen has moved to another account before the save ends', async () => {
      const saving = deferred<ExpenseDto>()
      createExpenseMock.mockReturnValue(saving.promise)
      const { result, rerender } = renderCard()
      await saveNewRefund(result)
      rerender({ routeAccountId: 'bank-chase', account: PAYPAL })

      await act(async () => saving.resolve(REFUND))

      expect(result.current.refundApplication.isOpen).toBe(false)
    })

    it('opens from its row, asks before leaving a changed panel, and closes with the route', async () => {
      const { result, rerender } = renderCard()
      act(() => result.current.openRowRefund(REFUND_ROW, openerButton()))
      await waitFor(() => expect(result.current.refundApplication.rows).toHaveLength(3))
      act(() => result.current.refundApplication.setAmount('credit', '5'))

      act(() => result.current.openAction('AddCharge', openerButton()))
      expect(result.current.discardPrompt.isPromptOpen).toBe(true)
      act(() => result.current.discardPrompt.keepEditing())
      expect(result.current.refundApplication.isOpen).toBe(true)

      rerender({ routeAccountId: 'bank-chase', account: PAYPAL })
      expect(result.current.refundApplication.isOpen).toBe(false)
    })

    it('stays open after a save when the refund is not among the viewed rows, and closes when that refund is deleted', async () => {
      createExpenseMock.mockResolvedValue(REFUND)
      const { result } = renderCard()
      await saveNewRefund(result)

      act(() => result.current.closeFormOfRemovedRow([]))
      expect(result.current.refundApplication.isOpen).toBe(true)
      act(() => result.current.closeFormsOf(REFUND_ROW))

      expect(result.current.refundApplication.isOpen).toBe(false)
    })

    it('closes a panel opened from a row that is gone after a refresh', () => {
      const { result } = renderCard()
      act(() => result.current.openRowRefund(REFUND_ROW, openerButton()))

      act(() => result.current.closeFormOfRemovedRow([]))

      expect(result.current.refundApplication.isOpen).toBe(false)
    })
  })

  it('closes a move form when an action is opened', () => {
    const { result } = renderActionForms()
    act(() => result.current.openRowMove(EXPENSE_ROW, openerButton()))
    const moveOpened = result.current.moveForm.isOpen

    act(() => result.current.openAction('AddIncome', openerButton()))

    expect(moveOpened).toBe(true)
    expect(result.current.moveForm.isOpen).toBe(false)
  })

  it('closes an open action before editing or moving a row', () => {
    const { result } = renderActionForms()
    act(() => result.current.openAction('AddIncome', openerButton()))
    act(() => result.current.openRowEdit(EXPENSE_ROW, openerButton()))
    const incomeOpenAfterEdit = result.current.incomeForm.isIncomeFormOpen
    act(() => result.current.openAction('Reconcile', openerButton()))

    act(() => result.current.openRowMove(EXPENSE_ROW, openerButton()))

    expect(incomeOpenAfterEdit).toBe(false)
    expect(result.current.adjustmentForm.isOpen).toBe(false)
    expect(result.current.moveForm.isOpen).toBe(true)
  })

  it('keeps a create action open when the row edited before it is closed', () => {
    const { result } = renderActionForms()
    act(() => result.current.openRowEdit(EXPENSE_ROW, openerButton()))
    act(() => result.current.openAction('AddIncome', openerButton()))

    act(() => result.current.closeFormsOf(EXPENSE_ROW))

    expect(result.current.incomeForm.isIncomeFormOpen).toBe(true)
  })

  it('closes the moved row\'s form, but not after another row is closed', () => {
    const { result } = renderActionForms()
    act(() => result.current.openRowMove(EXPENSE_ROW, openerButton()))

    act(() => result.current.closeFormsOf(INCOME_ROW))
    const stillOpen = result.current.moveForm.isOpen
    act(() => result.current.closeFormsOf(EXPENSE_ROW))

    expect(stillOpen).toBe(true)
    expect(result.current.moveForm.isOpen).toBe(false)
  })

  it('closes an open action before opening an operation, and keeps the operation open when rows are refreshed', () => {
    const { result } = renderActionForms()
    act(() => result.current.openAction('AddExpense', openerButton()))

    act(() => result.current.openOperation({ operation: DEPOSIT_OPERATION, income: null }))
    act(() => result.current.closeFormOfRemovedRow([]))

    expect(result.current.expenseForm.isOpen).toBe(false)
    expect(result.current.depositForm.isEditing).toBe(true)
  })

  it('focuses the open operation instead of leaving it when that same operation is followed', () => {
    const { result, formArea } = renderActionForms()
    act(() => result.current.openOperation({ operation: DEPOSIT_OPERATION, income: null }))
    const navigate = vi.fn()
    const opener = openerButton()
    opener.focus()

    act(() => result.current.followOperation(DEPOSIT_OPERATION.operationId, opener, navigate))

    expect(navigate).not.toHaveBeenCalled()
    expect(document.activeElement).toBe(formArea.querySelector('input[name="date"]'))
  })

  it('closes the open operation and navigates when a different operation is followed', () => {
    const { result } = renderActionForms()
    act(() => result.current.openOperation({ operation: DEPOSIT_OPERATION, income: null }))
    const navigate = vi.fn()

    act(() => result.current.followOperation('another-operation', openerButton(), navigate))

    expect(navigate).toHaveBeenCalledOnce()
    expect(result.current.depositForm.isOpen).toBe(false)
  })

  it('navigates when an operation is followed while no operation is open', () => {
    const { result } = renderActionForms()
    const navigate = vi.fn()

    act(() => result.current.followOperation(DEPOSIT_OPERATION.operationId, openerButton(), navigate))

    expect(navigate).toHaveBeenCalledOnce()
  })

  it('closes an edited row\'s form when the refreshed rows no longer hold it', () => {
    const { result } = renderActionForms()
    act(() => result.current.openRowEdit(EXPENSE_ROW, openerButton()))

    act(() => result.current.closeFormOfRemovedRow([INCOME_ROW]))

    expect(result.current.expenseForm.isOpen).toBe(false)
  })

  it('moves focus to the form again when a row being edited is moved instead', () => {
    const { result, formArea } = renderActionForms()
    act(() => result.current.openRowEdit(EXPENSE_ROW, openerButton()))
    const elsewhere = openerButton()
    elsewhere.focus()

    act(() => result.current.openRowMove(EXPENSE_ROW, openerButton()))

    expect(document.activeElement).toBe(formArea.querySelector('input[name="date"]'))
  })

  it('returns focus to the opener when the form closes with focus on the page body', () => {
    const { result } = renderActionForms()
    const opener = openerButton()
    act(() => result.current.openRowEdit(EXPENSE_ROW, opener))
    ;(document.activeElement as HTMLElement).blur()

    act(() => result.current.closeFormsOf(EXPENSE_ROW))

    expect(document.activeElement).toBe(opener)
  })

  it('leaves focus where it is when the form closes with focus elsewhere', () => {
    const { result } = renderActionForms()
    act(() => result.current.openRowEdit(EXPENSE_ROW, openerButton()))
    const elsewhere = openerButton()
    elsewhere.focus()

    act(() => result.current.closeFormsOf(EXPENSE_ROW))

    expect(document.activeElement).toBe(elsewhere)
  })

  it('moves focus to the next entry once only after a save', async () => {
    createExpenseMock.mockResolvedValue({ ...EXPENSE, id: 'e2' })
    const { result, rerender, formArea } = renderActionForms()
    act(() => result.current.openAction('AddExpense', openerButton()))
    act(() => result.current.expenseForm.setField('date', '2026-10-14'))
    act(() => result.current.expenseForm.setField('description', 'Tesco'))
    act(() => result.current.expenseForm.setField('value', '42.10'))
    act(() => result.current.expenseForm.setField('categoryId', 'category-extras'))
    await act(() => result.current.expenseForm.submit())
    const focusedAfterSave = document.activeElement
    const elsewhere = openerButton()
    elsewhere.focus()

    rerender({ routeAccountId: 'bank-barclays', account: BARCLAYS })

    expect(focusedAfterSave).toBe(formArea.querySelector('input[name="description"]'))

    expect(document.activeElement).toBe(elsewhere)
  })

  it('treats an account that has not loaded yet as not a card', () => {
    const { result } = renderHook(() => useAccountActionForms('bank-barclays', null, OPTIONS, { year: 2026, month: 10 }, vi.fn()))

    act(() => result.current.openAction('AddExpense', openerButton()))

    expect(result.current.activeAction).toBe('AddExpense')
  })

  it('moves focus to the form again when a pots account deposit switches to an income deposit', () => {
    const potsAccounts = [potsAccount({ id: 'p1', name: 'Reserva' })]
    const { result } = renderHook(() =>
      useAccountActionForms('bank-barclays', BARCLAYS, OPTIONS, { year: 2026, month: 10 }, vi.fn(), undefined, { accounts: potsAccounts, hasPots: true }),
    )
    const formArea = document.createElement('div')
    formArea.innerHTML = '<input name="date" /><input name="description" /><button>Save</button>'
    document.body.appendChild(formArea)
    result.current.formAreaRef.current = formArea
    act(() => result.current.openAction('Deposit', openerButton()))
    const elsewhere = openerButton()
    elsewhere.focus()

    act(() => result.current.openDepositFromIncome())

    expect(result.current.activeAction).toBe('Deposit')
    expect(document.activeElement).toBe(formArea.querySelector('input[name="date"]'))
  })
})
