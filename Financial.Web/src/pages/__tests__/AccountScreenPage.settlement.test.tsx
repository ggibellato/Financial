import {
  resetAccountScreenMocks,
  BARCLAYS_ID,
  CHASE_ID,
  ACCOUNTS,
  detailFor,
  renderScreen,
  findDialog,
  dialogButton,
  getAccountsMock,
  getAccountMock,
  getAccountTransactionsMock,
  getIncomeSourcesMock,
  createSettlementEntryMock,
  updateSettlementEntryMock,
  settleAccountMock,
} from '../../test/accountScreenPageHarness'
import { fireEvent, screen, waitFor, within } from '../../test/renderWithFluent'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it } from 'vitest'
import { ApiError } from '../../api/apiError'
import { accountTransactionRow } from '../../test/accountTransactionRow'
import { accountDetail, settlementAccount } from '../../test/account'
import { never } from '../../test-utils/deferred'

beforeEach(resetAccountScreenMocks)

describe('AccountScreenPage on a Settlement account', () => {
  const MAE_ID = '8f3b1c1a-2e3a-4b1a-9a7f-1000000000ae'
  const ENTRY_ROW = accountTransactionRow({
    id: 'entry-1',
    kind: 'SettlementEntry',
    date: '2026-10-10',
    description: 'Farmácia',
    amount: -150,
    currency: 'BRL',
    settlement: { id: 'entry-1', accountId: MAE_ID, date: '2026-10-10', description: 'Farmácia', note: '', paidBy: 'Other', currency: 'BRL', amount: 150, convertedCurrency: 'GBP', convertedValue: null, warning: null },
  })

  beforeEach(() => {
    const mae = settlementAccount({ id: MAE_ID, name: 'Mãe' })
    getAccountsMock.mockResolvedValue([...ACCOUNTS, mae])
    getAccountMock.mockImplementation((id, year, month) =>
      Promise.resolve(
        id === MAE_ID
          ? accountDetail({
              ...mae,
              savings: null,
              year,
              month,
              balance: 1,
              allowedActions: ['AddEntry', 'Settle'],
              currentBalances: [{ currency: 'BRL', balance: 167.8768 }, { currency: 'GBP', balance: 7.94214099 }],
            })
          : detailFor(id, year, month),
      ),
    )
    getAccountTransactionsMock.mockResolvedValue([ENTRY_ROW])
    createSettlementEntryMock.mockReset().mockResolvedValue(ENTRY_ROW.settlement!)
    updateSettlementEntryMock.mockReset().mockResolvedValue(ENTRY_ROW.settlement!)
    settleAccountMock.mockReset().mockResolvedValue(ENTRY_ROW.settlement!)
  })

  it('[AC P60-F12-settlement-screen-01] shows the current balance in the header and the entries in the Settlement columns', async () => {
    renderScreen(`/cashflow/accounts/${MAE_ID}?month=2026-10`)

    expect(await screen.findByText('Mãe owes you R$167.88 / £7.94')).toBeInTheDocument()
    expect(screen.getByText('Settlement · BRL, GBP')).toBeInTheDocument()
    const table = await screen.findByRole('table', { name: 'Transactions' })
    await waitFor(() => expect(within(table).getByText('Farmácia')).toBeInTheDocument())
    expect(within(table).getByRole('columnheader', { name: 'Paid by' })).toBeInTheDocument()
    expect(within(table).getByText('R$150.00')).toBeInTheDocument()
    expect(within(table).getByText('—')).toBeInTheDocument()
  })

  const openMaeScreen = async () => {
    const user = userEvent.setup()
    renderScreen(`/cashflow/accounts/${MAE_ID}?month=2026-10`)
    await screen.findByRole('table', { name: 'Transactions' })
    await waitFor(() => expect(screen.getByRole('button', { name: /^Edit entry\b/ })).toBeEnabled())
    return user
  }

  it('[AC P60-F12-settlement-screen-04] adds an entry, stays open with the kept fields, focus on Description and a toast', async () => {
    const user = await openMaeScreen()
    expect(getIncomeSourcesMock).not.toHaveBeenCalled()

    await user.click(screen.getByRole('button', { name: 'New entry' }))
    const form = screen.getByRole('form', { name: 'New entry' })
    expect(within(form).getByLabelText(/^Date/)).toHaveFocus()
    await user.click(within(form).getByRole('radio', { name: 'You' }))
    await user.type(within(form).getByLabelText(/^Description/), 'Mercado')
    await user.type(within(form).getByLabelText(/^Amount \(BRL\)/), '80')
    await user.click(within(form).getByRole('button', { name: 'Add entry' }))

    expect(await screen.findByText('Entry added')).toBeInTheDocument()
    expect(createSettlementEntryMock).toHaveBeenCalledWith(MAE_ID, expect.objectContaining({ description: 'Mercado', paidBy: 'You', currency: 'BRL', amount: 80 }))
    await waitFor(() => expect(within(form).getByLabelText(/^Description/)).toHaveFocus())
    expect(within(form).getByLabelText(/^Description/)).toHaveValue('')
    expect(within(form).getByRole('radio', { name: 'You' })).toBeChecked()
  })

  it('[AC P60-F12-settlement-screen-05] settles with the pre-filled values after confirming both totals become zero', async () => {
    const user = await openMaeScreen()

    await user.click(screen.getByRole('button', { name: 'Settle' }))
    const form = screen.getByRole('form', { name: 'Settle' })
    expect(within(form).getByLabelText(/^Amount \(BRL\)/)).toHaveValue('167.88')
    expect(within(form).getByLabelText(/^GBP value/)).toHaveValue('7.94')
    expect(within(form).getByText('Implied rate: 1 GBP = R$21.14')).toBeInTheDocument()
    await user.click(within(form).getByRole('button', { name: 'Save settlement' }))

    expect(await findDialog('Save this settlement?')).toHaveTextContent('Both totals become zero.')
    await user.click(await dialogButton('Save this settlement?', 'Save settlement'))

    expect(await screen.findByText('Settlement saved')).toBeInTheDocument()
    expect(settleAccountMock).toHaveBeenCalledWith(MAE_ID, expect.objectContaining({ paidBy: 'Other', currency: 'BRL', amount: 167.88, convertedValue: 7.94, description: 'Settlement' }))
    await waitFor(() => expect(screen.queryByRole('form', { name: 'Settle' })).not.toBeInTheDocument())
  })

  it('[AC P60-F12-settlement-screen-06] states the leftover before saving an edited settlement', async () => {
    const user = await openMaeScreen()
    await user.click(screen.getByRole('button', { name: 'Settle' }))
    const amount = screen.getByLabelText(/^Amount \(BRL\)/)
    await user.clear(amount)
    await user.type(amount, '100')

    await user.click(screen.getByRole('button', { name: 'Save settlement' }))

    expect(await findDialog('Save this settlement?')).toHaveTextContent('This leaves R$67.88 / £0.00 outstanding (Mãe owes you).')
  })

  it('[AC P60-F12-settlement-screen-08] puts focus on the chosen currency when Settle opens on a later one', async () => {
    const detail = await getAccountMock(MAE_ID, 2026, 10)
    getAccountMock.mockResolvedValue({ ...detail, currentBalances: [{ currency: 'BRL', balance: 0 }, { currency: 'GBP', balance: 5 }] })
    const user = await openMaeScreen()

    await user.click(screen.getByRole('button', { name: 'Settle' }))

    expect(within(screen.getByRole('form', { name: 'Settle' })).getByRole('radio', { name: 'GBP' })).toHaveFocus()
  })

  it('[AC P60-F12-settlement-screen-07] shows Settle disabled with its reason when the API disables it', async () => {
    const detail = await getAccountMock(MAE_ID, 2026, 10)
    getAccountMock.mockResolvedValue({ ...detail, disabledActions: { Settle: 'Nothing to settle.' }, currentBalances: [{ currency: 'BRL', balance: 0 }, { currency: 'GBP', balance: 0 }] })
    renderScreen(`/cashflow/accounts/${MAE_ID}?month=2026-10`)

    expect(await screen.findByText('Nothing to settle.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Settle' })).toHaveAttribute('aria-disabled', 'true')
    expect(screen.getByRole('button', { name: 'New entry' })).toBeEnabled()
  })

  it('[AC P60-F12-settlement-screen-08] hides the Converted column on a one-currency account', async () => {
    const detail = await getAccountMock(MAE_ID, 2026, 10)
    getAccountMock.mockResolvedValue({ ...detail, currentBalances: [{ currency: 'GBP', balance: 15 }] })
    renderScreen(`/cashflow/accounts/${MAE_ID}?month=2026-10`)

    const table = await screen.findByRole('table', { name: 'Transactions' })
    await waitFor(() => expect(within(table).getByRole('columnheader', { name: 'Paid by' })).toBeInTheDocument())
    expect(within(table).queryByRole('columnheader', { name: 'Converted' })).not.toBeInTheDocument()
  })

  it('[AC P60-F12-settlement-screen-02] edits an entry row, closes and toasts', async () => {
    const user = await openMaeScreen()

    await user.click(screen.getByRole('button', { name: /^Edit entry\b/ }))
    const form = screen.getByRole('form', { name: 'Edit entry' })
    expect(within(form).getByLabelText(/^Description/)).toHaveValue('Farmácia')
    await user.click(within(form).getByRole('button', { name: 'Save' }))

    expect(await screen.findByText('Entry updated')).toBeInTheDocument()
    expect(updateSettlementEntryMock).toHaveBeenCalledWith(MAE_ID, 'entry-1', expect.objectContaining({ description: 'Farmácia', paidBy: 'Other', amount: 150, convertedValue: null }))
    await waitFor(() => expect(screen.queryByRole('form', { name: 'Edit entry' })).not.toBeInTheDocument())
  })

  it('[AC P60-F12-settlement-screen-08] keeps the edit open with the warning the save returned', async () => {
    const warning = 'The GBP value rounds to 0.00, so it was left empty.'
    updateSettlementEntryMock.mockResolvedValue({ ...ENTRY_ROW.settlement!, warning })
    const user = await openMaeScreen()

    await user.click(screen.getByRole('button', { name: /^Edit entry\b/ }))
    await user.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText(warning)).toBeInTheDocument()
    expect(screen.getByRole('form', { name: 'Edit entry' })).toBeInTheDocument()
  })

  it('[AC P60-F12-settlement-screen-08] asks before discarding a typed entry when a row is opened, and keeps it on Keep editing', async () => {
    const user = await openMaeScreen()
    await user.click(screen.getByRole('button', { name: 'New entry' }))
    await user.type(screen.getByLabelText(/^Description/), 'Mercado')

    await user.click(screen.getByRole('button', { name: /^Edit entry\b/ }))

    await user.click(await dialogButton('Discard unsaved changes?', 'Keep editing'))
    expect(screen.getByLabelText(/^Description/)).toHaveValue('Mercado')
    expect(screen.queryByRole('form', { name: 'Edit entry' })).not.toBeInTheDocument()
  })

  it('[AC P60-F12-settlement-screen-08] [AC P63-F02-settlement-entry-form-dates-03] shows the server refusal in the form and keeps the values', async () => {
    createSettlementEntryMock.mockRejectedValue(new ApiError('Mãe is inactive.', 400))
    const user = await openMaeScreen()
    await user.click(screen.getByRole('button', { name: 'New entry' }))
    await user.click(screen.getByRole('radio', { name: 'Mãe' }))
    await user.type(screen.getByLabelText(/^Description/), 'Mercado')
    await user.type(screen.getByLabelText(/^Amount/), '80')

    await user.click(within(screen.getByRole('form', { name: 'New entry' })).getByRole('button', { name: 'Add entry' }))

    expect(await screen.findByText('Mãe is inactive.')).toBeInTheDocument()
    expect(screen.getByLabelText(/^Description/)).toHaveValue('Mercado')
  })

  describe('a planned entry on a one-currency account', () => {
    const PLANNED_ROW = accountTransactionRow({
      ...ENTRY_ROW,
      id: 'planned-1',
      date: '2026-12-01',
      description: 'Pocket money',
      amount: 25,
      currency: 'GBP',
      settlement: { ...ENTRY_ROW.settlement!, id: 'planned-1', date: '2026-12-01', description: 'Pocket money', paidBy: 'You', currency: 'GBP', amount: 25, convertedCurrency: null },
    })

    beforeEach(async () => {
      const detail = await getAccountMock(MAE_ID, 2026, 10)
      getAccountMock.mockResolvedValue({ ...detail, currency: 'GBP', currentBalances: [{ currency: 'GBP', balance: 15 }] })
    })

    it('[AC P63-CF-cross-feature-01] saves a future-dated entry and lists it as Planned', async () => {
      const inOctober = accountTransactionRow({ ...PLANNED_ROW, date: '2026-10-28', settlement: { ...PLANNED_ROW.settlement!, date: '2026-10-28' } })
      createSettlementEntryMock.mockResolvedValue(inOctober.settlement!)
      getAccountTransactionsMock.mockImplementation((_, year, month) =>
        Promise.resolve(year === 2026 && month === 10 && createSettlementEntryMock.mock.calls.length > 0 ? [ENTRY_ROW, inOctober] : [ENTRY_ROW]),
      )
      const user = await openMaeScreen()
      await user.click(screen.getByRole('button', { name: 'New entry' }))
      const form = screen.getByRole('form', { name: 'New entry' })
      fireEvent.change(within(form).getByLabelText(/^Date/), { target: { value: '2026-10-28' } })
      await user.click(within(form).getByRole('radio', { name: 'You' }))
      await user.type(within(form).getByLabelText(/^Description/), 'Pocket money')
      await user.type(within(form).getByLabelText(/^Amount/), '25')
      await user.click(within(form).getByRole('button', { name: 'Add entry' }))

      expect(await screen.findByText('Entry added')).toBeInTheDocument()
      expect(createSettlementEntryMock).toHaveBeenCalledWith(MAE_ID, expect.objectContaining({ date: '2026-10-28', description: 'Pocket money' }))
      const table = screen.getByRole('table', { name: 'Transactions' })
      const plannedRow = await waitFor(() => within(table).getByText('Pocket money').closest('tr') as HTMLElement)
      expect(within(plannedRow).getByText('Planned')).toBeInTheDocument()
    })

    it('[AC P63-CF-cross-feature-02] opens a listed planned entry in Edit entry with its future date open', async () => {
      getAccountTransactionsMock.mockResolvedValue([PLANNED_ROW])
      const user = await openMaeScreen()
      const edit = screen.getByRole('button', { name: /^Edit entry Pocket money/ })
      expect(within(edit.closest('tr') as HTMLElement).getByText('Planned')).toBeInTheDocument()

      await user.click(edit)

      const date = within(screen.getByRole('form', { name: 'Edit entry' })).getByLabelText(/^Date/)
      expect(date).toHaveValue('2026-12-01')
      expect(date).not.toHaveAttribute('max')
    })
  })

  it('closes the form and returns focus to New entry on Cancel', async () => {
    const user = await openMaeScreen()
    const addEntry = screen.getByRole('button', { name: 'New entry' })
    await user.click(addEntry)

    await user.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(screen.queryByRole('form', { name: 'New entry' })).not.toBeInTheDocument()
    expect(addEntry).toHaveFocus()
  })

  it('shows the empty message for a month without entries, and the header still shows the current balance', async () => {
    getAccountTransactionsMock.mockResolvedValue([])
    renderScreen(`/cashflow/accounts/${MAE_ID}?month=2022-03`)

    expect(await screen.findByText('No transactions in March 2022.')).toBeInTheDocument()
    expect(screen.getByText('Mãe owes you R$167.88 / £7.94')).toBeInTheDocument()
  })
})

