import {
  resetAccountScreenMocks,
  BARCLAYS_ID,
  CHASE_ID,
  WISE_EUR_ID,
  BANK_ACTIONS,
  withActions,
  renderScreen,
  findDialog,
  rowOf,
  dialogButton,
  getAccountTransactionsMock,
  updateExpenseMock,
  deleteExpenseMock,
  createAccountTransferMock,
  updateAccountTransferMock,
  deleteAccountTransferMock,
  createBalanceAdjustmentMock,
  deleteBalanceAdjustmentMock,
} from '../../test/accountScreenPageHarness'
import { act, fireEvent, screen, waitFor, within } from '../../test/renderWithFluent'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it } from 'vitest'
import { ApiError } from '../../api/apiError'
import type { AccountTransactionDto, AccountTransferDto, BalanceAdjustmentDto, ExpenseDto } from '../../api/types'
import { accountTransactionRow } from '../../test/accountTransactionRow'
import { deferred } from '../../test-utils/deferred'

beforeEach(resetAccountScreenMocks)

describe('AccountScreenPage transfers, reconcile and row actions', () => {
  const EXPENSE: ExpenseDto = {
    id: 'e1',
    date: '2026-10-14',
    description: 'Tesco',
    value: 42.1,
    categoryId: 'category-groceries',
    categoryName: 'Groceries',
    paymentSourceBankId: BARCLAYS_ID,
    paymentSourceBankName: 'Barclays',
    creditCardId: null,
    creditCardName: null,
    chargeDate: null,
    invoiceDate: null,
    paymentStatus: 'ImmediatePayment',
    roundUpAmount: 0.9,
    suggestedRoundUpAmount: null,
    cashbackAmount: null,
    suggestedCashbackAmount: null,
    countsAsTithe: true,
    offerEndDate: null,
    isPending: false,
  }

  const TRANSFER: AccountTransferDto = {
    id: 't1',
    date: '2026-10-05',
    sourceAccountId: BARCLAYS_ID,
    sourceAccountName: 'Barclays',
    sourceCurrency: 'GBP',
    destinationAccountId: CHASE_ID,
    destinationAccountName: 'Chase',
    destinationCurrency: 'GBP',
    amount: 200,
    destinationAmount: 200,
    note: null,
  }

  const ADJUSTMENT: BalanceAdjustmentDto = {
    id: 'a1',
    date: '2026-10-01',
    bankId: BARCLAYS_ID,
    bankName: 'Barclays',
    targetBalance: 2800.25,
    delta: -1.5,
    note: 'Bank fee',
  }

  const ROWS: AccountTransactionDto[] = [
    accountTransactionRow({ id: 'e1', kind: 'Expense', date: '2026-10-14', description: 'Tesco', amount: -42.1, roundUp: -0.9, expense: EXPENSE }),
    accountTransactionRow({ id: 't1', kind: 'TransferOut', date: '2026-10-05', counterpart: 'Chase', amount: -200, transfer: TRANSFER }),
    accountTransactionRow({ id: 'a1', kind: 'Adjustment', date: '2026-10-01', description: 'Bank fee', amount: -1.5, adjustment: ADJUSTMENT }),
  ]

  beforeEach(() => {
    withActions(BANK_ACTIONS)
    getAccountTransactionsMock.mockResolvedValue(ROWS)
    createAccountTransferMock.mockResolvedValue(TRANSFER)
    updateAccountTransferMock.mockResolvedValue(TRANSFER)
    updateExpenseMock.mockResolvedValue(EXPENSE)
    createBalanceAdjustmentMock.mockResolvedValue({ ...ADJUSTMENT, id: 'a2', targetBalance: 2790, delta: -10.25 })
  })

  async function openScreen() {
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
    await screen.findByRole('heading', { level: 1, name: 'Barclays' })
    await waitFor(() => expect(screen.getByRole('button', { name: 'Transfer to' })).toBeEnabled())
  }

  it('opens the row named by the edit address in its edit form and drops the address', async () => {
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10&tab=transactions&edit=TransferOut-t1`)
    await screen.findByRole('heading', { level: 1, name: 'Barclays' })

    expect(await screen.findByRole('heading', { name: 'Edit transfer' })).toBeInTheDocument()
    await waitFor(() => expect(screen.getByText(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10&tab=transactions`)).toBeInTheDocument())
    await waitFor(() => expect(screen.getByRole('heading', { name: 'Edit transfer' }).closest('form')).toContainElement(document.activeElement as HTMLElement))
    expect(screen.queryByRole('heading', { name: 'Edit expense' })).not.toBeInTheDocument()
  })

  it('says when the edit address names a row that can no longer be edited, opening nothing', async () => {
    getAccountTransactionsMock.mockResolvedValue(ROWS.map((row) => (row.id === 't1' ? { ...row, canEdit: false } : row)))
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10&edit=TransferOut-t1`)

    expect(await screen.findByRole('alert')).toHaveTextContent('This transaction is no longer in this month or can no longer be edited.')
    expect(screen.queryByRole('heading', { name: 'Edit transfer' })).not.toBeInTheDocument()
  })

  it('waits for the month to load before acting on the edit address it arrives with', async () => {
    getAccountTransactionsMock.mockResolvedValue([])
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-09`, [`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10&edit=TransferOut-t1`])
    expect(await screen.findByText('No transactions in September 2026.')).toBeInTheDocument()
    const pendingRows = deferred<AccountTransactionDto[]>()
    getAccountTransactionsMock.mockReturnValue(pendingRows.promise)

    fireEvent.click(screen.getByRole('button', { name: 'Browser back' }))

    await waitFor(() => expect(getAccountTransactionsMock).toHaveBeenCalledTimes(2))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()

    pendingRows.resolve(ROWS)

    expect(await screen.findByRole('heading', { name: 'Edit transfer' })).toBeInTheDocument()
  })

  it('says when the edit address names a row the month no longer has, and Dismiss drops it', async () => {
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10&edit=Expense-gone`)

    expect(await screen.findByRole('alert')).toHaveTextContent('This transaction is no longer in this month or can no longer be edited.')
    fireEvent.click(screen.getByRole('button', { name: 'Dismiss' }))

    await waitFor(() => expect(screen.queryByRole('alert')).not.toBeInTheDocument())
    expect(screen.getByText(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)).toBeInTheDocument()
  })

  it('Transfer to sends from this account to the chosen destination, then closes and returns focus', async () => {
    const user = userEvent.setup()
    await openScreen()
    const transferTo = screen.getByRole('button', { name: 'Transfer to' })

    await user.click(transferTo)
    const form = screen.getByRole('heading', { name: 'Transfer to' }).closest('form') as HTMLElement
    expect(within(form).getByText('Barclays', { selector: 'span' })).toBeInTheDocument()
    expect(within(form).queryByLabelText(/^Amount received/)).not.toBeInTheDocument()
    await user.selectOptions(within(form).getByRole('combobox', { name: /^To/ }), CHASE_ID)
    await user.type(within(form).getByLabelText(/^Amount/), '200')
    await user.click(within(form).getByRole('button', { name: 'Transfer' }))

    await waitFor(() =>
      expect(createAccountTransferMock).toHaveBeenCalledWith({
        date: '2026-10-15',
        sourceAccountId: BARCLAYS_ID,
        destinationAccountId: CHASE_ID,
        amount: 200,
        destinationAmount: null,
        note: null,
      }),
    )
    expect(await screen.findByText('Transfer saved')).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Transfer to' })).not.toBeInTheDocument()
    await waitFor(() => expect(transferTo).toHaveFocus())
  })

  it('Transfer from a different currency asks for the amount received in this account', async () => {
    const user = userEvent.setup()
    await openScreen()

    await user.click(screen.getByRole('button', { name: 'Transfer from' }))
    await user.selectOptions(screen.getByRole('combobox', { name: /^From/ }), WISE_EUR_ID)
    await user.type(screen.getByRole('textbox', { name: /^Amount(?! received)/ }), '100')
    await user.type(screen.getByLabelText(/^Amount received \(GBP\)/), '86.20')
    await user.click(screen.getByRole('button', { name: 'Transfer' }))

    await waitFor(() =>
      expect(createAccountTransferMock).toHaveBeenCalledWith(
        expect.objectContaining({
          sourceAccountId: WISE_EUR_ID,
          destinationAccountId: BARCLAYS_ID,
          amount: 100,
          destinationAmount: 86.2,
        }),
      ),
    )
  })

  it('Adjust balance starts from the header balance, records the adjustment and keeps its confirmation', async () => {
    const user = userEvent.setup()
    await openScreen()

    await user.click(screen.getByRole('button', { name: 'Adjust balance' }))
    const form = screen.getByTestId('balance-adjustment-form-panel')
    expect(form).toHaveTextContent('Balance at end of October 2026: £2,800.25')
    expect(within(form).queryByRole('combobox', { name: /Bank/ })).not.toBeInTheDocument()
    await user.type(within(form).getByRole('textbox', { name: /^Target balance/ }), '2790')
    await user.click(within(form).getByRole('button', { name: 'Adjust balance' }))

    await waitFor(() =>
      expect(createBalanceAdjustmentMock).toHaveBeenCalledWith(BARCLAYS_ID, { date: '2026-10-15', targetBalance: 2790, note: null }),
    )
    await waitFor(() => expect(screen.getAllByText('Balance adjusted').length).toBeGreaterThan(1))
    expect(screen.getByRole('heading', { name: 'Balance adjusted' })).toBeInTheDocument()
    await waitFor(() => expect(screen.getByRole('button', { name: 'Close' })).toHaveFocus())
  })

  it('[AC P60-F05-bank-account-screen-09] Edit opens the matching form pre-filled and Delete asks before calling the endpoint', async () => {
    const user = userEvent.setup()
    await openScreen()
    const editExpense = within(rowOf('Tesco')).getByRole('button', { name: /^Edit expense\b/ })

    await user.click(editExpense)
    expect(screen.getByRole('heading', { name: 'Edit expense' })).toBeInTheDocument()
    expect(screen.getByLabelText(/^Description/)).toHaveValue('Tesco')
    expect(screen.getByLabelText(/^Date/)).toHaveValue('2026-10-14')
    await user.clear(screen.getByLabelText(/^Value/))
    await user.type(screen.getByLabelText(/^Value/), '45')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateExpenseMock).toHaveBeenCalledWith('e1', expect.objectContaining({ value: 45, paymentSourceBankId: BARCLAYS_ID })),
    )
    expect(await screen.findByText('Expense updated')).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Edit expense' })).not.toBeInTheDocument()
    await waitFor(() => expect(editExpense).toHaveFocus())

    await user.click(within(rowOf('Chase')).getByRole('button', { name: /^Delete transfer\b/ }))
    const dialog = await findDialog('Delete transfer')
    expect(dialog).toHaveTextContent('Delete this transfer? This cannot be undone.')
    await user.click(within(dialog).getByText('Delete', { selector: 'button' }))

    await waitFor(() => expect(deleteAccountTransferMock).toHaveBeenCalledWith('t1'))
    expect(await screen.findByText('Transfer deleted')).toBeInTheDocument()
  })

  it('stops moving focus to the heading once the reload after a delete has arrived', async () => {
    const user = userEvent.setup()
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`, [`/cashflow/accounts/${BARCLAYS_ID}?month=2026-09`])
    await waitFor(() => expect(screen.getByRole('button', { name: 'Transfer to' })).toBeEnabled())
    getAccountTransactionsMock.mockResolvedValue(ROWS.slice(1))
    await user.click(within(rowOf('Tesco')).getByRole('button', { name: /^Delete expense\b/ }))
    await user.click(await dialogButton('Delete expense', 'Delete'))
    await waitFor(() => expect(screen.queryByText('Tesco')).not.toBeInTheDocument())
    getAccountTransactionsMock.mockResolvedValue([accountTransactionRow({ id: 'e2', kind: 'Expense', date: '2026-09-03', description: 'Sainsbury', amount: -10, canEdit: true })])
    act(() => screen.getByLabelText('Month').focus())
    act(() => screen.getByLabelText('Month').blur())

    fireEvent.click(screen.getByRole('button', { name: 'Browser back' }))

    expect(await screen.findByText('Sainsbury')).toBeInTheDocument()
    expect(document.body).toHaveFocus()
  })

  it('deletes nothing when the delete is cancelled, and returns focus to the row Delete button', async () => {
    const user = userEvent.setup()
    await openScreen()
    const deleteExpense = within(rowOf('Tesco')).getByRole('button', { name: /^Delete expense\b/ })

    await user.click(deleteExpense)
    await user.click(await dialogButton('Delete expense', 'Cancel'))

    await waitFor(() => expect(deleteExpense).toHaveFocus())
    expect(deleteExpenseMock).not.toHaveBeenCalled()
  })

  it.each([
    { removed: 'Tesco', button: /^Delete expense\b/, dialog: 'Delete expense', initial: ROWS, focused: 'the next row', target: () => within(rowOf('Chase')).getByRole('button', { name: /^Delete transfer\b/ }) },
    { removed: 'Bank fee', button: /^Delete balance adjustment\b/, dialog: 'Delete balance adjustment', initial: ROWS, focused: 'the previous row, as it was the last', target: () => within(rowOf('Chase')).getByRole('button', { name: /^Delete transfer\b/ }) },
    { removed: 'Tesco', button: /^Delete expense\b/, dialog: 'Delete expense', initial: [ROWS[0]], focused: 'the Transactions heading, as it was the only row', target: () => screen.getByRole('heading', { name: 'Transactions' }) },
  ])('moves focus to $focused after deleting $removed and the month reloads', async ({ removed, button, dialog, initial, target }) => {
    const user = userEvent.setup()
    getAccountTransactionsMock.mockResolvedValue(initial)
    await openScreen()
    const row = rowOf(removed)
    getAccountTransactionsMock.mockResolvedValue(initial.filter((candidate) => candidate.description !== removed))

    await user.click(within(row).getByRole('button', { name: button }))
    await user.click(await dialogButton(dialog, 'Delete'))

    await waitFor(() => expect(screen.queryByText(removed)).not.toBeInTheDocument())
    await waitFor(() => expect(target()).toHaveFocus())
  })

  it('edits a transfer with this account locked on its side and its counterpart selected', async () => {
    const user = userEvent.setup()
    await openScreen()

    await user.click(within(rowOf('Chase')).getByRole('button', { name: /^Edit transfer\b/ }))
    expect(screen.getByRole('heading', { name: 'Edit transfer' })).toBeInTheDocument()
    expect(screen.getByRole('combobox', { name: /^To/ })).toHaveValue(CHASE_ID)
    await user.clear(screen.getByLabelText(/^Amount/))
    await user.type(screen.getByLabelText(/^Amount/), '250')
    await user.click(screen.getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateAccountTransferMock).toHaveBeenCalledWith(
        't1',
        expect.objectContaining({ sourceAccountId: BARCLAYS_ID, destinationAccountId: CHASE_ID, amount: 250 }),
      ),
    )
    expect(await screen.findByText('Transfer updated')).toBeInTheDocument()
  })

  it('deletes an adjustment through its bank route and closes its open edit form', async () => {
    const user = userEvent.setup()
    await openScreen()

    await user.click(within(rowOf('Bank fee')).getByRole('button', { name: /^Edit balance adjustment\b/ }))
    expect(screen.getByRole('heading', { name: 'Edit balance adjustment' })).toBeInTheDocument()
    await user.click(within(rowOf('Bank fee')).getByRole('button', { name: /^Delete balance adjustment\b/ }))
    await user.click(await dialogButton('Delete balance adjustment', 'Delete'))

    await waitFor(() => expect(deleteBalanceAdjustmentMock).toHaveBeenCalledWith(BARCLAYS_ID, 'a1'))
    expect(await screen.findByText('Balance adjustment deleted')).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Edit balance adjustment' })).not.toBeInTheDocument()
  })

  it('keeps the delete dialog open with the reason when the delete fails', async () => {
    const user = userEvent.setup()
    deleteExpenseMock.mockRejectedValue(new ApiError('Failed to fetch.', 0))
    await openScreen()

    await user.click(within(rowOf('Tesco')).getByRole('button', { name: /^Delete expense\b/ }))
    const dialog = await findDialog('Delete expense')
    await user.click(within(dialog).getByText('Delete', { selector: 'button' }))

    expect(await within(dialog).findByText('Could not delete. Check the connection and try again.')).toBeInTheDocument()
    expect(within(dialog).getByText('Delete', { selector: 'button' })).toBeEnabled()
    expect(screen.queryByText('Expense deleted')).not.toBeInTheDocument()

    await user.click(within(dialog).getByText('Cancel', { selector: 'button' }))
    await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
  })

  it('asks to discard unsaved changes before opening a row edit', async () => {
    const user = userEvent.setup()
    await openScreen()

    await user.click(screen.getByRole('button', { name: 'Transfer to' }))
    await user.type(screen.getByLabelText(/^Amount/), '10')
    await user.click(within(rowOf('Tesco')).getByRole('button', { name: /^Edit expense\b/ }))

    expect(await findDialog('Discard unsaved changes?')).toBeInTheDocument()
    await user.click(await dialogButton('Discard unsaved changes?', 'Discard'))

    expect(screen.getByRole('heading', { name: 'Edit expense' })).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Transfer to' })).not.toBeInTheDocument()
  })

  it('[AC P60-F05-bank-account-screen-11] focus moves into a row edit and back to the row Edit button on Cancel', async () => {
    const user = userEvent.setup()
    await openScreen()
    const editAdjustment = within(rowOf('Bank fee')).getByRole('button', { name: /^Edit balance adjustment\b/ })

    await user.click(editAdjustment)
    await waitFor(() => expect(screen.getByLabelText(/^Date/)).toHaveFocus())
    await user.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(screen.queryByRole('heading', { name: 'Edit balance adjustment' })).not.toBeInTheDocument()
    expect(editAdjustment).toHaveFocus()
  })
})
