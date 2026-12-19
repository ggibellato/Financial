import {
  resetAccountScreenMocks,
  BARCLAYS_ID,
  CHASE_ID,
  ACCOUNTS,
  detailFor,
  TRANSACTIONS,
  CATEGORIES,
  INCOME_SOURCES,
  BANK_ACTIONS,
  COUNCIL_TAX,
  BILLS,
  BONUS_SOURCE,
  withActions,
  renderScreen,
  findDialog,
  dialogButton,
  operationForm,
  getAccountsMock,
  getAccountMock,
  getAccountTransactionsMock,
  getCategoriesMock,
  getIncomeSourcesMock,
  createExpenseMock,
  createIncomeMock,
  getTransferDestinationsMock,
  getTransferSourcesMock,
  getMensaisBillsMock,
  markMensaisBillPaidMock,
} from '../../test/accountScreenPageHarness'
import { fireEvent, screen, waitFor, within } from '../../test/renderWithFluent'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it } from 'vitest'
import { ApiError } from '../../api/apiError'
import type { ExpenseDto, IncomeDto } from '../../api/types'
import { potsAccount } from '../../test/account'
import { deferred, never } from '../../test-utils/deferred'
import { category } from '../../test/category'

beforeEach(resetAccountScreenMocks)

describe('AccountScreenPage actions', () => {
  const SAVED_EXPENSE: ExpenseDto = {
    id: 'e9',
    date: '2026-10-15',
    description: 'Lidl',
    value: 12.4,
    categoryId: 'category-home',
    categoryName: 'Home',
    paymentSourceBankId: BARCLAYS_ID,
    paymentSourceBankName: 'Barclays',
    creditCardId: null,
    creditCardName: null,
    chargeDate: null,
    invoiceDate: null,
    paymentStatus: 'ImmediatePayment',
    roundUpAmount: 0.6,
    suggestedRoundUpAmount: null,
    cashbackAmount: null,
    suggestedCashbackAmount: null,
    countsAsTithe: true,
    offerEndDate: null,
    isPending: false,
  }

  const SAVED_INCOME: IncomeDto = {
    id: 'i9',
    date: '2026-10-15',
    incomeSourceId: 'source-salary',
    incomeSourceName: 'Gleison',
    grossValue: null,
    netValue: 2500,
    bankId: BARCLAYS_ID,
    bankName: 'Barclays',
    description: null,
    potsAccountId: null,
    hasLinkedDeposit: false,
    fundingLines: [],
  }

  beforeEach(() => {
    createExpenseMock.mockResolvedValue(SAVED_EXPENSE)
    createIncomeMock.mockResolvedValue(SAVED_INCOME)
    withActions(BANK_ACTIONS)
  })

  async function openScreen() {
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
    await screen.findByRole('heading', { level: 1, name: 'Barclays' })
    await waitFor(() => expect(screen.getByRole('button', { name: 'New expense' })).toBeEnabled())
  }

  it('ticks Counts toward tithe for a tithe category and lets it be unticked', async () => {
    const user = userEvent.setup()
    getCategoriesMock.mockResolvedValue([...CATEGORIES, category('category-church', 'Church', { isTithe: true, hasReferences: true })])
    await openScreen()
    await user.click(screen.getByRole('button', { name: 'New expense' }))
    await user.selectOptions(await screen.findByLabelText(/^Category/), 'category-church')

    const tithe = screen.getByRole('checkbox', { name: 'Counts toward tithe' })
    expect(tithe).toBeChecked()
    await user.click(tithe)
    expect(tithe).not.toBeChecked()
  })

  it('ticks Split to pots for a source that splits and lets it be unticked', async () => {
    const user = userEvent.setup()
    getIncomeSourcesMock.mockResolvedValue([...INCOME_SOURCES, BONUS_SOURCE])
    await openScreen()
    await user.click(screen.getByRole('button', { name: 'New income' }))
    await user.selectOptions(await screen.findByLabelText(/^Source/), 'source-bonus')

    const split = screen.getByRole('checkbox', { name: 'Split to pots' })
    expect(split).toBeChecked()
    await user.click(split)
    expect(split).not.toBeChecked()
  })

  it('[AC P60-F05-bank-account-screen-05] renders exactly the allowed actions: seven for a bank, a reduced list as sent, none when inactive', async () => {
    await openScreen()

    const actionNames = () =>
      within(screen.getByRole('group', { name: 'Account actions' }))
        .getAllByRole('button')
        .map((button) => button.textContent)
    expect(actionNames()).toEqual([
      'New expense',
      'New income',
      'Transfer to',
      'Transfer from',
      'Pay recurring bill',
      'Pay card statement',
      'Adjust balance',
    ])
  })

  it('renders only the actions a reduced list allows, in its order', async () => {
    withActions(['Reconcile', 'AddIncome'])

    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

    await waitFor(() => expect(screen.getByRole('button', { name: 'New income' })).toBeEnabled())
    const actions = within(screen.getByRole('group', { name: 'Account actions' })).getAllByRole('button')
    expect(actions.map((button) => button.textContent)).toEqual(['Adjust balance', 'New income'])
  })

  it('renders no actions and blocks every row button for an inactive account, saying why', async () => {
    getAccountMock.mockImplementation((id, year, month) =>
      Promise.resolve({ ...detailFor(id, year, month), isActive: false, allowedActions: [] }),
    )
    getAccountTransactionsMock.mockResolvedValue(TRANSACTIONS.map((row) => ({ ...row, canEdit: false })))

    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

    await screen.findByText('Tesco')
    expect(screen.queryByRole('group', { name: 'Account actions' })).not.toBeInTheDocument()
    const rowButtons = screen.getAllByRole('button', { name: /^(Edit|Delete) / })
    expect(rowButtons).toHaveLength(TRANSACTIONS.length * 2)
    for (const button of rowButtons) {
      expect(button).toHaveAttribute('aria-disabled', 'true')
      expect(button).toHaveAccessibleDescription('This account is inactive, so its rows cannot be changed.')
    }
  })

  it('[AC P60-F05-bank-account-screen-08] Pay recurring bill lists the unpaid UK bills and pays the chosen one with this bank', async () => {
    const user = userEvent.setup()
    markMensaisBillPaidMock.mockResolvedValue({ ...COUNCIL_TAX, status: 'Paid' })
    await openScreen()
    getAccountMock.mockClear()
    const payBill = screen.getByRole('button', { name: 'Pay recurring bill' })

    await user.click(payBill)
    const picker = await screen.findByRole('combobox', { name: /^Bill/ })
    await waitFor(() => expect(picker).toHaveFocus())
    expect(within(picker).getAllByRole('option').map((option) => option.textContent)).toEqual([
      'Select a bill',
      'Due 5 · Council Tax · £120.00',
      'Due 20 · Water · £35.50',
    ])
    await user.selectOptions(picker, 'council')
    expect(screen.getByLabelText(/^Description/)).toHaveValue('Council Tax')
    expect(screen.getByLabelText(/^Date/)).toHaveValue('2026-10-15')
    await user.selectOptions(screen.getByLabelText(/^Category/), 'category-home')
    const form = screen.getByRole('heading', { name: 'Pay recurring bill' }).closest('form') as HTMLElement
    await user.click(within(form).getByRole('button', { name: 'Pay recurring bill' }))

    await waitFor(() =>
      expect(markMensaisBillPaidMock).toHaveBeenCalledWith('council', {
        expense: {
          date: '2026-10-15',
          description: 'Council Tax',
          value: 120,
          categoryId: 'category-home',
          paymentSourceBankId: BARCLAYS_ID,
        },
      }),
    )
    expect(await screen.findByText('Bill paid')).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Pay recurring bill' })).not.toBeInTheDocument()
    await waitFor(() => expect(getAccountMock).toHaveBeenCalledWith(BARCLAYS_ID, 2026, 10))
    await waitFor(() => expect(payBill).toHaveFocus())
  })

  it('says a bill is already paid and drops it from the list when the payment is refused for that', async () => {
    const user = userEvent.setup()
    markMensaisBillPaidMock.mockRejectedValue(
      new ApiError('The bill is already Paid; recording another payment expense would duplicate it.', 400),
    )
    await openScreen()

    await user.click(screen.getByRole('button', { name: 'Pay recurring bill' }))
    await user.selectOptions(await screen.findByRole('combobox', { name: /^Bill/ }), 'council')
    await user.selectOptions(screen.getByLabelText(/^Category/), 'category-home')
    getMensaisBillsMock.mockResolvedValue(BILLS.map((bill) => (bill.id === 'council' ? { ...bill, status: 'Paid' } : bill)))
    const form = screen.getByRole('heading', { name: 'Pay recurring bill' }).closest('form') as HTMLElement
    await user.click(within(form).getByRole('button', { name: 'Pay recurring bill' }))

    expect(await screen.findByText('This bill is already paid.')).toBeInTheDocument()
    expect(within(screen.getByRole('combobox', { name: /^Bill/ })).queryByRole('option', { name: /Council Tax/ })).not.toBeInTheDocument()
  })

  it('[AC P60-F05-bank-account-screen-10] shows the loading, server error, saving and success states; validation and unsaved changes have their own tests', async () => {
    const user = userEvent.setup()
    const pendingSave = deferred<ExpenseDto>()
    createExpenseMock
      .mockRejectedValueOnce(new ApiError('Failed to fetch.', 0))
      .mockImplementationOnce(() => pendingSave.promise)

    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
    expect(screen.getByLabelText('Loading account')).toBeInTheDocument()
    expect(screen.getByLabelText('Loading account details')).toBeInTheDocument()
    await waitFor(() => expect(screen.getByRole('button', { name: 'New expense' })).toBeEnabled())

    await user.click(screen.getByRole('button', { name: 'New expense' }))
    await user.type(screen.getByLabelText(/^Description/), 'Lidl')
    await user.type(screen.getByLabelText(/^Value/), '12.40')
    await user.click(within(await operationForm('New expense')).getByRole('button', { name: 'Add expense' }))
    expect(await screen.findByText('Could not save. Check the connection and try again.')).toBeInTheDocument()
    expect(screen.getByLabelText(/^Description/)).toHaveValue('Lidl')

    await user.click(within(await operationForm('New expense')).getByRole('button', { name: 'Add expense' }))
    expect(await screen.findByRole('button', { name: 'Saving…' })).toHaveAttribute('aria-disabled', 'true')
    expect(screen.getByLabelText(/^Description/)).toBeDisabled()
    pendingSave.resolve(SAVED_EXPENSE)
    expect(await screen.findByText('Expense added')).toBeInTheDocument()
  })

  it('keeps the other actions usable while the transfer counterparts are still loading', async () => {
    getTransferDestinationsMock.mockReturnValue(never())

    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

    await waitFor(() => expect(screen.getByRole('button', { name: 'New expense' })).toBeEnabled())
    expect(screen.getByRole('button', { name: 'Adjust balance' })).toBeEnabled()
    expect(screen.getByRole('button', { name: 'Transfer to' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Transfer from' })).toBeDisabled()
  })

  it('loads no transfer counterparts for an account that cannot transfer', async () => {
    withActions(['AddExpense'])

    await openScreen()

    expect(getTransferDestinationsMock).not.toHaveBeenCalled()
    expect(getTransferSourcesMock).not.toHaveBeenCalled()
  })

  it('renders no actions and loads no form options for an account that allows none', async () => {
    withActions([])

    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
    await screen.findByRole('heading', { level: 1, name: 'Barclays' })

    expect(screen.queryByRole('group', { name: 'Account actions' })).not.toBeInTheDocument()
    expect(getIncomeSourcesMock).not.toHaveBeenCalled()
  })

  it('[AC P60-F05-bank-account-screen-06] opens one inline form above the grid, and switching with unsaved changes asks to discard', async () => {
    const user = userEvent.setup()
    await openScreen()

    await user.click(screen.getByRole('button', { name: 'New expense' }))
    const expenseHeading = screen.getByRole('heading', { name: 'New expense' })
    const transactionsHeading = screen.getByRole('heading', { name: 'Transactions' })
    expect(expenseHeading.compareDocumentPosition(transactionsHeading) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()

    await user.type(screen.getByLabelText(/^Description/), 'Lidl')
    await user.click(screen.getByRole('button', { name: 'New income' }))

    expect(await findDialog('Discard unsaved changes?')).toBeInTheDocument()

    await user.click(await dialogButton('Discard unsaved changes?', 'Keep editing'))

    await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
    expect(screen.getByLabelText(/^Description/)).toHaveValue('Lidl')
    expect(screen.queryByRole('heading', { name: 'New income' })).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'New income' }))
    await user.click(await dialogButton('Discard unsaved changes?', 'Discard'))

    expect(screen.getByRole('heading', { name: 'New income' })).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'New expense' })).not.toBeInTheDocument()
  })

  it('switches between clean forms without asking', async () => {
    const user = userEvent.setup()
    await openScreen()

    await user.click(screen.getByRole('button', { name: 'New expense' }))
    await user.click(screen.getByRole('button', { name: 'New income' }))

    expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'New income' })).toBeInTheDocument()
  })

  it('[AC P60-F05-bank-account-screen-07] Add expense saves with this bank, refreshes header and grid, and stays open with the last date and category', async () => {
    const user = userEvent.setup()
    await openScreen()
    getAccountMock.mockClear()
    getAccountTransactionsMock.mockClear()

    await user.click(screen.getByRole('button', { name: 'New expense' }))
    expect(screen.getByText('Barclays', { selector: 'span' })).toBeInTheDocument()
    await user.type(screen.getByLabelText(/^Description/), 'Lidl')
    await user.type(screen.getByLabelText(/^Value/), '12.40')
    await user.selectOptions(screen.getByLabelText(/^Category/), 'category-home')
    await user.click(within(await operationForm('New expense')).getByRole('button', { name: 'Add expense' }))

    await waitFor(() =>
      expect(createExpenseMock).toHaveBeenCalledWith(
        expect.objectContaining({
          date: '2026-10-15',
          description: 'Lidl',
          value: 12.4,
          categoryId: 'category-home',
          paymentSourceBankId: BARCLAYS_ID,
          creditCardId: null,
          roundUpAmount: 0.6,
        }),
      ),
    )
    expect(await screen.findByText('Expense added')).toBeInTheDocument()
    await waitFor(() => expect(getAccountMock).toHaveBeenCalledWith(BARCLAYS_ID, 2026, 10))
    expect(getAccountTransactionsMock).toHaveBeenCalledWith(BARCLAYS_ID, 2026, 10)
    expect(screen.getByRole('heading', { name: 'New expense' })).toBeInTheDocument()
    expect(screen.getByLabelText(/^Date/)).toHaveValue('2026-10-15')
    expect(screen.getByLabelText(/^Category/)).toHaveValue('category-home')
    expect(screen.getByLabelText(/^Description/)).toHaveValue('')
    expect(screen.getByLabelText(/^Value/)).toHaveValue('')
  })

  it('moves focus to Description after a save so the next entry can be typed at once', async () => {
    const user = userEvent.setup()
    await openScreen()

    await user.click(screen.getByRole('button', { name: 'New expense' }))
    await user.type(screen.getByLabelText(/^Description/), 'Lidl')
    await user.type(screen.getByLabelText(/^Value/), '12.40{Enter}')

    expect(await screen.findByText('Expense added')).toBeInTheDocument()
    await waitFor(() => expect(screen.getByLabelText(/^Description/)).toHaveFocus())
  })

  it('names the Pots account the income was split to', async () => {
    const user = userEvent.setup()
    getAccountsMock.mockResolvedValue([...ACCOUNTS, potsAccount({ id: 'reserva', name: 'Reserva' })])
    createIncomeMock.mockResolvedValue({ ...SAVED_INCOME, potsAccountId: 'reserva' })
    await openScreen()

    await user.click(screen.getByRole('button', { name: 'New income' }))
    await user.type(screen.getByLabelText(/^Net value/), '2500')
    await user.click(within(await operationForm('New income')).getByRole('button', { name: 'Add income' }))

    expect(await screen.findByText('Income added and split to Reserva')).toBeInTheDocument()
  })

  it('closes the open form when the open action is pressed again, returning focus to it', async () => {
    const user = userEvent.setup()
    await openScreen()
    const addExpense = screen.getByRole('button', { name: 'New expense' })

    await user.click(addExpense)
    await user.click(addExpense)

    expect(screen.queryByRole('heading', { name: 'New expense' })).not.toBeInTheDocument()
    expect(addExpense).toHaveAttribute('aria-expanded', 'false')
    expect(addExpense).toHaveFocus()
  })

  it('closes the open form when the browser goes back to another account, so nothing saves to the wrong bank', async () => {
    const user = userEvent.setup()
    renderScreen(`/cashflow/accounts/${CHASE_ID}?month=2026-10`, [`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`])
    await screen.findByRole('heading', { level: 1, name: 'Chase' })
    await waitFor(() => expect(screen.getByRole('button', { name: 'New expense' })).toBeEnabled())

    await user.click(screen.getByRole('button', { name: 'New expense' }))
    expect(within(screen.getByRole('heading', { name: 'New expense' }).closest('form') as HTMLElement).getByText('Chase')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Browser back' }))

    expect(await screen.findByRole('heading', { level: 1, name: 'Barclays' })).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'New expense' })).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'New expense' }))
    await user.type(screen.getByLabelText(/^Description/), 'Lidl')
    await user.type(screen.getByLabelText(/^Value/), '12.40')
    await user.click(within(await operationForm('New expense')).getByRole('button', { name: 'Add expense' }))

    await waitFor(() =>
      expect(createExpenseMock).toHaveBeenCalledWith(expect.objectContaining({ paymentSourceBankId: BARCLAYS_ID })),
    )
  })

  it('Add income saves with this bank, shows the toast and stays open', async () => {
    const user = userEvent.setup()
    await openScreen()

    await user.click(screen.getByRole('button', { name: 'New income' }))
    expect(screen.getByText('Barclays', { selector: 'span' })).toBeInTheDocument()
    await user.type(screen.getByLabelText(/^Net value/), '2500')
    await user.click(within(await operationForm('New income')).getByRole('button', { name: 'Add income' }))

    await waitFor(() =>
      expect(createIncomeMock).toHaveBeenCalledWith(
        expect.objectContaining({ bankId: BARCLAYS_ID, netValue: 2500, incomeSourceId: 'source-salary' }),
      ),
    )
    expect(await screen.findByText('Income added')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'New income' })).toBeInTheDocument()
    expect(screen.getByLabelText(/^Net value/)).toHaveValue('')
  })

  it('keeps the values and shows the connection message when a save cannot reach the server', async () => {
    const user = userEvent.setup()
    createExpenseMock.mockRejectedValue(new ApiError('Failed to fetch.', 0))
    await openScreen()

    await user.click(screen.getByRole('button', { name: 'New expense' }))
    await user.type(screen.getByLabelText(/^Description/), 'Lidl')
    await user.type(screen.getByLabelText(/^Value/), '12.40')
    await user.click(within(await operationForm('New expense')).getByRole('button', { name: 'Add expense' }))

    expect(await screen.findByText('Could not save. Check the connection and try again.')).toBeInTheDocument()
    expect(screen.getByLabelText(/^Description/)).toHaveValue('Lidl')
    expect(screen.queryByText('Expense added')).not.toBeInTheDocument()
  })

  it('moves focus into the opened form and back to its action button on Cancel', async () => {
    const user = userEvent.setup()
    await openScreen()
    const addIncome = screen.getByRole('button', { name: 'New income' })

    await user.click(addIncome)

    await waitFor(() => expect(screen.getByLabelText(/^Date/)).toHaveFocus())
    expect(addIncome).toHaveAttribute('aria-expanded', 'true')

    await user.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(screen.queryByRole('heading', { name: 'New income' })).not.toBeInTheDocument()
    expect(addIncome).toHaveFocus()
  })

  it('closes a clean form on a month change without asking', async () => {
    const user = userEvent.setup()
    await openScreen()

    await user.click(screen.getByRole('button', { name: 'New expense' }))
    fireEvent.change(screen.getByLabelText('Month'), { target: { value: '2026-09' } })

    expect(await screen.findByText('Balance at end of September 2026')).toBeInTheDocument()
    expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'New expense' })).not.toBeInTheDocument()
  })

  it('opens a new entry on the last day of a past viewed month', async () => {
    const user = userEvent.setup()
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-09`)
    await screen.findByText('Balance at end of September 2026')
    await waitFor(() => expect(screen.getByRole('button', { name: 'New expense' })).toBeEnabled())

    await user.click(screen.getByRole('button', { name: 'New expense' }))

    expect(screen.getByLabelText(/^Date/)).toHaveValue('2026-09-30')
  })

  it('[AC P71-F03-remembered-cashflow-month-06] asks before a month change discards unsaved changes, and keeps the shown and remembered month on Keep editing', async () => {
    const user = userEvent.setup()
    await openScreen()

    await user.click(screen.getByRole('button', { name: 'New expense' }))
    await user.type(screen.getByLabelText(/^Description/), 'Lidl')
    fireEvent.change(screen.getByLabelText('Month'), { target: { value: '2026-09' } })

    expect(await findDialog('Discard unsaved changes?')).toBeInTheDocument()
    await user.click(await dialogButton('Discard unsaved changes?', 'Keep editing'))
    await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())

    expect(screen.getByLabelText('Month')).toHaveValue('2026-10')
    expect(sessionStorage.getItem('financial.cashflow.month')).toBe('2026-10')
    expect(screen.getByLabelText(/^Description/)).toHaveValue('Lidl')

    fireEvent.change(screen.getByLabelText('Month'), { target: { value: '2026-09' } })
    await user.click(await dialogButton('Discard unsaved changes?', 'Discard'))

    expect(await screen.findByText('Balance at end of September 2026')).toBeInTheDocument()
    expect(sessionStorage.getItem('financial.cashflow.month')).toBe('2026-09')
    expect(screen.queryByRole('heading', { name: 'New expense' })).not.toBeInTheDocument()
  })

  it('asks before an account change discards unsaved changes', async () => {
    const user = userEvent.setup()
    await openScreen()

    await user.click(screen.getByRole('button', { name: 'New expense' }))
    await user.type(screen.getByLabelText(/^Description/), 'Lidl')
    await user.click(screen.getByRole('combobox', { name: 'Account' }))
    await user.click(screen.getByRole('option', { name: 'Chase' }))

    expect(await findDialog('Discard unsaved changes?')).toBeInTheDocument()
    await user.click(await dialogButton('Discard unsaved changes?', 'Discard'))

    expect(await screen.findByRole('heading', { level: 1, name: 'Chase' })).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'New expense' })).not.toBeInTheDocument()
  })

  it('disables the actions and offers Try again when the form options fail to load', async () => {
    getIncomeSourcesMock.mockRejectedValueOnce(new Error('boom'))

    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

    expect(await screen.findByText('Unable to load the form options.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'New expense' })).toBeDisabled()

    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    await waitFor(() => expect(screen.getByRole('button', { name: 'New expense' })).toBeEnabled())
  })
})
