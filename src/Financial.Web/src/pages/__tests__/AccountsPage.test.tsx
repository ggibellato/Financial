import { type InitialEntry, MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AccountGroupMemberDto, AccountGroupSummaryDto, AccountTemplateGroupDto, ExpenseDto, MonthTransactionDto } from '../../api/types'
import { accountGroupMember } from '../../test/account'
import { accountTransactionRow } from '../../test/accountTransactionRow'
import { categoryTotal, GLEISON_TOTALS } from '../../test/category'
import { fireEvent, render, screen, waitFor, within } from '../../test/renderWithFluent'
import { requestDelete } from '../../test-utils/confirmDelete'
import { pinDate } from '../../test-utils/pinDate'
import AccountsPage from '../AccountsPage'
import { never } from '../../test-utils/deferred'

const {
  getAccountTemplateGroupsMock,
  getCategoryTotalsByMonthMock,
  getDefaultGroupSummaryMock,
  getTitheSummaryByMonthMock,
  getTitheYearMock,
  getMonthTransactionsMock,
  getIncomesByMonthMock,
  getIncomeSourcesMock,
  getAccountsMock,
  deleteExpenseMock,
} = vi.hoisted(() => ({
  getAccountTemplateGroupsMock: vi.fn<FinancialApiClient['getAccountTemplateGroups']>(),
  getCategoryTotalsByMonthMock: vi.fn<FinancialApiClient['getCategoryTotalsByMonth']>(),
  getDefaultGroupSummaryMock: vi.fn<FinancialApiClient['getDefaultGroupSummary']>(),
  getTitheSummaryByMonthMock: vi.fn<FinancialApiClient['getTitheSummaryByMonth']>(),
  getTitheYearMock: vi.fn<FinancialApiClient['getTitheYear']>(),
  getMonthTransactionsMock: vi.fn<FinancialApiClient['getMonthTransactions']>(),
  getIncomesByMonthMock: vi.fn<FinancialApiClient['getIncomesByMonth']>(),
  getIncomeSourcesMock: vi.fn<FinancialApiClient['getIncomeSources']>(),
  getAccountsMock: vi.fn<FinancialApiClient['getAccounts']>(),
  deleteExpenseMock: vi.fn<FinancialApiClient['deleteExpense']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAccountTemplateGroups: getAccountTemplateGroupsMock,
    getCategoryTotalsByMonth: getCategoryTotalsByMonthMock,
    getDefaultGroupSummary: getDefaultGroupSummaryMock,
    getTitheSummaryByMonth: getTitheSummaryByMonthMock,
    getTitheYear: getTitheYearMock,
    getMonthTransactions: getMonthTransactionsMock,
    getIncomesByMonth: getIncomesByMonthMock,
    getIncomeSources: getIncomeSourcesMock,
    getAccounts: getAccountsMock,
    deleteExpense: deleteExpenseMock,
  } as Partial<FinancialApiClient>,
}))

const TITHE_SUMMARY = { income: 100, investmentIncome: 0, incomeBase: 100, calculatedTithe: 10, tithePaid: 0, titheBalance: 10, carryForward: null }

const TITHE_YEAR = Array.from({ length: 12 }, (_, index) => ({ year: 2026, month: index + 1, summary: TITHE_SUMMARY }))

function member(accountId: string, name: string, templateName: string, fields: Partial<AccountGroupMemberDto> = {}): AccountGroupMemberDto {
  return accountGroupMember({ accountId, name, templateName, ...fields })
}

const BANKS: AccountTemplateGroupDto = {
  templateName: 'Bank',
  members: [
    member('barclays', 'Barclays', 'Bank', { balance: 2800.25, roundUpTotal: 1.2, cashbackTotal: 0 }),
    member('chase', 'Chase', 'Bank', { balance: 500, cashbackTotal: 0.34 }),
    member('itau', 'Itau', 'Bank', { currency: 'BRL', balance: 1000 }),
    member('old', 'Old Savings', 'Bank', { balance: 10, isActive: false }),
  ],
  totals: [
    { currency: 'GBP', total: 3310.25, cashbackTotal: 0.34, openStatementTotal: null, nextStatementPotLinkedTotal: null, potLinkedOwedTotal: null },
    { currency: 'BRL', total: 1000, cashbackTotal: null, openStatementTotal: null, nextStatementPotLinkedTotal: null, potLinkedOwedTotal: null },
  ],
}

const CARDS: AccountTemplateGroupDto = {
  templateName: 'CreditCard',
  members: [
    member('amex', 'BA Amex', 'CreditCard', {
      balance: -740.12,
      balanceIsOwed: true,
      statement: { outstandingTotal: 228, isPaid: false },
      totalOwed: 740.12,
      nextStatement: { year: 2026, month: 10, outstandingTotal: 512.3, potLinkedTotal: 120.5 },
      potLinkedOwed: 160.5,
    }),
    member('visa', 'Old Visa', 'CreditCard', { balanceIsOwed: true, isActive: false, totalOwed: 0, potLinkedOwed: 0 }),
  ],
  totals: [{ currency: 'GBP', total: 740.12, cashbackTotal: null, openStatementTotal: 228, nextStatementPotLinkedTotal: 120.5, potLinkedOwedTotal: 160.5 }],
}

