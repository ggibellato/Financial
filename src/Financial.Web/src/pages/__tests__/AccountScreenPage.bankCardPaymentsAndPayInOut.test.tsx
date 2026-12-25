import {
  resetAccountScreenMocks,
  BARCLAYS_ID,
  AMEX_ID,
  ACCOUNTS,
  TRANSACTIONS,
  CATEGORIES,
  BANK_ACTIONS,
  VISA_ID,
  CARD_PAYMENT_EDIT,
  CARD_PAYMENT_DELETE,
  CARD_PAYMENT_ROW,
  withActions,
  renderScreen,
  findDialog,
  enabledButton,
  rowOf,
  dialogButton,
  scrollIntoView,
  operationForm,
  getAccountsMock,
  getAccountMock,
  getAccountTransactionsMock,
  getCategoriesMock,
  createExpenseMock,
  updateExpenseMock,
  deleteCardCreditRefundMock,
  deleteBalanceAdjustmentMock,
  markCardStatementPaidMock,
  getPayableStatementsMock,
  createExternalPaymentMock,
  updateExternalPaymentMock,
  deleteExternalPaymentMock,
} from '../../test/accountScreenPageHarness'
import { screen, waitFor, within } from '../../test/renderWithFluent'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it } from 'vitest'
import { ApiError } from '../../api/apiError'
import type { AccountTransactionDto, CategoryDto, ExpenseDto, ExternalPaymentDto } from '../../api/types'
import { accountTransactionRow } from '../../test/accountTransactionRow'
import { accountDetail, savingsAccount } from '../../test/account'
import { category } from '../../test/category'
import { chooseCategory } from '../../test-utils/categoryCombobox'

beforeEach(resetAccountScreenMocks)