describe('AccountScreenPage', () => {
  it('[AC P60-F05-bank-account-screen-02] switching account in the picker keeps the selected month', async () => {
    const user = userEvent.setup()
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-09`)

    await user.click(await screen.findByRole('combobox', { name: 'Account' }))
    await user.click(screen.getByRole('option', { name: 'Chase' }))

    expect(await screen.findByRole('heading', { level: 1, name: 'Chase' })).toBeInTheDocument()
    expect(screen.getByText(`/cashflow/accounts/${CHASE_ID}?month=2026-09`)).toBeInTheDocument()
    expect(getAccountMock).toHaveBeenLastCalledWith(CHASE_ID, 2026, 9)
  })

  it('[AC P60-F05-bank-account-screen-03] the header shows name, template, currency and the month-end balance from the detail', async () => {
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

    expect(await screen.findByRole('heading', { level: 1, name: 'Barclays' })).toBeInTheDocument()
    expect(screen.getByText('Bank · GBP')).toBeInTheDocument()
    expect(screen.getByText('Balance at end of October 2026')).toBeInTheDocument()
    expect(screen.getByText('2,800.25 GBP')).toBeInTheDocument()
  })

  it('[AC P60-F05-bank-account-screen-04] the grid lists the month rows with signed amounts', async () => {
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

    const table = await screen.findByRole('table', { name: 'Transactions' })
    await waitFor(() => expect(within(table).getByText('Tesco')).toBeInTheDocument())
    expect(within(table).getByText('-42.10')).toBeInTheDocument()
    expect(within(table).getByText('-0.90')).toBeInTheDocument()
    expect(within(table).getByText('-200.00')).toBeInTheDocument()
  })

  it('keeps keyboard focus on the picker once the chosen account has loaded', async () => {
    const user = userEvent.setup()
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
    const picker = await screen.findByRole('combobox', { name: 'Account' })

    picker.focus()
    await user.keyboard('{Enter}{ArrowDown}{Enter}')

    expect(await screen.findByRole('heading', { level: 1, name: 'Chase' })).toBeInTheDocument()
    expect(screen.getByRole('combobox', { name: 'Account' })).toHaveFocus()
  })

  it('keeps the header and shows the error in the transactions area when a later load fails', async () => {
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
    await screen.findByRole('heading', { level: 1, name: 'Barclays' })
    getAccountTransactionsMock.mockRejectedValueOnce(new ApiError('Server error', 500))

    fireEvent.change(screen.getByLabelText('Month'), { target: { value: '2026-08' } })

    expect(await screen.findByText('Unable to load this account.')).toBeInTheDocument()
    expect(screen.getByRole('heading', { level: 1, name: 'Barclays' })).toBeInTheDocument()
    expect(screen.getByLabelText('Month')).toHaveValue('2026-08')
  })

  it('names the transactions panel by its tab, with a heading that takes focus without joining the tab order', async () => {
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

    const heading = await screen.findByRole('heading', { name: 'Transactions' })
    expect(screen.getByRole('tabpanel', { name: 'Transactions' })).toContainElement(heading)
    expect(heading).toHaveAttribute('tabindex', '-1')
  })

  it('leaves focus alone when the month first loads', async () => {
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

    expect(await screen.findByText('Tesco')).toBeInTheDocument()
    expect(document.body).toHaveFocus()
  })

  it('shows skeletons for the header and grid on first load', () => {
    getAccountMock.mockReturnValue(never())

    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

    expect(screen.getByLabelText('Loading account')).toBeInTheDocument()
    expect(screen.getByLabelText('Loading account details')).toBeInTheDocument()
  })

  it('shows the empty message naming the month when it has no transactions', async () => {
    getAccountTransactionsMock.mockResolvedValue([])

    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

    expect(await screen.findByText('No transactions in October 2026.')).toBeInTheDocument()
  })

  it('reloads for the month chosen in the month input', async () => {
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)
    await screen.findByRole('heading', { level: 1, name: 'Barclays' })

    fireEvent.change(screen.getByLabelText('Month'), { target: { value: '2026-08' } })

    expect(await screen.findByText('Balance at end of August 2026')).toBeInTheDocument()
    expect(screen.getByText(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-08`)).toBeInTheDocument()
  })

  it('shows the not-found message with a link to the Accounts page for an unknown account', async () => {
    getAccountMock.mockRejectedValue(new ApiError('Account not found', 404))

    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

    expect(await screen.findByText('This account does not exist.')).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    fireEvent.click(screen.getByRole('link', { name: 'Go to Accounts' }))
    expect(screen.getByText('Accounts page')).toBeInTheDocument()
  })

  it('shows the not-found message for a malformed id without loading anything', () => {
    renderScreen('/cashflow/accounts/not-a-guid?month=2026-10')

    expect(screen.getByText('This account does not exist.')).toBeInTheDocument()
    expect(getAccountMock).not.toHaveBeenCalled()
  })

  it('shows an error with Try again when the load fails, and Try again reloads', async () => {
    getAccountTransactionsMock.mockRejectedValueOnce(new ApiError('Server error', 500))

    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

    expect(await screen.findByText('Unable to load this account.')).toBeInTheDocument()
    expect(screen.queryByLabelText('Loading account')).not.toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('heading', { level: 1, name: 'Barclays' })).toBeInTheDocument()
  })
})
