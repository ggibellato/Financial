import { renderAsViewer } from '../../test/renderAsViewer'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/apiError'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { TitheMonthDto, TitheSummaryDto } from '../../api/types'
import { fireEvent, render, screen, waitFor, within } from '../../test/renderWithFluent'
import TitheTab from '../TitheTab'
import { deferred, never } from '../../test-utils/deferred'

const { getTitheSummaryByMonthMock, getTitheYearMock, updateTitheCarryForwardMock } = vi.hoisted(() => ({
  getTitheSummaryByMonthMock: vi.fn<FinancialApiClient['getTitheSummaryByMonth']>(),
  getTitheYearMock: vi.fn<FinancialApiClient['getTitheYear']>(),
  updateTitheCarryForwardMock: vi.fn<FinancialApiClient['updateTitheCarryForward']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getTitheSummaryByMonth: getTitheSummaryByMonthMock,
    getTitheYear: getTitheYearMock,
    updateTitheCarryForward: updateTitheCarryForwardMock,
  } as Partial<FinancialApiClient>,
}))

const OCTOBER: TitheSummaryDto = {
  income: 4227.3,
  investmentIncome: 0,
  incomeBase: 4227.3,
  calculatedTithe: 422.73,
  tithePaid: 400,
  titheBalance: 142.73,
  carryForward: { amount: 120, included: true, fromYear: 2026, fromMonth: 9 },
}

const EMPTY: TitheSummaryDto = { income: 0, investmentIncome: 0, incomeBase: 0, calculatedTithe: 0, tithePaid: 0, titheBalance: 0, carryForward: null }

const JANUARY_2027: TitheSummaryDto = { income: 3000, investmentIncome: 15, incomeBase: 3015, calculatedTithe: 301.5, tithePaid: 0, titheBalance: 301.5, carryForward: null }

const OTHER_MONTH: TitheSummaryDto = { income: 1000.1, investmentIncome: 0, incomeBase: 1000.1, calculatedTithe: 100.01, tithePaid: 120, titheBalance: -19.99, carryForward: null }

function history(): TitheMonthDto[] {
  return Array.from({ length: 12 }, (_, index) => ({ year: 2026, month: index + 1, summary: index + 1 === 10 ? OCTOBER : index + 1 === 9 ? EMPTY : OTHER_MONTH }))
}

function renderTab(onSelectMonth = vi.fn()) {
  render(<TitheTab year={2026} month={10} onSelectMonth={onSelectMonth} />)
  return onSelectMonth
}

function detail() {
  return screen.findByRole('table', { name: 'Tithe for October 2026' })
}

async function detailRows() {
  return within(await detail()).getAllByRole('row').map((row) => row.textContent)
}

function historyTable() {
  return screen.findByRole('table', { name: 'Tithe by month, 2026' })
}