describe('AccountScreenPage bank side card payments', () => {
  beforeEach(() => {
    withActions(BANK_ACTIONS)
  })

  async function openBank() {
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
    await screen.findByRole('heading', { level: 1, name: 'Barclays' })
    await waitFor(() => expect(screen.getByRole('button', { name: 'Pay card statement' })).toBeEnabled())
  }

  function payForm() {
    return screen.getByRole('heading', { name: 'Pay card statement' }).closest('form') as HTMLElement
  }

  it('reloads an open Pay card statement form after a credit refund is deleted, because its amounts can change', async () => {
    const user = userEvent.setup()
    deleteCardCreditRefundMock.mockResolvedValue(undefined)
    getAccountTransactionsMock.mockResolvedValue([
      accountTransactionRow({ id: 'cr1', kind: 'CardCreditRefund', date: '2026-10-15', description: 'BA Amex credit refund', counterpart: 'BA Amex', amount: 35, canEdit: false, transfer: { id: 'cr1' } as AccountTransactionDto['transfer'] }),
    ])
    await openBank()
    await user.click(screen.getByRole('button', { name: 'Pay card statement' }))
    await waitFor(() => expect(getPayableStatementsMock).toHaveBeenCalledTimes(1))

    await user.click(await screen.findByRole('button', { name: /^Delete credit refund\b/ }))
    const dialog = await findDialog('Delete credit refund')
    await user.click(within(dialog).getByText('Delete', { selector: 'button' }))

    await waitFor(() => expect(getPayableStatementsMock).toHaveBeenCalledTimes(2))
    expect(payForm()).toBeInTheDocument()
  })

  it('keeps an open Pay card statement form as it is when another kind of row is deleted', async () => {
    const user = userEvent.setup()
    getAccountTransactionsMock.mockResolvedValue([
      accountTransactionRow({ id: 'a1', kind: 'Adjustment', date: '2026-10-01', description: 'Bank fee', amount: -1.5, canEdit: true, adjustment: { id: 'a1', bankId: BARCLAYS_ID } as AccountTransactionDto['adjustment'] }),
    ])
    await openBank()
    await user.click(screen.getByRole('button', { name: 'Pay card statement' }))
    const card = await screen.findByRole('combobox', { name: /^Card/ })
    await waitFor(() => expect(within(card).getAllByRole('option')).toHaveLength(3))
    await user.selectOptions(card, AMEX_ID)
    getAccountTransactionsMock.mockResolvedValue([])

    await user.click(screen.getByRole('button', { name: /^Delete balance adjustment\b/ }))
    await user.click(await dialogButton('Delete balance adjustment', 'Delete'))

    await waitFor(() => expect(deleteBalanceAdjustmentMock).toHaveBeenCalledWith(BARCLAYS_ID, 'a1'))
    expect(await screen.findByText('No transactions in October 2026.')).toBeInTheDocument()
    expect(getPayableStatementsMock).toHaveBeenCalledTimes(1)
    expect(screen.getByRole('combobox', { name: /^Card/ })).toHaveValue(AMEX_ID)
  })

  it('[AC P60-F08-statement-payment-and-card-screen-04] Pay card statement chooses a card and statement and pays it with this bank', async () => {
    const user = userEvent.setup()
    markCardStatementPaidMock.mockResolvedValue({
      id: 's-oct',
      creditCardId: AMEX_ID,
      creditCardName: 'BA Amex',
      year: 2026,
      month: 10,
      isPaid: true, settledOn: null,
      outstandingTotal: 0,
      accumulatedOutstandingTotal: 12,
    })
    await openBank()
    getAccountMock.mockClear()
    const action = screen.getByRole('button', { name: 'Pay card statement' })

    await user.click(action)
    const card = await screen.findByRole('combobox', { name: /^Card/ })
    await waitFor(() => expect(card).toHaveFocus())
    await waitFor(() => expect(within(card).getAllByRole('option').map((option) => option.textContent)).toEqual(['Select a card', 'BA Amex', 'Platinum Visa 6007']))
    expect(within(payForm()).getByText('Barclays')).toBeInTheDocument()
    await user.selectOptions(card, AMEX_ID)
    const statement = screen.getByRole('combobox', { name: /^Statement/ })
    expect(within(statement).getAllByRole('option').map((option) => option.textContent)).toEqual([
      'Select a statement',
      'October 2026 · £210.45',
      'November 2026 · £12.00',
    ])
    await user.selectOptions(statement, 's-oct')
    expect(screen.getByLabelText(/^Amount/)).toHaveValue('£210.45')
    expect(screen.getByLabelText(/^Date/)).toHaveValue('2026-10-15')
    await user.click(within(payForm()).getByRole('button', { name: 'Pay card statement' }))

    await waitFor(() => expect(markCardStatementPaidMock).toHaveBeenCalledWith('s-oct', { paymentSourceBankId: BARCLAYS_ID, date: '2026-10-15' }))
    expect(await screen.findByText('Statement paid')).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Pay card statement' })).not.toBeInTheDocument()
    await waitFor(() => expect(getAccountMock).toHaveBeenCalledWith(BARCLAYS_ID, 2026, 10))
    await waitFor(() => expect(action).toHaveFocus())
  })

  it('selects the only statement of a card, and an empty submit focuses the first missing field', async () => {
    const user = userEvent.setup()
    await openBank()

    await user.click(screen.getByRole('button', { name: 'Pay card statement' }))
    const card = await screen.findByRole('combobox', { name: /^Card/ })
    await waitFor(() => expect(within(card).getAllByRole('option')).toHaveLength(3))
    await user.click(within(payForm()).getByRole('button', { name: 'Pay card statement' }))

    expect(await screen.findByText('Select a card.')).toBeInTheDocument()
    expect(screen.getByText('Select a statement.')).toBeInTheDocument()
    expect(card).toHaveFocus()
    await user.selectOptions(card, VISA_ID)
    expect(screen.getByRole('combobox', { name: /^Statement/ })).toHaveValue('v-oct')
    expect(screen.getByLabelText(/^Amount/)).toHaveValue('£80.00')
    expect(markCardStatementPaidMock).not.toHaveBeenCalled()
  })

  it('keeps the form with the server message and reloads the statements when the payment is refused', async () => {
    const user = userEvent.setup()
    markCardStatementPaidMock.mockRejectedValue(new ApiError('This statement is already paid.', 409))
    await openBank()

    await user.click(screen.getByRole('button', { name: 'Pay card statement' }))
    const card = await screen.findByRole('combobox', { name: /^Card/ })
    await waitFor(() => expect(within(card).getAllByRole('option')).toHaveLength(3))
    await user.selectOptions(card, VISA_ID)
    getPayableStatementsMock.mockClear()
    await user.click(within(payForm()).getByRole('button', { name: 'Pay card statement' }))

    expect(await within(payForm()).findByText('This statement is already paid.')).toBeInTheDocument()
    await waitFor(() => expect(getPayableStatementsMock).toHaveBeenCalledTimes(1))
  })

  it('says when no statement is waiting and offers Try again when the list fails to load', async () => {
    const user = userEvent.setup()
    getPayableStatementsMock.mockRejectedValueOnce(new Error('offline')).mockResolvedValue([])
    await openBank()

    await user.click(screen.getByRole('button', { name: 'Pay card statement' }))
    await user.click(await screen.findByRole('button', { name: 'Try again' }))

    expect(await screen.findByText('No card statement is waiting to be paid.')).toBeInTheDocument()
    expect(within(payForm()).getByRole('button', { name: 'Pay card statement' })).toBeDisabled()
  })

  it('asks before leaving a pay form with a chosen card', async () => {
    const user = userEvent.setup()
    await openBank()

    await user.click(screen.getByRole('button', { name: 'Pay card statement' }))
    const card = await screen.findByRole('combobox', { name: /^Card/ })
    await waitFor(() => expect(within(card).getAllByRole('option')).toHaveLength(3))
    await user.selectOptions(card, VISA_ID)
    await user.click(screen.getByRole('button', { name: 'New expense' }))

    expect(await findDialog('Discard unsaved changes?')).toBeInTheDocument()
  })

  it('[AC P60-F08-statement-payment-and-card-screen-02] a card payment row on a bank opens the card statement it paid from its Edit icon', async () => {
    const user = userEvent.setup()
    getAccountTransactionsMock.mockResolvedValue([...TRANSACTIONS, CARD_PAYMENT_ROW])
    await openBank()

    const edit = await screen.findByRole('button', { name: CARD_PAYMENT_EDIT })
    const row = edit.closest('tr') as HTMLElement
    expect(within(row).getByText('Card payment')).toBeInTheDocument()
    expect(within(row).queryByRole('link')).not.toBeInTheDocument()
    expect(within(row).getByRole('button', { name: CARD_PAYMENT_DELETE })).toHaveAccessibleDescription('Unmark the statement to remove this payment.')
    await user.click(edit)

    expect(await screen.findByText(`/cashflow/accounts/${AMEX_ID}?month=2026-09&tab=statements`)).toBeInTheDocument()
    const statement = await screen.findByRole('row', { current: true })
    expect(statement).toHaveTextContent('September 2026')
    expect(scrollIntoView.mock.contexts).toEqual([statement])
    expect(screen.getByRole('heading', { name: 'Statements' })).toHaveFocus()
  })

  it('keeps Pay card statement available when the expense form options fail to load', async () => {
    getCategoriesMock.mockRejectedValue(new ApiError('Server error', 500))
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

    await screen.findByRole('heading', { level: 1, name: 'Barclays' })

    await waitFor(() => expect(screen.getByRole('button', { name: 'Pay card statement' })).toBeEnabled())
    expect(screen.getByRole('button', { name: 'New expense' })).toBeDisabled()
  })

  it("asks before a card payment's Edit icon discards unsaved changes, and stays on Keep editing", async () => {
    const user = userEvent.setup()
    getAccountTransactionsMock.mockResolvedValue([...TRANSACTIONS, CARD_PAYMENT_ROW])
    await openBank()

    await user.click(screen.getByRole('button', { name: 'New expense' }))
    await user.type(await screen.findByLabelText(/^Description/), 'Lidl')
    await user.click(screen.getByRole('button', { name: CARD_PAYMENT_EDIT }))
    await user.click(await dialogButton('Discard unsaved changes?', 'Keep editing'))

    expect(screen.getByText(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)).toBeInTheDocument()
  })
})