const POTS: AccountTemplateGroupDto = {
  templateName: 'Pots',
  members: [
    member('old-pots', 'Old pots', 'Pots', { balance: 12.5, isActive: false }),
    member('reserva', 'Reserva', 'Pots', { balance: 704.08 }),
  ],
  totals: [{ currency: 'GBP', total: 716.58, cashbackTotal: null, openStatementTotal: null, nextStatementPotLinkedTotal: null, potLinkedOwedTotal: null }],
}

const SETTLEMENT: AccountTemplateGroupDto = {
  templateName: 'Settlement',
  members: [
    member('mae', 'Mãe', 'Settlement', {
      currency: 'BRL',
      balance: 167.8768,
      otherParticipant: 'Mãe',
      currencyBalances: [
        { currency: 'BRL', balance: 167.8768 },
        { currency: 'GBP', balance: 7.94214099 },
      ],
    }),
    member('samuel', 'Samuel', 'Settlement', { isActive: false, otherParticipant: 'Samuel' }),
    member('tia', 'Tia', 'Settlement', { balance: -15 }),
  ],
  totals: [],
}

const SUMMARY: AccountGroupSummaryDto = {
  year: 2026,
  month: 10,
  members: [],
  totals: [],
  categoryTotalsSum: 42.5,
  incomeTotals: [{ incomeSourceId: '1', name: 'Salary', netValue: 100, grossValue: 120 }],
  totalIncoming: 100,
}

const MONTH_TRANSACTIONS: MonthTransactionDto[] = [
  {
    accountId: 'barclays',
    accountName: 'Barclays',
    accountCurrency: 'GBP',
    accountIsActive: true,
    transaction: accountTransactionRow({ id: 'e1', kind: 'Expense', date: '2026-10-05', description: 'Lidl UK', categoryName: 'Mercado', amount: -42.5 }),
  },
]

function Address() {
  const location = useLocation()
  return <p>{`Address: ${location.search}`}</p>
}

function renderPage(entry: InitialEntry = '/cashflow/accounts') {
  return render(
    <MemoryRouter initialEntries={[entry]}>
      <AccountsPage />
      <Address />
    </MemoryRouter>,
  )
}

function selectTab(name: string) {
  fireEvent.click(screen.getByRole('tab', { name }))
}

async function openAllTransactions() {
  selectTab('All transactions')
  const grid = await screen.findByRole('table', { name: 'All transactions' })
  await waitFor(() => expect(within(grid).getByText('Lidl UK')).toBeInTheDocument())
}

function bodyRows(table: HTMLElement) {
  return within(table.querySelector('tbody')!).getAllByRole('row')
}

function accountNames(table: HTMLElement) {
  return bodyRows(table).map((row) => within(row).getAllByRole('cell')[0].textContent?.replace(/^Account:/, ''))
}

function headers(table: HTMLElement) {
  return within(within(table).getAllByRole('row')[0]).getAllByRole('columnheader').map((cell) => cell.textContent)
}

function footerRows(table: HTMLElement) {
  return [...table.querySelectorAll('tfoot tr')].map((row) =>
    within(row as HTMLElement).getAllByRole('cell').map((cell) => cell.textContent?.replace(/^[^:]*:/, '')),
  )
}

