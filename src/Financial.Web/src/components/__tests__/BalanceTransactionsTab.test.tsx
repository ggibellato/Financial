import AsViewer from '../../test/AsViewer'
import { act, fireEvent, screen, waitFor, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AssetDetailsDto, RealisedGainDto, SelectedNode, TransactionDto, WithdrawalPreviewDto } from '../../api/types'
import { ApiError } from '../../api/apiError'
import { requestDelete } from '../../test-utils/confirmDelete'
import { deferred, never } from '../../test-utils/deferred'
import { pinDate } from '../../test-utils/pinDate'
import { renderWithSelectedNode } from '../../test-utils/renderWithSelectedNode'
import { findDialog, queryDialog } from '../../test-utils/findDialog'
import { WithAppToaster } from '../../test/withAppToaster'
import BalanceTransactionsTab from '../BalanceTransactionsTab'
import { formatAmount } from '../../utils/formatters'

const brl = (value: number) => formatAmount(value, 'BRL')

async function totalRows(name: string) {
  const table = await screen.findByRole('table', { name })
  return within(table).getAllByRole('row').map((row) => row.textContent)
}

const { getAssetDetailsMock, addTransactionMock, updateTransactionMock, deleteTransactionMock, previewWithdrawalMock } = vi.hoisted(() => ({
  getAssetDetailsMock: vi.fn<FinancialApiClient['getAssetDetails']>(),
  addTransactionMock: vi.fn<FinancialApiClient['addTransaction']>(),
  updateTransactionMock: vi.fn<FinancialApiClient['updateTransaction']>(),
  deleteTransactionMock: vi.fn<FinancialApiClient['deleteTransaction']>(),
  previewWithdrawalMock: vi.fn<FinancialApiClient['previewWithdrawal']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAssetDetails: getAssetDetailsMock,
    addTransaction: addTransactionMock,
    updateTransaction: updateTransactionMock,
    deleteTransaction: deleteTransactionMock,
    previewWithdrawal: previewWithdrawalMock,
  } as Partial<FinancialApiClient>,
}))

const BALANCE_NODE: SelectedNode = {
  nodeType: 'Asset',
  brokerName: 'XPI',
  portfolioName: 'Previdência',
  assetName: 'Grão ARCA',
  ticker: 'GRAO',
  exchange: '',
  positionType: 'Long',
  isTrackedByBalance: true,
}

function transaction(overrides: Partial<TransactionDto>): TransactionDto {
  return {
    id: 'deposit-1',
    date: '2026-11-01T00:00:00',
    type: 'Deposit',
    quantity: 0,
    unitPrice: 0,
    fees: 5,
    withheld: 0,
    netCash: -10005,
    currency: 'BRL',
    fxRateSnapshot: null,
    amount: 10000,
    balanceBefore: null,
    realisedGain: null,
    ...overrides,
  }
}

const DEPOSIT = transaction({})
const WITHDRAWAL = transaction({
  id: 'withdrawal-1',
  date: '2026-11-05T00:00:00',
  type: 'Withdrawal',
  fees: 0,
  withheld: 75,
  netCash: 2925,
  amount: 3000,
  balanceBefore: 12000,
  realisedGain: 500,
})

const WITHDRAWAL_RECORD = {
  id: 'record-1',
  transactionId: 'withdrawal-1',
  date: '2026-11-05T00:00:00',
  method: 'ProportionalCost',
  lotsConsumed: [{ sourceTransactionId: null, quantity: 1, unitCost: 2500 }],
  quantitySold: 0,
  proceeds: 2925,
  costBasis: 2500,
  gainLoss: 425,
  currency: 'BRL',
  taxYear: '2026',
  status: 'Active',
  supersededByRecordId: null,
  createdAt: '2026-11-05T10:00:00Z',
} as RealisedGainDto

const NO_PREVIEW: WithdrawalPreviewDto = {
  balanceOnDate: null,
  balanceEntryDate: null,
  costRemoved: null,
  realisedGain: null,
  realisedGainNet: null,
}

const PREFILL_FROM_ENTRY: WithdrawalPreviewDto = { ...NO_PREVIEW, balanceOnDate: 13000, balanceEntryDate: '2026-11-01' }