describe('AccountScreenPage pay in and pay out', () => {
  const PAY_IN: ExternalPaymentDto = { id: 'x1', direction: 'In', date: '2026-10-03', accountId: BARCLAYS_ID, accountName: 'Barclays', amount: 100, description: 'Money from Ana' }
  const PAY_OUT: ExternalPaymentDto = { id: 'x2', direction: 'Out', date: '2026-10-04', accountId: BARCLAYS_ID, accountName: 'Barclays', amount: 30, description: 'Money to João' }

  const ROWS: AccountTransactionDto[] = [
    accountTransactionRow({ id: 'x1', kind: 'PayIn', date: PAY_IN.date, description: PAY_IN.description, amount: 100, canEdit: true, externalPayment: PAY_IN }),
    accountTransactionRow({ id: 'x2', kind: 'PayOut', date: PAY_OUT.date, description: PAY_OUT.description, amount: -30, canEdit: true, externalPayment: PAY_OUT }),
  ]

  beforeEach(() => {
    withActions(['AddExpense', 'PayIn', 'PayOut'])
    getAccountTransactionsMock.mockResolvedValue(ROWS)
    createExternalPaymentMock.mockReset().mockResolvedValue({ ...PAY_IN, id: 'x3' })
    updateExternalPaymentMock.mockReset().mockResolvedValue(PAY_IN)
    deleteExternalPaymentMock.mockReset().mockResolvedValue(undefined)
  })

  async function openScreen() {
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
    await screen.findByText('Money from Ana')
    await waitFor(() => expect(screen.getByRole('button', { name: 'Pay in' })).toBeEnabled())
  }

  async function openForm(user: ReturnType<typeof userEvent.setup>, action: string) {
    await openScreen()
    await user.click(screen.getByRole('button', { name: action }))
    return screen.getByRole('heading', { name: action }).closest('form') as HTMLElement
  }

  it('[AC P67-F02-pay-in-out-web-01] shows Pay in and Pay out as the server allows them', async () => {
    await openScreen()

    const actions = within(screen.getByRole('group', { name: 'Account actions' })).getAllByRole('button')
    expect(actions.map((button) => button.textContent)).toEqual(['New expense', 'Pay in', 'Pay out'])
  })

  it('[AC P67-F02-pay-in-out-web-01] shows only Pay out on a Round-up only account', async () => {
    withActions(['PayOut'])
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

    await waitFor(() => expect(screen.getByRole('button', { name: 'Pay out' })).toBeEnabled())
    expect(screen.queryByRole('button', { name: 'Pay in' })).not.toBeInTheDocument()
  })

  it('[AC P67-F02-pay-in-out-web-02] records a pay-in with the account locked, then clears for the next one with a toast', async () => {
    const user = userEvent.setup()
    const form = await openForm(user, 'Pay in')
    const date = within(form).getByLabelText(/^Date/)
    await waitFor(() => expect(date).toHaveFocus())
    expect(date).toHaveValue('2026-10-15')
    expect(within(form).getByText('Barclays')).toBeInTheDocument()

    await user.type(within(form).getByLabelText(/^Description/), '  Chase cashback ')
    await user.type(within(form).getByLabelText(/^Amount \(GBP\)/), '12.5')
    await user.click(within(form).getByRole('button', { name: 'Add pay-in' }))

    await waitFor(() =>
      expect(createExternalPaymentMock).toHaveBeenCalledWith(BARCLAYS_ID, { direction: 'In', date: '2026-10-15', description: 'Chase cashback', amount: 12.5 }),
    )
    expect(await screen.findByText('Pay-in added')).toBeInTheDocument()
    expect(within(form).getByLabelText(/^Description/)).toHaveValue('')
    expect(within(form).getByLabelText(/^Amount \(GBP\)/)).toHaveValue('')
  })

  it('[AC P67-F02-pay-in-out-web-02] names the pay-out form, button and toast after the action', async () => {
    const user = userEvent.setup()
    createExternalPaymentMock.mockResolvedValue(PAY_OUT)
    const form = await openForm(user, 'Pay out')

    await user.type(within(form).getByLabelText(/^Description/), 'Money to João')
    await user.type(within(form).getByLabelText(/^Amount \(GBP\)/), '30')
    await user.click(within(form).getByRole('button', { name: 'Add pay-out' }))

    await waitFor(() => expect(createExternalPaymentMock).toHaveBeenCalledWith(BARCLAYS_ID, expect.objectContaining({ direction: 'Out', amount: 30 })))
    expect(await screen.findByText('Pay-out added')).toBeInTheDocument()
  })

  it('[AC P67-F02-pay-in-out-web-02] moves focus to the error summary when several fields are invalid, and to the field when one is', async () => {
    const user = userEvent.setup()
    const form = await openForm(user, 'Pay in')

    await user.click(within(form).getByRole('button', { name: 'Add pay-in' }))

    expect(document.activeElement).toHaveTextContent('Enter a description.')
    expect(document.activeElement).toHaveTextContent('Enter an amount above 0 with at most 2 decimal places.')

    await user.type(within(form).getByLabelText(/^Description/), 'Gift')
    await user.type(within(form).getByLabelText(/^Amount \(GBP\)/), '1.005')
    await user.click(within(form).getByRole('button', { name: 'Add pay-in' }))

    expect(within(form).getByLabelText(/^Amount \(GBP\)/)).toHaveFocus()
    expect(createExternalPaymentMock).not.toHaveBeenCalled()
  })

  it('[AC P67-F02-pay-in-out-web-02] shows the server refusal in the form and keeps the values', async () => {
    const user = userEvent.setup()
    createExternalPaymentMock.mockRejectedValue(new ApiError('Barclays is inactive.', 400))
    const form = await openForm(user, 'Pay in')
    await user.type(within(form).getByLabelText(/^Description/), 'Gift')
    await user.type(within(form).getByLabelText(/^Amount \(GBP\)/), '20')

    await user.click(within(form).getByRole('button', { name: 'Add pay-in' }))

    expect(await within(form).findByText('Barclays is inactive.')).toBeInTheDocument()
    expect(within(form).getByLabelText(/^Description/)).toHaveValue('Gift')
  })

  it('[AC P67-F02-pay-in-out-web-03] labels the rows Pay in and Pay out with right-aligned signed amounts', async () => {
    await openScreen()

    expect(within(rowOf('Money from Ana')).getByText('Pay in')).toBeInTheDocument()
    expect(within(rowOf('Money to João')).getByText('Pay out')).toBeInTheDocument()
    const payOutAmount = within(rowOf('Money to João')).getAllByRole('cell').find((cell) => cell.textContent?.includes('30.00'))
    expect(payOutAmount?.textContent).toContain('-30.00')
    expect(payOutAmount).toHaveClass('data-table__col--numeric')
  })

  it('[AC P67-F02-pay-in-out-web-03] edits a pay-in in its form and saves it with a toast', async () => {
    const user = userEvent.setup()
    await openScreen()

    await user.click(within(rowOf('Money from Ana')).getByRole('button', { name: /^Edit pay-in\b/ }))
    const form = screen.getByRole('heading', { name: 'Edit pay-in' }).closest('form') as HTMLElement
    const amount = within(form).getByLabelText(/^Amount \(GBP\)/)
    expect(amount).toHaveValue('100.00')
    await user.clear(amount)
    await user.type(amount, '120')
    await user.click(within(form).getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateExternalPaymentMock).toHaveBeenCalledWith(BARCLAYS_ID, 'x1', { date: '2026-10-03', description: 'Money from Ana', amount: 120 }),
    )
    expect(await screen.findByText('Pay-in updated')).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByRole('heading', { name: 'Edit pay-in' })).not.toBeInTheDocument())
  })

  it('[AC P67-F02-pay-in-out-web-03] deletes a pay-out after asking', async () => {
    const user = userEvent.setup()
    await openScreen()

    await user.click(within(rowOf('Money to João')).getByRole('button', { name: /^Delete pay-out\b/ }))
    const dialog = await findDialog('Delete pay-out')
    expect(dialog).toHaveTextContent('Delete this pay-out? This cannot be undone.')
    await user.click(within(dialog).getByText('Delete', { selector: 'button' }))

    await waitFor(() => expect(deleteExternalPaymentMock).toHaveBeenCalledWith(BARCLAYS_ID, 'x2'))
    expect(await screen.findByText('Pay-out deleted')).toBeInTheDocument()
  })
})

