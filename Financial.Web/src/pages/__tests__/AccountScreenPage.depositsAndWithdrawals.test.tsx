import {
  resetAccountScreenMocks,
  BARCLAYS_ID,
  ACCOUNTS,
  CATEGORIES,
  INCOME_SOURCES,
  RESERVA_ID,
  BONUS_SOURCE,
  movementRow,
  withPotsAccount,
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
  createIncomeMock,
  getPotsMock,
  createPotDepositMock,
  createPotWithdrawalMock,
  updatePotWithdrawalMock,
  getPotOperationMock,
  deletePotOperationMock,
  getIncomesByMonthMock,
} from '../../test/accountScreenPageHarness'
import { act, fireEvent, screen, waitFor, within } from '../../test/renderWithFluent'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it } from 'vitest'
import { ApiError } from '../../api/apiError'
import type { CategoryDto, IncomeDto, PotOperationDto } from '../../api/types'
import { accountTransactionRow } from '../../test/accountTransactionRow'
import { accountDetail, potsAccount } from '../../test/account'
import { deferred } from '../../test-utils/deferred'

beforeEach(resetAccountScreenMocks)

describe('AccountScreenPage deposit and withdrawal forms', () => {
  const OPERATION_LINK = { operationId: 'op1', kind: 'Deposit', potsAccountId: RESERVA_ID, year: 2026, month: 10, incomeId: null }
  const DEPOSIT: PotOperationDto = {
    operationId: 'op1',
    kind: 'Deposit',
    potsAccountId: RESERVA_ID,
    date: '2026-10-05',
    description: 'Ramsay bonus',
    amount: 90,
    into: 'ActivePots',
    potId: null,
    bankId: null,
    categoryId: null,
    incomeId: null,
    creditCardId: null,
    statementYear: null,
    statementMonth: null,
    isPending: false,
    investmentWithdrawal: null,
    investmentWithdrawalBankId: null,
    investmentWithdrawalDate: null,
    roundUpAmount: null,
    fundingLines: [{ bankId: BARCLAYS_ID, amount: 90 }],
  }
  const WITHDRAWAL: PotOperationDto = {
    operationId: 'op2',
    kind: 'Withdrawal',
    potsAccountId: RESERVA_ID,
    date: '2026-10-09',
    description: 'Boots',
    amount: 20,
    into: null,
    incomeId: null,
    creditCardId: null,
    statementYear: null,
    statementMonth: null,
    isPending: false,
    investmentWithdrawal: null,
    investmentWithdrawalBankId: null,
    investmentWithdrawalDate: null,
    roundUpAmount: null,
    potId: 'pot-trips',
    bankId: BARCLAYS_ID,
    categoryId: 'category-home',
    fundingLines: [],
  }
  const LINKED_ROW_EDIT = /^Edit deposit Ramsay bonus, /
  const LINKED_ROW_DELETE = /^Delete deposit Ramsay bonus, /
  const linkedRow = (operation = OPERATION_LINK, description = 'Ramsay bonus') =>
    movementRow({ id: `m-${operation.operationId}`, description }, { canEdit: false, operation })

  function bankWithWithdrawFromPots() {
    const reserva = potsAccount({ id: RESERVA_ID, name: 'Reserva' })
    getAccountsMock.mockResolvedValue([...ACCOUNTS, reserva])
    withActions(['WithdrawFromPots'])
  }

  it('[AC P60-F10-linked-deposit-withdrawal-and-pots-screen-03] saves a deposit from the Pots account, says so, refreshes the pots and returns focus', async () => {
    const user = userEvent.setup()
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10`)
    await screen.findByRole('table', { name: 'Pots' })
    const deposit = screen.getByRole('button', { name: 'New deposit' })
    await waitFor(() => expect(deposit).toBeEnabled())
    expect(deposit).toHaveAttribute('aria-expanded', 'false')

    await user.click(deposit)
    const form = await operationForm('New deposit')
    expect(deposit).toHaveAttribute('aria-expanded', 'true')
    await within(form).findByRole('table', { name: 'Split preview' })
    expect(within(form).getByRole('radio', { name: 'Manual' })).toHaveFocus()
    fireEvent.change(within(form).getAllByLabelText(/^Amount \(GBP\)/)[0], { target: { value: '90' } })
    fireEvent.change(within(form).getByLabelText(/^Description/), { target: { value: 'Ramsay bonus' } })
    await user.click(within(form).getByRole('checkbox', { name: /No bank/ }))
    const potsReadsBeforeSave = getPotsMock.mock.calls.length
    await user.click(within(form).getByRole('button', { name: 'Add deposit' }))

    await waitFor(() =>
      expect(createPotDepositMock).toHaveBeenCalledWith(RESERVA_ID, {
        amount: 90,
        date: '2026-10-15',
        description: 'Ramsay bonus',
        potId: null,
        fundingLines: [],
      }),
    )
    expect(await screen.findByText('Deposit saved')).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByRole('form', { name: 'New deposit' })).not.toBeInTheDocument())
    await waitFor(() => expect(getPotsMock.mock.calls.length).toBeGreaterThan(potsReadsBeforeSave))
    await waitFor(() => expect(deposit).toHaveFocus())
  })

  it('asks before discarding a changed deposit', async () => {
    const user = userEvent.setup()
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10`)
    await screen.findByRole('table', { name: 'Pots' })
    await waitFor(() => expect(screen.getByRole('button', { name: 'New deposit' })).toBeEnabled())
    await user.click(screen.getByRole('button', { name: 'New deposit' }))
    await user.type(within(await operationForm('New deposit')).getByLabelText(/^Description/), 'x')

    await user.click(screen.getByRole('button', { name: 'New withdrawal' }))
    await user.click(await dialogButton('Discard unsaved changes?', 'Discard'))

    expect(await operationForm('New withdrawal')).toBeInTheDocument()
    expect(screen.queryByRole('form', { name: 'New deposit' })).not.toBeInTheDocument()
  })

  it('[AC P60-F10-linked-deposit-withdrawal-and-pots-screen-07] Deposit from an income opens the shared income form with the split ticked, this Pots account and an unlocked bank, and closes after saving', async () => {
    const user = userEvent.setup()
    getIncomeSourcesMock.mockResolvedValue([...INCOME_SOURCES, BONUS_SOURCE])
    createIncomeMock.mockResolvedValue({ id: 'i1', date: '2026-10-15', incomeSourceId: 'source-bonus', incomeSourceName: 'Bonus', grossValue: null, netValue: 100, bankId: BARCLAYS_ID, bankName: 'Barclays', description: null, potsAccountId: RESERVA_ID, hasLinkedDeposit: true, fundingLines: [] })
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10`)
    await screen.findByRole('table', { name: 'Pots' })
    await waitFor(() => expect(screen.getByRole('button', { name: 'New deposit' })).toBeEnabled())
    await user.click(screen.getByRole('button', { name: 'New deposit' }))
    const depositForm = await operationForm('New deposit')
    await user.click(within(depositForm).getByRole('radio', { name: 'From an income' }))
    await user.click(within(depositForm).getByRole('button', { name: 'Continue to the income form' }))

    expect(await screen.findByRole('heading', { name: 'New income' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'New deposit' })).toHaveAttribute('aria-expanded', 'true')
    expect(screen.getByLabelText(/^Source/)).toHaveValue('source-bonus')
    expect(screen.getByRole('checkbox', { name: 'Split to pots' })).toBeChecked()
    await waitFor(() => expect(screen.getByLabelText(/^Pots account/)).toHaveValue(RESERVA_ID))
    await waitFor(() => expect(screen.getByLabelText(/^Date/)).toHaveFocus())
    fireEvent.change(screen.getByLabelText(/^Bank/), { target: { value: BARCLAYS_ID } })
    fireEvent.change(screen.getByLabelText(/^Net value/), { target: { value: '100' } })
    await user.click(within(await operationForm('New income')).getByRole('button', { name: 'Add income' }))

    await waitFor(() => expect(createIncomeMock).toHaveBeenCalled())
    expect(createIncomeMock.mock.calls[0][0]).toMatchObject({ incomeSourceId: 'source-bonus', bankId: BARCLAYS_ID, potsAccountId: RESERVA_ID })
    expect(await screen.findByText('Deposit saved')).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByRole('heading', { name: 'New income' })).not.toBeInTheDocument())
  })

  it('[AC P60-F10-linked-deposit-withdrawal-and-pots-screen-07] Withdraw from pots on a bank sends what Withdraw on the Pots account sends', async () => {
    const user = userEvent.setup()
    bankWithWithdrawFromPots()
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
    const action = await screen.findByRole('button', { name: 'Withdraw from pots' })
    await waitFor(() => expect(action).toBeEnabled())

    await user.click(action)
    const form = await operationForm('Withdraw from pots')
    expect(action).toHaveAttribute('aria-expanded', 'true')
    await waitFor(() => expect(within(form).getByLabelText(/^Pot\b/)).toHaveValue('pot-home'))
    expect(getPotsMock).toHaveBeenCalledWith(RESERVA_ID, 2026, 10)
    fireEvent.change(within(form).getByLabelText(/^Description/), { target: { value: 'Boots' } })
    fireEvent.change(within(form).getByLabelText(/^Amount/), { target: { value: '20' } })
    await waitFor(() => expect(within(form).getByLabelText(/^Category/)).toHaveValue('category-home'))
    await user.click(within(form).getByRole('button', { name: 'Withdraw from pots' }))

    await waitFor(() =>
      expect(createPotWithdrawalMock).toHaveBeenCalledWith(RESERVA_ID, {
        potId: 'pot-home',
        amount: 20,
        date: '2026-10-15',
        description: 'Boots',
        bankId: BARCLAYS_ID,
        categoryId: 'category-home',
        creditCardId: null,
        statementYear: null,
        statementMonth: null,
        roundUpAmount: 0,
        isPending: false,
        confirmed: false,
      }),
    )
    expect(await screen.findByText('Withdrawal saved')).toBeInTheDocument()
    await waitFor(() => expect(action).toHaveFocus())
  })

  it('[AC P60-F10-linked-deposit-withdrawal-and-pots-screen-07] Withdraw on the Pots account through the same bank sends the same request', async () => {
    const user = userEvent.setup()
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10`)
    await screen.findByRole('table', { name: 'Pots' })
    await waitFor(() => expect(screen.getByRole('button', { name: 'New withdrawal' })).toBeEnabled())

    await user.click(screen.getByRole('button', { name: 'New withdrawal' }))
    const form = await operationForm('New withdrawal')
    await waitFor(() => expect(within(form).getByLabelText(/^Pot\b/)).toHaveValue('pot-home'))
    fireEvent.change(within(form).getByLabelText(/^Description/), { target: { value: 'Boots' } })
    fireEvent.change(within(form).getByLabelText(/^Amount/), { target: { value: '20' } })
    await user.click(within(form).getByRole('radio', { name: 'Bank' }))
    fireEvent.change(within(form).getByRole('combobox', { name: /^Bank/ }), { target: { value: BARCLAYS_ID } })
    await user.click(within(form).getByRole('button', { name: 'Add withdrawal' }))

    await waitFor(() =>
      expect(createPotWithdrawalMock).toHaveBeenCalledWith(RESERVA_ID, {
        potId: 'pot-home',
        amount: 20,
        date: '2026-10-15',
        description: 'Boots',
        bankId: BARCLAYS_ID,
        categoryId: 'category-home',
        creditCardId: null,
        statementYear: null,
        statementMonth: null,
        roundUpAmount: 0,
        isPending: false,
        confirmed: false,
      }),
    )
  })

  it("opens a linked Pots row's operation from its Edit icon, and takes it out of the URL on Cancel", async () => {
    const user = userEvent.setup()
    getPotOperationMock.mockResolvedValue(DEPOSIT)
    withPotsAccount([linkedRow()])
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions`)

    const edit = await screen.findByRole('button', { name: LINKED_ROW_EDIT })
    expect(screen.queryByRole('link', { name: 'Ramsay bonus' })).not.toBeInTheDocument()
    await user.click(edit)
    expect(screen.getByText(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions&operation=op1`)).toBeInTheDocument()

    const form = await operationForm('Edit deposit')
    expect(getPotOperationMock).toHaveBeenCalledWith('op1')
    await waitFor(() => expect(within(form).getByRole('group', { name: 'Funding line 1' })).toBeInTheDocument())
    await user.click(within(form).getByRole('button', { name: 'Cancel' }))

    await waitFor(() => expect(screen.queryByRole('form', { name: 'Edit deposit' })).not.toBeInTheDocument())
    await waitFor(() => expect(screen.getByText(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions`)).toBeInTheDocument())
    expect(screen.getByRole('button', { name: LINKED_ROW_EDIT })).toHaveFocus()
  })

  it("deletes a linked Pots row's whole operation from its Delete icon after confirmation", async () => {
    const user = userEvent.setup()
    deletePotOperationMock.mockResolvedValue(undefined)
    withPotsAccount([linkedRow()])
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions`)

    await user.click(await screen.findByRole('button', { name: LINKED_ROW_DELETE }))
    expect(await findDialog('Delete deposit')).toHaveTextContent('Its pot lines and any bank expenses are deleted with it.')
    await user.click(await dialogButton('Delete deposit', 'Delete'))

    await waitFor(() => expect(deletePotOperationMock).toHaveBeenCalledWith('op1'))
    expect(await screen.findByText('Deposit deleted')).toBeInTheDocument()
    expect(getPotOperationMock).not.toHaveBeenCalled()
  })

  it("moves focus to the next row's Delete after a row deletes its operation and the month reloads", async () => {
    const user = userEvent.setup()
    deletePotOperationMock.mockResolvedValue(undefined)
    const remaining = linkedRow({ ...OPERATION_LINK, operationId: 'op2' }, 'Boots refund')
    withPotsAccount([linkedRow(), remaining])
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions`)
    const remove = await screen.findByRole('button', { name: LINKED_ROW_DELETE })
    getAccountTransactionsMock.mockResolvedValue([remaining])

    await user.click(remove)
    await user.click(await dialogButton('Delete deposit', 'Delete'))

    await waitFor(() => expect(screen.queryByText('Ramsay bonus')).not.toBeInTheDocument())
    await waitFor(() => expect(screen.getByRole('button', { name: /^Delete deposit Boots refund, / })).toHaveFocus())
  })

  it('keeps an unrelated open form and its input when a row deletes an operation', async () => {
    const user = userEvent.setup()
    deletePotOperationMock.mockResolvedValue(undefined)
    withPotsAccount([linkedRow()])
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions`)
    const deposit = await screen.findByRole('button', { name: 'New deposit' })
    await waitFor(() => expect(deposit).toBeEnabled())
    await user.click(deposit)
    await user.type(within(await operationForm('New deposit')).getByLabelText(/^Description/), 'typed')

    await user.click(screen.getByRole('button', { name: LINKED_ROW_DELETE }))
    await user.click(await dialogButton('Delete deposit', 'Delete'))

    expect(await screen.findByText('Deposit deleted')).toBeInTheDocument()
    const form = screen.getByRole('form', { name: 'New deposit' })
    expect(within(form).getByLabelText(/^Description/)).toHaveValue('typed')
    await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
    expect(form).not.toContainElement(document.activeElement as HTMLElement)
  })

  it('opens a withdrawal from the address alone, saves it and clears the address', async () => {
    const user = userEvent.setup()
    getPotOperationMock.mockResolvedValue(WITHDRAWAL)
    updatePotWithdrawalMock.mockResolvedValue(WITHDRAWAL)
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions&operation=op2`)

    const form = await operationForm('Edit withdrawal')
    await waitFor(() => expect(within(form).getByLabelText(/^Pot\b/)).toHaveValue('pot-trips'))
    await user.click(within(form).getByRole('button', { name: 'Save' }))

    await waitFor(() => expect(updatePotWithdrawalMock).toHaveBeenCalledWith(RESERVA_ID, 'op2', expect.objectContaining({ potId: 'pot-trips', amount: 20 })))
    expect(await screen.findByText('Withdrawal saved')).toBeInTheDocument()
    await waitFor(() => expect(screen.getByText(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions`)).toBeInTheDocument())
  })

  it("keeps the form open when its own row's Edit icon is pressed again", async () => {
    const user = userEvent.setup()
    getPotOperationMock.mockResolvedValue(DEPOSIT)
    withPotsAccount([linkedRow()])
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions`)
    await user.click(await screen.findByRole('button', { name: LINKED_ROW_EDIT }))
    await operationForm('Edit deposit')

    await user.click(screen.getByRole('button', { name: LINKED_ROW_EDIT }))

    expect(screen.getByRole('form', { name: 'Edit deposit' })).toBeInTheDocument()
    expect(screen.getByText(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions&operation=op1`)).toBeInTheDocument()
    expect(getPotOperationMock).toHaveBeenCalledOnce()
  })

  it('asks before an opening operation replaces a changed form', async () => {
    const user = userEvent.setup()
    const pendingLoad = deferred<PotOperationDto>()
    getPotOperationMock.mockReturnValue(pendingLoad.promise)
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&operation=op1`)
    const deposit = await screen.findByRole('button', { name: 'New deposit' })
    await waitFor(() => expect(deposit).toBeEnabled())
    await waitFor(() => expect(getPotOperationMock).toHaveBeenCalled())
    await user.click(deposit)
    await user.type(within(await operationForm('New deposit')).getByLabelText(/^Description/), 'typed')

    pendingLoad.resolve(DEPOSIT)

    await user.click(await dialogButton('Discard unsaved changes?', 'Discard'))
    const form = await operationForm('Edit deposit')
    await user.click(within(form).getByRole('button', { name: 'Cancel' }))

    await waitFor(() => expect(screen.queryByRole('form', { name: 'Edit deposit' })).not.toBeInTheDocument())
    await waitFor(() => expect(screen.getByText(`/cashflow/accounts/${RESERVA_ID}?month=2026-10`)).toBeInTheDocument())
  })

  it('says while the deposit named in the address loads', async () => {
    const pendingLoad = deferred<PotOperationDto>()
    getPotOperationMock.mockReturnValue(pendingLoad.promise)
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&operation=op1`)

    expect(await screen.findByText('Loading the deposit or withdrawal…')).toBeInTheDocument()

    pendingLoad.resolve(DEPOSIT)

    expect(await operationForm('Edit deposit')).toBeInTheDocument()
    expect(screen.queryByText('Loading the deposit or withdrawal…')).not.toBeInTheDocument()
  })

  it('reads the deposit named in the address only once the form options have loaded', async () => {
    const pendingCategories = deferred<CategoryDto[]>()
    getCategoriesMock.mockReturnValue(pendingCategories.promise)
    getPotOperationMock.mockResolvedValue(DEPOSIT)
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&operation=op1`)
    await screen.findByRole('table', { name: 'Pots' })
    await act(async () => {})

    expect(getPotOperationMock).not.toHaveBeenCalled()

    pendingCategories.resolve(CATEGORIES)

    expect(await operationForm('Edit deposit')).toBeInTheDocument()
  })

  it('returns focus to the selected tab when a form opened from the address closes', async () => {
    const user = userEvent.setup()
    getPotOperationMock.mockResolvedValue(DEPOSIT)
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&operation=op1`)

    const form = await operationForm('Edit deposit')
    await user.click(within(form).getByRole('button', { name: 'Cancel' }))

    await waitFor(() => expect(screen.getByRole('tab', { name: 'Pots', selected: true })).toHaveFocus())
  })

  it('opens the income form for a deposit that belongs to an income', async () => {
    getPotOperationMock.mockResolvedValue({ ...DEPOSIT, incomeId: 'i1' })
    getIncomesByMonthMock.mockResolvedValue([
      { id: 'i1', date: '2026-10-05', incomeSourceId: 'source-salary', incomeSourceName: 'Gleison', grossValue: null, netValue: 100, bankId: BARCLAYS_ID, bankName: 'Barclays', description: 'Ramsay bonus', potsAccountId: RESERVA_ID, hasLinkedDeposit: true, fundingLines: [] },
    ])
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions&operation=op1`)

    expect(await screen.findByRole('heading', { name: 'Edit income' })).toBeInTheDocument()
    expect(getIncomesByMonthMock).toHaveBeenCalledWith(2026, 10)
    expect(screen.getByLabelText(/^Net value/)).toHaveValue('100.00')
    expect(screen.queryByRole('button', { name: /^Delete (deposit|withdrawal)$/ })).not.toBeInTheDocument()
  })

  describe('linked rows on a bank screen', () => {
    const BANK_ROW_LINK = { operationId: 'op1', kind: 'Deposit', potsAccountId: RESERVA_ID, year: 2026, month: 10, incomeId: null as string | null }
    const INCOME: IncomeDto = {
      id: 'i1', date: '2026-10-05', incomeSourceId: 'source-bonus', incomeSourceName: 'Bonus', grossValue: null, netValue: 100,
      bankId: BARCLAYS_ID, bankName: 'Barclays', description: 'Ramsay bonus', potsAccountId: RESERVA_ID, hasLinkedDeposit: true,
      fundingLines: [{ bankId: BARCLAYS_ID, amount: 90 }],
    }
    const BANK_ROW_EDIT = /^Edit deposit Deposit to Reserva, /
    const BANK_ROW_DELETE = /^Delete deposit Deposit to Reserva, /
    const bankRow = (incomeId: string | null) =>
      accountTransactionRow({ id: 'e-linked', kind: 'Expense', date: '2026-10-05', description: 'Deposit to Reserva', amount: -90, canEdit: false, operation: { ...BANK_ROW_LINK, incomeId } })

    it('[AC P60-F10-linked-deposit-withdrawal-and-pots-screen-07] goes to the operation on the Pots screen, as the row is read-only here', async () => {
      const user = userEvent.setup()
      withPotsAccount([bankRow(null)])
      getPotOperationMock.mockResolvedValue(DEPOSIT)
      renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

      const remove = await screen.findByRole('button', { name: BANK_ROW_DELETE })
      expect(remove).toHaveAccessibleDescription('Delete it from the pots account.')
      await user.click(remove)
      expect(deletePotOperationMock).not.toHaveBeenCalled()
      const edit = screen.getByRole('button', { name: BANK_ROW_EDIT })
      await waitFor(() => expect(edit).toBeEnabled())
      await user.click(edit)

      await waitFor(() => expect(screen.getByText(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions&operation=op1`)).toBeInTheDocument())
    })

    it("opens the income's edit form on the bank screen for an income's deposit from its Edit icon, and takes the operation out of the address on Cancel", async () => {
      const user = userEvent.setup()
      withPotsAccount([bankRow('i1')])
      getIncomeSourcesMock.mockResolvedValue([...INCOME_SOURCES, BONUS_SOURCE])
      getPotOperationMock.mockResolvedValue({ ...DEPOSIT, incomeId: 'i1' })
      getIncomesByMonthMock.mockResolvedValue([INCOME])
      renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

      const edit = await screen.findByRole('button', { name: BANK_ROW_EDIT })
      await waitFor(() => expect(edit).toBeEnabled())
      await user.click(edit)

      expect(await screen.findByRole('heading', { name: 'Edit income' })).toBeInTheDocument()
      expect(screen.getByText(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10&operation=op1`)).toBeInTheDocument()
      expect(screen.getByRole('group', { name: 'Funded from' })).toHaveTextContent('Barclays')

      await user.click(screen.getByRole('button', { name: 'Cancel' }))

      await waitFor(() => expect(screen.getByText(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)).toBeInTheDocument())
      expect(screen.getByRole('button', { name: BANK_ROW_EDIT })).toHaveFocus()
    })

    it('says the operation is not here when a bank address names one with no income, and Dismiss moves focus to the heading', async () => {
      const user = userEvent.setup()
      withPotsAccount([])
      getPotOperationMock.mockResolvedValue(DEPOSIT)
      renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10&operation=op1`)

      expect(await screen.findByRole('alert')).toHaveTextContent('This deposit or withdrawal no longer exists.')
      await user.click(screen.getByRole('button', { name: 'Dismiss' }))

      await waitFor(() => expect(screen.getByRole('heading', { name: 'Transactions' })).toHaveFocus())
    })
  })

  it('opens the form on an inactive Pots account, which has no actions to load its options', async () => {
    getPotOperationMock.mockResolvedValue(DEPOSIT)
    const reserva = potsAccount({ id: RESERVA_ID, name: 'Reserva', isActive: false })
    getAccountsMock.mockResolvedValue([...ACCOUNTS, reserva])
    getAccountMock.mockImplementation((id, year, month) =>
      Promise.resolve(accountDetail({ ...reserva, savings: null, id, year, month })),
    )
    getAccountTransactionsMock.mockResolvedValue([])
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&operation=op1`)

    expect(await operationForm('Edit deposit')).toBeInTheDocument()
    expect(getIncomeSourcesMock).toHaveBeenCalled()
  })

  it.each([
    ['gone', () => getPotOperationMock.mockRejectedValue(new ApiError('Not found', 404))],
    ['in another Pots account', () => getPotOperationMock.mockResolvedValue({ ...DEPOSIT, potsAccountId: 'another' })],
    ['of an income no longer in its month', () => { getPotOperationMock.mockResolvedValue({ ...DEPOSIT, incomeId: 'gone' }); getIncomesByMonthMock.mockResolvedValue([]) }],
  ])('says so when the operation is %s, and Dismiss clears the address', async (_, arrange) => {
    const user = userEvent.setup()
    arrange()
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&operation=op1`)

    expect(await screen.findByRole('alert')).toHaveTextContent('This deposit or withdrawal no longer exists.')
    await user.click(screen.getByRole('button', { name: 'Dismiss' }))

    await waitFor(() => expect(screen.getByText(`/cashflow/accounts/${RESERVA_ID}?month=2026-10`)).toBeInTheDocument())
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(screen.getByRole('tab', { name: 'Pots', selected: true })).toHaveFocus()
  })

  it('offers a retry when the operation cannot be read', async () => {
    const user = userEvent.setup()
    getPotOperationMock.mockRejectedValueOnce(new Error('offline')).mockResolvedValue(DEPOSIT)
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&operation=op1`)

    expect(await screen.findByRole('alert')).toHaveTextContent('Unable to load this deposit or withdrawal.')
    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await operationForm('Edit deposit')).toBeInTheDocument()
  })

  it('deletes the whole operation after confirmation, says so and closes the form', async () => {
    const user = userEvent.setup()
    getPotOperationMock.mockResolvedValue(WITHDRAWAL)
    deletePotOperationMock.mockResolvedValue(undefined)
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions&operation=op2`)
    const form = await operationForm('Edit withdrawal')

    await user.click(within(form).getByRole('button', { name: 'Delete withdrawal' }))
    expect(await findDialog('Delete withdrawal')).toHaveTextContent('Its pot lines and any bank expenses are deleted with it.')
    await user.click(await dialogButton('Delete withdrawal', 'Delete'))

    await waitFor(() => expect(deletePotOperationMock).toHaveBeenCalledWith('op2'))
    expect(await screen.findByText('Withdrawal deleted')).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByRole('form', { name: 'Edit withdrawal' })).not.toBeInTheDocument())
    await waitFor(() => expect(screen.getByText(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions`)).toBeInTheDocument())
  })

  it('keeps the form and shows the error when the delete fails, and Cancel leaves it open', async () => {
    const user = userEvent.setup()
    getPotOperationMock.mockResolvedValue(DEPOSIT)
    deletePotOperationMock.mockRejectedValue(new ApiError('This deposit belongs to an income; edit the income.', 409))
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&operation=op1`)
    const form = await operationForm('Edit deposit')

    await user.click(within(form).getByRole('button', { name: 'Delete deposit' }))
    await user.click(await dialogButton('Delete deposit', 'Delete'))

    expect(await findDialog('Delete deposit')).toHaveTextContent('This deposit belongs to an income; edit the income.')
    await user.click(await dialogButton('Delete deposit', 'Cancel'))
    await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
    expect(screen.getByRole('form', { name: 'Edit deposit' })).toBeInTheDocument()
  })
})