function details(transactions: TransactionDto[], realisedGains: RealisedGainDto[] = []): AssetDetailsDto {
  return { currency: 'BRL', transactions, realisedGains } as AssetDetailsDto
}

async function renderTab(transactions: TransactionDto[] = [], realisedGains: RealisedGainDto[] = []) {
  getAssetDetailsMock.mockResolvedValue(details(transactions, realisedGains))
  renderWithSelectedNode(
    <WithAppToaster>
      <BalanceTransactionsTab />
    </WithAppToaster>,
    BALANCE_NODE,
  )
  await screen.findByRole('button', { name: 'New transaction' })
}

const amountInput = () => screen.getByRole('textbox', { name: /^Amount/ })
const balanceBeforeInput = () => screen.getByRole('textbox', { name: /^Balance before withdrawal/ })
const withheldInput = () => screen.getByRole('textbox', { name: /^IR withheld/ })

const dataRows = () => within(screen.getByRole('table')).getAllByRole('row').slice(1)

function openNewForm() {
  fireEvent.click(screen.getByRole('button', { name: 'New transaction' }))
}

function chooseWithdrawal() {
  fireEvent.click(screen.getByRole('radio', { name: 'Withdrawal' }))
}

describe('BalanceTransactionsTab', () => {
  beforeEach(() => {
    pinDate('2026-11-10T12:00:00Z')
    previewWithdrawalMock.mockResolvedValue(NO_PREVIEW)
  })

  afterEach(() => {
    vi.useRealTimers()
    vi.clearAllMocks()
  })

  it('[AC P69-F02-deposits-and-withdrawals-01] offers only Deposit and Withdrawal with no quantity or unit price', async () => {
    await renderTab()

    openNewForm()

    const types = within(screen.getByRole('radiogroup')).getAllByRole('radio').map((radio) => radio.getAttribute('value'))
    expect(types).toEqual(['Deposit', 'Withdrawal'])
    expect(screen.getByRole('radio', { name: 'Deposit' })).toBeChecked()
    expect(screen.queryByLabelText(/Quantity/)).not.toBeInTheDocument()
    expect(screen.queryByLabelText(/Unit price/)).not.toBeInTheDocument()
  })

  it('[AC P69-F02-deposits-and-withdrawals-02] shows the reinvested-payouts hint under Amount for a deposit', async () => {
    await renderTab()

    openNewForm()

    expect(screen.getByText("Only new money you add. Reinvested payouts that stay in the balance aren't recorded.")).toBeInTheDocument()
  })

  it('shows the net paid for a deposit as the amount plus fees', async () => {
    await renderTab()
    openNewForm()
    expect(screen.getByText('Enter the amount to see the total.')).toBeInTheDocument()

    fireEvent.change(amountInput(), { target: { value: '1000' } })
    fireEvent.change(screen.getByRole('textbox', { name: /^Fees/ }), { target: { value: '5' } })

    expect(await totalRows('Deposit total')).toEqual([`Amount${brl(1000)}`, `Fees${brl(5)}`, `Net paid${brl(1005)}`])
  })

  it('shows the net received for a withdrawal as the amount less IR withheld', async () => {
    await renderTab()
    openNewForm()
    chooseWithdrawal()

    fireEvent.change(amountInput(), { target: { value: '3000' } })
    fireEvent.change(withheldInput(), { target: { value: '45' } })

    expect(await totalRows('Withdrawal total')).toEqual([`Amount${brl(3000)}`, `IR withheld${brl(-45)}`, `Net received${brl(2955)}`])
  })

  it('names negative fees on a deposit instead of showing the total', async () => {
    await renderTab()
    openNewForm()

    fireEvent.change(amountInput(), { target: { value: '1000' } })
    fireEvent.change(screen.getByRole('textbox', { name: /^Fees/ }), { target: { value: '-5' } })

    expect(await screen.findByText('Enter valid fees to see the total.')).toBeInTheDocument()
  })

  it('names a negative IR withheld on a withdrawal instead of showing the total', async () => {
    await renderTab()
    openNewForm()
    chooseWithdrawal()

    fireEvent.change(amountInput(), { target: { value: '3000' } })
    fireEvent.change(withheldInput(), { target: { value: '-45' } })

    expect(await screen.findByText('Enter a valid IR withheld to see the total.')).toBeInTheDocument()
  })

  it('shows IR withheld and Balance before for a withdrawal, keeping the date and amount', async () => {
    await renderTab()
    openNewForm()
    fireEvent.change(amountInput(), { target: { value: '3000' } })

    chooseWithdrawal()

    expect(amountInput()).toHaveValue('3000')
    expect(withheldInput()).toBeInTheDocument()
    expect(balanceBeforeInput()).toBeRequired()
    expect(screen.queryByRole('textbox', { name: /^Fees/ })).not.toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Add withdrawal' })).toBeInTheDocument()
  })

  it('sends amount and balanceBefore when saving a withdrawal, then shows Withdrawal saved and closes the form', async () => {
    await renderTab([DEPOSIT])
    addTransactionMock.mockResolvedValue(details([DEPOSIT, WITHDRAWAL], [WITHDRAWAL_RECORD]))
    openNewForm()
    chooseWithdrawal()
    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2026-11-05' } })
    fireEvent.change(amountInput(), { target: { value: '3000' } })
    fireEvent.change(withheldInput(), { target: { value: '75' } })
    fireEvent.change(balanceBeforeInput(), { target: { value: '12000' } })

    fireEvent.click(screen.getByRole('button', { name: 'Add withdrawal' }))

    await waitFor(() =>
      expect(addTransactionMock).toHaveBeenCalledWith({
        brokerName: 'XPI',
        portfolioName: 'Previdência',
        assetName: 'Grão ARCA',
        scope: 'active',
        date: '2026-11-05',
        type: 'Withdrawal',
        quantity: 0,
        unitPrice: 0,
        fees: 0,
        withheld: 75,
        amount: 3000,
        balanceBefore: 12000,
        specificLotAllocations: null,
      }),
    )
    expect(await screen.findByText('Withdrawal saved')).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'New transaction' })).not.toBeInTheDocument()
  })

  it('shows the gross and net gain of a withdrawal, dashes for a deposit, and fees or IR withheld in one column', async () => {
    await renderTab([DEPOSIT, WITHDRAWAL], [WITHDRAWAL_RECORD])

    expect(dataRows().map((row) => within(row).getAllByRole('cell').slice(0, 7).map((cell) => cell.textContent))).toEqual([
      [
        'Date:05/11/2026',
        'Type:Withdrawal',
        'Amount (BRL):3,000.00',
        'Fees / IR withheld (BRL):75.00',
        'Balance before (BRL):12,000.00',
        'Realised gain (BRL):+500.00',
        'Net of IR (BRL):+425.00',
      ],
      [
        'Date:01/11/2026',
        'Type:Deposit',
        'Amount (BRL):10,000.00',
        'Fees / IR withheld (BRL):5.00',
        'Balance before (BRL):—',
        'Realised gain (BRL):—',
        'Net of IR (BRL):—',
      ],
    ])
    expect(within(dataRows()[1]).getAllByRole('img', { name: 'Not applicable for a deposit' })).toHaveLength(3)
    expect(screen.getByRole('button', { name: 'Edit withdrawal 05/11/2026 3,000.00' })).toBeInTheDocument()
  })

  it('right-aligns the header of every amount column', async () => {
    await renderTab([DEPOSIT])

    const headers = screen.getAllByRole('columnheader').slice(0, 7)
    expect(headers.map((header) => [header.textContent, header.classList.contains('data-table__col--numeric')])).toEqual([
      ['Date', false],
      ['Type', false],
      ['Amount (BRL)', true],
      ['Fees / IR withheld (BRL)', true],
      ['Balance before (BRL)', true],
      ['Realised gain (BRL)', true],
      ['Net of IR (BRL)', true],
    ])
  })

  describe('sorting', () => {
    const withdrawalOn = (day: number, figures: { amount: number; withheld: number; balanceBefore: number; realisedGain: number }) =>
      transaction({ ...WITHDRAWAL, ...figures, id: `nov-${day}`, date: `2026-11-0${day}T00:00:00` })
    const NOV_1 = transaction({ id: 'nov-1', amount: 4000 })
    const NOV_5 = withdrawalOn(5, { amount: 3000, withheld: 300, balanceBefore: 12000, realisedGain: 500 })
    const NOV_6 = withdrawalOn(6, { amount: 1000, withheld: 350, balanceBefore: 9000, realisedGain: 700 })
    const NOV_7 = withdrawalOn(7, { amount: 2000, withheld: 10, balanceBefore: 15000, realisedGain: 300 })
    const netGain = (transactionId: string, gainLoss: number): RealisedGainDto => ({ ...WITHDRAWAL_RECORD, transactionId, gainLoss })
    const NET_GAINS = [netGain('nov-5', 200), netGain('nov-6', 350), netGain('nov-7', 290)]

    const shownDays = () => dataRows().map((row) => Number(/(\d\d)\/11\/2026/.exec(row.textContent ?? '')?.[1]))

    it('opens newest first, marked on the Date header', async () => {
      await renderTab([NOV_6, NOV_1, NOV_7, NOV_5], NET_GAINS)

      expect(shownDays()).toEqual([7, 6, 5, 1])
      expect(screen.getByRole('columnheader', { name: 'Date' })).toHaveAttribute('aria-sort', 'descending')
    })

    it.each([
      ['Type', [1, 7, 6, 5]],
      ['Amount (BRL)', [6, 7, 5, 1]],
      ['Fees / IR withheld (BRL)', [1, 7, 5, 6]],
      ['Balance before (BRL)', [6, 5, 7, 1]],
      ['Realised gain (BRL)', [7, 5, 6, 1]],
      ['Net of IR (BRL)', [5, 7, 6, 1]],
    ])('sorts by %s', async (header, days) => {
      await renderTab([NOV_7, NOV_6, NOV_5, NOV_1], NET_GAINS)

      fireEvent.click(screen.getByRole('button', { name: header }))

      expect(shownDays()).toEqual(days)
      expect(screen.getByRole('columnheader', { name: header })).toHaveAttribute('aria-sort', 'ascending')
    })
  })

  it('returns focus to New transaction when the form that held it closes', async () => {
    await renderTab([DEPOSIT])
    openNewForm()
    const cancel = screen.getByRole('button', { name: 'Cancel' })
    cancel.focus()

    fireEvent.click(cancel)

    expect(screen.getByRole('button', { name: 'New transaction' })).toHaveFocus()
  })

  it('leaves focus where the user moved it while the save was running', async () => {
    const saving = deferred<AssetDetailsDto>()
    addTransactionMock.mockReturnValue(saving.promise)
    await renderTab([DEPOSIT])
    openNewForm()
    fireEvent.change(amountInput(), { target: { value: '1000' } })
    fireEvent.click(screen.getByRole('button', { name: 'Add deposit' }))
    const amountHeader = screen.getByRole('button', { name: 'Amount (BRL)' })
    amountHeader.focus()

    await act(async () => saving.resolve(details([DEPOSIT])))

    expect(screen.queryByRole('heading', { name: 'New transaction' })).not.toBeInTheDocument()
    expect(amountHeader).toHaveFocus()
  })

  it('[AC P69-F02-deposits-and-withdrawals-16] keeps the input and shows the save failure text on a 503', async () => {
    await renderTab()
    addTransactionMock.mockRejectedValue(new ApiError('Service unavailable', 503))
    openNewForm()
    fireEvent.change(amountInput(), { target: { value: '1000' } })

    fireEvent.click(screen.getByRole('button', { name: 'Add deposit' }))

    expect(await screen.findByText("Couldn't save the transaction. Your entry is still in the form.")).toBeInTheDocument()
    expect(amountInput()).toHaveValue('1000')
  })

  it('shows the server message when the change is refused', async () => {
    await renderTab([DEPOSIT, WITHDRAWAL], [WITHDRAWAL_RECORD])
    updateTransactionMock.mockRejectedValue(
      new ApiError('The withdrawal on 05/11/2026 would have no deposit before it. Adjust that withdrawal first.', 409),
    )
    fireEvent.click(screen.getByRole('button', { name: 'Edit deposit 01/11/2026 10,000.00', hidden: true }))
    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2026-11-08' } })

    fireEvent.click(screen.getByRole('button', { name: 'Save' }))

    expect(await screen.findByText(/would have no deposit before it/)).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Edit deposit' })).toBeInTheDocument()
  })

  it('[AC P69-F02-deposits-and-withdrawals-15] shows each inline message and the error summary on submit, and marks the fields invalid', async () => {
    await renderTab()
    openNewForm()
    chooseWithdrawal()
    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2026-11-11' } })
    fireEvent.change(amountInput(), { target: { value: '0' } })

    fireEvent.click(screen.getByRole('button', { name: 'Add withdrawal' }))

    for (const message of ['Date must not be in the future.', 'Enter an amount greater than 0.', 'Enter the balance just before the withdrawal.']) {
      expect(screen.getByRole('button', { name: message })).toBeInTheDocument()
      expect(screen.getAllByText(message)).toHaveLength(2)
    }
    expect(amountInput()).toHaveAttribute('aria-invalid', 'true')
    expect(addTransactionMock).not.toHaveBeenCalled()
  })

  it('[AC P69-F02-deposits-and-withdrawals-15] validates a field when it loses focus and not before', async () => {
    await renderTab()
    openNewForm()
    chooseWithdrawal()
    fireEvent.change(amountInput(), { target: { value: '500' } })
    fireEvent.change(balanceBeforeInput(), { target: { value: '400' } })

    expect(screen.queryByText('Balance before withdrawal must be at least the amount withdrawn.')).not.toBeInTheDocument()
    fireEvent.blur(balanceBeforeInput())

    expect(screen.getByText('Balance before withdrawal must be at least the amount withdrawn.')).toBeInTheDocument()
    expect(screen.queryByText('Enter the balance just before the withdrawal.')).not.toBeInTheDocument()
  })

  it('[AC P69-F02-deposits-and-withdrawals-17] asks before discarding a dirty form and closes a clean one at once', async () => {
    await renderTab()
    openNewForm()
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))
    expect(screen.queryByRole('heading', { name: 'New transaction' })).not.toBeInTheDocument()

    openNewForm()
    fireEvent.change(amountInput(), { target: { value: '100' } })
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(await findDialog('Discard unsaved changes?')).toBeInTheDocument()
  })

  it('asks before deleting a withdrawal with the recalculation warning, then deletes it', async () => {
    await renderTab([DEPOSIT, WITHDRAWAL], [WITHDRAWAL_RECORD])
    deleteTransactionMock.mockResolvedValue(details([DEPOSIT]))

    const dialog = await requestDelete('withdrawal 05/11/2026 3,000.00', 'withdrawal')

    expect(within(dialog).getByText('Delete this withdrawal? Realised gains of later withdrawals will be recalculated.')).toBeInTheDocument()
    fireEvent.click(within(dialog).getByRole('button', { name: 'Delete', hidden: true }))
    await waitFor(() =>
      expect(deleteTransactionMock).toHaveBeenCalledWith({
        brokerName: 'XPI',
        portfolioName: 'Previdência',
        assetName: 'Grão ARCA',
        scope: 'active',
        id: 'withdrawal-1',
      }),
    )
  })

  it('asks before discarding unsaved edits when the row being edited is deleted', async () => {
    await renderTab([DEPOSIT, WITHDRAWAL], [WITHDRAWAL_RECORD])
    fireEvent.click(screen.getByRole('button', { name: 'Edit withdrawal 05/11/2026 3,000.00', hidden: true }))
    fireEvent.change(amountInput(), { target: { value: '2500' } })

    fireEvent.click(screen.getByRole('button', { name: 'Delete withdrawal 05/11/2026 3,000.00', hidden: true }))

    expect(await findDialog('Discard unsaved changes?')).toBeInTheDocument()
    expect(queryDialog('Delete withdrawal')).not.toBeInTheDocument()
  })

  it('shows the delete refusal under the grid', async () => {
    await renderTab([DEPOSIT, WITHDRAWAL], [WITHDRAWAL_RECORD])
    deleteTransactionMock.mockRejectedValue(new ApiError('The withdrawal on 05/11/2026 would have no deposit before it.', 409))

    const dialog = await requestDelete('deposit 01/11/2026 10,000.00', 'deposit')
    fireEvent.click(within(dialog).getByRole('button', { name: 'Delete', hidden: true }))

    expect(await screen.findByText('The withdrawal on 05/11/2026 would have no deposit before it.')).toBeInTheDocument()
  })

  it('[AC P69-F02-deposits-and-withdrawals-08] pre-fills the balance before from the date until the user types, and names the entry date', async () => {
    await renderTab([DEPOSIT])
    previewWithdrawalMock.mockResolvedValue(PREFILL_FROM_ENTRY)
    openNewForm()
    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2026-11-05' } })

    chooseWithdrawal()

    await waitFor(() => expect(balanceBeforeInput()).toHaveValue('13,000.00'))
    expect(screen.getByText(/^From your balance on 01\/11\/2026\. Change it if XP shows a different balance/)).toBeInTheDocument()
    expect(previewWithdrawalMock).toHaveBeenLastCalledWith(
      expect.objectContaining({ assetName: 'Grão ARCA', id: null, date: '2026-11-05', amount: null, balanceBefore: null }),
    )

    fireEvent.change(balanceBeforeInput(), { target: { value: '12500' } })
    previewWithdrawalMock.mockResolvedValue({ ...PREFILL_FROM_ENTRY, balanceOnDate: 9000 })
    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2026-11-06' } })

    await waitFor(() => expect(previewWithdrawalMock).toHaveBeenLastCalledWith(expect.objectContaining({ date: '2026-11-06', balanceBefore: 12500 })))
    expect(balanceBeforeInput()).toHaveValue('12500')
    expect(screen.getByText('The balance XP showed just before this withdrawal.')).toBeInTheDocument()
  })

  it('[AC P69-F02-deposits-and-withdrawals-09] leaves the balance before empty and required when there is no entry before the date', async () => {
    await renderTab([DEPOSIT])
    openNewForm()
    chooseWithdrawal()

    expect(await screen.findByText('No balance recorded before this date. Enter the balance just before the withdrawal.')).toBeInTheDocument()
    expect(balanceBeforeInput()).toHaveValue('')

    fireEvent.click(screen.getByRole('button', { name: 'Add withdrawal' }))

    expect(screen.getAllByText('Enter the balance just before the withdrawal.').length).toBeGreaterThan(0)
    expect(addTransactionMock).not.toHaveBeenCalled()
  })

  it('[AC P69-F02-deposits-and-withdrawals-10] shows the cost removed and the realised gain gross and net before saving', async () => {
    await renderTab([DEPOSIT])
    previewWithdrawalMock.mockResolvedValue({ ...PREFILL_FROM_ENTRY, balanceOnDate: 12000, costRemoved: 2500, realisedGain: 500, realisedGainNet: 425 })
    openNewForm()
    chooseWithdrawal()
    expect(screen.getByText('Enter the amount and the balance before to see the realised gain.')).toBeInTheDocument()

    fireEvent.change(amountInput(), { target: { value: '3000' } })
    fireEvent.change(withheldInput(), { target: { value: '75' } })

    const line = await screen.findByText(/^Cost removed/)
    expect(line).toHaveTextContent(/^Cost removed R\$\s?2,500\.00 · Realised gain \+R\$\s?500\.00 \(net \+R\$\s?425\.00\)$/)
    expect(within(line).getByText(/2,500\.00/).tagName).toBe('STRONG')
    expect(previewWithdrawalMock).toHaveBeenLastCalledWith(expect.objectContaining({ amount: 3000, withheld: 75, balanceBefore: null }))
  })

  it('says the preview failed and still allows saving', async () => {
    await renderTab([DEPOSIT])
    previewWithdrawalMock.mockRejectedValue(new ApiError('Service unavailable', 503))
    openNewForm()
    chooseWithdrawal()

    expect(await screen.findByText("Couldn't work out the realised gain. You can still save.")).toBeInTheDocument()
    expect(screen.getByText("Couldn't get your balance for this date. Enter the balance just before the withdrawal.")).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Add withdrawal' })).toBeEnabled()
  })

  it('asks for the balance again when the typed balance is cleared, without previewing against the recorded one', async () => {
    await renderTab([DEPOSIT])
    previewWithdrawalMock.mockResolvedValue({ ...PREFILL_FROM_ENTRY, balanceOnDate: 12000, costRemoved: 2500, realisedGain: 500, realisedGainNet: 425 })
    openNewForm()
    chooseWithdrawal()
    fireEvent.change(amountInput(), { target: { value: '3000' } })
    await screen.findByText(/^Cost removed/)

    fireEvent.change(balanceBeforeInput(), { target: { value: '' } })

    expect(await screen.findByText('Enter the amount and the balance before to see the realised gain.')).toBeInTheDocument()
    expect(balanceBeforeInput()).toHaveValue('')
  })

  it('clears the pre-filled balance when the lookup for a new date fails', async () => {
    await renderTab([DEPOSIT])
    previewWithdrawalMock.mockResolvedValue(PREFILL_FROM_ENTRY)
    openNewForm()
    chooseWithdrawal()
    await waitFor(() => expect(balanceBeforeInput()).toHaveValue('13,000.00'))

    previewWithdrawalMock.mockRejectedValue(new ApiError('Service unavailable', 503))
    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2026-11-06' } })

    expect(await screen.findByText("Couldn't get your balance for this date. Enter the balance just before the withdrawal.")).toBeInTheDocument()
    expect(balanceBeforeInput()).toHaveValue('')
  })

  it('does not count the pre-fill as an unsaved change', async () => {
    await renderTab([DEPOSIT])
    previewWithdrawalMock.mockResolvedValue(PREFILL_FROM_ENTRY)
    openNewForm()
    chooseWithdrawal()
    await waitFor(() => expect(balanceBeforeInput()).toHaveValue('13,000.00'))

    fireEvent.click(screen.getByRole('radio', { name: 'Deposit' }))
    fireEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(screen.queryByRole('heading', { name: 'New transaction' })).not.toBeInTheDocument()
    expect(screen.queryByRole('dialog', { name: 'Discard unsaved changes?', hidden: true })).not.toBeInTheDocument()
  })

  it('keeps the stored balance before when editing a withdrawal and sends it with the withdrawal id', async () => {
    await renderTab([DEPOSIT, WITHDRAWAL], [WITHDRAWAL_RECORD])
    previewWithdrawalMock.mockResolvedValue({ ...PREFILL_FROM_ENTRY, balanceOnDate: 9999 })

    fireEvent.click(screen.getByRole('button', { name: 'Edit withdrawal 05/11/2026 3,000.00', hidden: true }))

    await waitFor(() =>
      expect(previewWithdrawalMock).toHaveBeenLastCalledWith(expect.objectContaining({ id: 'withdrawal-1', balanceBefore: 12000 })),
    )
    expect(balanceBeforeInput()).toHaveValue('12,000.00')
    expect(screen.getByText('The balance XP showed just before this withdrawal.')).toBeInTheDocument()
  })

  it('shows the empty state with no deposits or withdrawals', async () => {
    await renderTab()

    expect(screen.getByText("No deposits or withdrawals yet. Add the money you've put into this holding.")).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('shows the loading state', async () => {
    getAssetDetailsMock.mockReturnValue(never())
    renderWithSelectedNode(<BalanceTransactionsTab />, BALANCE_NODE)

    expect(await screen.findByText('Loading…')).toBeInTheDocument()
  })

  it('offers a retry when loading fails', async () => {
    getAssetDetailsMock.mockRejectedValueOnce(new Error('down')).mockResolvedValue(details([DEPOSIT]))
    renderWithSelectedNode(<BalanceTransactionsTab />, BALANCE_NODE)

    fireEvent.click(await screen.findByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('table')).toBeInTheDocument()
  })
})

describe('BalanceTransactionsTab as a viewer', () => {
  it('[AC P79-F03-read-only-screens-02] does not invite to add the first deposit', async () => {
    getAssetDetailsMock.mockResolvedValue(details([]))
    renderWithSelectedNode(
      <AsViewer>
        <BalanceTransactionsTab />
      </AsViewer>,
      BALANCE_NODE,
    )

    expect(await screen.findByText('No deposits or withdrawals yet.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'New transaction' })).not.toBeInTheDocument()
  })
})
