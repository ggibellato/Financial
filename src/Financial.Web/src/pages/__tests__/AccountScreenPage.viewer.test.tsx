import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { ExpenseDto } from '../../api/types'
import { accountTransactionRow } from '../../test/accountTransactionRow'
import { mockIntersectionObserver } from '../../test/mockIntersectionObserver'
import { transactionPage } from '../../test/transactionPage'
import { fireEvent, screen, waitFor, within } from '../../test/renderWithFluent'
import { expectReadOnlyGrid } from '../../test/expectReadOnlyGrid'
import {
  AMEX_ID,
  BANK_ACTIONS,
  BARCLAYS_ID,
  RESERVA_ID,
  getCategoriesMock,
  getPotOperationMock,
  renderScreen,
  resetAccountScreenMocks,
  searchAccountTransactionsMock,
  withActions,
  withPotsAccount,
} from '../../test/accountScreenPageHarness'

const openAsViewer = (address: string) => renderScreen(address, [], false)
const SAVE_CONTROLS = /^(add|edit|delete|transfer|pay|move|confirm|apply|settle|adjust|manage|save|unmark)/i

const expense = (id: string, description: string) =>
  accountTransactionRow({ id, kind: 'Expense', date: '2026-10-14', description, amount: -5, canEdit: true, expense: { id, description } as ExpenseDto })

describe('AccountScreenPage as a viewer', () => {
  beforeEach(() => {
    resetAccountScreenMocks()
    withActions(BANK_ACTIONS)
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('[AC P79-F03-read-only-screens-02] shows the transactions with no action, and loads no list that only forms need', async () => {
    openAsViewer(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10`)

    expectReadOnlyGrid(await screen.findByRole('table', { name: 'Transactions' }))
    expect(screen.queryByRole('group', { name: 'Account actions' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: SAVE_CONTROLS })).not.toBeInTheDocument()
    expect(getCategoriesMock).not.toHaveBeenCalled()
  })

  it('[AC P79-F03-read-only-screens-02] shows the statements of a card with no action', async () => {
    openAsViewer(`/cashflow/accounts/${AMEX_ID}?month=2026-10&tab=statements`)

    const table = await screen.findByRole('table', { name: 'Statements' })
    expectReadOnlyGrid(table)
    expect(within(table.querySelector('tbody')!).queryByRole('button')).not.toBeInTheDocument()
  })

  it.each(['operation=op1', 'edit=e1'])('[AC P79-F03-read-only-screens-02] opens no form from an address with %s', async (parameter) => {
    withPotsAccount()
    openAsViewer(`/cashflow/accounts/${RESERVA_ID}?month=2026-10&tab=transactions&${parameter}`)

    await screen.findByRole('table', { name: 'Transactions' })

    expect(getPotOperationMock).not.toHaveBeenCalled()
    expect(screen.queryByRole('button', { name: 'Save' })).not.toBeInTheDocument()
    expect(screen.queryByText(/no longer/)).not.toBeInTheDocument()
  })

  it('[AC P79-F03-read-only-screens-03] keeps focus in the grid after loading more fails and is tried again', async () => {
    const { scrollNearTheEnd } = mockIntersectionObserver()
    searchAccountTransactionsMock
      .mockResolvedValueOnce(transactionPage([expense('e1', 'Tesco')], { nextCursor: 'c1', matchingCount: 2, totalCount: 2 }))
      .mockRejectedValueOnce(new Error('Network down'))
      .mockResolvedValueOnce(transactionPage([expense('e2', 'Aldi')], { matchingCount: 2, totalCount: 2 }))
    openAsViewer(`/cashflow/accounts/${BARCLAYS_ID}?month=2026-10&tab=all`)
    const grid = await screen.findByRole('table', { name: 'All transactions' })
    await screen.findByText('Tesco')

    await scrollNearTheEnd()
    fireEvent.click(await screen.findByRole('button', { name: 'Try again' }))

    expect(await screen.findByText('Aldi')).toBeInTheDocument()
    await waitFor(() => expect(grid).toHaveFocus())
  })
})