describe('AccountScreenPage expense form focus', () => {
  async function openExpenseForm(user: ReturnType<typeof userEvent.setup>) {
    withActions(['AddExpense'])
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
    await user.click(await enabledButton('New expense'))
    return screen.getByRole('heading', { name: 'New expense' }).closest('form') as HTMLElement
  }

  it('[AC P67-F03-ui-cleanups-02] moves focus to the error summary when several fields are invalid', async () => {
    const user = userEvent.setup()
    const form = await openExpenseForm(user)

    await user.click(within(form).getByRole('button', { name: 'Add expense' }))

    expect(document.activeElement).toHaveTextContent('Description is required.')
    expect(document.activeElement).toHaveTextContent('Value must be a non-zero number.')
    expect(createExpenseMock).not.toHaveBeenCalled()
  })

  it('[AC P67-F03-ui-cleanups-02] moves focus to the one invalid field, round-up included', async () => {
    const user = userEvent.setup()
    const form = await openExpenseForm(user)
    await user.type(within(form).getByLabelText(/^Description/), 'Tesco')
    await user.type(within(form).getByLabelText(/^Value/), '10')
    await user.clear(within(form).getByLabelText(/^Round-up/))
    await user.type(within(form).getByLabelText(/^Round-up/), '5')

    await user.click(within(form).getByRole('button', { name: 'Add expense' }))

    expect(within(form).getByLabelText(/^Round-up/)).toHaveFocus()
    expect(createExpenseMock).not.toHaveBeenCalled()
  })
})

