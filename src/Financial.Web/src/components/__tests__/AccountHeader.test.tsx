import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import type { AccountDetailDto, AccountDto, AccountStatementDto } from '../../api/types'
import { fireEvent, render, screen, within } from '../../test/renderWithFluent'
import AccountHeader from '../AccountHeader'
import { account, accountDetail, settlementAccount } from '../../test/account'
import { UNTRACKED_STATEMENT_FIGURES } from '../../test/statement'

const ACCOUNTS: AccountDto[] = [
  account({ id: 'amex', name: 'BA Amex', templateName: 'CreditCard' }),
  account({ id: 'barclays', name: 'Barclays' }),
  account({ id: 'chase', name: 'Chase' }),
  settlementAccount({ id: 'mae', name: 'Mãe' }),
  account({ id: 'old', name: 'Old Savings', isActive: false }),
  account({ id: 'reserva', name: 'Reserva', templateName: 'Pots' }),
  account({ id: 'wallet', name: 'Wallet', templateName: 'Cash', currency: 'BRL' }),
]

const OCTOBER_UNPAID: AccountStatementDto = {
  id: 's-oct', potLinkedTotal: null, investmentWithdrawalCount: 0, ...UNTRACKED_STATEMENT_FIGURES,
  year: 2026,
  month: 10,
  total: 650.1,
  creditIn: 0,
  outstandingTotal: 650.1,
  creditCarried: 0,
  status: 'Unpaid',
  isPaid: false, settledOn: null,
  dueDate: '2026-11-03',
  dueDateSource: null,
  dueDateEarliest: null,
  dueDateLatest: null,
  paidOn: null,
  paidAmount: null,
  paidFromAccountName: null,
}

const AMEX = accountDetail({
  id: 'amex',
  name: 'BA Amex',
  templateName: 'CreditCard',
  balance: -812.33,
  balanceIsOwed: true,
  hasStatements: true,
  totalOwed: 740.12,
  viewedStatement: OCTOBER_UNPAID,
})

const BARCLAYS = accountDetail({ id: 'barclays', name: 'Barclays', balance: 1234.56 })

const MAE = accountDetail({
  id: 'mae',
  name: 'Mãe',
  templateName: 'Settlement',
  currency: 'BRL',
  balance: 999.99,
  currentBalances: [
    { currency: 'BRL', balance: 167.8768 },
    { currency: 'GBP', balance: 7.94214099 },
  ],
  otherParticipant: 'Mãe',
})

function renderHeader(
  account: AccountDetailDto = BARCLAYS,
  { selectedAccountId = account.id, isBusy = false, hasParticipants = false } = {},
) {
  const handlers = { onMonthChange: vi.fn(), onAccountSelect: vi.fn() }
  const header = (accounts: AccountDto[]) => (
    <AccountHeader
      account={account}
      hasParticipants={hasParticipants}
      accounts={accounts}
      selectedAccountId={selectedAccountId}
      monthInputValue="2026-10"
      isBusy={isBusy}
      onMonthChange={handlers.onMonthChange}
      onAccountSelect={handlers.onAccountSelect}
    />
  )
  const { rerender } = render(header(ACCOUNTS))
  return { ...handlers, rerenderWithAccounts: (accounts: AccountDto[]) => rerender(header(accounts)) }
}

