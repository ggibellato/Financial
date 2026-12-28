import {
  resetAccountScreenMocks,
  BARCLAYS_ID,
  AMEX_ID,
  ACCOUNTS,
  detailFor,
  TRANSACTIONS,
  CARD_STATEMENTS,
  VISA_ID,
  CARD_PAYMENT_EDIT,
  CARD_PAYMENT_ROW,
  RESERVA_ID,
  withPotsAccount,
  withActions,
  renderScreen,
  findDialog,
  enabledButton,
  dialogButton,
  scrollIntoView,
  operationForm,
  getAccountsMock,
  getAccountMock,
  getAccountTransactionsMock,
  createExpenseMock,
  updateExpenseMock,
  deleteExpenseMock,
  deleteAccountTransferMock,
  createCardCreditRefundMock,
  createCardPaymentMock,
  deleteCardCreditRefundMock,
  getCardsInCreditMock,
  getAccountStatementsMock,
  getCardBreakdownMock,
  setStatementDueDateMock,
  markCardStatementPaidMock,
  confirmExpenseMock,
  getRefundApplicationMock,
  applyRefundMock,
  moveChargeToStatementMock,
  createPotWithdrawalMock,
} from '../../test/accountScreenPageHarness'
import { act, fireEvent, screen, waitFor, within } from '../../test/renderWithFluent'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it } from 'vitest'
import { ApiError } from '../../api/apiError'
import type { AccountTransactionDto, AccountTransferDto, CardCreditDto, ExpenseDto } from '../../api/types'
import { accountTransactionRow } from '../../test/accountTransactionRow'
import { cardBreakdown, cardBreakdownLine, cardWarning } from '../../test/cardBreakdown'
import { refundApplication } from '../../test/refundApplication'
import { deferred } from '../../test-utils/deferred'

beforeEach(resetAccountScreenMocks)