describe('AccountScreenPage expenses on a Savings account', () => {
  const RAINY_DAY_ID = '8f3b1c1a-2e3a-4b1a-9a7f-700000000001'
  const RAINY_DAY = savingsAccount({ id: RAINY_DAY_ID, name: 'Rainy Day Save' })
  const INVESTIMENTO: CategoryDto = category('category-investimento', 'Investimento', { isInvestment: true, hasReferences: true })
  const TRADING_212: ExpenseDto = {
    id: 'e70',
    date: '2026-10-15',
    description: 'Trading 212',
    value: 15.45,
    categoryId: INVESTIMENTO.id,
    categoryName: INVESTIMENTO.name,
    paymentSourceBankId: RAINY_DAY_ID,
    paymentSourceBankName: RAINY_DAY.name,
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

  const SAVINGS_EXPENSE_ROW = accountTransactionRow({
    id: TRADING_212.id, kind: 'Expense', date: TRADING_212.date, description: TRADING_212.description, categoryName: INVESTIMENTO.name, amount: -TRADING_212.value, expense: TRADING_212,
  })

  beforeEach(() => {
    getAccountsMock.mockResolvedValue([...ACCOUNTS, RAINY_DAY])
    getAccountMock.mockImplementation((id, year, month) =>
      Promise.resolve(accountDetail({ id, name: RAINY_DAY.name, templateName: 'Savings', year, month, balance: 500, allowedActions: ['AddExpense', 'AddIncome', 'AddInterest', 'TransferTo'] })),
    )
    getCategoriesMock.mockResolvedValue([...CATEGORIES, INVESTIMENTO])
    createExpenseMock.mockResolvedValue(TRADING_212)
    updateExpenseMock.mockResolvedValue({ ...TRADING_212, value: 20 })
  })

  async function openScreen() {
    renderScreen(`/cashflow/accounts/${RAINY_DAY_ID}?month=2026-10`)
    await screen.findByRole('heading', { level: 1, name: 'Rainy Day Save' })
    await waitFor(() => expect(screen.getByRole('button', { name: 'New expense' })).toBeEnabled())
  }

  it('[AC P70-F02-savings-expenses-web-01] [AC P70-F02-savings-expenses-web-02] adds an expense paid from the Savings account, with no round-up or cashback', async () => {
    const user = userEvent.setup()
    await openScreen()

    await user.click(screen.getByRole('button', { name: 'New expense' }))
    const form = await operationForm('New expense')
    expect(within(form).getByText('Rainy Day Save')).toBeInTheDocument()
    expect(within(form).queryByRole('combobox', { name: /^Payment source/ })).not.toBeInTheDocument()
    expect(within(form).queryByLabelText(/^Round-up/)).not.toBeInTheDocument()
    expect(within(form).queryByLabelText(/^Cashback/)).not.toBeInTheDocument()
    await user.type(within(form).getByLabelText(/^Description/), 'Trading 212')
    await user.type(within(form).getByLabelText(/^Value/), '15.45')
    chooseCategory('Investimento')
    await user.click(within(form).getByRole('button', { name: 'Add expense' }))

    await waitFor(() =>
      expect(createExpenseMock).toHaveBeenCalledWith(
        expect.objectContaining({ value: 15.45, categoryId: INVESTIMENTO.id, paymentSourceBankId: RAINY_DAY_ID, creditCardId: null, roundUpAmount: null }),
      ),
    )
    expect(await screen.findByText('Expense added')).toBeInTheDocument()
  })

  it('[AC P70-F02-savings-expenses-web-03] lists a Savings expense without Round-up or Cashback columns', async () => {
    getAccountTransactionsMock.mockResolvedValue([SAVINGS_EXPENSE_ROW])
    await openScreen()

    const table = screen.getByRole('table', { name: 'Transactions' })
    expect(within(table).getByText('-15.45')).toBeInTheDocument()
    expect(within(table).queryByRole('columnheader', { name: /^Round-up/ })).not.toBeInTheDocument()
    expect(within(table).queryByRole('columnheader', { name: 'Cashback' })).not.toBeInTheDocument()
  })

  it('[AC P70-F02-savings-expenses-web-03] edits a Savings expense row with the account still locked', async () => {
    const user = userEvent.setup()
    getAccountTransactionsMock.mockResolvedValue([SAVINGS_EXPENSE_ROW])
    await openScreen()

    await user.click(within(rowOf(TRADING_212.description)).getByRole('button', { name: /^Edit expense\b/ }))
    const form = await operationForm('Edit expense')
    expect(within(form).getByText('Rainy Day Save')).toBeInTheDocument()
    await user.clear(within(form).getByLabelText(/^Value/))
    await user.type(within(form).getByLabelText(/^Value/), '20')
    await user.click(within(form).getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateExpenseMock).toHaveBeenCalledWith(TRADING_212.id, expect.objectContaining({ value: 20, paymentSourceBankId: RAINY_DAY_ID })),
    )
  })
})
