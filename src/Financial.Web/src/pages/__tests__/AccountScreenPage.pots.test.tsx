import {
  resetAccountScreenMocks,
  BARCLAYS_ID,
  RESERVA_ID,
  POTS_SUMMARY,
  movementRow,
  LEGACY_WITHDRAWAL,
  withPotsAccount,
  renderScreen,
  findDialog,
  dialogButton,
  getAccountMock,
  getAccountTransactionsMock,
  getIncomeSourcesMock,
  getPotsMock,
  updatePotsMock,
  updateReserveMovementMock,
  deleteReserveMovementMock,
} from '../../test/accountScreenPageHarness'
import { fireEvent, screen, waitFor, within } from '../../test/renderWithFluent'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it } from 'vitest'
import { ApiError } from '../../api/apiError'
import type { AccountDetailDto, ReserveMovementDto } from '../../api/types'
import { accountDetail } from '../../test/account'
import { deferred } from '../../test-utils/deferred'

beforeEach(resetAccountScreenMocks)

describe('AccountScreenPage on a Pots account', () => {
  it('[AC P60-F10-linked-deposit-withdrawal-and-pots-screen-15] opens on the Pots tab with each pot, its split and balance at the end of the month, and the total', async () => {
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10`)

    const table = await screen.findByRole('table', { name: 'Pots' })
    expect(screen.getByRole('tablist', { name: 'Pots views' })).toBeInTheDocument()
    expect(screen.getByRole('tab', { name: 'Pots', selected: true })).toBeInTheDocument()
    expect(screen.getByRole('tabpanel', { name: 'Pots' })).toBeInTheDocument()
    expect(getPotsMock).toHaveBeenCalledWith(RESERVA_ID, 2026, 10)
    expect(screen.getByText('Balances at end of October 2026')).toBeInTheDocument()
    const homeRow = within(table).getByText('Home').closest('tr') as HTMLElement
    expect(within(homeRow).getByText('60.00%').closest('td')).toHaveClass('data-table__col--numeric')
    expect(within(homeRow).getByText('1,000.25').closest('td')).toHaveClass('data-table__col--numeric')
    expect(within(within(table).getByText('Old car').closest('tr') as HTMLElement).getByText('Inactive')).toBeInTheDocument()
    expect(screen.getByText('1,500.50', { selector: 'strong' }).closest('p')).toHaveTextContent('Pots total GBP: 1,500.50')
  })

  it('[AC P60-F10-linked-deposit-withdrawal-and-pots-screen-15] shows the loading state, then the error with a retry that reloads the pots', async () => {
    const user = userEvent.setup()
    withPotsAccount()
    let failLoad: (reason: Error) => void = () => {}
    getPotsMock.mockReturnValueOnce(new Promise((_, reject) => { failLoad = reject }))
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10`)

    expect(await screen.findByLabelText('Loading pots')).toBeInTheDocument()
    await waitFor(() => expect(getPotsMock).toHaveBeenCalled())
    failLoad(new Error('offline'))

    expect(await screen.findByText('Unable to load the pots.')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('table', { name: 'Pots' })).toBeInTheDocument()
  })

  it('[AC P60-F10-linked-deposit-withdrawal-and-pots-screen-15] says when the account has no pots yet, with no total', async () => {
    withPotsAccount()
    getPotsMock.mockResolvedValue({ ...POTS_SUMMARY, total: 0, pots: [] })
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10`)

    expect(await screen.findByText('This account has no pots yet.')).toBeInTheDocument()
    expect(screen.queryByText(/Pots total/)).not.toBeInTheDocument()
  })

  it('reads the pots again for another month', async () => {
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10`)
    await screen.findByRole('table', { name: 'Pots' })

    fireEvent.change(screen.getByLabelText('Month'), { target: { value: '2026-08' } })

    await waitFor(() => expect(getPotsMock).toHaveBeenLastCalledWith(RESERVA_ID, 2026, 8))
    expect(await screen.findByText('Balances at end of August 2026')).toBeInTheDocument()
  })

  it('offers Deposit and Withdraw as forms and Manage pots as a dialog', async () => {
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10`)
    await screen.findByRole('table', { name: 'Pots' })

    const actions = within(screen.getByRole('group', { name: 'Account actions' })).getAllByRole('button')
    expect(actions.map((button) => button.textContent)).toEqual(['New deposit', 'New withdrawal', 'Manage pots'])
    expect(actions[0]).toHaveAttribute('aria-expanded', 'false')
    expect(actions[1]).toHaveAttribute('aria-expanded', 'false')
    expect(actions[2]).toHaveAttribute('aria-haspopup', 'dialog')
    expect(actions[2]).not.toHaveAttribute('aria-expanded')
    await waitFor(() => expect(getIncomeSourcesMock).toHaveBeenCalled())
  })

  it('keeps Manage pots disabled while the pots cannot be read', async () => {
    withPotsAccount()
    getPotsMock.mockRejectedValue(new Error('offline'))
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10`)

    expect(await screen.findByText('Unable to load the pots.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Manage pots' })).toBeDisabled()
  })

  it('[AC P60-F10-linked-deposit-withdrawal-and-pots-screen-14] saves Manage pots, says so, refreshes the Pots tab and returns focus to the action', async () => {
    const user = userEvent.setup()
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10`)
    await screen.findByRole('table', { name: 'Pots' })
    const manage = screen.getByRole('button', { name: 'Manage pots' })

    await user.click(manage)
    const dialog = await findDialog('Manage pots')
    expect(dialog).toHaveTextContent('Reserva')
    const potsReadsBeforeSave = getPotsMock.mock.calls.length
    const name = within(within(dialog).getByRole('group', { name: 'Pot Home', hidden: true })).getByLabelText(/^Name/)
    await user.clear(name)
    await user.type(name, 'House')
    await user.click(await dialogButton('Manage pots', 'Save'))

    await waitFor(() =>
      expect(updatePotsMock).toHaveBeenCalledWith(RESERVA_ID, {
        pots: [
          { id: 'pot-home', name: 'House', splitPercentage: 60, isActive: true },
          { id: 'pot-trips', name: 'Trips', splitPercentage: 40, isActive: true },
          { id: 'pot-old', name: 'Old car', splitPercentage: 0, isActive: false },
        ],
      }),
    )
    expect(await screen.findByText('Pots saved')).toBeInTheDocument()
    await waitFor(() => expect(getPotsMock.mock.calls.length).toBeGreaterThan(potsReadsBeforeSave))
    await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
    expect(manage).toHaveFocus()
  })

  it('returns focus to Manage pots when it was opened through the discard prompt', async () => {
    const user = userEvent.setup()
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions`)
    const edit = within((await screen.findByText('Boots')).closest('tr') as HTMLElement).getByRole('button', { name: /^Edit pot transaction\b/ })
    await waitFor(() => expect(edit).toBeEnabled())
    await user.click(edit)
    await user.type(within(screen.getByRole('form', { name: 'Edit pot transaction' })).getByLabelText(/^Description/), ' x')
    const manage = screen.getByRole('button', { name: 'Manage pots' })

    await user.click(manage)
    await user.click(await dialogButton('Discard unsaved changes?', 'Discard'))
    await user.click(await dialogButton('Manage pots', 'Cancel'))

    await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
    await waitFor(() => expect(manage).toHaveFocus())
  })

  it('closes an open Manage pots when the route moves to another account', async () => {
    const user = userEvent.setup()
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10`, [`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`])
    await screen.findByRole('table', { name: 'Pots' })
    await user.click(screen.getByRole('button', { name: 'Manage pots' }))
    await findDialog('Manage pots')

    fireEvent.click(screen.getByText('Browser back'))

    await waitFor(() => expect(screen.queryByRole('dialog', { hidden: true })).not.toBeInTheDocument())
  })

  it('switches to Transactions in the URL and lists the movements as date, pot, description and amount', async () => {
    const user = userEvent.setup()
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10`)
    await screen.findByRole('table', { name: 'Pots' })

    await user.click(screen.getByRole('tab', { name: 'Transactions' }))

    expect(screen.getByText(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions`)).toBeInTheDocument()
    const row = screen.getByText('Boots').closest('tr') as HTMLElement
    expect(within(row).getByText('Trips')).toBeInTheDocument()
    expect(within(row).getByText('-20.00')).toBeInTheDocument()
    expect(screen.getByRole('columnheader', { name: /^Pot/ })).toBeInTheDocument()
    expect(screen.queryByRole('columnheader', { name: /^Round-up/ })).not.toBeInTheDocument()
  })

  it("offers only its operation's Edit and Delete on a linked movement", async () => {
    const linked = movementRow(
      { id: 'm-linked', description: 'Ramsay bonus' },
      { canEdit: false, operation: { operationId: 'op1', kind: 'Deposit', potsAccountId: RESERVA_ID, year: 2026, month: 10, incomeId: null } },
    )
    withPotsAccount([linked])
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions`)

    const row = (await screen.findByText('Ramsay bonus')).closest('tr') as HTMLElement
    expect(within(row).getAllByRole('button').map((button) => button.getAttribute('aria-label'))).toEqual([
      expect.stringMatching(/^Edit deposit Ramsay bonus, /),
      expect.stringMatching(/^Delete deposit Ramsay bonus, /),
    ])
  })

  it('[AC P60-F10-linked-deposit-withdrawal-and-pots-screen-08] edits a legacy movement with no form actions on the account, then refreshes the rows and the pots', async () => {
    const user = userEvent.setup()
    withPotsAccount()
    updateReserveMovementMock.mockResolvedValue(LEGACY_WITHDRAWAL.movement as ReserveMovementDto)
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions`)

    const row = (await screen.findByText('Boots')).closest('tr') as HTMLElement
    const edit = within(row).getByRole('button', { name: /^Edit pot transaction\b/ })
    await waitFor(() => expect(edit).toBeEnabled())
    await user.click(edit)

    const form = screen.getByRole('form', { name: 'Edit pot transaction' })
    expect(within(form).getByLabelText(/^Pot/)).toHaveValue('pot-trips')
    expect(within(form).getByRole('option', { name: 'Old car (inactive)' })).toBeInTheDocument()
    expect(within(form).getByLabelText(/^Amount \(GBP\)/)).toBeInTheDocument()
    const potsReadsBeforeSave = getPotsMock.mock.calls.length
    await user.clear(within(form).getByLabelText(/^Description/))
    await user.type(within(form).getByLabelText(/^Description/), 'Boots chemist')
    await user.selectOptions(within(form).getByLabelText(/^Pot/), 'pot-home')
    await user.click(within(form).getByRole('button', { name: 'Save' }))

    await waitFor(() =>
      expect(updateReserveMovementMock).toHaveBeenCalledWith('m-boots', { bucketId: 'pot-home', amount: -20, date: '2026-10-09', description: 'Boots chemist' }),
    )
    expect(await screen.findByText('Pot transaction updated')).toBeInTheDocument()
    expect(screen.queryByRole('form', { name: 'Edit pot transaction' })).not.toBeInTheDocument()
    await waitFor(() => expect(getPotsMock.mock.calls.length).toBeGreaterThan(potsReadsBeforeSave))
  })

  it('keeps the values and shows the server message when a movement edit fails', async () => {
    const user = userEvent.setup()
    withPotsAccount()
    updateReserveMovementMock.mockRejectedValue(new ApiError('This pot transaction belongs to a pot deposit or withdrawal; edit it from the Pots account.', 409))
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions`)

    const edit = within((await screen.findByText('Boots')).closest('tr') as HTMLElement).getByRole('button', { name: /^Edit pot transaction\b/ })
    await waitFor(() => expect(edit).toBeEnabled())
    await user.click(edit)
    const form = screen.getByRole('form', { name: 'Edit pot transaction' })
    await user.clear(within(form).getByLabelText(/^Description/))
    await user.type(within(form).getByLabelText(/^Description/), 'Boots chemist')
    await user.click(within(form).getByRole('button', { name: 'Save' }))

    expect(await within(form).findByText(/belongs to a pot deposit or withdrawal/)).toBeInTheDocument()
    expect(within(form).getByLabelText(/^Description/)).toHaveValue('Boots chemist')
  })

  it('asks before discarding an unsaved movement edit on a tab change', async () => {
    const user = userEvent.setup()
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions`)

    const edit = within((await screen.findByText('Boots')).closest('tr') as HTMLElement).getByRole('button', { name: /^Edit pot transaction\b/ })
    await waitFor(() => expect(edit).toBeEnabled())
    await user.click(edit)
    await user.type(within(screen.getByRole('form', { name: 'Edit pot transaction' })).getByLabelText(/^Description/), ' x')
    await user.click(screen.getByRole('tab', { name: 'Pots' }))

    expect(await findDialog('Discard unsaved changes?')).toBeInTheDocument()
    expect(screen.getByRole('form', { name: 'Edit pot transaction' })).toBeInTheDocument()
  })

  it('keeps Edit disabled and offers a retry on Transactions when the pots cannot be read', async () => {
    const user = userEvent.setup()
    withPotsAccount()
    getPotsMock.mockRejectedValueOnce(new Error('offline'))
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions`)

    expect(await screen.findByText('Unable to load the pots.')).toBeInTheDocument()
    const edit = within(screen.getByText('Boots').closest('tr') as HTMLElement).getByRole('button', { name: /^Edit pot transaction\b/ })
    expect(edit).toBeDisabled()

    await user.click(screen.getByRole('button', { name: 'Try again' }))

    await waitFor(() => expect(edit).toBeEnabled())
    expect(screen.queryByText('Unable to load the pots.')).not.toBeInTheDocument()
  })

  it('[AC P60-F10-linked-deposit-withdrawal-and-pots-screen-08] deletes a legacy movement after a confirmation that counts the lines of its split', async () => {
    const user = userEvent.setup()
    withPotsAccount([
      movementRow({ id: 'm-1', bucketName: 'Home', splitLineCount: 2 }),
      movementRow({ id: 'm-2', bucketId: 'pot-trips', bucketName: 'Trips', amount: 15, splitLineCount: 2 }),
    ])
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions`)

    const row = (await screen.findByText('Home')).closest('tr') as HTMLElement
    await user.click(within(row).getByRole('button', { name: /^Delete pot transaction\b/ }))

    const dialog = await findDialog('Delete pot transaction')
    expect(dialog).toHaveTextContent('Delete this pot transaction? It is part of a split, so all 2 lines will be deleted. This cannot be undone.')
    await user.click(await dialogButton('Delete pot transaction', 'Delete'))

    await waitFor(() => expect(deleteReserveMovementMock).toHaveBeenCalledWith('m-1'))
    expect(await screen.findByText('2 pot transaction lines deleted')).toBeInTheDocument()
  })

  it('closes the edit form of another line of the split when the split is deleted', async () => {
    const user = userEvent.setup()
    withPotsAccount([
      movementRow({ id: 'm-1', bucketName: 'Home', splitLineCount: 2 }),
      movementRow({ id: 'm-2', bucketId: 'pot-trips', bucketName: 'Trips', amount: 15, splitLineCount: 2 }),
    ])
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions`)

    const tripsRow = (await screen.findByText('Trips')).closest('tr') as HTMLElement
    const edit = within(tripsRow).getByRole('button', { name: /^Edit pot transaction\b/ })
    await waitFor(() => expect(edit).toBeEnabled())
    await user.click(edit)
    await screen.findByRole('form', { name: 'Edit pot transaction' })
    getAccountTransactionsMock.mockResolvedValue([])
    await user.click(within(screen.getByRole('cell', { name: /Home/ }).closest('tr') as HTMLElement).getByRole('button', { name: /^Delete pot transaction\b/ }))
    await user.click(await dialogButton('Delete pot transaction', 'Delete'))

    expect(await screen.findByText('2 pot transaction lines deleted')).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByRole('form', { name: 'Edit pot transaction' })).not.toBeInTheDocument())
    await waitFor(() => expect(screen.getByRole('tab', { name: 'Transactions', selected: true })).toHaveFocus())
  })

  it('keeps the edit form of a line the delete did not remove', async () => {
    const user = userEvent.setup()
    const trips = movementRow({ id: 'm-2', bucketId: 'pot-trips', bucketName: 'Trips', amount: -15, description: 'Boots' })
    withPotsAccount([movementRow({ id: 'm-1', bucketName: 'Home', amount: -5, description: 'Taxi' }), trips])
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions`)

    const tripsRow = (await screen.findByText('Trips')).closest('tr') as HTMLElement
    const edit = within(tripsRow).getByRole('button', { name: /^Edit pot transaction\b/ })
    await waitFor(() => expect(edit).toBeEnabled())
    await user.click(edit)
    await screen.findByRole('form', { name: 'Edit pot transaction' })
    getAccountTransactionsMock.mockResolvedValue([trips])
    await user.click(within(screen.getByRole('cell', { name: /Home/ }).closest('tr') as HTMLElement).getByRole('button', { name: /^Delete pot transaction\b/ }))
    await user.click(await dialogButton('Delete pot transaction', 'Delete'))

    expect(await screen.findByText('Pot transaction deleted')).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByRole('cell', { name: /Home/ })).not.toBeInTheDocument())
    expect(screen.getByRole('form', { name: 'Edit pot transaction' })).toBeInTheDocument()
  })

  it('tells where to edit a line of an older split income', async () => {
    withPotsAccount([movementRow({ id: 'm-1', incomeId: 'i1' }, { canEdit: false })])
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions`)

    const edit = await screen.findByRole('button', { name: /^Edit pot transaction\b/ })
    expect(edit).toHaveAttribute('aria-disabled', 'true')
    expect(edit).toHaveAccessibleDescription('Edit from the income.')
  })

  it('shows a failed account reload on the Pots tab instead of figures the header disagrees with', async () => {
    const user = userEvent.setup()
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10`)
    await screen.findByRole('table', { name: 'Pots' })

    getAccountMock.mockRejectedValueOnce(new Error('offline'))
    fireEvent.change(screen.getByLabelText('Month'), { target: { value: '2026-08' } })

    expect(await screen.findByText('Unable to load this account.')).toBeInTheDocument()
    expect(screen.queryByRole('table', { name: 'Pots' })).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('table', { name: 'Pots' })).toBeInTheDocument()
  })

  it('paints a neutral skeleton, with no Transactions heading, until the account is known', async () => {
    withPotsAccount()
    const pendingAccount = deferred<AccountDetailDto>()
    getAccountMock.mockReturnValueOnce(pendingAccount.promise)
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=pots`)

    expect(screen.getByLabelText('Loading account details')).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Transactions' })).not.toBeInTheDocument()

    pendingAccount.resolve(accountDetail({ id: RESERVA_ID, name: 'Reserva', templateName: 'Pots', balance: 1500.5 }))

    expect(await screen.findByRole('table', { name: 'Pots' })).toBeInTheDocument()
  })

  it('[AC P60-F05-bank-account-screen-02] keeps the month and opens the Pots tab of the account picked', async () => {
    const user = userEvent.setup()
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-09`)

    await user.click(await screen.findByRole('combobox', { name: 'Account' }))
    await user.click(screen.getByRole('option', { name: 'Reserva' }))

    expect(await screen.findByText(`/cashflow/accounts/${RESERVA_ID}?month=2026-09`)).toBeInTheDocument()
    expect(await screen.findByRole('table', { name: 'Pots' })).toBeInTheDocument()
  })

  it('reads no pots on a bank', async () => {
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10&tab=pots`)

    expect(await screen.findByText('Tesco')).toBeInTheDocument()
    expect(screen.queryByRole('tab', { name: 'Pots' })).not.toBeInTheDocument()
    expect(getPotsMock).not.toHaveBeenCalled()
  })
})