describe('TitheTab', () => {
  beforeEach(() => {
    getTitheSummaryByMonthMock.mockReset().mockResolvedValue(OCTOBER)
    getTitheYearMock.mockReset().mockResolvedValue(history())
    updateTitheCarryForwardMock.mockReset()
  })

  it('[AC P61-F03-tithe-tab-and-history-01] shows the income base, tithe, tithe paid, carry-in with its month and the balance owed', async () => {
    renderTab()

    expect(await detailRows()).toEqual([
      'Income4,227.30',
      'Investment income0.00',
      'Income base4,227.30',
      'Tithe (10%)422.73',
      'Tithe paid-400.00',
      'Carry-in from September 2026+120.00',
      'Balance owed142.73',
    ])
    expect(getTitheSummaryByMonthMock).toHaveBeenCalledWith(2026, 10)
  })

  it('[AC P61-F03-tithe-tab-and-history-06] shows a negative balance as in credit, in words', async () => {
    getTitheSummaryByMonthMock.mockResolvedValue(OTHER_MONTH)
    renderTab()

    expect((await detailRows()).at(-1)).toBe('Balance in credit19.99')
  })

  it('[AC P61-F03-tithe-tab-and-history-06] shows an empty month with zero figures, no checkbox and a no-income message', async () => {
    getTitheSummaryByMonthMock.mockResolvedValue(EMPTY)
    renderTab()

    expect(await detailRows()).toEqual(['Income0.00', 'Investment income0.00', 'Income base0.00', 'Tithe (10%)0.00', 'Tithe paid0.00', 'Balance0.00'])
    expect(screen.getByText('No income this month.')).toBeInTheDocument()
    expect(screen.queryByRole('checkbox')).not.toBeInTheDocument()
  })

  it('[AC P61-F03-tithe-tab-and-history-02] shows the carry-forward checkbox only with a carry-in, checked from the server', async () => {
    renderTab()

    const checkbox = await screen.findByRole('checkbox', { name: "Include September 2026's balance of 120.00" })
    expect(checkbox).toBeChecked()
    expect(screen.queryByText('No income this month.')).not.toBeInTheDocument()
  })

  it('[AC P61-F03-tithe-tab-and-history-02] keeps focus on the checkbox and shows progress while saving, then shows the refreshed figures', async () => {
    const pendingUpdate = deferred<TitheSummaryDto>()
    updateTitheCarryForwardMock.mockReturnValue(pendingUpdate.promise)
    renderTab()
    const checkbox = await screen.findByRole('checkbox', { name: /Include September 2026/ })
    checkbox.focus()
    const excluded = { ...OCTOBER, titheBalance: 22.73, carryForward: { amount: 120, included: false, fromYear: 2026, fromMonth: 9 } }
    getTitheSummaryByMonthMock.mockResolvedValue(excluded)

    fireEvent.click(checkbox)

    expect(updateTitheCarryForwardMock).toHaveBeenCalledWith(2026, 10, { included: false })
    expect(checkbox).toHaveAttribute('aria-disabled', 'true')
    expect(checkbox).toHaveFocus()
    expect(screen.getByText('Saving…')).toBeInTheDocument()
    fireEvent.click(checkbox)
    expect(updateTitheCarryForwardMock).toHaveBeenCalledOnce()

    pendingUpdate.resolve(excluded)

    await waitFor(() => expect(checkbox).not.toBeChecked())
    expect(await detailRows()).toEqual([
      'Income4,227.30',
      'Investment income0.00',
      'Income base4,227.30',
      'Tithe (10%)422.73',
      'Tithe paid-400.00',
      'Carry-in from September 2026Not included',
      'Balance owed22.73',
    ])
    expect(screen.queryByText('Saving…')).not.toBeInTheDocument()
    expect(getTitheYearMock).toHaveBeenCalledTimes(2)
  })

  it('[AC P61-F03-tithe-tab-and-history-02] shows a failed update in an error message bar and leaves the checkbox as it was', async () => {
    updateTitheCarryForwardMock.mockRejectedValue(new ApiError('Server error', 500))
    renderTab()

    fireEvent.click(await screen.findByRole('checkbox', { name: /Include September 2026/ }))

    expect(await screen.findByText("Couldn't update the carry-forward. Try again.")).toBeInTheDocument()
    expect(screen.getByRole('checkbox', { name: /Include September 2026/ })).toBeChecked()
  })

  it('[AC P61-F03-tithe-tab-and-history-02] keeps the no-balance message visible after the refresh removes the checkbox', async () => {
    updateTitheCarryForwardMock.mockRejectedValue(new ApiError('No carry-forward is available for 2026-10.', 400))
    renderTab()
    const checkbox = await screen.findByRole('checkbox', { name: /Include September 2026/ })
    getTitheSummaryByMonthMock.mockResolvedValue({ ...OCTOBER, carryForward: null })

    fireEvent.click(checkbox)

    expect(await screen.findByText('There is no balance to carry into this month.')).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByRole('checkbox')).not.toBeInTheDocument())
    expect(screen.getByText('There is no balance to carry into this month.')).toBeInTheDocument()
  })

  it('[AC P61-F03-tithe-tab-and-history-03] lists the twelve months with the chosen one marked and a totals footer', async () => {
    renderTab()

    const table = await historyTable()
    const [header, ...rows] = within(table).getAllByRole('row')
    expect(within(header).getAllByRole('columnheader').map((cell) => cell.textContent)).toEqual(['Month', 'Income', 'Investment income', 'Income base', 'Tithe (10%)', 'Tithe paid', 'Carry-in', 'Included', 'Balance'])
    const body = rows.slice(0, 12)
    expect(body).toHaveLength(12)
    expect(body[0]).toHaveTextContent('January 2026')
    expect(body[11]).toHaveTextContent('December 2026')
    expect(body.filter((row) => row.getAttribute('aria-current') === 'date')).toEqual([body[9]])
    expect(within(body[9]).getByRole('button', { name: 'Show October 2026' })).toHaveAttribute('aria-current', 'date')
    expect(within(table).getAllByRole('button').filter((button) => button.hasAttribute('aria-current'))).toHaveLength(1)
    expect(body[9]).toHaveTextContent(/4,227\.30.*0\.00.*4,227\.30.*422\.73.*400\.00.*120\.00.*Yes.*142\.73 owed/)
    expect(within(body[8]).getByRole('img', { name: 'No carry-in' })).toBeInTheDocument()
    expect(body[0]).toHaveTextContent('19.99 in credit')
    const footer = rows[12]
    expect(footer).toHaveTextContent('Total')
    expect(footer).toHaveTextContent('14,228.30')
    expect(footer).toHaveTextContent('1,422.83')
    expect(footer).toHaveTextContent('1,600.00')
    expect(within(footer).getAllByRole('img', { name: 'Not totalled' })).toHaveLength(3)
  })

  it('[AC P61-F03-tithe-tab-and-history-03] selects a month from its row', async () => {
    const onSelectMonth = renderTab()

    fireEvent.click(await screen.findByRole('button', { name: 'Show March 2026' }))

    expect(onSelectMonth).toHaveBeenCalledWith('2026-03')
  })

  it('[AC P61-F03-tithe-tab-and-history-06] shows a loading state for the detail and the history', () => {
    getTitheSummaryByMonthMock.mockReturnValue(never())
    getTitheYearMock.mockReturnValue(never())
    renderTab()

    expect(screen.getByRole('heading', { name: 'Tithe for October 2026' })).toBeInTheDocument()
    expect(screen.getByText('Loading the tithe…')).toBeInTheDocument()
    expect(screen.getByText('Loading the tithe history…')).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('[AC P61-F03-tithe-tab-and-history-06] shows each load error on its own with Try again, keeping the other part', async () => {
    getTitheYearMock.mockRejectedValueOnce(new Error('boom'))
    renderTab()

    expect(await screen.findByText('Unable to load the tithe history.')).toBeInTheDocument()
    expect((await detailRows())[0]).toBe('Income4,227.30')

    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await historyTable()).toBeInTheDocument()
    expect(getTitheYearMock).toHaveBeenCalledTimes(2)
  })

  it('[AC P61-F03-tithe-tab-and-history-06] shows the detail error while the history still loads', async () => {
    getTitheSummaryByMonthMock.mockRejectedValueOnce(new Error('boom'))
    renderTab()

    expect(await screen.findByText('Unable to load the tithe for this month.')).toBeInTheDocument()
    expect(await historyTable()).toBeInTheDocument()
  })

  it('[AC P77-F02-investment-income-on-the-tithe-tab-01] [AC P77-F02-investment-income-on-the-tithe-tab-04] [AC P77-CF-cross-feature-01] shows the income and the investment income as named lines above the income base', async () => {
    getTitheSummaryByMonthMock.mockResolvedValue(JANUARY_2027)
    renderTab()

    expect((await detailRows()).slice(0, 4)).toEqual(['Income3,000.00', 'Investment income15.00', 'Income base3,015.00', 'Tithe (10%)301.50'])
    const card = await detail()
    expect(within(card).getByRole('rowheader', { name: 'Income' })).toBeInTheDocument()
    expect(within(card).getByRole('rowheader', { name: 'Investment income' })).toBeInTheDocument()
  })

  it('[AC P77-F02-investment-income-on-the-tithe-tab-05] closes the income group with the income base as its total and starts the tithe group after it', async () => {
    getTitheSummaryByMonthMock.mockResolvedValue(JANUARY_2027)
    renderTab()

    const card = await detail()
    const [incomeGroup, titheGroup] = within(card).getAllByRole('rowgroup')
    expect(within(incomeGroup).getAllByRole('rowheader').map((cell) => cell.textContent)).toEqual(['Income', 'Investment income', 'Income base'])
    expect(within(titheGroup).getAllByRole('rowheader').map((cell) => cell.textContent)).toEqual(['Tithe (10%)', 'Tithe paid'])
    expect(within(incomeGroup).getByText('3,015.00').tagName).toBe('STRONG')
    expect(within(incomeGroup).getByText('15.00').tagName).not.toBe('STRONG')
  })

  it('[AC P77-F02-investment-income-on-the-tithe-tab-02] shows the income and investment income of each month, right-aligned, with their totals', async () => {
    getTitheYearMock.mockResolvedValue(history().map((row) => (row.month === 1 ? { ...row, summary: JANUARY_2027 } : row)))
    renderTab()

    const table = await historyTable()
    const [, ...rows] = within(table).getAllByRole('row')
    const january = within(rows[0]).getAllByRole('cell')
    expect(january.slice(1, 4).map((cell) => cell.textContent)).toEqual(['Income:3,000.00', 'Investment income:15.00', 'Income base:3,015.00'])
    january.slice(1, 3).forEach((cell) => expect(cell).toHaveClass('data-table__col--numeric'))
    const footer = within(rows[12]).getAllByRole('cell')
    expect(footer.slice(1, 4).map((cell) => cell.textContent)).toEqual(['Income:16,228.20', 'Investment income:15.00', 'Income base:16,243.20'])
  })

  it('[AC P77-F02-investment-income-on-the-tithe-tab-03] shows 0.00 investment income in the row of a month without any', async () => {
    renderTab()

    const table = await historyTable()
    expect(within(within(table).getAllByRole('row')[10]).getAllByRole('cell')[2]).toHaveTextContent('Investment income:0.00')
  })
})

describe('TitheTab as a viewer', () => {
  it('[AC P79-F03-read-only-screens-02] keeps the carry-in line and the history, without the checkbox', async () => {
    getTitheSummaryByMonthMock.mockResolvedValue(OCTOBER)
    getTitheYearMock.mockResolvedValue(history())

    renderAsViewer(<TitheTab year={2026} month={10} onSelectMonth={vi.fn()} />)

    expect(await detail()).toHaveTextContent('Carry-in from September 2026')
    expect(await historyTable()).toHaveTextContent('Yes')
    expect(screen.queryByRole('checkbox')).not.toBeInTheDocument()
  })
})