describe('AccountHeader', () => {
  it('shows the name, template, currency and month-end balance', () => {
    renderHeader()

    expect(screen.getByRole('heading', { level: 1, name: 'Barclays' })).toBeInTheDocument()
    expect(screen.getByText('Bank · GBP')).toBeInTheDocument()
    expect(screen.getByText('Balance at end of October 2026')).toBeInTheDocument()
    expect(screen.getByText('1,234.56 GBP')).toBeInTheDocument()
  })

  it('[AC P60-F07-credit-card-template-and-card-migration-08] shows a card under its template\'s display name, with no bank balance label', () => {
    renderHeader(AMEX)

    expect(screen.getByText('Credit card · GBP')).toBeInTheDocument()
    expect(screen.queryByText(/at end of/)).not.toBeInTheDocument()
  })

  it("[AC P60-F15-card-refunds-and-credit-07] shows a card's viewed statement as unpaid with its amount to pay, not its month-end balance, and the total owed", () => {
    renderHeader(AMEX)

    const statementFigure = screen.getByText('October 2026 statement').parentElement as HTMLElement
    expect(within(statementFigure).getByText('650.10 GBP')).toBeInTheDocument()
    expect(within(statementFigure).getByText('Unpaid')).not.toBe(statementFigure)
    expect(screen.getByText('Total owed')).toBeInTheDocument()
    expect(screen.getByText('740.12 GBP')).toBeInTheDocument()
    expect(screen.queryByText('812.33 GBP')).not.toBeInTheDocument()
  })

  it("shows the Pot part of a card's unpaid viewed statement and of its total owed", () => {
    renderHeader({ ...AMEX, viewedStatement: { ...OCTOBER_UNPAID, potLinkedTotal: 120 }, potLinkedOwed: 160.5 })

    const statementFigure = screen.getByText('October 2026 statement').parentElement as HTMLElement
    expect(within(statementFigure).getByText('120.00 GBP from Pots')).toBeInTheDocument()
    expect(statementFigure.textContent).toBe('October 2026 statement650.10 GBP120.00 GBP from PotsUnpaid')
    const totalOwedFigure = screen.getByText('Total owed').parentElement as HTMLElement
    expect(within(totalOwedFigure).getByText('160.50 GBP from Pots')).toBeInTheDocument()
  })

  describe('on a card that tracks pending charges', () => {
    const PENDING_AMEX = { ...AMEX, statementAmountExcludingPending: 600.1, totalOwedExcludingPending: 690.12 }
    const figure = (label: string) => screen.getByText(label).parentElement?.textContent

    it('[AC P76-F03-totals-01] shows each amount excluding pending directly under the one it belongs to', () => {
      renderHeader({ ...PENDING_AMEX, viewedStatement: { ...OCTOBER_UNPAID, potLinkedTotal: 120 }, potLinkedOwed: 160.5 })

      expect(figure('October 2026 statement')).toBe(
        'October 2026 statement650.10 GBPExcluding pending 600.10 GBP120.00 GBP from PotsUnpaid',
      )
      expect(figure('Total owed')).toBe(
        'Total owed740.12 GBPExcluding pending 690.12 GBP160.50 GBP from PotsStatement due 3 Nov 2026',
      )
    })

    it('[AC P76-F03-totals-05] repeats the main amounts when nothing is pending', () => {
      renderHeader({ ...AMEX, statementAmountExcludingPending: 650.1, totalOwedExcludingPending: 740.12 })

      expect(screen.getByText('Excluding pending 650.10 GBP')).toBeInTheDocument()
      expect(screen.getByText('Excluding pending 740.12 GBP')).toBeInTheDocument()
    })

    it('[AC P76-F03-totals-07] shows only the total owed line for a paid statement', () => {
      renderHeader({
        ...PENDING_AMEX,
        statementAmountExcludingPending: null,
        viewedStatement: { ...OCTOBER_UNPAID, outstandingTotal: 0, status: 'Paid', isPaid: true, paidOn: '2026-11-12', paidAmount: 650.1 },
      })

      expect(figure('October 2026 statement')).toBe('October 2026 statement650.10 GBPPaid 12 Nov 2026')
      expect(screen.getAllByText(/^Excluding pending/)).toHaveLength(1)
    })

    it('[AC P76-F03-totals-08] shows a total below zero as credit, and nothing left on the statement as 0.00', () => {
      renderHeader({ ...AMEX, statementAmountExcludingPending: 0, totalOwedExcludingPending: -20 })

      expect(screen.getByText('Excluding pending 0.00 GBP')).toBeInTheDocument()
      expect(screen.getByText('Excluding pending Credit 20.00 GBP')).toBeInTheDocument()
    })
  })

  it('[AC P76-F03-totals-06] shows no excluding pending line on a card that does not track pending charges', () => {
    renderHeader(AMEX)

    expect(screen.queryByText(/^Excluding pending/)).not.toBeInTheDocument()
  })

  it("shows the unpaid viewed statement's due date under the total owed", () => {
    renderHeader({ ...AMEX, potLinkedOwed: 160.5 })

    const totalOwedFigure = screen.getByText('Total owed').parentElement as HTMLElement
    expect(totalOwedFigure.textContent).toBe('Total owed740.12 GBP160.50 GBP from PotsStatement due 3 Nov 2026')
  })

  it('shows no statement due date when the unpaid statement has none', () => {
    renderHeader({ ...AMEX, viewedStatement: { ...OCTOBER_UNPAID, dueDate: null } })

    expect(screen.queryByText(/^Statement due/)).not.toBeInTheDocument()
  })

  it('shows no statement due date once the statement is paid', () => {
    renderHeader({ ...AMEX, viewedStatement: { ...OCTOBER_UNPAID, status: 'Paid', isPaid: true, paidOn: '2026-11-02' } })

    expect(screen.queryByText(/^Statement due/)).not.toBeInTheDocument()
    expect(screen.getByText('Paid 2 Nov 2026')).toBeInTheDocument()
  })

  it('shows no Pot part for a statement that is not unpaid', () => {
    renderHeader({ ...AMEX, viewedStatement: { ...OCTOBER_UNPAID, status: 'Paid', isPaid: true, potLinkedTotal: null }, potLinkedOwed: 0 })

    expect(screen.getAllByText(/from Pots$/)).toHaveLength(1)
    expect(screen.getByText('0.00 GBP from Pots')).toBeInTheDocument()
  })

  it('[AC P60-F15-card-refunds-and-credit-07] shows a paid statement with the amount paid and its date', () => {
    renderHeader({
      ...AMEX,
      viewedStatement: { ...OCTOBER_UNPAID, outstandingTotal: 0, status: 'Paid', isPaid: true, paidOn: '2026-11-12', paidAmount: 650.1, paidFromAccountName: 'Barclays' },
    })

    expect(screen.getByText('650.10 GBP')).toBeInTheDocument()
    expect(screen.getByText('Paid 12 Nov 2026')).toBeInTheDocument()
  })

  it('shows Paid alone when the payment date is unknown, with a missing amount as 0.00', () => {
    renderHeader({ ...AMEX, viewedStatement: { ...OCTOBER_UNPAID, outstandingTotal: 0, status: 'Paid', isPaid: true } })

    expect(screen.getByText('0.00 GBP')).toBeInTheDocument()
    expect(screen.getByText('Paid')).toBeInTheDocument()
  })

  it('[AC P60-F15-card-refunds-and-credit-07] shows a Nothing due statement with the credit it carries', () => {
    renderHeader({ ...AMEX, viewedStatement: { ...OCTOBER_UNPAID, total: -35, outstandingTotal: 0, creditCarried: 35, status: 'NothingDue' } })

    expect(screen.getByText('0.00 GBP')).toBeInTheDocument()
    expect(screen.getByText('Nothing due · 35.00 credit carried')).toBeInTheDocument()
  })

  it('shows a statement settled for its pot withdrawals as settled', () => {
    renderHeader({ ...AMEX, viewedStatement: { ...OCTOBER_UNPAID, total: 0, outstandingTotal: 0, status: 'NothingDue', settledOn: '2026-11-03' } })

    expect(screen.getByText('Settled 3 Nov 2026 — pot withdrawals only')).toBeInTheDocument()
  })

  describe('on a card that tracks part payments', () => {
    const TRACKED_UNPAID: AccountStatementDto = {
      ...OCTOBER_UNPAID, outstandingTotal: 38.24, statementBalance: 211.18, standardBalance: 113.24,
      requiredAmount: 113.24, amountPaid: 75, remainingRequired: 38.24,
    }
    const renderTracked = (statement: Partial<AccountStatementDto>) =>
      renderHeader({ ...AMEX, tracksPartPayments: true, viewedStatement: { ...TRACKED_UNPAID, ...statement } })
    const statementFigure = () => screen.getByText('October 2026 statement').parentElement?.textContent

    it.each([
      ['Unpaid', 'Unpaid'],
      ['Overdue', 'Overdue'],
    ])('shows an %s statement with what is still to pay and its due date', (status, text) => {
      renderTracked({ status })

      expect(statementFigure()).toBe(`October 2026 statement38.24 GBP${text}`)
      expect(screen.getByText('Statement due 3 Nov 2026')).toBeInTheDocument()
    })

    it('shows an Open statement with its spending so far and no due line', () => {
      renderTracked({ status: 'Open', outstandingTotal: 20, standardBalance: 20, requiredAmount: null, amountPaid: 0, remainingRequired: null })

      expect(statementFigure()).toBe('October 2026 statement20.00 GBPOpen')
      expect(screen.queryByText(/^Statement due/)).not.toBeInTheDocument()
    })

    it.each([
      ['Paid', 'Paid'],
      ['PaidLate', 'Paid late'],
    ])('shows a %s statement with the amount paid and no due line', (status, text) => {
      renderTracked({ status, outstandingTotal: 0, amountPaid: 120, remainingRequired: 0 })

      expect(statementFigure()).toBe(`October 2026 statement120.00 GBP${text}`)
      expect(screen.queryByText(/^Statement due/)).not.toBeInTheDocument()
    })

    it('shows a Nothing due statement as 0.00', () => {
      renderTracked({ status: 'NothingDue', outstandingTotal: 0, amountPaid: 0, requiredAmount: 0, remainingRequired: 0 })

      expect(statementFigure()).toBe('October 2026 statement0.00 GBPNothing due')
    })

    it('keeps the payment date of a statement paid before tracking', () => {
      renderTracked({ status: 'Paid', isPaid: true, outstandingTotal: 0, amountPaid: 650.1, paidAmount: 650.1, paidOn: '2026-11-12', closedBeforeTracking: true })

      expect(statementFigure()).toBe('October 2026 statement650.10 GBPPaid 12 Nov 2026')
    })
  })

  it('shows a month before the card\'s first statement as 0.00 Nothing due', () => {
    renderHeader({ ...AMEX, viewedStatement: null })

    expect(screen.getByText('October 2026 statement')).toBeInTheDocument()
    expect(screen.getByText('0.00 GBP')).toBeInTheDocument()
    expect(screen.getByText('Nothing due')).toBeInTheDocument()
  })

  it("[AC P60-F14-accounts-page-by-template-and-card-totals-03] a month change changes the statement figure but not the total owed", () => {
    const header = (detail: AccountDetailDto) => (
      <AccountHeader
        account={detail}
        hasParticipants={false}
        accounts={ACCOUNTS}
        selectedAccountId={detail.id}
        monthInputValue={`${detail.year}-${String(detail.month).padStart(2, '0')}`}
        isBusy={false}
        onMonthChange={vi.fn()}
        onAccountSelect={vi.fn()}
      />
    )
    const { rerender } = render(header({ ...AMEX, month: 9, viewedStatement: { ...OCTOBER_UNPAID, month: 9, outstandingTotal: 154.04 } }))

    expect(screen.getByText('September 2026 statement')).toBeInTheDocument()
    expect(screen.getByText('154.04 GBP')).toBeInTheDocument()
    expect(screen.getByText('740.12 GBP')).toBeInTheDocument()

    rerender(header(AMEX))

    expect(screen.getByText('October 2026 statement')).toBeInTheDocument()
    expect(screen.getByText('650.10 GBP')).toBeInTheDocument()
    expect(screen.getByText('740.12 GBP')).toBeInTheDocument()
  })

  it('shows a total owed of nothing as 0.00, not -0.00', () => {
    renderHeader({ ...AMEX, viewedStatement: null, totalOwed: -0 })

    expect(screen.getAllByText('0.00 GBP')).toHaveLength(2)
  })

  it('[AC P60-F15-card-refunds-and-credit-07] shows a card in credit as Credit instead of a negative total owed', () => {
    renderHeader({ ...AMEX, totalOwed: -35 })

    expect(screen.getByText('Total owed')).toBeInTheDocument()
    expect(screen.getByText('Credit 35.00 GBP')).toBeInTheDocument()
  })

  it('[AC P60-F15-card-refunds-and-credit-07] leaves a bank header on its month-end balance, with no statement or total owed', () => {
    renderHeader()

    expect(screen.getByText('Balance at end of October 2026')).toBeInTheDocument()
    expect(screen.queryByText(/ statement$/)).not.toBeInTheDocument()
    expect(screen.queryByText('Total owed')).not.toBeInTheDocument()
  })

  it('shows no Inactive badge for an active account', () => {
    renderHeader()

    expect(screen.queryByText('Inactive')).not.toBeInTheDocument()
  })

  it('shows an Inactive badge for an inactive account and keeps it as the picker value', () => {
    renderHeader({ ...BARCLAYS, id: 'old', name: 'Old Savings', isActive: false })

    expect(screen.getByText('Inactive')).toBeInTheDocument()
    expect(screen.getByRole('combobox', { name: 'Account' })).toHaveTextContent('Old Savings')
  })

  it('keeps an account with participants opened from its URL as the picker value', () => {
    renderHeader({ ...BARCLAYS, id: 'mae', name: 'Mãe', templateName: 'Settlement', currency: 'BRL' })

    expect(screen.getByRole('combobox', { name: 'Account' })).toHaveTextContent('Mãe')
  })

  it('lists only active accounts in the picker, grouped by template', async () => {
    const user = userEvent.setup()
    renderHeader()

    await user.click(screen.getByRole('combobox', { name: 'Account' }))

    const bankGroup = screen.getByRole('group', { name: 'Bank' })
    expect(within(bankGroup).getAllByRole('option').map((option) => option.textContent)).toEqual(['Barclays', 'Chase'])
    expect(within(screen.getByRole('group', { name: 'Cash' })).getByRole('option', { name: 'Wallet' })).toBeInTheDocument()
    expect(within(screen.getByRole('group', { name: 'Credit card' })).getByRole('option', { name: 'BA Amex' })).toBeInTheDocument()
    expect(screen.queryByRole('option', { name: 'Old Savings' })).not.toBeInTheDocument()
  })

  it('orders the picker groups alphabetically by account type, whatever order the accounts arrive in', async () => {
    const user = userEvent.setup()
    renderHeader()

    await user.click(screen.getByRole('combobox', { name: 'Account' }))

    expect(screen.getAllByRole('group').map((group) => within(group).getAllByRole('option').map((option) => option.textContent))).toEqual([
      ['Barclays', 'Chase'],
      ['Wallet'],
      ['BA Amex'],
      ['Reserva'],
      ['Mãe'],
    ])
  })

  it('lists an active Settlement account under Settlement in the picker', async () => {
    const user = userEvent.setup()
    renderHeader()

    await user.click(screen.getByRole('combobox', { name: 'Account' }))

    expect(within(screen.getByRole('group', { name: 'Settlement' })).getByRole('option', { name: 'Mãe' })).toBeInTheDocument()
  })

  describe('on a Settlement account', () => {
    it('[AC P60-F12-settlement-screen-01] [AC P63-F04-settlement-balance-label-02] shows the current balance per currency with who owes whom, Settled when it rounds to 0.00', () => {
      renderHeader(MAE, { hasParticipants: true })

      expect(screen.getByText('Settlement · BRL, GBP')).toBeInTheDocument()
      expect(screen.getByText('Current balance')).toBeInTheDocument()
      expect(screen.getByText('Mãe owes you R$167.88 / £7.94')).toBeInTheDocument()
      expect(screen.queryByText(/at end of/)).not.toBeInTheDocument()
    })

    it('[AC P63-F04-settlement-balance-label-02] says the balance includes planned entries while the account has any', () => {
      renderHeader({ ...MAE, hasPlannedEntries: true }, { hasParticipants: true })

      expect(screen.getByText('Balance (includes planned)')).toBeInTheDocument()
      expect(screen.queryByText('Current balance')).not.toBeInTheDocument()
    })

    it('[AC P60-F12-settlement-screen-01] reads Settled when every currency rounds to 0.00', () => {
      renderHeader(
        { ...MAE, currentBalances: [{ currency: 'BRL', balance: -0.004 }, { currency: 'GBP', balance: 0.004 }] },
        { hasParticipants: true },
      )

      expect(screen.getByText('Settled')).toBeInTheDocument()
    })

    it('[AC P60-F12-settlement-screen-01] says you owe when the balance is negative, on one currency', () => {
      renderHeader(
        { ...MAE, name: 'Samuel', currency: 'GBP', otherParticipant: 'Samuel', currentBalances: [{ currency: 'GBP', balance: -15 }] },
        { hasParticipants: true },
      )

      expect(screen.getByText('Settlement · GBP')).toBeInTheDocument()
      expect(screen.getByText('You owe Samuel £15.00')).toBeInTheDocument()
    })

    it('[AC P60-F12-settlement-screen-01] joins opposite directions with a separator', () => {
      renderHeader(
        { ...MAE, currentBalances: [{ currency: 'BRL', balance: 3.2 }, { currency: 'GBP', balance: -1 }] },
        { hasParticipants: true },
      )

      expect(screen.getByText('Mãe owes you R$3.20 · You owe Mãe £1.00')).toBeInTheDocument()
    })

    it('[AC P60-F12-settlement-screen-01] is unchanged by the viewed month', () => {
      renderHeader({ ...MAE, year: 2022, month: 3, balance: 12 }, { hasParticipants: true })

      expect(screen.getByText('Mãe owes you R$167.88 / £7.94')).toBeInTheDocument()
    })

    it('falls back to the account name when it has no other participant', () => {
      renderHeader({ ...MAE, otherParticipant: null, currentBalances: [{ currency: 'BRL', balance: 5 }] }, { hasParticipants: true })

      expect(screen.getByText('Mãe owes you R$5.00')).toBeInTheDocument()
    })
  })

  it('reports the chosen account', async () => {
    const user = userEvent.setup()
    const { onAccountSelect } = renderHeader()

    await user.click(screen.getByRole('combobox', { name: 'Account' }))
    await user.click(screen.getByRole('option', { name: 'Chase' }))

    expect(onAccountSelect).toHaveBeenCalledWith('chase')
  })

  it('does not report reselecting the current account', async () => {
    const user = userEvent.setup()
    const { onAccountSelect } = renderHeader()

    await user.click(screen.getByRole('combobox', { name: 'Account' }))
    await user.click(screen.getByRole('option', { name: 'Barclays' }))

    expect(onAccountSelect).not.toHaveBeenCalled()
  })

  it('dims the summary while busy', () => {
    renderHeader(BARCLAYS, { isBusy: true })
    expect(screen.getByRole('heading', { level: 1 }).closest('.account-screen__summary')).toHaveClass('account-screen__summary--busy')
  })

  it("top-aligns a card's statement figure", () => {
    renderHeader(AMEX)
    expect(screen.getByText('October 2026 statement').parentElement).toHaveClass('account-screen__balance', 'account-screen__balance--top-aligned')
  })

  it('marks the account shown as the selected picker option', async () => {
    const user = userEvent.setup()
    renderHeader()

    await user.click(screen.getByRole('combobox', { name: 'Account' }))

    expect(screen.getByRole('option', { name: 'Barclays' })).toHaveAttribute('aria-selected', 'true')
    expect(screen.getByRole('option', { name: 'Chase' })).toHaveAttribute('aria-selected', 'false')
  })

  it('lists the accounts passed in after they change', async () => {
    const user = userEvent.setup()
    const { rerenderWithAccounts } = renderHeader()

    rerenderWithAccounts([...ACCOUNTS, { ...ACCOUNTS[0], id: 'monzo', name: 'Monzo' }])
    await user.click(screen.getByRole('combobox', { name: 'Account' }))

    expect(screen.getByRole('option', { name: 'Monzo' })).toBeInTheDocument()
  })

  it('shows the account being navigated to as the picker value while the header still shows the loaded one', () => {
    renderHeader(BARCLAYS, { selectedAccountId: 'chase', isBusy: true })

    expect(screen.getByRole('combobox', { name: 'Account' })).toHaveTextContent('Chase')
    expect(screen.getByRole('heading', { level: 1, name: 'Barclays' })).toBeInTheDocument()
    expect(screen.getByRole('banner')).toHaveAttribute('aria-busy', 'true')
  })

  it('keeps focus on the picker after an account is chosen with the keyboard', async () => {
    const user = userEvent.setup()
    renderHeader()
    const picker = screen.getByRole('combobox', { name: 'Account' })

    picker.focus()
    await user.keyboard('{Enter}{ArrowDown}{Enter}')

    expect(picker).toHaveFocus()
  })

  it('reports a month change', () => {
    const { onMonthChange } = renderHeader()

    fireEvent.change(screen.getByLabelText('Month'), { target: { value: '2026-09' } })

    expect(onMonthChange).toHaveBeenCalledWith('2026-09')
  })

  describe('Round-up destinations', () => {
    it('[AC P66-F03-destinations-web-02] names where a bank sends its round-ups and cashback', () => {
      renderHeader({
        ...BARCLAYS,
        roundUpDestination: { kind: 'Account', accountId: 'saver', accountName: 'Chase round-up saver' },
        cashbackDestination: { kind: 'InvestedAutomatically', accountId: null, accountName: null },
      })

      expect(screen.getByText('Round-ups go to Chase round-up saver · Cashback is invested automatically')).toBeInTheDocument()
    })

    it('shows no destination line for a bank whose destinations are None', () => {
      renderHeader({ ...BARCLAYS, roundUpDestination: { kind: 'None', accountId: null, accountName: null } })

      expect(screen.queryByText(/go to|invested automatically/)).not.toBeInTheDocument()
    })

    it('[AC P66-F03-destinations-web-04] shows a Round-up only badge with visible text', () => {
      renderHeader(
        accountDetail({
          id: 'saver',
          name: 'Chase round-up saver',
          templateName: 'Savings',
          savings: {
            interestFrequency: 'Monthly',
            paymentDay: 1,
            isTaxFree: false,
            roundUpOnly: true,
            currentRate: { annualPercent: 5, effectiveFrom: '2026-01-01' },
            upcomingRate: null,
          },
        }),
      )

      expect(screen.getByText('Round-up only')).toBeInTheDocument()
    })
  })

  describe('Savings terms', () => {
    const saver = (savings: AccountDetailDto['savings']) =>
      accountDetail({ id: 'save', name: 'Chase Save', templateName: 'Savings', balance: 800, savings })

    it('[AC P64-F04-savings-web-04] shows the current and upcoming rates, the monthly schedule and a Tax-free badge', () => {
      renderHeader(
        saver({
          interestFrequency: 'Monthly',
          paymentDay: 5,
          isTaxFree: true,
          roundUpOnly: false,
          currentRate: { annualPercent: 4.5, effectiveFrom: '2026-09-01' },
          upcomingRate: { annualPercent: 3.75, effectiveFrom: '2027-01-01' },
        }),
      )

      expect(screen.getByText('4.50% a year since 1 Sept 2026 · 3.75% a year from 1 Jan 2027')).toBeInTheDocument()
      expect(screen.getByText('Interest paid monthly on day 5')).toBeInTheDocument()
      expect(screen.getByText('Tax-free')).toBeInTheDocument()
    })

    it('[AC P64-F04-savings-web-04] shows daily interest, no Tax-free badge on a taxed account, and says when no rate is in force yet', () => {
      renderHeader(
        saver({
          interestFrequency: 'Daily',
          paymentDay: null,
          isTaxFree: false,
          roundUpOnly: false,
          currentRate: null,
          upcomingRate: { annualPercent: 3, effectiveFrom: '2026-12-01' },
        }),
      )

      expect(screen.getByText('No rate in force yet · 3.00% a year from 1 Dec 2026')).toBeInTheDocument()
      expect(screen.getByText('Interest paid daily')).toBeInTheDocument()
      expect(screen.queryByText('Tax-free')).not.toBeInTheDocument()
    })

    it('shows no savings terms for other accounts', () => {
      renderHeader()

      expect(screen.queryByText(/Interest paid/)).not.toBeInTheDocument()
    })
  })
})
