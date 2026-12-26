import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { AccountTransactionDto, ExpenseDto } from '../../api/types'
import { act, cleanup, fireEvent, screen, waitFor, within } from '../../test/renderWithFluent'
import { accountTransactionRow } from '../../test/accountTransactionRow'
import { mockIntersectionObserver } from '../../test/mockIntersectionObserver'
import { transactionPage } from '../../test/transactionPage'
import { deferred, never } from '../../test-utils/deferred'
import {
  AMEX_ID,
  BANK_ACTIONS,
  BARCLAYS_ID,
  RESERVA_ID,
  deleteExpenseMock,
  dialogButton,
  enabledButton,
  movementRow,
  renderScreen,
  resetAccountScreenMocks,
  searchAccountTransactionsMock,
  withActions,
  withPotsAccount,
} from '../../test/accountScreenPageHarness'

const ALL_TAB = `/cashflow/accounts/${BARCLAYS_ID}?month=2026-10&tab=all`

const expenseRecord = (id: string, date: string, description: string): ExpenseDto => ({
  id,
  date,
  description,
  value: 5,
  categoryId: 'category-groceries',
  categoryName: 'Groceries',
  paymentSourceBankId: BARCLAYS_ID,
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
})

const expense = (id: string, date: string, description: string): AccountTransactionDto =>
  accountTransactionRow({ id, kind: 'Expense', date, description, categoryName: 'Groceries', amount: -5, canEdit: true, expense: expenseRecord(id, date, description) })

const TESCO = expense('e1', '2026-10-14', 'Tesco')
const BAKERY = expense('e2', '2025-03-02', 'Bakery')
const ALDI = expense('e3', '2024-07-09', 'Aldi')
const FIRST_PAGE = transactionPage([TESCO, BAKERY], { nextCursor: 'c1', matchingCount: 3, totalCount: 3, availableTypes: ['Expense', 'Income'] })
const LAST_PAGE = transactionPage([ALDI], { matchingCount: 3, totalCount: 3, availableTypes: ['Expense', 'Income'] })

const grid = () => screen.findByRole('table', { name: 'All transactions' })
const descriptions = async () =>
  within(await grid())
    .getAllByRole('row')
    .slice(1)
    .map((tableRow) => within(tableRow).getAllByRole('cell')[1].textContent)