describe('AccountsPage', () => {
  beforeEach(() => {
    pinDate('2026-10-15T12:00:00+01:00')
    getAccountTemplateGroupsMock.mockReset().mockResolvedValue([BANKS, CARDS, POTS])
    getCategoryTotalsByMonthMock.mockReset().mockResolvedValue([categoryTotal('mercado', 'Mercado', { totalValue: 42.5 })])
    getDefaultGroupSummaryMock.mockReset().mockResolvedValue(SUMMARY)
    getTitheSummaryByMonthMock.mockReset().mockResolvedValue(TITHE_SUMMARY)
    getTitheYearMock.mockReset().mockResolvedValue(TITHE_YEAR)
    getMonthTransactionsMock.mockReset().mockResolvedValue(MONTH_TRANSACTIONS)
    getIncomesByMonthMock.mockReset().mockResolvedValue([])
    getIncomeSourcesMock.mockReset().mockResolvedValue([])
    getAccountsMock.mockReset().mockResolvedValue([])
  })

  it('[AC P60-F13-consolidated-navigation-and-retirement-04] shows the moved notice above the grids when a redirect found no account', async () => {
    renderPage({ pathname: '/cashflow/accounts', state: { movedNotice: true } })

    const banks = await screen.findByRole('table', { name: 'Banks' })
    const notice = screen.getByRole('status')
    expect(notice).toHaveTextContent('That page moved to the account screen.')
    expect(notice.compareDocumentPosition(banks) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })

  it('shows no moved notice on an ordinary visit', async () => {
    renderPage()

    expect(await screen.findByRole('table', { name: 'Banks' })).toBeInTheDocument()
    expect(screen.queryByText('That page moved to the account screen.')).not.toBeInTheDocument()
  })

  it('[AC P60-F14-accounts-page-by-template-and-card-totals-01] shows one grid per template in order, each listing its accounts with the Inactive badge and a per-currency footer', async () => {
    renderPage()

    const banks = await screen.findByRole('table', { name: 'Banks' })
    expect(getAccountTemplateGroupsMock).toHaveBeenCalledTimes(1)
    expect(getAccountTemplateGroupsMock).toHaveBeenCalledWith(2026, 10)
    expect(screen.getAllByRole('heading', { level: 2 }).map((heading) => heading.textContent)).toEqual(['Banks', 'Credit cards', 'Pots'])
    expect(headers(banks)).toEqual(['Account', 'Currency', 'Balance', 'Round-up', 'Cashback'])
    expect(accountNames(banks)).toEqual(['Barclays', 'Chase', 'Itau', 'Old SavingsInactive'])
    expect(within(bodyRows(banks)[0]).getByText('2,800.25')).toBeInTheDocument()
    expect(within(bodyRows(banks)[2]).getByText('BRL')).toBeInTheDocument()
    expect(within(bodyRows(banks)[0]).queryByText('Inactive')).not.toBeInTheDocument()
    expect(footerRows(banks)).toEqual([
      ['Bank total GBP', '', '3,310.25', '', '0.34'],
      ['Bank total BRL', '', '1,000.00', '', ''],
    ])
    expect(banks.querySelector('tfoot td')?.textContent).toBe('Total:Bank total GBP')

    const pots = screen.getByRole('table', { name: 'Pots' })
    expect(headers(pots)).toEqual(['Account', 'Currency', 'Balance'])
    expect(accountNames(pots)).toEqual(['Old potsInactive', 'Reserva'])
    expect(within(bodyRows(pots)[1]).getByText('704.08')).toBeInTheDocument()
    expect(footerRows(pots)).toEqual([['Pots total GBP', '', '716.58']])
  })

  it("shows a card's paid statement for the month as Paid, with the month's open total from the server under the column", async () => {
    getAccountTemplateGroupsMock.mockResolvedValue([
      {
        ...CARDS,
        members: [
          CARDS.members[0],
          member('visa', 'Visa', 'CreditCard', { balanceIsOwed: true, totalOwed: 0, statement: { outstandingTotal: 90, isPaid: true } }),
        ],
      },
    ])

    renderPage()

    const cards = await screen.findByRole('table', { name: 'Credit cards' })
    expect(within(bodyRows(cards)[1]).getByText('Paid')).toBeInTheDocument()
    expect(footerRows(cards)).toEqual([['Card total GBP', '', '228.00', '', '120.50', '740.12', '160.50']])
  })

  it('shows no grid for a template without listed accounts', async () => {
    getAccountTemplateGroupsMock.mockResolvedValue([BANKS, CARDS])

    renderPage()

    expect(await screen.findByRole('table', { name: 'Banks' })).toBeInTheDocument()
    expect(screen.getAllByRole('heading', { level: 2 }).map((heading) => heading.textContent)).toEqual(['Banks', 'Credit cards'])
    expect(screen.queryByRole('table', { name: 'Pots' })).not.toBeInTheDocument()
  })

  it('[AC P60-F14-accounts-page-by-template-and-card-totals-02] shows each card’s next statement to pay, or a dash, and its total owed', async () => {
    renderPage()

    const cards = await screen.findByRole('table', { name: 'Credit cards' })
    expect(headers(cards)).toEqual([
      'Account',
      'Currency',
      'Oct 2026 statement',
      'Next statement',
      'Next from Pots',
      'Total owed',
      'Owed from Pots',
    ])
    const [amex, visa] = bodyRows(cards)
    expect(within(amex).getByText('Oct 2026 · 512.30')).toBeInTheDocument()
    expect(within(amex).getByText('740.12')).toBeInTheDocument()
    expect(within(amex).queryByText('Owed 740.12')).not.toBeInTheDocument()
    expect(within(visa).getAllByText('—')).toHaveLength(3)
    expect(within(visa).getAllByText('0.00')).toHaveLength(2)
    expect(within(visa).getByText('Inactive')).toBeInTheDocument()
  })

  it('shows the Pot-linked part of each card’s next statement and total owed, with their totals', async () => {
    renderPage()

    const cards = await screen.findByRole('table', { name: 'Credit cards' })
    const [amex] = bodyRows(cards)
    expect(within(amex).getByText('Oct 2026 · 120.50')).toBeInTheDocument()
    expect(within(amex).getByText('160.50')).toBeInTheDocument()
    expect(footerRows(cards)).toEqual([['Card total GBP', '', '228.00', '', '120.50', '740.12', '160.50']])
  })

  it('[AC P60-F15-card-refunds-and-credit-06] shows a card in credit as Credit x in its Total owed cell and the footer, with no next statement', async () => {
    getAccountTemplateGroupsMock.mockResolvedValue([
      {
        templateName: 'CreditCard',
        members: [member('amex', 'BA Amex', 'CreditCard', { balance: 35, balanceIsOwed: true, totalOwed: -35, nextStatement: null, potLinkedOwed: 0 })],
        totals: [{ currency: 'GBP', total: -35, cashbackTotal: null, openStatementTotal: 0, nextStatementPotLinkedTotal: 0, potLinkedOwedTotal: 0 }],
      },
    ])

    renderPage()

    const cards = await screen.findByRole('table', { name: 'Credit cards' })
    const [amex] = bodyRows(cards)
    expect(within(amex).getByText('Credit 35.00')).toBeInTheDocument()
    expect(within(amex).getAllByText('—')).toHaveLength(3)
    expect(footerRows(cards)).toEqual([['Card total GBP', '', '0.00', '', '0.00', 'Credit 35.00', '0.00']])
  })

  it('keeps a negative balance total as a plain figure on a bank grid', async () => {
    getAccountTemplateGroupsMock.mockResolvedValue([{ ...BANKS, totals: [{ currency: 'GBP', total: -20, cashbackTotal: 0.34, openStatementTotal: null, nextStatementPotLinkedTotal: null, potLinkedOwedTotal: null }] }])

    renderPage()

    expect(footerRows(await screen.findByRole('table', { name: 'Banks' }))).toEqual([['Bank total GBP', '', '-20.00', '', '0.34']])
  })

  it('sorts the cards by total owed', async () => {
    renderPage()

    const cards = await screen.findByRole('table', { name: 'Credit cards' })
    fireEvent.click(within(cards).getByRole('button', { name: 'Total owed' }))

    expect(bodyRows(screen.getByRole('table', { name: 'Credit cards' })).map((row) => within(row).getByRole('link').textContent)).toEqual(['Old Visa', 'BA Amex'])
  })

  it('[AC P60-F14-accounts-page-by-template-and-card-totals-04] links bank and card rows to their account screen for the month', async () => {
    renderPage()

    const banks = await screen.findByRole('table', { name: 'Banks' })
    expect(within(banks).getByRole('link', { name: 'Barclays' })).toHaveAttribute('href', '/cashflow/accounts/barclays?month=2026-10')
    expect(within(screen.getByRole('table', { name: 'Credit cards' })).getByRole('link', { name: 'BA Amex' })).toHaveAttribute(
      'href',
      '/cashflow/accounts/amex?month=2026-10',
    )
  })

  it('keeps every account name on one line, truncated, with linked rows still linking and the Inactive badge beside it', async () => {
    renderPage()

    const banks = await screen.findByRole('table', { name: 'Banks' })
    expect(within(banks).getByRole('link', { name: 'Barclays' })).toHaveClass('truncated-text')
    const inactiveRow = bodyRows(banks)[3]
    expect(within(inactiveRow).getByRole('link', { name: 'Old Savings' })).toHaveClass('truncated-text')
    expect(within(inactiveRow).getByText('Inactive')).toBeInTheDocument()
  })

  it('links a Pots row to the Pots tab of its account screen for the month', async () => {
    renderPage()

    const pots = await screen.findByRole('table', { name: 'Pots' })
    expect(within(pots).getByRole('link', { name: 'Reserva' })).toHaveAttribute('href', expect.stringMatching(/\?month=2026-10&tab=pots$/))
  })

  it('[AC P60-F11-settlement-template-and-mae-migration-07] shows the Settlement grid with who owes whom per currency and no totals', async () => {
    getAccountTemplateGroupsMock.mockResolvedValue([BANKS, CARDS, POTS, SETTLEMENT])

    renderPage()

    const settlement = await screen.findByRole('table', { name: 'Settlement' })
    expect(screen.getAllByRole('heading', { level: 2 }).map((heading) => heading.textContent)).toEqual(['Banks', 'Credit cards', 'Pots', 'Settlement'])
    expect(headers(settlement)).toEqual(['Account', 'Balance'])
    expect(accountNames(settlement)).toEqual(['Mãe', 'SamuelInactive', 'Tia'])
    const [mae, samuel, tia] = bodyRows(settlement)
    expect(within(mae).getByText('Mãe owes you R$167.88 / £7.94')).toBeInTheDocument()
    expect(within(samuel).getByText('Settled')).toBeInTheDocument()
    expect(within(tia).getByText('You owe Tia £15.00')).toBeInTheDocument()
    expect(footerRows(settlement)).toEqual([])
  })

  it('links a Settlement row to its account screen for the month, without a tab', async () => {
    getAccountTemplateGroupsMock.mockResolvedValue([SETTLEMENT])

    renderPage()

    const settlement = await screen.findByRole('table', { name: 'Settlement' })
    expect(within(settlement).getByRole('link', { name: 'Mãe' })).toHaveAttribute('href', '/cashflow/accounts/mae?month=2026-10')
  })

  it('sorts the Settlement grid by the main-currency balance', async () => {
    getAccountTemplateGroupsMock.mockResolvedValue([SETTLEMENT])

    renderPage()

    const settlement = await screen.findByRole('table', { name: 'Settlement' })
    fireEvent.click(within(settlement).getByRole('button', { name: 'Balance' }))

    expect(accountNames(screen.getByRole('table', { name: 'Settlement' }))).toEqual(['Tia', 'SamuelInactive', 'Mãe'])
  })

  it('shows an unknown template under its own name with a "Total" footer and plain-text rows', async () => {
    getAccountTemplateGroupsMock.mockResolvedValue([
      { templateName: 'Loans', members: [member('loan', 'Car loan', 'Loans', { balance: 50 })], totals: [{ currency: 'GBP', total: 50, cashbackTotal: null, openStatementTotal: null, nextStatementPotLinkedTotal: null, potLinkedOwedTotal: null }] },
    ])

    renderPage()

    const table = await screen.findByRole('table', { name: 'Loans' })
    expect(headers(table)).toEqual(['Account', 'Currency', 'Balance'])
    expect(within(table).queryByRole('link')).not.toBeInTheDocument()
    expect(footerRows(table)).toEqual([['Total GBP', '', '50.00']])
  })

  it('shows the month the balances belong to', async () => {
    renderPage()

    expect(await screen.findByText('Balances at end of October 2026')).toBeInTheDocument()
  })

  it('shows one loading state while the groups are pending', () => {
    getAccountTemplateGroupsMock.mockReturnValue(never())

    renderPage()

    expect(screen.getAllByText('Loading…')).toHaveLength(1)
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('shows one error with Try again and no partial grid, and Try again reloads', async () => {
    getAccountTemplateGroupsMock.mockRejectedValueOnce(new Error('boom'))

    renderPage()

    expect(await screen.findByText('Unable to load the accounts.')).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
    fireEvent.click(screen.getByRole('button', { name: 'Try again' }))

    expect(await screen.findByRole('table', { name: 'Banks' })).toBeInTheDocument()
    expect(getAccountTemplateGroupsMock).toHaveBeenCalledTimes(2)
  })

  it('moves focus into the reloaded Banks grid, not the month picker, after Try again', async () => {
    getAccountTemplateGroupsMock.mockRejectedValueOnce(new Error('boom'))

    renderPage()
    fireEvent.click(await screen.findByRole('button', { name: 'Try again' }))

    const banks = await screen.findByRole('table', { name: 'Banks' })
    await waitFor(() => expect(within(banks).getByRole('button', { name: 'Account' })).toHaveFocus())
    expect(screen.getByLabelText('Month')).not.toHaveFocus()
  })

  it('shows "No accounts this month." when no template has a listed account', async () => {
    getAccountTemplateGroupsMock.mockResolvedValue([])

    renderPage()

    expect(await screen.findByText('No accounts this month.')).toBeInTheDocument()
    expect(screen.queryByRole('table')).not.toBeInTheDocument()
  })

  it('[AC P61-F01-accounts-overview-tabs-and-monthly-fold-01] shows the month picker on the current month', async () => {
    renderPage()

    expect(screen.getByLabelText('Month')).toHaveValue('2026-10')
    expect(await screen.findByText('Balances at end of October 2026')).toBeInTheDocument()
  })

  it('[AC P61-F01-accounts-overview-tabs-and-monthly-fold-01] opens on the month in the address', async () => {
    renderPage('/cashflow/accounts?month=2026-09')

    expect(await screen.findByText('Balances at end of September 2026')).toBeInTheDocument()
    expect(getAccountTemplateGroupsMock).toHaveBeenLastCalledWith(2026, 9)
  })

  it('[AC P61-F01-accounts-overview-tabs-and-monthly-fold-02] shows the groups, heading and links for the chosen month', async () => {
    renderPage()
    await screen.findByRole('table', { name: 'Banks' })

    fireEvent.change(screen.getByLabelText('Month'), { target: { value: '2026-08' } })

    expect(await screen.findByText('Balances at end of August 2026')).toBeInTheDocument()
    expect(getAccountTemplateGroupsMock).toHaveBeenLastCalledWith(2026, 8)
    const banks = await screen.findByRole('table', { name: 'Banks' })
    expect(within(banks).getByRole('link', { name: 'Barclays' })).toHaveAttribute('href', '/cashflow/accounts/barclays?month=2026-08')
    expect(within(screen.getByRole('table', { name: 'Pots' })).getByRole('link', { name: 'Reserva' })).toHaveAttribute(
      'href',
      '/cashflow/accounts/reserva?month=2026-08&tab=pots',
    )
  })

  it('opens the account screen when a row link is followed', async () => {
    render(
      <MemoryRouter initialEntries={['/cashflow/accounts']}>
        <Routes>
          <Route path="/cashflow/accounts" element={<AccountsPage />} />
          <Route path="/cashflow/accounts/:accountId" element={<p>Account screen</p>} />
        </Routes>
      </MemoryRouter>,
    )

    fireEvent.click(await screen.findByRole('link', { name: 'Chase' }))

    expect(screen.getByText('Account screen')).toBeInTheDocument()
  })

  it(`[AC P61-F01-accounts-overview-tabs-and-monthly-fold-02] [AC P67-F03-ui-cleanups-01] shows each bank's round-up, the missing-value mark when round-up is off for the chosen month, and no Round-up column on other balance grids`, async () => {
    renderPage('/cashflow/accounts?month=2026-09')

    const banks = await screen.findByRole('table', { name: 'Banks' })
    expect(getAccountTemplateGroupsMock).toHaveBeenCalledWith(2026, 9)
    const [barclays, chase] = bodyRows(banks)
    expect(within(barclays).getAllByRole('cell').map((cell) => cell.textContent?.replace(/^[^:]*:/, ''))).toEqual(['Barclays', 'GBP', '2,800.25', '1.20', '0.00'])
    expect(within(chase).getAllByRole('cell').at(-2)?.textContent).toContain('—')
    expect(headers(screen.getByRole('table', { name: 'Pots' }))).toEqual(['Account', 'Currency', 'Balance'])
  })

  it("[AC P65-F03-cashback-web-04] shows each bank's cashback right-aligned and the Bank group's cashback total per currency", async () => {
    renderPage()

    const banks = await screen.findByRole('table', { name: 'Banks' })
    const chaseCashback = within(bodyRows(banks)[1]).getAllByRole('cell').at(-1)
    expect(chaseCashback?.textContent).toContain('0.34')
    expect(chaseCashback).toHaveClass('data-table__col--numeric')
    expect(footerRows(banks).map((row) => row.at(-1))).toEqual(['0.34', ''])
    expect(within(bodyRows(banks)[2]).getAllByRole('cell').at(-1)?.textContent).toContain('—')
    expect(headers(screen.getByRole('table', { name: 'Pots' }))).not.toContain('Cashback')
  })

  it("shows each savings account's AER right-aligned after its balance, a missing mark with no rate in force, and sorts by it", async () => {
    getAccountTemplateGroupsMock.mockResolvedValue([
      {
        templateName: 'Savings',
        members: [
          member('chase-save', 'Chase Save', 'Savings', { balance: 1200, annualRatePercent: 4.5 }),
          member('isa', 'Cash ISA', 'Savings', { balance: 300, annualRatePercent: null }),
          member('trading', 'Trading 212', 'Savings', { balance: 50, annualRatePercent: 3.75 }),
        ],
        totals: [{ currency: 'GBP', total: 1550, cashbackTotal: null, openStatementTotal: null, nextStatementPotLinkedTotal: null, potLinkedOwedTotal: null }],
      },
    ])
    renderPage()

    const savings = await screen.findByRole('table', { name: 'Savings' })
    expect(headers(savings)).toEqual(['Account', 'Currency', 'Balance', 'AER'])
    const [chaseSave, isa] = bodyRows(savings)
    const chaseRate = within(chaseSave).getAllByRole('cell').at(-1)
    expect(chaseRate?.textContent).toContain('4.50%')
    expect(chaseRate).toHaveClass('data-table__col--numeric')
    expect(within(isa).getByRole('img', { name: 'No rate' })).toBeInTheDocument()

    fireEvent.click(within(savings).getByRole('button', { name: 'AER' }))

    expect(accountNames(savings)).toEqual(['Trading 212', 'Chase Save', 'Cash ISA'])
  })

  it('names the page with one level-1 heading above the grids’ level-2 headings', async () => {
    renderPage()

    await screen.findByRole('table', { name: 'Banks' })
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Accounts')
  })

  it('[AC P61-F01-accounts-overview-tabs-and-monthly-fold-01] shows the month picker and the tabs in order, Accounts selected', async () => {
    renderPage()

    expect(screen.getByRole('tablist', { name: 'Accounts views' })).toBeInTheDocument()
    expect(screen.getAllByRole('tab').map((tab) => tab.getAttribute('value'))).toEqual(['accounts', 'summary', 'income', 'tithe', 'transactions'])
    expect(screen.getAllByRole('tab').map((tab) => tab.querySelector('.fui-Tab__content')?.textContent)).toEqual(['Accounts', 'Summary', 'Income', 'Tithe', 'All transactions'])
    expect(screen.getByRole('tab', { name: 'Accounts' })).toHaveAttribute('aria-selected', 'true')
    expect(await screen.findByRole('tabpanel', { name: 'Accounts' })).toContainElement(await screen.findByRole('table', { name: 'Banks' }))
  })

  it('[AC P61-F01-accounts-overview-tabs-and-monthly-fold-01] opens the tab in the address and falls back to Accounts for an unknown one', async () => {
    const { unmount } = renderPage('/cashflow/accounts?tab=summary&month=2026-09')

    expect(screen.getByRole('tab', { name: 'Summary' })).toHaveAttribute('aria-selected', 'true')
    expect(await screen.findByRole('table', { name: 'Category totals' })).toBeInTheDocument()
    expect(getDefaultGroupSummaryMock).toHaveBeenCalledWith(2026, 9)
    unmount()

    renderPage('/cashflow/accounts?tab=unknown')
    expect(screen.getByRole('tab', { name: 'Accounts' })).toHaveAttribute('aria-selected', 'true')
  })

  it('[AC P75-F05-month-category-totals-breakdown-12] keeps a category expanded through a month change and a tab change', async () => {
    getCategoryTotalsByMonthMock.mockResolvedValue(GLEISON_TOTALS)
    renderPage('/cashflow/accounts?tab=summary&month=2026-10')
    fireEvent.click(await screen.findByRole('button', { name: 'Show sub-categories of Gleison' }))

    fireEvent.change(screen.getByLabelText('Month'), { target: { value: '2026-09' } })
    await waitFor(() => expect(getCategoryTotalsByMonthMock).toHaveBeenLastCalledWith(2026, 9))
    expect(await screen.findByRole('row', { name: 'Gleison › Clothes' })).toBeInTheDocument()

    selectTab('Tithe')
    expect(screen.queryByRole('row', { name: 'Gleison › Clothes' })).not.toBeInTheDocument()
    selectTab('Summary')
    expect(await screen.findByRole('row', { name: 'Gleison › Clothes' })).toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: 'Hide sub-categories of Gleison' }))
    expect(screen.queryByRole('row', { name: 'Gleison › Clothes' })).not.toBeInTheDocument()
  })

  it('[AC P61-F02-income-tab-and-bankless-income-01] shows the Income tab third and loads its incomes only while it is open', async () => {
    renderPage('/cashflow/accounts?month=2026-09')
    await screen.findByRole('table', { name: 'Banks' })

    expect(screen.getAllByRole('tab')[2]).toHaveAccessibleName('Income')
    expect(getIncomesByMonthMock).not.toHaveBeenCalled()

    selectTab('Income')

    expect(await screen.findByRole('tabpanel', { name: 'Income' })).toContainElement(await screen.findByRole('table', { name: 'Incomes' }))
    expect(getIncomesByMonthMock).toHaveBeenCalledExactlyOnceWith(2026, 9)
  })

  it('[AC P61-CF-cross-feature-01] shows the Tithe tab fourth and loads the tithe only while it is open', async () => {
    renderPage('/cashflow/accounts?month=2026-09')
    await screen.findByRole('table', { name: 'Banks' })

    expect(screen.getAllByRole('tab')[3]).toHaveAccessibleName('Tithe')
    expect(getTitheSummaryByMonthMock).not.toHaveBeenCalled()
    expect(getTitheYearMock).not.toHaveBeenCalled()

    selectTab('Tithe')

    expect(await screen.findByRole('tabpanel', { name: 'Tithe' })).toContainElement(await screen.findByRole('table', { name: 'Tithe by month, 2026' }))
    expect(getTitheSummaryByMonthMock).toHaveBeenCalledExactlyOnceWith(2026, 9)
    expect(getTitheYearMock).toHaveBeenCalledExactlyOnceWith(2026)
  })

  it('[AC P61-F03-tithe-tab-and-history-03] selects a month from the tithe history, keeping the Tithe tab and the loaded history', async () => {
    renderPage('/cashflow/accounts?month=2026-09&tab=tithe')

    fireEvent.click(await screen.findByRole('button', { name: 'Show March 2026' }))

    await waitFor(() => expect(getTitheSummaryByMonthMock).toHaveBeenLastCalledWith(2026, 3))
    const params = new URLSearchParams(screen.getByText(/^Address: /).textContent?.replace('Address: ', ''))
    expect(params.get('month')).toBe('2026-03')
    expect(params.get('tab')).toBe('tithe')
    expect(getTitheYearMock).toHaveBeenCalledOnce()
    expect(screen.getByRole('table', { name: 'Tithe by month, 2026' })).toBeInTheDocument()
  })

  it('[AC P61-F01-accounts-overview-tabs-and-monthly-fold-01] writes the selected tab to the address, keeping the month', async () => {
    renderPage('/cashflow/accounts?month=2026-09')

    selectTab('Summary')

    const params = new URLSearchParams(screen.getByText(/^Address: /).textContent?.replace('Address: ', ''))
    expect(params.get('tab')).toBe('summary')
    expect(params.get('month')).toBe('2026-09')
    expect(await screen.findByRole('tabpanel', { name: 'Summary' })).toBeInTheDocument()
  })

  it('[AC P61-F01-accounts-overview-tabs-and-monthly-fold-03] shows the Summary with its Result and no bank or card grid', async () => {
    renderPage('/cashflow/accounts?tab=summary')

    expect(await screen.findByRole('table', { name: 'Month result' })).toHaveTextContent(/Surplus\+57\.50$/)
    expect(screen.queryByRole('table', { name: 'Banks' })).not.toBeInTheDocument()
    expect(screen.queryByRole('table', { name: 'Credit cards' })).not.toBeInTheDocument()
  })

  it(`[AC P61-F01-accounts-overview-tabs-and-monthly-fold-04] renders All transactions with F16's grid for the chosen month`, async () => {
    renderPage('/cashflow/accounts?month=2026-09')

    await openAllTransactions()

    expect(getMonthTransactionsMock).toHaveBeenCalledWith(2026, 9)
    expect(screen.getByRole('tabpanel', { name: 'All transactions' })).toContainElement(screen.getByRole('table', { name: 'All transactions' }))
  })

  it('reloads the same month after a row is deleted on All transactions', async () => {
    const [lidl, ...rest] = MONTH_TRANSACTIONS
    const deletable = { ...lidl, transaction: { ...lidl.transaction, expense: { id: 'e1' } as ExpenseDto } }
    getMonthTransactionsMock.mockResolvedValueOnce([deletable, ...rest]).mockResolvedValue(rest)
    deleteExpenseMock.mockReset().mockResolvedValue()
    renderPage('/cashflow/accounts?month=2026-09')
    await openAllTransactions()

    const dialog = await requestDelete('expense Lidl UK, 05/10/2026, Barclays, Mercado', 'expense')
    fireEvent.click(within(dialog).getByRole('button', { name: 'Delete', hidden: true }))

    await waitFor(() => expect(getMonthTransactionsMock).toHaveBeenCalledTimes(2))
    expect(getMonthTransactionsMock).toHaveBeenNthCalledWith(2, 2026, 9)
    expect(deleteExpenseMock).toHaveBeenCalledExactlyOnceWith('e1')
    await waitFor(() => expect(screen.queryByText('Lidl UK')).not.toBeInTheDocument())
  })

  it(`[AC P61-F01-accounts-overview-tabs-and-monthly-fold-05] requests only the open tab's data`, async () => {
    renderPage()
    await screen.findByRole('table', { name: 'Banks' })

    expect(getAccountTemplateGroupsMock).toHaveBeenCalledOnce()
    expect(getDefaultGroupSummaryMock).not.toHaveBeenCalled()
    expect(getMonthTransactionsMock).not.toHaveBeenCalled()

    selectTab('Summary')
    await screen.findByRole('table', { name: 'Category totals' })

    expect(getDefaultGroupSummaryMock).toHaveBeenCalledOnce()
    expect(getMonthTransactionsMock).not.toHaveBeenCalled()
    expect(getAccountTemplateGroupsMock).toHaveBeenCalledOnce()
  })

  it('[AC P61-F01-accounts-overview-tabs-and-monthly-fold-05] reloads the open tab for a new month and keeps it selected', async () => {
    renderPage('/cashflow/accounts?tab=summary')
    await screen.findByRole('table', { name: 'Category totals' })

    fireEvent.change(screen.getByLabelText('Month'), { target: { value: '2026-08' } })

    await waitFor(() => expect(getDefaultGroupSummaryMock).toHaveBeenLastCalledWith(2026, 8))
    expect(screen.getByRole('tab', { name: 'Summary' })).toHaveAttribute('aria-selected', 'true')
    expect(await screen.findByRole('table', { name: 'Category totals' })).toBeInTheDocument()
    expect(getAccountTemplateGroupsMock).not.toHaveBeenCalled()
    expect(getMonthTransactionsMock).not.toHaveBeenCalled()
  })

  it(`[AC P61-F01-accounts-overview-tabs-and-monthly-fold-05] never shows the previous month's figures while the new month loads`, async () => {
    renderPage('/cashflow/accounts?tab=summary')
    await screen.findByRole('table', { name: 'Category totals' })
    getDefaultGroupSummaryMock.mockReturnValue(never())

    fireEvent.change(screen.getByLabelText('Month'), { target: { value: '2026-08' } })

    expect(await screen.findByText('Loading…')).toBeInTheDocument()
    expect(screen.queryByRole('table', { name: 'Category totals' })).not.toBeInTheDocument()
  })

  it('reloads All transactions on a month change and starts again with no filter', async () => {
    renderPage()
    await openAllTransactions()
    fireEvent.click(screen.getByRole('button', { name: 'Filter by Account' }))
    fireEvent.click(screen.getByRole('checkbox', { name: '(All)' }))
    expect(screen.getByRole('button', { name: 'Clear filters' })).toBeInTheDocument()

    fireEvent.change(screen.getByLabelText('Month'), { target: { value: '2026-08' } })

    await waitFor(() => expect(getMonthTransactionsMock).toHaveBeenLastCalledWith(2026, 8))
    await screen.findByText('Lidl UK')
    expect(screen.queryByRole('button', { name: 'Clear filters' })).not.toBeInTheDocument()
  })

  it('reloads a tab every time it is reopened', async () => {
    renderPage()
    await openAllTransactions()

    selectTab('Summary')
    selectTab('All transactions')

    await waitFor(() => expect(getMonthTransactionsMock).toHaveBeenCalledTimes(2))
  })

  it('[AC P61-F01-accounts-overview-tabs-and-monthly-fold-07] keeps a load error to its tab and leaves the others selectable and working', async () => {
    getDefaultGroupSummaryMock.mockRejectedValue(new Error('boom'))
    renderPage('/cashflow/accounts?tab=summary')

    expect(await screen.findByText('Unable to load the summary.')).toBeInTheDocument()

    await openAllTransactions()
    expect(screen.queryByText('Unable to load the summary.')).not.toBeInTheDocument()
    selectTab('Accounts')
    expect(await screen.findByRole('table', { name: 'Banks' })).toBeInTheDocument()
  })

  it('[AC P61-F01-accounts-overview-tabs-and-monthly-fold-07] keeps the month picker and tabs usable while a tab loads', () => {
    getAccountTemplateGroupsMock.mockReturnValue(never())
    renderPage()

    expect(screen.getByText('Loading…')).toBeInTheDocument()
    expect(screen.getByLabelText('Month')).toBeEnabled()
    selectTab('Summary')
    expect(screen.getByRole('tab', { name: 'Summary' })).toHaveAttribute('aria-selected', 'true')
  })
})