describe('AccountScreenPage card screen', () => {
  const TAXI: ExpenseDto = {
    id: 'c1',
    date: '2026-09-28',
    description: 'Taxi',
    value: 30,
    categoryId: 'category-groceries',
    categoryName: 'Groceries',
    paymentSourceBankId: null,
    paymentSourceBankName: null,
    creditCardId: AMEX_ID,
    creditCardName: 'BA Amex',
    chargeDate: '2026-09-28',
    invoiceDate: '2026-10-01',
    paymentStatus: 'CreditCardCharge',
    roundUpAmount: null,
    suggestedRoundUpAmount: null,
    cashbackAmount: null,
    suggestedCashbackAmount: null,
    countsAsTithe: true,
    offerEndDate: null,
    isPending: false,
  }

  const CARD_ROWS: AccountTransactionDto[] = [
    accountTransactionRow({ id: 'c1', kind: 'CardCharge', date: '2026-09-28', description: 'Taxi', amount: -30, canEdit: true, expense: TAXI }),
    accountTransactionRow({ id: 'p1', kind: 'CardPayment', date: '2026-10-12', counterpart: 'Barclays', amount: 480, canEdit: false }),
  ]

  beforeEach(() => {
    getAccountTransactionsMock.mockResolvedValue(CARD_ROWS)
  })

  it('shows no Statements tab on a bank', async () => {
    getAccountTransactionsMock.mockResolvedValue(TRANSACTIONS)
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

    expect(await screen.findByText('Tesco')).toBeInTheDocument()
    expect(screen.queryByRole('tab', { name: 'Statements' })).not.toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: /^Date/ })).toBeInTheDocument()
  })

  it('[AC P60-F08-statement-payment-and-card-screen-12] a card opens on Transactions with the Purchased column, card payment rows and charge actions', async () => {
    renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

    expect(await screen.findByText('Taxi')).toBeInTheDocument()
    expect(screen.getByRole('tablist', { name: 'Card views' })).toBeInTheDocument()
    expect(screen.getByRole('tab', { name: 'Transactions', selected: true })).toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: /^Purchased/ })).toBeInTheDocument()
    expect(screen.queryByRole('columnheader', { name: /^Round-up/ })).not.toBeInTheDocument()
    expect(screen.getByText('Card payment')).toBeInTheDocument()
    const taxiRow = screen.getByText('Taxi').closest('tr') as HTMLElement
    expect(within(taxiRow).getByRole('button', { name: /^Edit card charge\b/ })).toBeInTheDocument()
    expect(within(taxiRow).getByRole('button', { name: /^Delete card charge\b/ })).toBeInTheDocument()
    expect(within(taxiRow).getByRole('button', { name: /^Move card charge\b.* to a later statement$/ })).toBeInTheDocument()
    const paymentRow = screen.getByText('Card payment').closest('tr') as HTMLElement
    expect(within(paymentRow).queryByRole('button', { name: /^Move\b/ })).not.toBeInTheDocument()
    expect(within(paymentRow).getByRole('button', { name: /^Delete card payment\b/ })).toHaveAttribute('aria-disabled', 'true')
    expect(getAccountStatementsMock).not.toHaveBeenCalled()
  })

  it('leaves focus alone when browser back leaves the Statements tab', async () => {
    renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10&tab=statements`, [`/cashflow/accounts/${AMEX_ID}?month=2026-10`])
    const pay = await screen.findByRole('button', { name: 'Pay October 2026 statement' })
    act(() => pay.focus())

    fireEvent.click(screen.getByRole('button', { name: 'Browser back' }))

    expect(await screen.findByText('Taxi')).toBeInTheDocument()
    await act(async () => {})
    expect(document.body).toHaveFocus()
  })

  it("opens a new charge on the statement after the card's latest due-dated one", async () => {
    const user = userEvent.setup()
    getAccountMock.mockImplementation((id, year, month) =>
      Promise.resolve({ ...detailFor(id, year, month), allowedActions: ['AddCharge'], firstOpenStatementMonth: '2026-11-01' }),
    )
    renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

    await user.click(await enabledButton('New charge'))
    const form = screen.getByRole('heading', { name: 'New charge' }).closest('form') as HTMLElement

    expect(within(form).getByLabelText('Statement month')).toHaveValue('2026-11')
  })

  it('adds a charge with the card locked and the invoice month from the date', async () => {
    const user = userEvent.setup()
    withActions(['AddCharge'])
    createExpenseMock.mockResolvedValue({ ...TAXI, id: 'c2', description: 'Lunch' })
    renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

    await user.click(await enabledButton('New charge'))
    const form = screen.getByRole('heading', { name: 'New charge' }).closest('form') as HTMLElement
    expect(within(form).getByText('BA Amex')).toBeInTheDocument()
    expect(within(form).queryByLabelText(/^Payment source/)).not.toBeInTheDocument()
    expect(within(form).getByLabelText('Statement month')).toHaveValue('2026-10')
    await user.type(within(form).getByLabelText(/^Description/), 'Lunch')
    await user.type(within(form).getByLabelText(/^Value/), '12.40')
    await user.click(within(form).getByRole('button', { name: 'Add charge' }))

    await waitFor(() =>
      expect(createExpenseMock).toHaveBeenCalledWith(
        expect.objectContaining({
          date: '2026-10-15',
          description: 'Lunch',
          value: 12.4,
          creditCardId: AMEX_ID,
          paymentSourceBankId: null,
          invoiceDate: '2026-10-01',
          roundUpAmount: null,
        }),
      ),
    )
    expect(await screen.findByText('Charge added')).toBeInTheDocument()
  })

  it('[AC P62-F03-withdraw-forms-on-pots-account-and-card-02] Withdraw from pots on a card locks the card and saves a card-paid withdrawal', async () => {
    const user = userEvent.setup()
    withPotsAccount()
    withActions(['AddCharge', 'WithdrawFromPots'])
    renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

    await user.click(await enabledButton('Withdraw from pots'))
    const form = await operationForm('Withdraw from pots')
    expect(within(form).getByText('BA Amex')).toBeInTheDocument()
    await waitFor(() => expect(within(form).getByLabelText(/^Pot\b/)).toHaveValue('pot-home'))
    await waitFor(() => expect(within(form).getByRole('combobox', { name: /^Statement/ })).toHaveValue('2026-10'))
    fireEvent.change(within(form).getByLabelText(/^Description/), { target: { value: 'Flights' } })
    fireEvent.change(within(form).getByLabelText(/^Amount/), { target: { value: '20' } })
    await user.click(within(form).getByRole('button', { name: 'Withdraw from pots' }))

    await waitFor(() =>
      expect(createPotWithdrawalMock).toHaveBeenCalledWith(RESERVA_ID, {
        potId: 'pot-home',
        amount: 20,
        date: '2026-10-15',
        description: 'Flights',
        bankId: null,
        creditCardId: AMEX_ID,
        statementYear: 2026,
        statementMonth: 10,
        categoryId: 'category-home',
        roundUpAmount: null,
        isPending: false,
        confirmed: false,
      }),
    )
    expect(await screen.findByText('Withdrawal saved')).toBeInTheDocument()
  })

  it('edits an unpaid charge in card mode with the card locked', async () => {
    const user = userEvent.setup()
    updateExpenseMock.mockResolvedValue({ ...TAXI, value: 32 })
    renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

    await user.click(await enabledButton(/^Edit card charge\b/))
    const form = screen.getByRole('heading', { name: 'Edit charge' }).closest('form') as HTMLElement
    expect(within(form).getByText('BA Amex')).toBeInTheDocument()
    expect(within(form).getByLabelText('Statement month')).toHaveValue('2026-10')
    await user.clear(within(form).getByLabelText(/^Value/))
    await user.type(within(form).getByLabelText(/^Value/), '32')
    await user.click(within(form).getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateExpenseMock).toHaveBeenCalledWith(
        'c1',
        expect.objectContaining({ value: 32, creditCardId: AMEX_ID, paymentSourceBankId: null, invoiceDate: '2026-10-01' }),
      ),
    )
    expect(await screen.findByText('Charge updated')).toBeInTheDocument()
  })

  describe('confirming a pending charge', () => {
    const chargeRow = (isPending: boolean) =>
      accountTransactionRow({ id: 'c1', kind: 'CardCharge', date: '2026-09-28', description: 'Taxi', amount: -30, canEdit: true, expense: { ...TAXI, isPending } })
    const confirmButton = () => screen.findByRole('button', { name: 'Confirm card charge Taxi, 28/09/2026' })

    beforeEach(() => {
      confirmExpenseMock.mockReset()
      getAccountsMock.mockResolvedValue(ACCOUNTS.map((candidate) => (candidate.id === AMEX_ID ? { ...candidate, tracksPendingCharges: true } : candidate)))
      getAccountTransactionsMock.mockResolvedValue([chargeRow(true)])
    })

    it('[AC P76-F02-pending-status-05] confirms in one click, drops the tag and keeps focus in the row', async () => {
      const user = userEvent.setup()
      confirmExpenseMock.mockImplementation(() => {
        getAccountTransactionsMock.mockResolvedValue([chargeRow(false)])
        return Promise.resolve(TAXI)
      })
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

      await user.click(await confirmButton())

      expect(await screen.findByText('Charge confirmed')).toBeInTheDocument()
      expect(confirmExpenseMock.mock.calls).toEqual([['c1']])
      expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument()
      await waitFor(() => expect(screen.queryByText('Pending')).not.toBeInTheDocument())
      expect(screen.queryByRole('button', { name: /^Confirm/ })).not.toBeInTheDocument()
      expect(screen.getByRole('button', { name: /^Move card charge Taxi\b/ })).toHaveFocus()
    })

    it('[AC P76-F03-totals-04] brings the amount excluding pending up to the total owed', async () => {
      const user = userEvent.setup()
      const withTotals = (totalOwedExcludingPending: number) =>
        getAccountMock.mockImplementation((id, year, month) =>
          Promise.resolve({ ...detailFor(id, year, month), totalOwed: 350, totalOwedExcludingPending }),
        )
      withTotals(320)
      confirmExpenseMock.mockImplementation(() => {
        withTotals(350)
        return Promise.resolve(TAXI)
      })
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)
      expect(await screen.findByText('Excluding pending 320.00 GBP')).toBeInTheDocument()

      await user.click(await confirmButton())

      expect(await screen.findByText('Excluding pending 350.00 GBP')).toBeInTheDocument()
    })

    it('[AC P76-F02-pending-status-15] keeps the tag and shows why when it fails, and can be tried again', async () => {
      const user = userEvent.setup()
      confirmExpenseMock.mockRejectedValueOnce(new ApiError('This charge is not pending.', 400))
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

      await user.click(await confirmButton())

      expect(await screen.findByText('This charge is not pending.')).toBeInTheDocument()
      expect(screen.getByText('Pending')).toBeInTheDocument()
      confirmExpenseMock.mockResolvedValueOnce(TAXI)
      await user.click(await confirmButton())
      expect(await screen.findByText('Charge confirmed')).toBeInTheDocument()
      expect(screen.queryByText('This charge is not pending.')).not.toBeInTheDocument()
    })

    it('keeps the charge from being edited until the confirm has finished, so a save cannot undo it', async () => {
      const user = userEvent.setup()
      const confirming = deferred<ExpenseDto>()
      confirmExpenseMock.mockReturnValue(confirming.promise)
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)
      const edit = await enabledButton(/^Edit card charge Taxi\b/)

      await user.click(await confirmButton())
      expect(edit).toHaveAttribute('aria-disabled', 'true')
      expect(edit).toHaveAccessibleDescription('This charge is being confirmed.')
      await act(async () => confirming.resolve(TAXI))

      await waitFor(() => expect(edit).not.toHaveAttribute('aria-disabled'))
    })

    it('drops an earlier failure once the charge is confirmed from its form', async () => {
      const user = userEvent.setup()
      confirmExpenseMock.mockRejectedValue(new ApiError('This charge is not pending.', 400))
      updateExpenseMock.mockResolvedValue(TAXI)
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)
      await user.click(await confirmButton())
      await screen.findByText('This charge is not pending.')
      getAccountTransactionsMock.mockResolvedValue([chargeRow(false)])

      await user.click(await enabledButton(/^Edit card charge\b/))
      await user.click(screen.getByRole('checkbox', { name: 'Pending' }))
      await user.click(screen.getByRole('button', { name: 'Save' }))

      expect(await screen.findByText('Charge updated')).toBeInTheDocument()
      await waitFor(() => expect(screen.queryByText('This charge is not pending.')).not.toBeInTheDocument())
    })

    it('does not bring an earlier failure back after visiting Statements', async () => {
      const user = userEvent.setup()
      confirmExpenseMock.mockRejectedValue(new ApiError('This charge is not pending.', 400))
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)
      await user.click(await confirmButton())
      await screen.findByText('This charge is not pending.')

      await user.click(screen.getByRole('tab', { name: 'Statements' }))
      await user.click(screen.getByRole('tab', { name: 'Transactions' }))

      expect(await confirmButton()).toBeInTheDocument()
      expect(screen.queryByText('This charge is not pending.')).not.toBeInTheDocument()
    })

    it('asks before closing a changed form', async () => {
      const user = userEvent.setup()
      confirmExpenseMock.mockResolvedValue(TAXI)
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)
      await user.click(await enabledButton(/^Edit card charge\b/))
      await user.type(screen.getByLabelText(/^Description/), ' home')

      await user.click(await confirmButton())
      await screen.findByText('Discard unsaved changes?')
      expect(confirmExpenseMock).not.toHaveBeenCalled()
      await user.click(screen.getByRole('button', { name: 'Discard', hidden: true }))

      await waitFor(() => expect(confirmExpenseMock).toHaveBeenCalledWith('c1'))
      expect(screen.queryByRole('heading', { name: 'Edit charge' })).not.toBeInTheDocument()
    })

    it('marks a new charge as pending from the form', async () => {
      const user = userEvent.setup()
      withActions(['AddCharge'])
      createExpenseMock.mockResolvedValue({ ...TAXI, isPending: true })
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

      await user.click(await enabledButton('New charge'))
      await user.type(screen.getByLabelText(/^Description/), 'Train')
      await user.type(screen.getByLabelText(/^Value/), '50')
      await user.click(screen.getByRole('checkbox', { name: 'Pending' }))
      await user.click(screen.getByRole('button', { name: 'Add charge' }))

      await waitFor(() => expect(createExpenseMock).toHaveBeenCalledWith(expect.objectContaining({ description: 'Train', isPending: true })))
    })
  })

  describe('credit refund to a bank', () => {
    const REFUND_TRANSFER: AccountTransferDto = {
      id: 'cr1',
      date: '2026-10-15',
      sourceAccountId: AMEX_ID,
      sourceAccountName: 'BA Amex',
      sourceCurrency: 'GBP',
      destinationAccountId: BARCLAYS_ID,
      destinationAccountName: 'Barclays',
      destinationCurrency: 'GBP',
      amount: 35,
      destinationAmount: 35,
      note: null,
    }

    function cardInCredit(credit: number) {
      getAccountMock.mockImplementation((id, year, month) =>
        Promise.resolve({ ...detailFor(id, year, month), totalOwed: -credit, allowedActions: ['AddCharge', 'AddRefund', 'RefundCreditToBank'] }),
      )
    }

    async function openRefundForm(user: ReturnType<typeof userEvent.setup>) {
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)
      await user.click(await screen.findByRole('button', { name: 'Refund credit to bank' }))
      return screen.getByRole('heading', { name: 'Refund credit to bank' }).closest('form') as HTMLElement
    }

    it('[AC P60-F15-card-refunds-and-credit-05] refunds the credit to the chosen bank, closes, reloads and returns focus to the action', async () => {
      const user = userEvent.setup()
      cardInCredit(35)
      createCardCreditRefundMock.mockResolvedValue(REFUND_TRANSFER)
      const form = await openRefundForm(user)
      const bank = within(form).getByRole('combobox', { name: /^To bank/ })
      expect(bank).toHaveFocus()
      expect(within(form).getByText('BA Amex')).toBeInTheDocument()
      expect(within(form).getByLabelText(/^Amount \(GBP\)/)).toHaveValue('35.00')
      expect(within(form).getByLabelText(/^Date/)).toHaveValue('2026-10-15')
      await within(form).findByRole('option', { name: 'Barclays' })
      expect(within(form).queryByRole('option', { name: 'BA Amex' })).not.toBeInTheDocument()
      const loadsBefore = getAccountMock.mock.calls.length

      await user.selectOptions(bank, BARCLAYS_ID)
      await user.click(within(form).getByRole('button', { name: 'Refund credit to bank' }))

      await waitFor(() =>
        expect(createCardCreditRefundMock).toHaveBeenCalledWith({
          date: '2026-10-15',
          sourceAccountId: AMEX_ID,
          destinationAccountId: BARCLAYS_ID,
          amount: 35,
          destinationAmount: null,
          note: null,
        }),
      )
      expect(await screen.findByText('Credit refunded')).toBeInTheDocument()
      expect(screen.queryByRole('heading', { name: 'Refund credit to bank' })).not.toBeInTheDocument()
      await waitFor(() => expect(getAccountMock.mock.calls.length).toBeGreaterThan(loadsBefore))
      await waitFor(() => expect(screen.getByRole('button', { name: 'Refund credit to bank' })).toHaveFocus())
    })

    it('keeps the form and shows the message when the server refuses', async () => {
      const user = userEvent.setup()
      cardInCredit(35)
      createCardCreditRefundMock.mockRejectedValue(new ApiError('On that date the card had less credit than this refund; choose a later date.', 400))
      const form = await openRefundForm(user)
      await user.selectOptions(within(form).getByRole('combobox', { name: /^To bank/ }), await within(form).findByRole('option', { name: 'Barclays' }))

      await user.click(within(form).getByRole('button', { name: 'Refund credit to bank' }))

      expect(await within(form).findByText('On that date the card had less credit than this refund; choose a later date.')).toBeInTheDocument()
      expect(within(form).getByRole('combobox', { name: /^To bank/ })).toHaveValue(BARCLAYS_ID)
    })

    it('prompts before discarding a changed form', async () => {
      const user = userEvent.setup()
      cardInCredit(35)
      const form = await openRefundForm(user)
      await user.selectOptions(within(form).getByRole('combobox', { name: /^To bank/ }), await within(form).findByRole('option', { name: 'Barclays' }))

      await user.click(screen.getByRole('button', { name: 'New charge' }))

      expect(await findDialog('Discard unsaved changes?')).toBeInTheDocument()
      expect(screen.getByRole('heading', { name: 'Refund credit to bank' })).toBeInTheDocument()
    })

    it('moves focus to the Transactions heading when the whole credit is refunded and the action goes', async () => {
      const user = userEvent.setup()
      cardInCredit(35)
      createCardCreditRefundMock.mockResolvedValue(REFUND_TRANSFER)
      const form = await openRefundForm(user)
      await user.selectOptions(within(form).getByRole('combobox', { name: /^To bank/ }), await within(form).findByRole('option', { name: 'Barclays' }))
      withActions(['AddCharge', 'AddRefund'])
      getAccountTransactionsMock.mockImplementation(() => Promise.resolve([...TRANSACTIONS]))

      await user.click(within(form).getByRole('button', { name: 'Refund credit to bank' }))

      await waitFor(() => expect(screen.queryByRole('button', { name: 'Refund credit to bank' })).not.toBeInTheDocument())
      await waitFor(() => expect(screen.getByRole('tab', { name: 'Transactions' })).toHaveAttribute('aria-selected', 'true'))
      await waitFor(() => expect(screen.getByRole('heading', { name: 'Transactions' })).toHaveFocus())
    })

    it('reloads the Statements tab after a refund made from it, and moves focus to the tab when the action goes', async () => {
      const user = userEvent.setup()
      cardInCredit(35)
      getAccountStatementsMock.mockResolvedValue(CARD_STATEMENTS)
      createCardCreditRefundMock.mockResolvedValue(REFUND_TRANSFER)
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10&tab=statements`)
      await user.click(await screen.findByRole('button', { name: 'Refund credit to bank' }))
      const form = screen.getByRole('heading', { name: 'Refund credit to bank' }).closest('form') as HTMLElement
      await user.selectOptions(within(form).getByRole('combobox', { name: /^To bank/ }), await within(form).findByRole('option', { name: 'Barclays' }))
      await waitFor(() => expect(getAccountStatementsMock).toHaveBeenCalledTimes(1))
      withActions(['AddCharge', 'AddRefund'])
      getAccountTransactionsMock.mockImplementation(() => Promise.resolve([...TRANSACTIONS]))

      await user.click(within(form).getByRole('button', { name: 'Refund credit to bank' }))

      await waitFor(() => expect(getAccountStatementsMock).toHaveBeenCalledTimes(2))
      await waitFor(() => expect(screen.queryByRole('button', { name: 'Refund credit to bank' })).not.toBeInTheDocument())
      await waitFor(() => expect(screen.getByRole('tab', { name: 'Statements' })).toHaveFocus())
    })

    it('does not offer the action unless the server allows it', async () => {
      withActions(['AddCharge', 'AddRefund'])
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

      expect(await screen.findByRole('button', { name: 'New refund' })).toBeInTheDocument()
      expect(screen.queryByRole('button', { name: 'Refund credit to bank' })).not.toBeInTheDocument()
    })

    const CREDIT_REFUND_ROW = accountTransactionRow({ id: 'cr1', kind: 'CardCreditRefund', date: '2026-10-15', description: 'BA Amex credit refund', counterpart: 'Barclays', amount: -35, canEdit: false, transfer: REFUND_TRANSFER })

    async function findCreditRefundRow(accountId: string) {
      getAccountTransactionsMock.mockResolvedValue([CREDIT_REFUND_ROW])
      renderScreen(`/cashflow/accounts/${accountId}?month=2026-10`)
      return (await screen.findByText('BA Amex credit refund')).closest('tr') as HTMLElement
    }

    it('[AC P60-F15-card-refunds-and-credit-05] labels a credit refund row with Delete as its only working action', async () => {
      const row = await findCreditRefundRow(AMEX_ID)

      expect(within(row).getByText('Card credit refund')).toBeInTheDocument()
      expect(within(row).getByText('-35.00')).toBeInTheDocument()
      expect(within(row).getAllByRole('button').map((button) => button.getAttribute('aria-label'))).toEqual([
        'Edit credit refund BA Amex credit refund, 15/10/2026',
        'Delete credit refund BA Amex credit refund, 15/10/2026',
      ])
      expect(within(row).getByRole('button', { name: /^Edit credit refund\b/ })).toHaveAttribute('aria-disabled', 'true')
      expect(within(row).getByRole('button', { name: /^Delete credit refund\b/ })).not.toHaveAttribute('aria-disabled')
    })

    it.each([
      ['card', AMEX_ID],
      ['bank', BARCLAYS_ID],
    ])('[AC P60-F15-card-refunds-and-credit-05] deletes a credit refund from the %s screen after the confirmation, then reloads', async (_, accountId) => {
      const user = userEvent.setup()
      deleteCardCreditRefundMock.mockResolvedValue(undefined)
      const row = await findCreditRefundRow(accountId)
      const loadsBefore = getAccountMock.mock.calls.length

      await user.click(within(row).getByRole('button', { name: /^Delete credit refund\b/ }))
      const dialog = await findDialog('Delete credit refund')
      expect(dialog).toHaveTextContent("Delete this credit refund? The card's credit returns.")
      const pendingReload = deferred<AccountTransactionDto[]>()
      getAccountTransactionsMock.mockImplementation(() => pendingReload.promise)
      await user.click(within(dialog).getByText('Delete', { selector: 'button' }))

      await waitFor(() => expect(deleteCardCreditRefundMock).toHaveBeenCalledWith('cr1'))
      expect(deleteAccountTransferMock).not.toHaveBeenCalled()
      expect(await screen.findByText('Credit refund deleted')).toBeInTheDocument()
      await waitFor(() => expect(getAccountMock.mock.calls.length).toBeGreaterThan(loadsBefore))
      act(() => pendingReload.resolve([]))
      await waitFor(() => expect(screen.queryByText('BA Amex credit refund')).not.toBeInTheDocument())
      await waitFor(() => expect(screen.getByRole('heading', { name: 'Transactions' })).toHaveFocus())
    })

    it('keeps the dialog and shows the message when the delete fails', async () => {
      const user = userEvent.setup()
      deleteCardCreditRefundMock.mockRejectedValue(new ApiError('Transfer not found.', 404))
      const row = await findCreditRefundRow(AMEX_ID)

      await user.click(within(row).getByRole('button', { name: /^Delete credit refund\b/ }))
      const dialog = await findDialog('Delete credit refund')
      await user.click(within(dialog).getByText('Delete', { selector: 'button' }))

      expect(await within(dialog).findByText('Transfer not found.')).toBeInTheDocument()
      expect(screen.queryByText('Credit refund deleted')).not.toBeInTheDocument()
    })

    it('blocks Delete on the row when the screen account is inactive', async () => {
      getAccountMock.mockImplementation((id, year, month) => Promise.resolve({ ...detailFor(id, year, month), isActive: false, allowedActions: [] }))

      const row = await findCreditRefundRow(AMEX_ID)

      const remove = within(row).getByRole('button', { name: /^Delete credit refund\b/ })
      expect(remove).toHaveAttribute('aria-disabled', 'true')
      expect(remove).toHaveAccessibleDescription('This account is inactive, so its rows cannot be changed.')
    })

    it('shows the fresh statements on opening the Statements tab after a delete', async () => {
      const user = userEvent.setup()
      deleteCardCreditRefundMock.mockResolvedValue(undefined)
      getAccountStatementsMock.mockResolvedValue(CARD_STATEMENTS)
      const row = await findCreditRefundRow(AMEX_ID)
      await user.click(within(row).getByRole('button', { name: /^Delete credit refund\b/ }))
      const dialog = await findDialog('Delete credit refund')
      await user.click(within(dialog).getByText('Delete', { selector: 'button' }))
      await screen.findByText('Credit refund deleted')
      expect(getAccountStatementsMock).not.toHaveBeenCalled()

      await user.click(screen.getByRole('tab', { name: 'Statements' }))

      await waitFor(() => expect(getAccountStatementsMock).toHaveBeenCalledTimes(1))
    })
  })

  describe('receive card credit on a bank', () => {
    const CARD_CREDIT: CardCreditDto = { accountId: AMEX_ID, name: 'BA Amex', currency: 'GBP', isActive: false, credit: 35 }

    async function openReceiveForm(user: ReturnType<typeof userEvent.setup>) {
      withActions(['AddExpense', 'ReceiveCardCredit'])
      renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
      await user.click(await screen.findByRole('button', { name: 'Receive card credit' }))
      return screen.getByRole('heading', { name: 'Receive card credit' }).closest('form') as HTMLElement
    }

    it('[AC P60-F15-card-refunds-and-credit-05] receives the chosen card credit into the bank, closes with a toast and returns focus to the action', async () => {
      const user = userEvent.setup()
      getCardsInCreditMock.mockResolvedValue([CARD_CREDIT])
      createCardCreditRefundMock.mockResolvedValue({
        id: 'cr2',
        date: '2026-10-15',
        sourceAccountId: AMEX_ID,
        sourceAccountName: 'BA Amex',
        sourceCurrency: 'GBP',
        destinationAccountId: BARCLAYS_ID,
        destinationAccountName: 'Barclays',
        destinationCurrency: 'GBP',
        amount: 35,
        destinationAmount: 35,
        note: null,
      })
      const form = await openReceiveForm(user)
      const card = within(form).getByRole('combobox', { name: /^From/ })
      expect(card).toHaveFocus()
      expect(within(form).getByText('Barclays')).toBeInTheDocument()

      await user.selectOptions(card, await within(form).findByRole('option', { name: 'BA Amex (inactive) · Credit 35.00' }))
      expect(within(form).getByLabelText(/^Amount \(GBP\)/)).toHaveValue('35.00')
      await user.click(within(form).getByRole('button', { name: 'Receive card credit' }))

      await waitFor(() =>
        expect(createCardCreditRefundMock).toHaveBeenCalledWith({
          date: '2026-10-15',
          sourceAccountId: AMEX_ID,
          destinationAccountId: BARCLAYS_ID,
          amount: 35,
          destinationAmount: null,
          note: null,
        }),
      )
      expect(await screen.findByText('Card credit received')).toBeInTheDocument()
      expect(screen.queryByRole('heading', { name: 'Receive card credit' })).not.toBeInTheDocument()
      await waitFor(() => expect(screen.getByRole('button', { name: 'Receive card credit' })).toHaveFocus())
    })

    it('shows the hint and keeps the submit disabled when no card has credit', async () => {
      const user = userEvent.setup()
      getCardsInCreditMock.mockResolvedValue([])
      const form = await openReceiveForm(user)

      expect(await within(form).findByText('No card in GBP has credit to refund.')).toBeInTheDocument()
      expect(within(form).getByRole('button', { name: 'Receive card credit' })).toBeDisabled()
    })

    it('prompts before discarding a chosen card', async () => {
      const user = userEvent.setup()
      getCardsInCreditMock.mockResolvedValue([CARD_CREDIT])
      const form = await openReceiveForm(user)
      await user.selectOptions(within(form).getByRole('combobox', { name: /^From/ }), await within(form).findByRole('option', { name: /^BA Amex/ }))

      await user.click(screen.getByRole('button', { name: 'New expense' }))

      expect(await findDialog('Discard unsaved changes?')).toBeInTheDocument()
      expect(screen.getByRole('heading', { name: 'Receive card credit' })).toBeInTheDocument()
    })
  })

  describe('refunds', () => {
    const SHOES = { ...TAXI, id: 'r1', description: 'Shoes returned', value: -40, date: '2026-10-08', chargeDate: '2026-10-08' }
    const REFUND_ROWS = [
      ...CARD_ROWS,
      accountTransactionRow({ id: 'r1', kind: 'CardRefund', date: '2026-10-08', description: 'Shoes returned', amount: 40, canEdit: true, expense: SHOES }),
    ]

    it('[AC P60-F15-card-refunds-and-credit-01] adds a refund from a positive amount, saved negative, and stays open for the next one', async () => {
      const user = userEvent.setup()
      withActions(['AddCharge', 'AddRefund'])
      createExpenseMock.mockResolvedValue({ ...SHOES, id: 'r2' })
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

      await user.click(await enabledButton('New refund'))
      const form = screen.getByRole('heading', { name: 'New refund' }).closest('form') as HTMLElement
      expect(within(form).getByText('BA Amex')).toBeInTheDocument()
      expect(within(form).getByLabelText(/^Date/)).toHaveValue('2026-10-15')
      expect(within(form).getByLabelText('Statement month')).toHaveValue('2026-10')
      await user.type(within(form).getByLabelText(/^Description/), 'Shoes returned')
      await user.type(within(form).getByLabelText(/^Amount/), '40')
      await user.click(within(form).getByRole('button', { name: 'Add refund' }))

      await waitFor(() =>
        expect(createExpenseMock).toHaveBeenCalledWith(
          expect.objectContaining({ date: '2026-10-15', description: 'Shoes returned', value: -40, creditCardId: AMEX_ID, paymentSourceBankId: null, invoiceDate: '2026-10-01' }),
        ),
      )
      expect(await screen.findByText('Refund added')).toBeInTheDocument()
      expect(screen.getByRole('heading', { name: 'New refund' })).toBeInTheDocument()
      await waitFor(() => expect(screen.getByLabelText(/^Description/)).toHaveFocus())
    })

    it('labels a refund row Refund with a positive amount and opens Edit in refund mode', async () => {
      const user = userEvent.setup()
      getAccountTransactionsMock.mockResolvedValue(REFUND_ROWS)
      updateExpenseMock.mockResolvedValue({ ...SHOES, value: -55 })
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

      const row = (await screen.findByText('Shoes returned')).closest('tr') as HTMLElement
      expect(within(row).getByText('Refund')).toBeInTheDocument()
      expect(within(row).getByText('+40.00')).toBeInTheDocument()
      expect(within(row).getByRole('button', { name: /^Move refund\b.* to a later statement$/ })).toBeInTheDocument()

      await user.click(await enabledButton(/^Edit refund\b/, row))
      const form = screen.getByRole('heading', { name: 'Edit refund' }).closest('form') as HTMLElement
      expect(within(form).getByLabelText(/^Amount/)).toHaveValue('40.00')
      await user.clear(within(form).getByLabelText(/^Amount/))
      await user.type(within(form).getByLabelText(/^Amount/), '55')
      await user.click(within(form).getByRole('button', { name: 'Save' }))

      await waitFor(() => expect(updateExpenseMock).toHaveBeenCalledWith('r1', expect.objectContaining({ value: -55, creditCardId: AMEX_ID })))
      expect(await screen.findByText('Refund updated')).toBeInTheDocument()
    })

    const refundRows = (status: string): AccountTransactionDto[] => [{ ...REFUND_ROWS.at(-1)!, refund: { status, notApplied: 0 } }]
    const withRefundOnTrackedCard = () => {
      getAccountMock.mockImplementation((id, year, month) => Promise.resolve({ ...detailFor(id, year, month), tracksPartPayments: true }))
      getAccountTransactionsMock.mockResolvedValue(refundRows('NotDecided'))
      getRefundApplicationMock.mockReset().mockResolvedValue(refundApplication())
    }

    it('[AC P74-F05-refund-applications-07] applies a refund from its row', async () => {
      const user = userEvent.setup()
      withRefundOnTrackedCard()
      applyRefundMock.mockReset().mockResolvedValue(refundApplication({ status: 'Applied' }))
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)
      expect(await screen.findByText('Not decided')).toBeInTheDocument()
      await waitFor(() => expect(getCardBreakdownMock).toHaveBeenCalledTimes(1))

      await user.click(await enabledButton(/^Apply refund Shoes returned/))
      const form = screen.getByRole('form', { name: 'Apply refund' })
      getAccountTransactionsMock.mockResolvedValue(refundRows('Applied'))
      await user.click(await within(form).findByRole('button', { name: 'Apply 2 suggestions' }))

      expect(await screen.findByText('Refund applied')).toBeInTheDocument()
      expect(await screen.findByText('Applied')).toBeInTheDocument()
      expect(screen.queryByRole('form', { name: 'Apply refund' })).not.toBeInTheDocument()
      await waitFor(() => expect(getCardBreakdownMock).toHaveBeenCalledTimes(2))
      expect(screen.getByRole('button', { name: /^Apply refund Shoes returned/ })).toHaveFocus()
    })

    it('asks before Decide later drops changed amounts', async () => {
      const user = userEvent.setup()
      withRefundOnTrackedCard()
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)
      await user.click(await enabledButton(/^Apply refund Shoes returned/))
      await user.click(await screen.findByRole('checkbox', { name: 'Include Card credit' }))

      await user.click(screen.getByRole('button', { name: 'Decide later' }))
      await user.click(await dialogButton('Discard unsaved changes?', 'Keep editing'))
      expect(screen.getByRole('checkbox', { name: 'Include Card credit' })).toBeChecked()
      await user.click(screen.getByRole('button', { name: 'Decide later' }))
      await user.click(await dialogButton('Discard unsaved changes?', 'Discard'))

      expect(screen.queryByRole('form', { name: 'Apply refund' })).not.toBeInTheDocument()
    })

    const openMoveRefund = async (user: ReturnType<typeof userEvent.setup>) => {
      await user.click(await screen.findByRole('button', { name: /^Move refund\b.* to a later statement$/ }))
      return screen.getByRole('heading', { name: 'Move refund to a later statement' }).closest('form') as HTMLElement
    }

    const moveToDecember = async (user: ReturnType<typeof userEvent.setup>, form: HTMLElement) => {
      const statement = within(form).getByLabelText(/^Statement/)
      await waitFor(() => expect(within(statement).getAllByRole('option')).toHaveLength(13))
      await user.selectOptions(statement, '2026-12')
      await user.click(within(form).getByRole('button', { name: /^Move refund\b/ }))
    }

    it('moves a refund with refund wording and the positive amount the grid shows', async () => {
      const user = userEvent.setup()
      getAccountTransactionsMock.mockResolvedValue(REFUND_ROWS)
      moveChargeToStatementMock.mockResolvedValue({ ...SHOES, invoiceDate: '2026-12-01' })
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

      const form = await openMoveRefund(user)
      expect(within(form).getByText('Shoes returned (08/10/2026, 40.00) is on the October 2026 statement.')).toBeInTheDocument()
      await moveToDecember(user, form)

      expect(moveChargeToStatementMock).toHaveBeenCalledWith('r1', { year: 2026, month: 12 })
      expect(await screen.findByText('Refund moved')).toBeInTheDocument()
    })

    it('says the refund failed to move when the failure has no server message', async () => {
      const user = userEvent.setup()
      getAccountTransactionsMock.mockResolvedValue(REFUND_ROWS)
      moveChargeToStatementMock.mockRejectedValue('no message')
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

      const form = await openMoveRefund(user)
      await moveToDecember(user, form)

      expect(await within(form).findByText('Failed to move the refund.')).toBeInTheDocument()
      expect(screen.queryByText('Refund moved')).not.toBeInTheDocument()
    })

    it('deletes a refund after confirming with its own wording', async () => {
      const user = userEvent.setup()
      getAccountTransactionsMock.mockResolvedValue(REFUND_ROWS)
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

      await user.click(await screen.findByRole('button', { name: /^Delete refund\b/ }))
      getAccountTransactionsMock.mockResolvedValue(CARD_ROWS)
      await user.click(await dialogButton('Delete refund', 'Delete'))

      expect(deleteExpenseMock).toHaveBeenCalledWith('r1')
      expect(await screen.findByText('Refund deleted')).toBeInTheDocument()
    })
  })

  it('[AC P60-F08-statement-payment-and-card-screen-07] moves a charge to a later unpaid statement and focuses the Transactions heading', async () => {
    const user = userEvent.setup()
    moveChargeToStatementMock.mockResolvedValue({ ...TAXI, invoiceDate: '2026-12-01' })
    renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

    await user.click(await screen.findByRole('button', { name: /^Move card charge\b.* to a later statement$/ }))
    const form = screen.getByRole('heading', { name: 'Move charge to a later statement' }).closest('form') as HTMLElement
    expect(within(form).getByText('Taxi (28/09/2026, 30.00) is on the October 2026 statement.')).toBeInTheDocument()
    const statement = within(form).getByLabelText(/^Statement/)
    await waitFor(() => expect(within(statement).getAllByRole('option')).toHaveLength(13))
    expect(within(statement).getByRole('option', { name: 'November 2026' })).toBeInTheDocument()
    expect(within(statement).getByRole('option', { name: 'December 2026 (new)' })).toBeInTheDocument()

    await user.click(within(form).getByRole('button', { name: 'Move charge' }))
    expect(within(form).getByText('Select a statement.')).toBeInTheDocument()
    expect(moveChargeToStatementMock).not.toHaveBeenCalled()

    getAccountTransactionsMock.mockResolvedValue(CARD_ROWS.slice(1))
    await user.selectOptions(statement, '2026-12')
    await user.click(within(form).getByRole('button', { name: 'Move charge' }))

    expect(moveChargeToStatementMock).toHaveBeenCalledWith('c1', { year: 2026, month: 12 })
    expect(await screen.findByText('Charge moved')).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByText('Taxi')).not.toBeInTheDocument())
    expect(screen.queryByRole('heading', { name: 'Move charge to a later statement' })).not.toBeInTheDocument()
    await waitFor(() => expect(screen.getByRole('heading', { name: 'Transactions' })).toHaveFocus())
  })

  it('deletes an unpaid charge after confirmation', async () => {
    const user = userEvent.setup()
    renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

    await user.click(await screen.findByRole('button', { name: /^Delete card charge\b/ }))
    getAccountTransactionsMock.mockResolvedValue(CARD_ROWS.slice(1))
    await user.click(await dialogButton('Delete card charge', 'Delete'))

    expect(deleteExpenseMock).toHaveBeenCalledWith('c1')
    expect(await screen.findByText('Card charge deleted')).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByText('Taxi')).not.toBeInTheDocument())
  })

  it('keeps the move form open with the server message when the move is refused', async () => {
    const user = userEvent.setup()
    moveChargeToStatementMock.mockRejectedValue(new ApiError('Charges can only move to a later, unpaid statement.', 400))
    renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

    await user.click(await screen.findByRole('button', { name: /^Move card charge\b.* to a later statement$/ }))
    const statement = screen.getByLabelText(/^Statement/)
    await waitFor(() => expect(within(statement).getAllByRole('option')).toHaveLength(13))
    await user.selectOptions(statement, '2026-11')
    await user.click(screen.getByRole('button', { name: 'Move charge' }))

    expect(await screen.findByText('Charges can only move to a later, unpaid statement.')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Move charge to a later statement' })).toBeInTheDocument()
  })

  it('asks before leaving a move form with a chosen statement', async () => {
    const user = userEvent.setup()
    renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

    await user.click(await screen.findByRole('button', { name: /^Move card charge\b.* to a later statement$/ }))
    const statement = screen.getByLabelText(/^Statement/)
    await waitFor(() => expect(within(statement).getAllByRole('option')).toHaveLength(13))
    await user.selectOptions(statement, '2026-11')
    await user.click(screen.getByRole('tab', { name: 'Statements' }))

    expect(await findDialog('Discard unsaved changes?')).toBeInTheDocument()
    await user.click(await dialogButton('Discard unsaved changes?', 'Keep editing'))
    expect(screen.getByLabelText(/^Statement/)).toHaveValue('2026-11')
  })

  it('keeps the tab in the URL across tab and month changes', async () => {
    const user = userEvent.setup()
    renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

    await user.click(await screen.findByRole('tab', { name: 'Statements' }))

    expect(screen.getByText(`/cashflow/accounts/${AMEX_ID}?month=2026-10&tab=statements`)).toBeInTheDocument()
    expect(await screen.findByRole('row', { current: true })).toHaveTextContent('October 2026')
    expect(scrollIntoView).not.toHaveBeenCalled()

    fireEvent.change(screen.getByLabelText('Month'), { target: { value: '2026-09' } })

    expect(await screen.findByText(`/cashflow/accounts/${AMEX_ID}?month=2026-09&tab=statements`)).toBeInTheDocument()
    await waitFor(() => expect(screen.getByRole('row', { current: true })).toHaveTextContent('September 2026'))

    await user.click(screen.getByRole('tab', { name: 'Transactions' }))

    expect(screen.getByText(`/cashflow/accounts/${AMEX_ID}?month=2026-09`)).toBeInTheDocument()
  })

  it('[AC P60-F08-statement-payment-and-card-screen-11] pays a statement from the Statements tab and refreshes the screen', async () => {
    const user = userEvent.setup()
    markCardStatementPaidMock.mockResolvedValue({
      id: 's-oct', creditCardId: AMEX_ID, creditCardName: 'BA Amex', year: 2026, month: 10, isPaid: true, settledOn: null, outstandingTotal: 0, accumulatedOutstandingTotal: 0,
    })
    renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10&tab=statements`)

    await user.click(await screen.findByRole('button', { name: 'Pay October 2026 statement' }))
    await user.selectOptions(screen.getByLabelText(/^Bank/), BARCLAYS_ID)
    await user.click(screen.getByRole('button', { name: 'Pay statement' }))

    expect(markCardStatementPaidMock).toHaveBeenCalledWith('s-oct', { paymentSourceBankId: BARCLAYS_ID, date: '2026-10-15' })
    expect(await screen.findByText('Statement paid')).toBeInTheDocument()
    await waitFor(() => expect(getAccountStatementsMock).toHaveBeenCalledTimes(2))
    expect(getAccountMock).toHaveBeenCalledTimes(2)
    expect(screen.queryByRole('button', { name: 'Pay statement' })).not.toBeInTheDocument()
  })

  it('[AC P74-F03-part-payments-19] shows a tracked card’s statements with its minimum payment rule and no Pay', async () => {
    getAccountMock.mockImplementation((id, year, month) =>
      Promise.resolve({ ...detailFor(id, year, month), tracksPartPayments: true, minimumPaymentPercentage: null, lowestMinimumPayment: 5 }),
    )
    getAccountStatementsMock.mockResolvedValue([
      {
        ...CARD_STATEMENTS[1], status: 'Unpaid', closingDate: '2026-10-31', statementBalance: 210.45, standardBalance: 210.45,
        minimumPayment: 5, minimumPaymentSource: 'Estimated', requiredAmount: 210.45, amountPaid: 0, remainingRequired: 210.45,
      },
    ])
    renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10&tab=statements`)

    expect(await screen.findByText('Estimated: At least £5.00, percentage unknown')).toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: /Standard balance/ })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Pay October 2026 statement' })).not.toBeInTheDocument()
  })

  it('[AC P74-F03-part-payments-04] records a payment on a tracked card, says how it was applied and refreshes the statements', async () => {
    const user = userEvent.setup()
    getAccountMock.mockImplementation((id, year, month) =>
      Promise.resolve({ ...detailFor(id, year, month), tracksPartPayments: true, allowedActions: ['AddCharge', 'RecordCardPayment'] }),
    )
    getAccountStatementsMock.mockResolvedValue([
      {
        ...CARD_STATEMENTS[1], status: 'Unpaid', closingDate: '2026-10-05', statementBalance: 210.45, standardBalance: 210.45,
        minimumPayment: 5, minimumPaymentSource: 'Estimated', requiredAmount: 210.45, amountPaid: 0, remainingRequired: 210.45,
      },
    ])
    createCardPaymentMock.mockReset().mockResolvedValue({ transferId: 'p1', amount: 210.45, lines: [{ kind: 'Statement', year: 2026, month: 10, amount: 210.45 }] })
    renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10&tab=statements`)
    await waitFor(() => expect(screen.getByRole('button', { name: 'Record payment' })).toBeEnabled())

    await user.click(screen.getByRole('button', { name: 'Record payment' }))
    const form = screen.getByRole('form', { name: 'Record payment' })
    expect(within(form).getByLabelText(/^Date/)).toHaveFocus()
    await waitFor(() => expect(within(form).getByRole('textbox', { name: /^Amount/ })).toHaveValue('210.45'))
    await user.selectOptions(within(form).getByRole('combobox', { name: /^From/ }), BARCLAYS_ID)
    const loadsBefore = getAccountStatementsMock.mock.calls.length
    await user.click(within(form).getByRole('button', { name: 'Record payment' }))

    expect(await screen.findByText('£210.45 recorded: £210.45 to the October statement.')).toBeInTheDocument()
    expect(createCardPaymentMock).toHaveBeenCalledWith({ cardId: AMEX_ID, bankId: BARCLAYS_ID, date: '2026-10-15', amount: 210.45, note: null })
    await waitFor(() => expect(getAccountStatementsMock.mock.calls.length).toBeGreaterThan(loadsBefore))
    expect(screen.queryByRole('form', { name: 'Record payment' })).not.toBeInTheDocument()
  })

  describe('what you owe today', () => {
    const panel = () => screen.findByRole('region', { name: 'What you owe today' })

    beforeEach(() => {
      getAccountMock.mockImplementation((id, year, month) =>
        Promise.resolve({ ...detailFor(id, year, month), tracksPartPayments: id === AMEX_ID, allowedActions: ['AddCharge', 'RecordCardPayment'] }),
      )
    })

    it('sits between the header and the action bar', async () => {
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

      const region = await panel()
      const header = screen.getByRole('heading', { level: 1, name: 'BA Amex' })
      const action = screen.getByRole('button', { name: 'Record payment' })
      expect(header.compareDocumentPosition(region)).toBe(Node.DOCUMENT_POSITION_FOLLOWING)
      expect(region.compareDocumentPosition(action)).toBe(Node.DOCUMENT_POSITION_FOLLOWING)
    })

    it('[AC P74-F04-balance-breakdown-03] keeps the breakdown when the month changes', async () => {
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)
      expect(await within(await panel()).findByText('£211.18')).toBeInTheDocument()

      fireEvent.change(screen.getByLabelText('Month'), { target: { value: '2026-08' } })
      expect(await screen.findByText('August 2026 statement')).toBeInTheDocument()

      expect(within(await panel()).getByText('£211.18')).toBeInTheDocument()
      expect(getCardBreakdownMock).toHaveBeenCalledExactlyOnceWith(AMEX_ID)
    })

    it('[AC P74-F04-balance-breakdown-06] updates the warnings after a payment', async () => {
      const user = userEvent.setup()
      getCardBreakdownMock
        .mockResolvedValueOnce(cardBreakdown({ warnings: [cardWarning({ kind: 'DueSoon', date: '2026-10-20', year: 2026, month: 9 })] }))
        .mockResolvedValue(cardBreakdown({ toPay: null, totalOwed: 97.94 }))
      createCardPaymentMock.mockReset().mockResolvedValue({ transferId: 'p1', amount: 113.24, lines: [] })
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)
      expect(await screen.findByText('£113.24 is due by 20 Oct for the September statement.')).toBeInTheDocument()

      await user.click(await enabledButton('Record payment'))
      const form = screen.getByRole('form', { name: 'Record payment' })
      await user.type(await within(form).findByRole('textbox', { name: /^Amount/ }), '113.24')
      await user.selectOptions(within(form).getByRole('combobox', { name: /^From/ }), BARCLAYS_ID)
      await user.click(within(form).getByRole('button', { name: 'Record payment' }))

      await waitFor(() => expect(screen.queryByText(/is due by 20 Oct/)).not.toBeInTheDocument())
      expect(getCardBreakdownMock).toHaveBeenCalledTimes(2)
    })

    it('[AC P74-F04-balance-breakdown-14] shows no panel on an untracked card and asks for no breakdown', async () => {
      getAccountMock.mockImplementation((id, year, month) => Promise.resolve(detailFor(id, year, month)))
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

      expect(await screen.findByText('Taxi')).toBeInTheDocument()
      expect(screen.queryByRole('region', { name: 'What you owe today' })).not.toBeInTheDocument()
      expect(getCardBreakdownMock).not.toHaveBeenCalled()
    })

    describe('links', () => {
      const CARD = `/cashflow/accounts/${AMEX_ID}`
      const OCTOBER_CHARGES = [
        accountTransactionRow({ id: 'c-dyas', kind: 'CardCharge', date: '2026-10-04', description: 'Dyas kettle', amount: -97.94, canEdit: true }),
        accountTransactionRow({ id: 'c-taxi', kind: 'CardCharge', date: '2026-10-10', description: 'Taxi', amount: -30, canEdit: true }),
      ]
      const JANUARY_CHARGE = accountTransactionRow({ id: 'c-jan', kind: 'CardCharge', date: '2027-01-02', description: 'New year', amount: -5, canEdit: true })
      const transactionsHeading = () => screen.getByRole('heading', { name: 'Transactions' })
      const followLink = async (name: RegExp) => userEvent.click(await within(await panel()).findByRole('link', { name }))

      beforeEach(() => {
        getAccountTransactionsMock.mockImplementation((_, year) => Promise.resolve(year === 2027 ? [JANUARY_CHARGE] : OCTOBER_CHARGES))
        getCardBreakdownMock.mockResolvedValue(
          cardBreakdown({
            lines: [
              cardBreakdownLine({ kind: 'Statement', amount: 113.24, year: 2026, month: 9 }),
              cardBreakdownLine({ kind: 'Offer', amount: 97.94, year: 2026, month: 10, expenseId: 'c-dyas', description: 'Robert Dyas' }),
              cardBreakdownLine({ kind: 'Offer', amount: 10, year: 2026, month: 10, expenseId: 'c-gone', description: 'Moved charge' }),
              cardBreakdownLine({ kind: 'NewPurchases', amount: 5, year: 2027, month: 1 }),
            ],
          }),
        )
      })

      it('[AC P74-F04-balance-breakdown-15] opens a statement line on its row, with focus on the Statements heading', async () => {
        renderScreen(`${CARD}?month=2026-10`)

        await followLink(/^September statement/)

        expect(screen.getByText(`${CARD}?month=2026-09&tab=statements`)).toBeInTheDocument()
        const row = await screen.findByRole('row', { current: true })
        expect(row).toHaveTextContent('September 2026')
        expect(screen.getByRole('heading', { name: 'Statements' })).toHaveFocus()
        expect(scrollIntoView.mock.contexts).toEqual([row])
      })

      it('[AC P74-F04-balance-breakdown-15] opens an offer line on its highlighted charge, without its edit form, and drops it with the month', async () => {
        renderScreen(`${CARD}?month=2026-09&tab=statements`)

        await followLink(/^Robert Dyas/)

        expect(screen.getByText(`${CARD}?month=2026-10&charge=c-dyas`)).toBeInTheDocument()
        const row = await screen.findByRole('row', { current: true })
        expect(row).toHaveTextContent('Dyas kettle')
        expect(transactionsHeading()).toHaveFocus()
        expect(scrollIntoView).toHaveBeenCalled()
        expect(screen.queryByRole('form')).not.toBeInTheDocument()

        fireEvent.change(screen.getByLabelText('Month'), { target: { value: '2026-08' } })

        expect(await screen.findByText(`${CARD}?month=2026-08`)).toBeInTheDocument()
        expect(screen.queryByRole('row', { current: true })).not.toBeInTheDocument()
      })

      it('keeps its links on the card it shows when another account fails to load', async () => {
        renderScreen(`${CARD}?month=2026-10`)
        const link = await within(await panel()).findByRole('link', { name: /^September statement/ })
        getAccountMock.mockRejectedValue(new Error('down'))

        await userEvent.click(screen.getByRole('combobox', { name: 'Account' }))
        await userEvent.click(await screen.findByRole('option', { name: /Barclays/ }))

        expect(await screen.findByRole('alert')).toBeInTheDocument()
        expect(link).toBeInTheDocument()
        expect(link).toHaveAttribute('href', `${CARD}?month=2026-09&tab=statements`)
      })

      it('moves focus to the heading once the month loads when a charge is opened from a load error', async () => {
        getAccountMock.mockImplementationOnce((id, year, month) => Promise.resolve({ ...detailFor(id, year, month), tracksPartPayments: true })).mockRejectedValueOnce(new Error('down'))
        renderScreen(`${CARD}?month=2026-10`)
        await panel()
        fireEvent.change(screen.getByLabelText('Month'), { target: { value: '2026-08' } })
        expect(await screen.findByRole('alert')).toBeInTheDocument()

        await followLink(/^Robert Dyas/)

        expect(await screen.findByRole('row', { current: true })).toHaveTextContent('Dyas kettle')
        expect(transactionsHeading()).toHaveFocus()
      })

      it('brings the charge into view when the user scrolled before following its link', async () => {
        renderScreen(`${CARD}?month=2026-10`)
        await within(await panel()).findByRole('link', { name: /^Robert Dyas/ })
        fireEvent.wheel(document.body)

        await followLink(/^Robert Dyas/)

        expect(scrollIntoView.mock.contexts).toEqual([screen.getByRole('row', { current: true })])
      })

      describe('reached before what you owe today has loaded', () => {
        const breakdown = cardBreakdown()
        const CHARGE_URL = `${CARD}?month=2026-10&charge=c-dyas`

        async function openChargeBeforePanel() {
          const request = deferred<typeof breakdown>()
          getCardBreakdownMock.mockReturnValue(request.promise)
          renderScreen(CHARGE_URL)
          const row = await screen.findByRole('row', { current: true })
          await waitFor(() => expect(getCardBreakdownMock).toHaveBeenCalled())
          expect(scrollIntoView).not.toHaveBeenCalled()
          return { request, row }
        }

        it('brings the charge of the address into view once the panel has its final size', async () => {
          const { request, row } = await openChargeBeforePanel()

          await act(async () => request.resolve(breakdown))

          expect(scrollIntoView.mock.contexts).toEqual([row])
        })

        it('brings the charge into view when the panel fails to load, and stays there when it loads on Try again', async () => {
          const { request, row } = await openChargeBeforePanel()
          await act(async () => request.reject(new Error('down')))
          expect(scrollIntoView.mock.contexts).toEqual([row])
          getCardBreakdownMock.mockResolvedValue(breakdown)

          await userEvent.click(within(await panel()).getByRole('button', { name: 'Try again' }))

          expect(await screen.findByText('£211.18')).toBeInTheDocument()
          expect(scrollIntoView).toHaveBeenCalledOnce()
        })

        it('waits for its own panel when Back comes from a card whose panel failed', async () => {
          const request = deferred<typeof breakdown>()
          getAccountMock.mockImplementation((id, year, month) => Promise.resolve({ ...detailFor(AMEX_ID, year, month), id, tracksPartPayments: true }))
          getCardBreakdownMock.mockImplementation((id) => (id === AMEX_ID ? request.promise : Promise.reject(new Error('down'))))
          renderScreen(`/cashflow/accounts/${VISA_ID}?month=2026-10`, [CHARGE_URL])
          await within(await panel()).findByRole('button', { name: 'Try again' })

          await userEvent.click(screen.getByRole('button', { name: 'Browser back' }))
          const row = await screen.findByRole('row', { current: true })
          await waitFor(() => expect(getCardBreakdownMock).toHaveBeenCalledWith(AMEX_ID))
          expect(scrollIntoView).not.toHaveBeenCalled()
          await act(async () => request.resolve(breakdown))

          expect(scrollIntoView.mock.contexts).toEqual([row])
        })

        it('brings the statement a bank payment links to into view once the panel has loaded, with focus moved at once', async () => {
          const request = deferred<typeof breakdown>()
          getCardBreakdownMock.mockReturnValue(request.promise)
          getAccountTransactionsMock.mockResolvedValue([CARD_PAYMENT_ROW])
          renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
          await userEvent.click(await screen.findByRole('button', { name: CARD_PAYMENT_EDIT }))
          const row = await screen.findByRole('row', { current: true })
          expect(screen.getByRole('heading', { name: 'Statements' })).toHaveFocus()
          await waitFor(() => expect(getCardBreakdownMock).toHaveBeenCalled())
          expect(scrollIntoView).not.toHaveBeenCalled()

          await act(async () => request.resolve(breakdown))

          expect(scrollIntoView.mock.contexts).toEqual([row])
        })

        it('leaves the screen where the user scrolled it meanwhile', async () => {
          const { request } = await openChargeBeforePanel()
          fireEvent.wheel(document.body)

          await act(async () => request.resolve(breakdown))

          expect(scrollIntoView).not.toHaveBeenCalled()
        })
      })

      it('opens the new purchases on the transactions of their month', async () => {
        renderScreen(`${CARD}?month=2026-10`)

        await followLink(/^Not yet on a statement/)

        expect(await screen.findByText('New year')).toBeInTheDocument()
        expect(screen.getByText(`${CARD}?month=2027-01`)).toBeInTheDocument()
        expect(transactionsHeading()).toHaveFocus()
      })

      it('shows the month with nothing highlighted, and no error, when the charge is no longer in it', async () => {
        renderScreen(`${CARD}?month=2026-10`)

        await followLink(/^Moved charge/)

        expect(await screen.findByText('Dyas kettle')).toBeInTheDocument()
        expect(screen.queryByRole('row', { current: true })).not.toBeInTheDocument()
        expect(screen.queryByRole('alert')).not.toBeInTheDocument()
        expect(transactionsHeading()).toHaveFocus()
      })

      it('shows the charge again when its link is already the URL and a filter hides it', async () => {
        renderScreen(`${CARD}?month=2026-10`)
        await followLink(/^Robert Dyas/)
        await userEvent.click(screen.getByRole('button', { name: 'Filter by Description' }))
        fireEvent.change(screen.getByRole('searchbox', { name: 'Description contains' }), { target: { value: 'Taxi' } })
        expect(screen.queryByText('Dyas kettle')).not.toBeInTheDocument()

        await followLink(/^Robert Dyas/)

        expect(screen.getByRole('row', { current: true })).toHaveTextContent('Dyas kettle')
        expect(transactionsHeading()).toHaveFocus()
        expect(scrollIntoView).toHaveBeenCalledTimes(2)
      })

      it('keeps a filter typed after the link when the month changes', async () => {
        renderScreen(`${CARD}?month=2026-10`)
        await followLink(/^Robert Dyas/)
        await userEvent.click(screen.getByRole('button', { name: 'Filter by Description' }))
        fireEvent.change(screen.getByRole('searchbox', { name: 'Description contains' }), { target: { value: 'Taxi' } })

        fireEvent.change(screen.getByLabelText('Month'), { target: { value: '2026-08' } })

        expect(await screen.findByText('Taxi')).toBeInTheDocument()
        expect(screen.queryByText('Dyas kettle')).not.toBeInTheDocument()
      })

      it('[AC P74-F04-balance-breakdown-15] asks before a link discards unsaved changes, and follows it only on Discard', async () => {
        const user = userEvent.setup()
        renderScreen(`${CARD}?month=2026-10`)
        await user.click(await enabledButton('Record payment'))
        const amount = await screen.findByRole('textbox', { name: /^Amount/ })
        fireEvent.change(amount, { target: { value: '12' } })

        await followLink(/^September statement/)
        await user.click(await dialogButton('Discard unsaved changes?', 'Keep editing'))

        expect(screen.getByText(`${CARD}?month=2026-10`)).toBeInTheDocument()
        expect(amount).toHaveValue('12')

        await followLink(/^September statement/)
        await user.click(await dialogButton('Discard unsaved changes?', 'Discard'))

        expect(await screen.findByText(`${CARD}?month=2026-09&tab=statements`)).toBeInTheDocument()
        expect(screen.queryByRole('form', { name: 'Record payment' })).not.toBeInTheDocument()
        await waitFor(() => expect(screen.getByRole('heading', { name: 'Statements', hidden: true })).toHaveFocus())
      })
    })

    it('leaves the rest of the screen usable when the breakdown fails, and retries it alone', async () => {
      const user = userEvent.setup()
      getCardBreakdownMock.mockRejectedValueOnce(new Error('down'))
      renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10`)

      const region = await panel()
      expect(await screen.findByText('Taxi')).toBeInTheDocument()
      await user.click(await within(region).findByRole('button', { name: 'Try again' }))

      expect(await within(region).findByText('£211.18')).toBeInTheDocument()
      expect(getAccountMock).toHaveBeenCalledTimes(1)
    })
  })

  it('asks before a tab change discards an unsaved payment', async () => {
    const user = userEvent.setup()
    renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10&tab=statements`)

    await user.click(await screen.findByRole('button', { name: 'Pay October 2026 statement' }))
    await user.selectOptions(screen.getByLabelText(/^Bank/), BARCLAYS_ID)
    await user.click(screen.getByRole('tab', { name: 'Transactions' }))
    await user.click(await dialogButton('Discard unsaved changes?', 'Keep editing'))

    await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
    expect(screen.getByLabelText(/^Bank/)).toHaveValue(BARCLAYS_ID)

    await user.click(screen.getByRole('tab', { name: 'Transactions' }))
    await user.click(await dialogButton('Discard unsaved changes?', 'Discard'))

    expect(await screen.findByRole('tab', { name: 'Transactions', selected: true })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Pay statement' })).not.toBeInTheDocument()
  })

  it('saves a due date from the Statements tab, shows the toast and reloads the statements', async () => {
    const user = userEvent.setup()
    renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10&tab=statements`)

    await user.click(await screen.findByRole('button', { name: 'Set the October 2026 due date' }))
    fireEvent.change(screen.getByLabelText(/^Due date/), { target: { value: '2026-10-25' } })
    await user.click(screen.getByRole('button', { name: 'Save due date' }))

    expect(setStatementDueDateMock).toHaveBeenCalledWith(AMEX_ID, 2026, 10, { dueDate: '2026-10-25' })
    expect(await screen.findByText('Due date saved')).toBeInTheDocument()
    await waitFor(() => expect(getAccountStatementsMock).toHaveBeenCalledTimes(2))
  })

  it('asks before a tab change discards an edited due date', async () => {
    const user = userEvent.setup()
    renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10&tab=statements`)

    await user.click(await screen.findByRole('button', { name: 'Set the October 2026 due date' }))
    fireEvent.change(screen.getByLabelText(/^Due date/), { target: { value: '2026-10-25' } })
    await user.click(screen.getByRole('tab', { name: 'Transactions' }))
    await user.click(await dialogButton('Discard unsaved changes?', 'Discard'))

    expect(await screen.findByRole('tab', { name: 'Transactions', selected: true })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Save due date' })).not.toBeInTheDocument()
  })

  it('keeps one form open: opening Pay closes an untouched due-date form', async () => {
    const user = userEvent.setup()
    renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10&tab=statements`)

    await user.click(await screen.findByRole('button', { name: 'Set the October 2026 due date' }))
    await user.click(screen.getByRole('button', { name: 'Pay October 2026 statement' }))

    expect(screen.queryByRole('button', { name: 'Save due date' })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Pay statement' })).toBeInTheDocument()
  })

  it('shows no Pay or Unmark on an inactive card', async () => {
    getAccountMock.mockImplementation((id, year, month) => Promise.resolve({ ...detailFor(id, year, month), isActive: false }))
    renderScreen(`/cashflow/accounts/${AMEX_ID}?month=2026-10&tab=statements`)

    expect(await screen.findByText('Paid 512.30 on 12 Oct 2026 from Barclays')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^(Pay|Unmark) / })).not.toBeInTheDocument()
  })
})