describe('AccountScreenPage all transactions', () => {
  let scrolling: ReturnType<typeof mockIntersectionObserver>

  beforeEach(() => {
    resetAccountScreenMocks()
    scrolling = mockIntersectionObserver()
    searchAccountTransactionsMock.mockResolvedValueOnce(FIRST_PAGE).mockResolvedValue(LAST_PAGE)
  })
  afterEach(() => {
    cleanup()
    vi.unstubAllGlobals()
  })

  it.each([
    ['a bank', BARCLAYS_ID, ['Transactions', 'All transactions']],
    ['a card', AMEX_ID, ['Transactions', 'All transactions', 'Statements']],
    ['a pots account', RESERVA_ID, ['Pots', 'Transactions', 'All transactions']],
  ])('offers the tab on %s next to Transactions', async (_, accountId, labels) => {
    withPotsAccount()
    renderScreen(`/cashflow/accounts/${accountId}?month=2026-10`)

    await screen.findByRole('tab', { name: 'All transactions' })

    const tabs = screen.getAllByRole('tab')
    expect(tabs).toHaveLength(labels.length)
    tabs.forEach((tab, index) => expect(tab).toHaveAccessibleName(labels[index]))
    expect(searchAccountTransactionsMock).not.toHaveBeenCalled()
  })

  it('has no month picker on the new tab and keeps it on Transactions', async () => {
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

    fireEvent.click(await screen.findByRole('tab', { name: 'All transactions' }))
    await grid()
    expect(screen.queryByLabelText('Month')).not.toBeInTheDocument()

    fireEvent.click(screen.getByRole('tab', { name: 'Transactions' }))
    expect(await screen.findByLabelText('Month')).toHaveValue('2026-10')
    expect(await screen.findByRole('table', { name: 'Transactions' })).toBeInTheDocument()
  })

  it('adds the next batch below the loaded rows near the end, then says there is no more', async () => {
    renderScreen(ALL_TAB)
    await screen.findByText('Bakery')
    const next = deferred<typeof LAST_PAGE>()
    searchAccountTransactionsMock.mockReset().mockReturnValue(next.promise)

    await scrolling.stayAwayFromTheEnd()
    expect(searchAccountTransactionsMock).not.toHaveBeenCalled()
    await scrolling.scrollNearTheEnd()

    expect(searchAccountTransactionsMock.mock.calls).toEqual([[BARCLAYS_ID, { types: null, categoryPaths: null, description: null, cursor: 'c1' }]])
    expect(screen.getByText('Loading more transactions…')).toBeInTheDocument()
    expect(await descriptions()).toEqual(['Description:Tesco', 'Description:Bakery'])
    expect(screen.queryByText('No more transactions')).not.toBeInTheDocument()

    await act(async () => next.resolve(LAST_PAGE))
    expect(await descriptions()).toEqual(['Description:Tesco', 'Description:Bakery', 'Description:Aldi'])
    expect(screen.queryByText('Loading more transactions…')).not.toBeInTheDocument()
    expect(screen.getByText('No more transactions')).toBeInTheDocument()
    expect(scrolling.isWatching()).toBe(false)
  })

  it('offers a retry when the next batch fails, without asking again by itself', async () => {
    renderScreen(ALL_TAB)
    await screen.findByText('Bakery')
    searchAccountTransactionsMock.mockReset().mockRejectedValueOnce('offline').mockResolvedValue(LAST_PAGE)

    await scrolling.scrollNearTheEnd()

    expect(await screen.findByRole('alert')).toHaveTextContent('Unable to load more transactions.')
    expect(scrolling.isWatching()).toBe(false)
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))
    expect(await screen.findByText('Aldi')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /^Delete expense Bakery/ })).toHaveFocus()
  })

  it('shows its fixed order on the Date header and offers no sorting of the loaded rows', async () => {
    renderScreen(ALL_TAB)
    await screen.findByText('Bakery')

    expect(screen.getByRole('columnheader', { name: /^Date/ })).toHaveAttribute('aria-sort', 'descending')
    expect(screen.queryByRole('button', { name: 'Amount' })).not.toBeInTheDocument()
  })

  it('filters on the server, keeps the filter usable when nothing matches, and clears it', async () => {
    renderScreen(ALL_TAB)
    await screen.findByText('Bakery')
    searchAccountTransactionsMock.mockReset().mockResolvedValue(transactionPage([], { matchingCount: 0, totalCount: 3 }))

    fireEvent.click(screen.getByRole('button', { name: 'Filter by Description' }))
    fireEvent.change(screen.getByRole('searchbox', { name: 'Description contains' }), { target: { value: 'aldi' } })

    await waitFor(() => expect(searchAccountTransactionsMock).toHaveBeenLastCalledWith(BARCLAYS_ID, { types: null, categoryPaths: null, description: 'aldi', cursor: null }))
    expect(await screen.findByText('No rows match the current filters.')).toBeInTheDocument()
    expect(screen.queryByText('No more transactions')).not.toBeInTheDocument()
    expect(screen.getAllByText('Filtered: 0 of 3 rows')).not.toHaveLength(0)

    searchAccountTransactionsMock.mockResolvedValue(FIRST_PAGE)
    fireEvent.click(screen.getByText('Clear filters', { selector: 'button' }))
    expect(await screen.findByText('Tesco')).toBeInTheDocument()
  })

  it('shows the loading rows first, and says so when the account has none', async () => {
    const first = deferred<typeof FIRST_PAGE>()
    searchAccountTransactionsMock.mockReset().mockReturnValue(first.promise)
    renderScreen(ALL_TAB)

    expect(await screen.findByLabelText('Loading transactions')).toBeInTheDocument()
    await act(async () => first.resolve(transactionPage([])))
    expect(screen.getByText('This account has no transactions.')).toBeInTheDocument()
  })

  it('shows an error with a retry when the first batch fails', async () => {
    searchAccountTransactionsMock.mockReset().mockRejectedValue('offline')
    renderScreen(ALL_TAB)

    expect(await screen.findByRole('alert')).toHaveTextContent('Unable to load the transactions.')
    searchAccountTransactionsMock.mockResolvedValue(LAST_PAGE)
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))
    expect(await screen.findByText('Aldi')).toBeInTheDocument()
  })

  it('edits a row of another month and keeps the form open while the list refreshes after another delete, even when the filter hides that row', async () => {
    withActions(BANK_ACTIONS)
    renderScreen(ALL_TAB)
    fireEvent.click(await enabledButton(/^Edit expense Bakery/))
    expect(await screen.findByRole('form', { name: 'Edit expense' })).toBeInTheDocument()
    searchAccountTransactionsMock.mockReset().mockResolvedValue(transactionPage([ALDI]))

    fireEvent.click(await enabledButton(/^Delete expense Tesco/))
    fireEvent.click(await dialogButton('Delete expense', 'Delete'))

    await waitFor(() => expect(deleteExpenseMock).toHaveBeenCalledWith('e1'))
    await waitFor(() => expect(screen.queryByText('Tesco')).not.toBeInTheDocument())
    expect(screen.getByText('Aldi')).toBeInTheDocument()
    expect(screen.getByRole('form', { name: 'Edit expense', hidden: true })).toBeInTheDocument()
  })

  it('shows the current month in the header and in new forms, and returns to the picked month', async () => {
    withActions(BANK_ACTIONS)
    renderScreen(`/cashflow/accounts/${BARCLAYS_ID}?month=2025-03&tab=all`)

    expect(await screen.findByText('Balance at end of October 2026')).toBeInTheDocument()
    fireEvent.click(await enabledButton('New expense'))
    expect(await screen.findByLabelText(/^Date/)).toHaveValue('2026-10-15')

    fireEvent.click(screen.getByRole('tab', { name: 'Transactions' }))
    expect(await screen.findByLabelText('Month')).toHaveValue('2025-03')
  })

  it('keeps the filters in reach when a filtered load fails', async () => {
    renderScreen(ALL_TAB)
    await screen.findByText('Bakery')
    searchAccountTransactionsMock.mockReset().mockRejectedValueOnce('offline').mockResolvedValue(FIRST_PAGE)
    fireEvent.click(screen.getByRole('button', { name: 'Filter by Description' }))
    fireEvent.change(screen.getByRole('searchbox', { name: 'Description contains' }), { target: { value: 'aldi' } })

    expect(await screen.findByText('Unable to load the transactions.')).toBeInTheDocument()
    expect(screen.getByRole('searchbox', { name: 'Description contains' })).toHaveValue('aldi')
    expect(screen.queryByText('No rows match the current filters.')).not.toBeInTheDocument()
    fireEvent.click(screen.getByText('Clear filters', { selector: 'button' }))
    expect(await screen.findByText('Tesco')).toBeInTheDocument()
    expect(screen.queryByText('Unable to load the transactions.')).not.toBeInTheDocument()
  })

  it('stays on the tab when a linked deposit or withdrawal is opened from a pots row', async () => {
    const linked = movementRow(
      { id: 'm1', date: '2025-02-03', description: 'Boots' },
      { canEdit: false, operation: { operationId: 'op1', kind: 'Withdrawal', potsAccountId: RESERVA_ID, year: 2025, month: 2, incomeId: null } },
    )
    withPotsAccount([linked])
    searchAccountTransactionsMock.mockReset().mockResolvedValue(transactionPage([linked]))
    renderScreen(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=all`)

    fireEvent.click(await enabledButton(/^Edit withdrawal Boots/))

    expect(await screen.findByText(/\?month=2026-10&tab=all&operation=op1$/)).toBeInTheDocument()
    expect(screen.getByRole('tab', { name: 'All transactions' })).toHaveAttribute('aria-selected', 'true')
  })

  it('does not load the list twice while the first batch is on its way', async () => {
    searchAccountTransactionsMock.mockReset().mockReturnValue(never())
    renderScreen(ALL_TAB)

    await screen.findByLabelText('Loading transactions')

    expect(scrolling.isWatching()).toBe(false)
    expect(searchAccountTransactionsMock).toHaveBeenCalledOnce()
  })
})
