import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/apiError'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AccountStatementDto } from '../../api/types'
import { useCardStatements, type CardStatements, type StoredStatement } from '../../hooks/useCardStatements'
import type { ShowLinkedRow } from '../../hooks/useAccountScreen'
import type { DueDateFormState, StatementDueDateFormHandle } from '../../hooks/useStatementDueDateForm'
import type { StatementMinimumPaymentFormHandle } from '../../hooks/useStatementMinimumPaymentForm'
import { fireEvent, render, screen, waitFor, within } from '../../test/renderWithFluent'
import CardStatementsTab from '../CardStatementsTab'
import type { MinimumPaymentRule } from '../statementColumns'
import { findErrorAlert, getErrorAlert } from '../../test-utils/errorAlert'
import { never } from '../../test-utils/deferred'
import { UNTRACKED_STATEMENT_FIGURES } from '../../test/statement'

const { getAccountStatementsMock, getAccountsMock, setStatementDueDateMock, setStatementMinimumPaymentMock } = vi.hoisted(() => ({
  getAccountStatementsMock: vi.fn<FinancialApiClient['getAccountStatements']>(),
  getAccountsMock: vi.fn<FinancialApiClient['getAccounts']>(),
  setStatementDueDateMock: vi.fn<FinancialApiClient['setStatementDueDate']>(),
  setStatementMinimumPaymentMock: vi.fn<FinancialApiClient['setStatementMinimumPayment']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAccountStatements: getAccountStatementsMock,
    getAccounts: getAccountsMock,
    setStatementDueDate: setStatementDueDateMock,
    setStatementMinimumPayment: setStatementMinimumPaymentMock,
  } as Partial<FinancialApiClient>,
}))

const INVESTIMENTO_WITHDRAWAL = { operationId: 'op1', potsAccountName: 'Reserva', potName: 'Investimento', amount: 120 }

const NOVEMBER: AccountStatementDto = {
  id: null, year: 2026, month: 11, total: 0, creditIn: 0, outstandingTotal: 0, creditCarried: 0, status: 'NothingDue', isPaid: false, settledOn: null, dueDate: null, dueDateSource: null, dueDateEarliest: null, dueDateLatest: null, paidOn: null, paidAmount: null, paidFromAccountName: null, potLinkedTotal: null, potWithdrawals: [], ...UNTRACKED_STATEMENT_FIGURES,
}
const OCTOBER: StoredStatement = {
  id: 's-oct', year: 2026, month: 10, total: 210.45, creditIn: 0, outstandingTotal: 210.45, creditCarried: 0, status: 'Unpaid', isPaid: false, settledOn: null, dueDate: '2026-11-03', dueDateSource: null, dueDateEarliest: null, dueDateLatest: null, paidOn: null, paidAmount: null, paidFromAccountName: null, potLinkedTotal: null, potWithdrawals: [], ...UNTRACKED_STATEMENT_FIGURES,
}
const SEPTEMBER: StoredStatement = {
  id: 's-sep', year: 2026, month: 9, total: 512.3, creditIn: 0, outstandingTotal: 0, creditCarried: 0, status: 'Paid', isPaid: true, settledOn: null, dueDate: '2026-10-03', dueDateSource: null, dueDateEarliest: null, dueDateLatest: null, paidOn: '2026-10-12', paidAmount: 512.3, paidFromAccountName: 'Barclays', potLinkedTotal: null, potWithdrawals: [], ...UNTRACKED_STATEMENT_FIGURES,
}
const CARRYING: AccountStatementDto = {
  id: 's-aug', year: 2026, month: 8, total: -35, creditIn: 12.5, outstandingTotal: 0, creditCarried: 47.5, status: 'NothingDue', isPaid: false, settledOn: null, dueDate: null, dueDateSource: null, dueDateEarliest: null, dueDateLatest: null, paidOn: null, paidAmount: null, paidFromAccountName: null, potLinkedTotal: null, potWithdrawals: [], ...UNTRACKED_STATEMENT_FIGURES,
}
const CARRYING_JULY: AccountStatementDto = { ...CARRYING, id: 's-jul', month: 7 }

function dueDateHandle(overrides: Partial<StatementDueDateFormHandle> = {}): StatementDueDateFormHandle {
  return { form: null, failedValidations: 0, isDirty: false, open: vi.fn(), close: vi.fn(), setDate: vi.fn(), save: vi.fn(), clear: vi.fn(), ...overrides }
}

function minimumPaymentHandle(overrides: Partial<StatementMinimumPaymentFormHandle> = {}): StatementMinimumPaymentFormHandle {
  return { form: null, failedValidations: 0, isDirty: false, open: vi.fn(), close: vi.fn(), setAmount: vi.fn(), save: vi.fn(), clear: vi.fn(), ...overrides }
}

function dueDateFormState(overrides: Partial<DueDateFormState> = {}): DueDateFormState {
  return { statement: { ...OCTOBER, dueDate: '2026-10-25', dueDateSource: 'FromStatement' }, date: '2026-10-25', pendingAction: null, error: null, dateError: undefined, ...overrides }
}

function cardStatements(overrides: Partial<CardStatements> = {}): CardStatements {
  return {
    statements: [NOVEMBER, OCTOBER, SEPTEMBER],
    isLoading: false,
    error: null,
    retry: vi.fn(),
    payers: [
      { id: 'barclays', name: 'Barclays', roundUpEnabled: false, isActive: true },
      { id: 'closed', name: 'Closed', roundUpEnabled: false, isActive: false },
    ],
    isLoadingPayers: false,
    payersError: null,
    retryPayers: vi.fn(),
    payForm: null,
    savedCount: 0,
    failedSubmit: null,
    isFormDirty: false,
    dueDateForm: dueDateHandle(),
    minimumPaymentForm: minimumPaymentHandle(),
    openPayForm: vi.fn(),
    openSettleForm: vi.fn(),
    closeForms: vi.fn(),
    setPayField: vi.fn(),
    submitPayForm: vi.fn(),
    unmark: null,
    requestUnmark: vi.fn(),
    cancelUnmark: vi.fn(),
    confirmUnmark: vi.fn(),
    ...overrides,
  }
}

const runAtOnce = (change: () => void) => change()

interface TrackingProps {
  tracksPartPayments: boolean
  minimumPaymentRule: MinimumPaymentRule | null
}

const UNTRACKED: TrackingProps = { tracksPartPayments: false, minimumPaymentRule: null }

function tabElement(
  statements: CardStatements,
  canAct: boolean,
  guardChange: (change: () => void) => void = runAtOnce,
  tracking: TrackingProps = UNTRACKED,
  linkKey: string | null = null,
  showLinkedRow: ShowLinkedRow | null = null,
) {
  return (
    <CardStatementsTab
      cardStatements={statements}
      viewedYear={2026}
      viewedMonth={10}
      currency="GBP"
      tracksPartPayments={tracking.tracksPartPayments}
      minimumPaymentRule={tracking.minimumPaymentRule}
      canAct={canAct}
      linkKey={linkKey}
      showLinkedRow={showLinkedRow}
      guardChange={guardChange}
    />
  )
}

function renderTab(overrides: Partial<CardStatements> = {}, canAct = true, guardChange?: (change: () => void) => void) {
  const statements = cardStatements(overrides)
  const view = render(tabElement(statements, canAct, guardChange))
  return { ...statements, rerenderWith: (next: Partial<CardStatements>) => view.rerender(tabElement(cardStatements({ ...overrides, ...next }), canAct, guardChange)) }
}

function rowOf(month: string) {
  return screen.getByRole('cell', { name: new RegExp(month) }).closest('tr') as HTMLElement
}

function shownMonths() {
  return screen.getAllByRole('row').slice(1).map((row) => (row as HTMLTableRowElement).cells[0].textContent)
}

function potLine(text: string) {
  return (_: string, element: Element | null) => element?.tagName === 'LI' && element.textContent === text
}

describe('CardStatementsTab', () => {
  it('[AC P60-F08-statement-payment-and-card-screen-11] lists each month with its total, due date and status, highlighting the viewed month', () => {
    renderTab()

    expect(within(rowOf('October 2026')).getAllByText('210.45')).toHaveLength(2)
    expect(within(rowOf('October 2026')).getByText('03/11/2026')).toBeInTheDocument()
    expect(within(rowOf('November 2026')).getAllByText('—')).toHaveLength(2)
    expect(within(rowOf('September 2026')).getByText('Paid 512.30 on 12 Oct 2026 from Barclays')).toBeInTheDocument()
    expect(within(rowOf('October 2026')).getByText('Unpaid')).toBeInTheDocument()
    expect(screen.getByRole('row', { current: true })).toBe(rowOf('October 2026'))
    expect(within(rowOf('October 2026')).getByText('Viewed month')).toBeInTheDocument()
  })

  it('lists the newest month first and sorts by a header', async () => {
    renderTab()

    expect(shownMonths()).toEqual([expect.stringContaining('November'), expect.stringContaining('October'), expect.stringContaining('September')])

    await userEvent.click(screen.getByRole('button', { name: /^Total/ }))

    expect(shownMonths()).toEqual([expect.stringContaining('November'), expect.stringContaining('October'), expect.stringContaining('September')])
    expect(screen.getByRole('columnheader', { name: /^Total/ })).toHaveAttribute('aria-sort', 'ascending')

    await userEvent.click(screen.getByRole('button', { name: /^Status/ }))

    expect(shownMonths()).toEqual([expect.stringContaining('November'), expect.stringContaining('September'), expect.stringContaining('October')])
  })

  it('orders months across a year end and marks only the viewed year’s month', () => {
    renderTab({ statements: [{ ...NOVEMBER, year: 2025, month: 10 }, OCTOBER, { ...NOVEMBER, year: 2027, month: 1 }] })

    expect(shownMonths()).toEqual([expect.stringContaining('January 2027'), expect.stringContaining('October 2026'), expect.stringContaining('October 2025')])
    expect(screen.getAllByRole('row', { current: true })).toEqual([rowOf('October 2026')])
  })

  it('sorts paid statements by the day they were paid, an unknown day first', async () => {
    const august = { ...SEPTEMBER, id: 's-aug', month: 8, paidOn: '2026-10-20' }
    const july = { ...SEPTEMBER, id: 's-jul', month: 7, paidOn: null }
    renderTab({ statements: [SEPTEMBER, august, july] })

    await userEvent.click(screen.getByRole('button', { name: /^Status/ }))

    expect(shownMonths()).toEqual([expect.stringContaining('July'), expect.stringContaining('September'), expect.stringContaining('August')])
  })

  it.each([
    ['below the table area', { top: 380, bottom: 420 }, 170],
    ['behind the sticky header', { top: 110, bottom: 150 }, 110],
    ['already in view', { top: 200, bottom: 240 }, 150],
  ])('scrolls only the table when the viewed month is %s', (_where, viewedRow, scrollTop) => {
    const scrollIntoView = (Element.prototype.scrollIntoView = vi.fn())
    const rect = vi.spyOn(Element.prototype, 'getBoundingClientRect').mockImplementation(function (this: Element) {
      if (this.tagName === 'THEAD') return new DOMRect(0, 100, 800, 50)
      if (this.tagName === 'TR') return new DOMRect(0, viewedRow.top, 800, viewedRow.bottom - viewedRow.top)
      return new DOMRect(0, 100, 800, 300)
    })
    try {
      const statements = renderTab({ statements: [], isLoading: true })
      const tableArea = screen.getByRole('table', { name: 'Statements' }).parentElement!
      tableArea.scrollTop = 150

      statements.rerenderWith({ statements: [NOVEMBER, OCTOBER, SEPTEMBER], isLoading: false })

      expect(tableArea.scrollTop).toBe(scrollTop)
      expect(scrollIntoView).not.toHaveBeenCalled()
    } finally {
      rect.mockRestore()
    }
  })

  describe('opened by a link', () => {
    const showLinkedRow = vi.fn<ShowLinkedRow>()
    const linkedTab = (linkKey: string | null, overrides: Partial<CardStatements> = {}, show: ShowLinkedRow | null = showLinkedRow) =>
      tabElement(cardStatements(overrides), true, runAtOnce, UNTRACKED, linkKey, show)

    beforeEach(() => {
      showLinkedRow.mockReset()
    })

    it('[AC P74-F04-balance-breakdown-15] focuses the heading, then brings the row into view once the statements load', () => {
      const { rerender } = render(linkedTab('link-1', { statements: [], isLoading: true }))
      expect(screen.getByRole('heading', { name: 'Statements' })).toHaveFocus()
      expect(showLinkedRow).not.toHaveBeenCalled()

      rerender(linkedTab('link-1'))

      expect(showLinkedRow.mock.calls).toEqual([[rowOf('October 2026')]])
    })

    it('waits for the rest of the screen before bringing the row into view', () => {
      const { rerender } = render(linkedTab('link-1', {}, null))
      expect(screen.getByRole('heading', { name: 'Statements' })).toHaveFocus()

      rerender(linkedTab('link-1'))

      expect(showLinkedRow.mock.calls).toEqual([[rowOf('October 2026')]])
    })

    it('leaves the page where it is when the statements reload after the link', () => {
      const { rerender } = render(linkedTab('link-1'))

      rerender(linkedTab('link-1', { statements: [OCTOBER, SEPTEMBER] }))

      expect(showLinkedRow).toHaveBeenCalledOnce()
    })

    it('answers the same link again', () => {
      const { rerender } = render(linkedTab('link-1'))
      screen.getByRole('button', { name: 'Pay October 2026 statement' }).focus()

      rerender(linkedTab('link-2'))

      expect(screen.getByRole('heading', { name: 'Statements' })).toHaveFocus()
      expect(showLinkedRow).toHaveBeenCalledTimes(2)
    })

    it('moves neither focus nor the page when no link opened it', () => {
      render(linkedTab(null))

      expect(document.body).toHaveFocus()
      expect(showLinkedRow).not.toHaveBeenCalled()
    })
  })

  it('lets the Statements heading take focus without adding it to the tab order', () => {
    renderTab()

    expect(screen.getByRole('heading', { name: 'Statements' })).toHaveAttribute('tabindex', '-1')
  })

  it('[AC P60-F15-card-refunds-and-credit-03] shows Total, Credit in and To pay in that order, and an empty month as Nothing due', () => {
    renderTab({ statements: [NOVEMBER, CARRYING] })

    expect(screen.getAllByRole('columnheader').map((header) => header.textContent)).toEqual(['Month', 'Total', 'Credit in', 'To pay', 'Due date', 'Status', ''])
    const cells = within(rowOf('August 2026')).getAllByRole('cell').map((cell) => cell.textContent)
    expect(cells.slice(1, 4)).toEqual(['Total:-35.00', 'Credit in:12.50', 'To pay:0.00'])
    expect(within(rowOf('November 2026')).getByText('Nothing due')).toBeInTheDocument()
    expect(within(rowOf('November 2026')).getAllByRole('cell')[2]).toHaveTextContent('—')
  })

  it('[AC P60-F15-card-refunds-and-credit-02] shows no Pay on a Nothing due row, stored or not, and names the credit it carries', () => {
    renderTab({ statements: [NOVEMBER, CARRYING] })

    expect(within(rowOf('August 2026')).getByText('Nothing due · 47.50 credit carried')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^Pay / })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^Unmark / })).not.toBeInTheDocument()
  })

  it('[AC P62-F04-settle-a-nothing-due-statement-01] offers Settle pot withdrawals only on a stored Nothing due statement with pending pot withdrawals', async () => {
    const withPots = { ...CARRYING, potLinkedTotal: null, potWithdrawals: [INVESTIMENTO_WITHDRAWAL] } as StoredStatement
    const statements = renderTab({
      statements: [withPots, { ...NOVEMBER, potLinkedTotal: null, potWithdrawals: [INVESTIMENTO_WITHDRAWAL] }, { ...OCTOBER, potLinkedTotal: null, potWithdrawals: [INVESTIMENTO_WITHDRAWAL] }, CARRYING_JULY],
    })

    await userEvent.click(screen.getByRole('button', { name: 'Settle pot withdrawals for August 2026' }))

    expect(statements.openSettleForm).toHaveBeenCalledWith(withPots)
    expect(screen.getAllByRole('button', { name: /^Settle / })).toHaveLength(1)
  })

  it('shows a settled statement as settled with Unmark settled and no other action', async () => {
    const settled = { ...CARRYING, settledOn: '2026-10-03', potLinkedTotal: null, potWithdrawals: [INVESTIMENTO_WITHDRAWAL] } as StoredStatement
    const statements = renderTab({ statements: [settled] })
    const row = rowOf('August 2026')

    await userEvent.click(within(row).getByRole('button', { name: 'Unmark settled for August 2026' }))

    expect(within(row).getByText('Settled 3 Oct 2026 — pot withdrawals only')).toBeInTheDocument()
    expect(within(row).getAllByRole('button')).toHaveLength(1)
    expect(statements.requestUnmark).toHaveBeenCalledWith(settled)
  })

  it('shows the settle form with the pot withdrawals, their total and its own save label', () => {
    const withPots = { ...CARRYING, potLinkedTotal: null, potWithdrawals: [INVESTIMENTO_WITHDRAWAL, { ...INVESTIMENTO_WITHDRAWAL, operationId: 'op2', potName: 'Viagem', amount: 60 }] } as StoredStatement
    renderTab({ statements: [withPots], payForm: { kind: 'settle', statement: withPots, bankId: 'barclays', date: '2026-10-15', isSaving: false, error: null, fieldErrors: {} } })
    const form = screen.getByRole('form', { name: 'Settle August 2026 pot withdrawals' })

    expect(within(form).getByLabelText('Total from pots')).toHaveValue('£180.00')
    expect(within(form).getByText(potLine('Takes £120.00 from Reserva (Investimento) on Barclays.'))).toBeInTheDocument()
    expect(within(form).getByText(potLine('Takes £60.00 from Reserva (Viagem) on Barclays.'))).toBeInTheDocument()
    expect(within(form).getByRole('button', { name: 'Settle pot withdrawals' })).toBeInTheDocument()
  })

  it('asks before unmarking a settled statement and names the withdrawals it removes', () => {
    const settled = { ...CARRYING, settledOn: '2026-09-03', potLinkedTotal: null, potWithdrawals: [INVESTIMENTO_WITHDRAWAL] } as StoredStatement
    renderTab({ statements: [settled], unmark: { statement: settled, isBusy: false, error: null } })
    const dialog = screen.getByRole('dialog', { name: 'Unmark settled statement' })

    expect(within(dialog).getByText('Unmark August 2026 as settled? This removes its 1 investment withdrawal and it goes back to Nothing due.')).toBeInTheDocument()
    expect(within(dialog).getByRole('button', { name: 'Unmark settled' })).toBeInTheDocument()
  })

  it('shows the amount actually paid when carried credit made it differ from the total', () => {
    renderTab({ statements: [{ ...SEPTEMBER, creditIn: 100.3, paidAmount: 412 }] })

    expect(within(rowOf('September 2026')).getByText('Paid 412.00 on 12 Oct 2026 from Barclays')).toBeInTheDocument()
  })

  it('shows no empty Actions label on a row with no action', () => {
    renderTab({ statements: [NOVEMBER] }, false)

    expect(screen.queryByText(/^Actions/)).not.toBeInTheDocument()
  })

  it('moves focus to the Bank field when Pay opens on another statement', () => {
    const payFormFor = (statement: StoredStatement) => ({ kind: 'pay' as const, statement, bankId: '', date: '2026-10-15', isSaving: false, error: null, fieldErrors: {} })
    const statements = renderTab({ payForm: payFormFor(OCTOBER) })
    screen.getByLabelText(/^Date/).focus()

    statements.rerenderWith({ payForm: payFormFor({ ...OCTOBER, id: 's-dec', month: 12 }) })

    expect(screen.getByLabelText(/^Bank/)).toHaveFocus()
  })

  it('moves focus to the due date field when the due date form opens on another statement', () => {
    const statements = renderTab({ dueDateForm: dueDateHandle({ form: dueDateFormState() }) })
    screen.getByRole('button', { name: 'Cancel' }).focus()

    statements.rerenderWith({ dueDateForm: dueDateHandle({ form: dueDateFormState({ statement: NOVEMBER, date: '' }) }) })

    expect(screen.getByLabelText(/^Due date/)).toHaveFocus()
  })

  it('offers no Pay on an unpaid row with no stored statement', () => {
    renderTab({ statements: [{ ...OCTOBER, id: null }] })

    expect(within(rowOf('October 2026')).getByText('Unpaid')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^Pay / })).not.toBeInTheDocument()
  })

  it('shows the amount paid alone when the payment date is unknown', () => {
    renderTab({ statements: [{ ...SEPTEMBER, paidOn: null, paidFromAccountName: null }] })

    expect(within(rowOf('September 2026')).getByText('Paid 512.30')).toBeInTheDocument()
  })

  it('shows the amount and date when the bank is unknown', () => {
    renderTab({ statements: [{ ...SEPTEMBER, paidFromAccountName: null }] })

    expect(within(rowOf('September 2026')).getByText('Paid 512.30 on 12 Oct 2026')).toBeInTheDocument()
  })

  it('shows a skeleton while loading', () => {
    renderTab({ statements: [], isLoading: true })

    expect(screen.getByLabelText('Loading statements')).toBeInTheDocument()
  })

  it('says when the card has no statements yet', () => {
    renderTab({ statements: [] })

    expect(screen.getByText('No statements yet.')).toBeInTheDocument()
  })

  it('shows the load error with Try again', async () => {
    const statements = renderTab({ statements: [], error: 'Unable to load the statements' })

    await userEvent.click(screen.getByRole('button', { name: /Try again/ }))

    expect(screen.getByText('Unable to load the statements')).toBeInTheDocument()
    expect(statements.retry).toHaveBeenCalled()
    expect(screen.getByRole('heading', { name: 'Statements' })).toHaveFocus()
  })

  it('offers Pay on unpaid rows and Unmark on paid rows', async () => {
    const statements = renderTab()

    await userEvent.click(screen.getByRole('button', { name: 'Pay October 2026 statement' }))
    await userEvent.click(screen.getByRole('button', { name: 'Unmark September 2026 statement' }))

    expect(statements.openPayForm).toHaveBeenCalledWith(OCTOBER)
    expect(statements.requestUnmark).toHaveBeenCalledWith(SEPTEMBER)
    expect(within(rowOf('September 2026')).queryByRole('button', { name: /^Pay/ })).not.toBeInTheDocument()
  })

  it('says why an inactive card offers no Pay or Unmark', () => {
    renderTab({}, false)

    expect(screen.queryByRole('button', { name: /^(Pay|Unmark) / })).not.toBeInTheDocument()
    expect(screen.getByText("This card is inactive, so its statements can't be paid, settled, unmarked or given a due date here.")).toBeInTheDocument()
  })

  it('opens Pay only through the discard guard', async () => {
    const guardChange = vi.fn()
    const statements = renderTab({}, true, guardChange)

    await userEvent.click(screen.getByRole('button', { name: 'Pay October 2026 statement' }))

    expect(guardChange).toHaveBeenCalledTimes(1)
    expect(statements.openPayForm).not.toHaveBeenCalled()
  })

  it('moves focus to the Statements heading after a payment or unmark is saved', () => {
    const statements = renderTab()

    statements.rerenderWith({ savedCount: 1 })

    expect(screen.getByRole('heading', { name: 'Statements' })).toHaveFocus()
  })

  it('shows the pay form with the amount read-only, its errors and its saving state', () => {
    renderTab({
      payForm: {
        kind: 'pay',
        statement: OCTOBER,
        bankId: '',
        date: '2026-10-16',
        isSaving: false,
        error: 'This statement is already paid.',
        fieldErrors: { bankId: 'Select a bank.', date: 'Date must not be in the future.' },
      },
    })

    expect(screen.getByRole('heading', { name: 'Pay October 2026 statement' })).toBeInTheDocument()
    expect(screen.getByText('This statement is already paid.')).toBeInTheDocument()
    expect(screen.getByText('Select a bank.')).toBeInTheDocument()
    expect(screen.getByText('Date must not be in the future.')).toBeInTheDocument()
    expect(screen.getByLabelText('Amount')).toHaveValue('£210.45')
    expect(screen.getByLabelText('Amount')).toHaveAttribute('readonly')
    expect(screen.getByLabelText(/^Bank/)).toHaveFocus()
  })

  it('keeps the pay form and its error in view when the statements then fail to reload', () => {
    renderTab({
      error: 'Unable to load the statements',
      payForm: { kind: 'pay' as const, statement: OCTOBER, bankId: 'barclays', date: '2026-10-16', isSaving: false, error: 'Failed to pay the statement', fieldErrors: {} },
    })

    expect(screen.getByRole('heading', { name: 'Pay October 2026 statement' })).toBeInTheDocument()
    expect(screen.getByText('Failed to pay the statement')).toBeInTheDocument()
    expect(screen.getByText('Couldn’t refresh the statements, so the list below may be out of date.')).toBeInTheDocument()
  })

  it('keeps the statements on screen, says they may be out of date and retries from the heading when a reload fails', async () => {
    const statements = renderTab({ error: 'Unable to load the statements' })

    expect(screen.getByRole('alert')).toHaveTextContent('Couldn’t refresh the statements, so the list below may be out of date.')
    expect(rowOf('October 2026')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Try again to load the statements' }))
    expect(statements.retry).toHaveBeenCalled()
    expect(screen.getByRole('heading', { name: 'Statements' })).toHaveFocus()
  })

  it('moves focus to the first invalid field after a failed submit', () => {
    const payForm = { kind: 'pay' as const, statement: OCTOBER, bankId: 'barclays', date: '', isSaving: false, error: null, fieldErrors: { date: 'Enter a date.' } }
    const statements = renderTab({ payForm })

    statements.rerenderWith({ payForm, failedSubmit: { firstInvalidField: 'date' } })

    expect(screen.getByLabelText(/^Date/)).toHaveFocus()
  })

  it('moves focus back to the Bank field when a submit fails for want of a bank', () => {
    const payForm = { kind: 'pay' as const, statement: OCTOBER, bankId: '', date: '2026-10-15', isSaving: false, error: null, fieldErrors: { bankId: 'Select a bank.' } }
    const statements = renderTab({ payForm })
    screen.getByRole('button', { name: 'Pay statement' }).focus()

    statements.rerenderWith({ payForm, failedSubmit: { firstInvalidField: 'bankId' } })

    expect(screen.getByLabelText(/^Bank/)).toHaveFocus()
  })

  it('submits the pay form without leaving the page', () => {
    const statements = renderTab({ payForm: { kind: 'pay' as const, statement: OCTOBER, bankId: 'barclays', date: '2026-10-15', isSaving: false, error: null, fieldErrors: {} } })

    const notPrevented = fireEvent.submit(screen.getByRole('form', { name: 'Pay October 2026 statement' }))

    expect(notPrevented).toBe(false)
    expect(statements.submitPayForm).toHaveBeenCalled()
  })

  it('says when the banks fail to load and retries them', async () => {
    const statements = renderTab({
      payersError: 'Unable to load the banks',
      payForm: { kind: 'pay' as const, statement: OCTOBER, bankId: '', date: '2026-10-15', isSaving: false, error: null, fieldErrors: {} },
    })

    expect(screen.getByText('Unable to load the banks')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: /try again/i }))
    expect(statements.retryPayers).toHaveBeenCalled()
  })

  it('shows no bank load error while the banks are fine', () => {
    renderTab({ payForm: { kind: 'pay' as const, statement: OCTOBER, bankId: '', date: '2026-10-15', isSaving: false, error: null, fieldErrors: {} } })

    expect(screen.queryByRole('button', { name: /try again/i })).not.toBeInTheDocument()
  })

  it('offers only active banks in the pay form', () => {
    renderTab({ payForm: { kind: 'pay' as const, statement: OCTOBER, bankId: '', date: '2026-10-15', isSaving: false, error: null, fieldErrors: {} } })

    expect(screen.getByRole('option', { name: 'Select a bank' })).toBeInTheDocument()
    expect(screen.getByRole('option', { name: 'Barclays' })).toBeInTheDocument()
    expect(screen.queryByRole('option', { name: 'Closed' })).not.toBeInTheDocument()
  })

  it('uses the amount to pay in the form and its column, not the gross total', () => {
    const creditLowered = { ...OCTOBER, creditIn: 60.45, outstandingTotal: 150 }
    renderTab({
      statements: [creditLowered],
      payForm: { kind: 'pay' as const, statement: creditLowered, bankId: '', date: '2026-10-15', isSaving: false, error: null, fieldErrors: {} },
    })

    expect(within(rowOf('October 2026')).getByText('150.00')).toBeInTheDocument()
    expect(screen.getByLabelText('Amount')).toHaveValue('£150.00')
  })

  it('disables the bank picker while the banks load', () => {
    renderTab({
      isLoadingPayers: true,
      payForm: { kind: 'pay' as const, statement: OCTOBER, bankId: '', date: '2026-10-15', isSaving: false, error: null, fieldErrors: {} },
    })

    expect(screen.getByLabelText(/^Bank/)).toBeDisabled()
    expect(screen.getByRole('option', { name: 'Loading banks…' })).toBeInTheDocument()
  })

  it('disables the pay form fields and keeps Saving… focused while it saves', () => {
    const payForm = { kind: 'pay' as const, statement: OCTOBER, bankId: 'barclays', date: '2026-10-15', isSaving: false, error: null, fieldErrors: {} }
    const statements = renderTab({ payForm })
    screen.getByRole('button', { name: 'Pay statement' }).focus()

    statements.rerenderWith({ payForm: { ...payForm, isSaving: true } })

    const save = screen.getByRole('button', { name: 'Saving…' })
    expect(save).toHaveAttribute('aria-disabled', 'true')
    expect(save).toHaveFocus()
    expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()
    expect(screen.getByLabelText(/^Bank/)).toBeDisabled()
  })

  it('disables every row action while a payment saves', () => {
    renderTab({ payForm: { kind: 'pay' as const, statement: OCTOBER, bankId: 'barclays', date: '2026-10-15', isSaving: true, error: null, fieldErrors: {} } })

    expect(screen.getByRole('button', { name: 'Pay October 2026 statement' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Set the November 2026 due date' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Unmark September 2026 statement' })).toBeDisabled()
  })

  it('moves focus to the server message when the payment fails', () => {
    const payForm = { kind: 'pay' as const, statement: OCTOBER, bankId: 'barclays', date: '2026-10-15', isSaving: true, error: null, fieldErrors: {} }
    const statements = renderTab({ payForm })

    statements.rerenderWith({ payForm: { ...payForm, isSaving: false, error: 'Barclays is inactive.' } })

    expect(getErrorAlert()).toHaveTextContent('Barclays is inactive.')
    expect(getErrorAlert()).toHaveFocus()
  })

  it('submits and cancels the pay form', async () => {
    const statements = renderTab({
      payForm: { kind: 'pay' as const, statement: OCTOBER, bankId: 'barclays', date: '2026-10-15', isSaving: false, error: null, fieldErrors: {} },
    })

    await userEvent.selectOptions(screen.getByLabelText(/^Bank/), 'barclays')
    fireEvent.change(screen.getByLabelText(/^Date/), { target: { value: '2026-10-14' } })
    await userEvent.click(screen.getByRole('button', { name: 'Pay statement' }))
    await userEvent.click(screen.getByRole('button', { name: 'Cancel' }))

    expect(statements.setPayField).toHaveBeenCalledWith('bankId', 'barclays')
    expect(statements.setPayField).toHaveBeenCalledWith('date', '2026-10-14')
    expect(statements.submitPayForm).toHaveBeenCalled()
    expect(statements.closeForms).toHaveBeenCalled()
  })

  it('asks before unmarking and shows the reason when unmark fails', async () => {
    renderTab({ unmark: { statement: SEPTEMBER, isBusy: false, error: 'The payment for this statement was changed elsewhere. Reload and try again.' } })

    expect(await screen.findByText('Unmark September 2026 as paid? The payment will be deleted.')).toBeInTheDocument()
    expect(screen.getByText('The payment for this statement was changed elsewhere. Reload and try again.')).toBeInTheDocument()
  })

  it('disables the unmark dialog’s buttons while it unmarks', async () => {
    renderTab({ unmark: { statement: SEPTEMBER, isBusy: true, error: null } })

    const dialog = (await screen.findByText('Unmark September 2026 as paid? The payment will be deleted.')).closest('[role="dialog"]') as HTMLElement
    expect(within(dialog).getByText('Unmark', { selector: 'button' })).toBeDisabled()
    expect(within(dialog).getByText('Cancel', { selector: 'button' })).toBeDisabled()
  })

  describe('due date', () => {
    const IN_MONTH: StoredStatement = { ...OCTOBER, dueDate: '2026-10-25', dueDateSource: 'FromStatement' }

    beforeEach(() => {
      getAccountStatementsMock.mockReset().mockResolvedValue([IN_MONTH])
      getAccountsMock.mockReset().mockResolvedValue([])
      setStatementDueDateMock.mockReset().mockResolvedValue(undefined)
    })

    function RealTab({ onChanged }: { onChanged: (message: string) => void }) {
      return tabElement(useCardStatements('card-amex', onChanged), true)
    }

    it("[AC P60-F13-consolidated-navigation-and-retirement-03] sets and clears a statement's due date", async () => {
      const onChanged = vi.fn()
      render(<RealTab onChanged={onChanged} />)

      await userEvent.click(await screen.findByRole('button', { name: 'Set the October 2026 due date' }))
      expect(screen.getByRole('heading', { name: 'October 2026 due date' })).toBeInTheDocument()
      expect(screen.getByLabelText(/^Due date/)).toHaveFocus()
      fireEvent.change(screen.getByLabelText(/^Due date/), { target: { value: '2026-10-20' } })
      await userEvent.click(screen.getByRole('button', { name: 'Save due date' }))

      expect(setStatementDueDateMock).toHaveBeenCalledWith('card-amex', 2026, 10, { dueDate: '2026-10-20' })
      await waitFor(() => expect(onChanged).toHaveBeenCalledWith('Due date saved'))
      await waitFor(() => expect(getAccountStatementsMock).toHaveBeenCalledTimes(2))
      expect(screen.queryByRole('button', { name: 'Save due date' })).not.toBeInTheDocument()
      expect(screen.getByRole('heading', { name: 'Statements' })).toHaveFocus()

      await userEvent.click(screen.getByRole('button', { name: 'Set the October 2026 due date' }))
      await userEvent.click(screen.getByRole('button', { name: 'Clear due date' }))

      expect(setStatementDueDateMock).toHaveBeenLastCalledWith('card-amex', 2026, 10, { dueDate: null })
      await waitFor(() => expect(onChanged).toHaveBeenCalledWith('Due date cleared'))
    })

    it('[AC P74-F01-card-statement-settings-06] marks a due date worked out from the card settings as Calculated', () => {
      renderTab({
        statements: [
          { ...NOVEMBER, month: 12, dueDate: '2026-12-30', dueDateSource: 'Calculated' },
          { ...NOVEMBER, dueDate: '2026-11-30', dueDateSource: 'Calculated' },
        ],
      })

      expect(within(rowOf('November 2026')).getByText('30/11/2026')).toBeInTheDocument()
      expect(within(rowOf('November 2026')).getByText('Calculated')).toBeInTheDocument()
      expect(within(rowOf('December 2026')).getByText('30/12/2026')).toBeInTheDocument()
      expect(within(rowOf('December 2026')).getByText('Calculated')).toBeInTheDocument()
    })

    it('[AC P74-F01-card-statement-settings-07] marks a typed due date as From statement and shows no marker without a due date', () => {
      renderTab({ statements: [{ ...OCTOBER, dueDate: '2026-12-29', dueDateSource: 'FromStatement' }, NOVEMBER] })

      expect(within(rowOf('October 2026')).getByText('29/12/2026')).toBeInTheDocument()
      expect(within(rowOf('October 2026')).getByText('From statement')).toBeInTheDocument()
      expect(within(rowOf('November 2026')).queryByText(/Calculated|From statement/)).not.toBeInTheDocument()
    })

    it('[AC P74-F01-card-statement-settings-09] limits the editor to the window and offers no Clear for a calculated date', async () => {
      const windowed = { ...NOVEMBER, dueDate: '2026-12-15', dueDateSource: 'Calculated', dueDateEarliest: '2026-11-21', dueDateLatest: '2027-01-19' }
      renderTab({ dueDateForm: dueDateHandle({ form: dueDateFormState({ statement: windowed, date: '2026-12-15' }) }) })

      const input = screen.getByLabelText(/^Due date/)
      expect(input).toHaveAttribute('min', '2026-11-21')
      expect(input).toHaveAttribute('max', '2027-01-19')
      expect(screen.getByText("Calculated from the card's closing day and due days. Saving it keeps this date for this statement. The due date must be between 21 November 2026 and 19 January 2027.")).toBeInTheDocument()
      expect(screen.queryByRole('button', { name: 'Clear due date' })).not.toBeInTheDocument()
    })

    it('offers Due date on Unpaid and Nothing due rows, stored or not, and never on a Paid row', () => {
      renderTab({ statements: [NOVEMBER, OCTOBER, SEPTEMBER, CARRYING, { ...OCTOBER, id: null, month: 7 }] })

      expect(screen.getByRole('button', { name: 'Set the November 2026 due date' })).toBeInTheDocument()
      expect(screen.getByRole('button', { name: 'Set the October 2026 due date' })).toBeInTheDocument()
      expect(screen.getByRole('button', { name: 'Set the August 2026 due date' })).toBeInTheDocument()
      expect(screen.getByRole('button', { name: 'Set the July 2026 due date' })).toBeInTheDocument()
      expect(screen.queryByRole('button', { name: 'Set the September 2026 due date' })).not.toBeInTheDocument()
    })

    it('offers no Due date on an inactive card or a card with no rows', () => {
      const { rerenderWith } = renderTab({}, false)
      expect(screen.queryByRole('button', { name: /due date$/ })).not.toBeInTheDocument()

      rerenderWith({ statements: [] })
      expect(screen.getByText('No statements yet.')).toBeInTheDocument()
      expect(screen.queryByRole('button', { name: /due date$/ })).not.toBeInTheDocument()
    })

    it('opens only through the discard guard', async () => {
      const guardChange = vi.fn()
      const dueDateForm = dueDateHandle()
      renderTab({ dueDateForm }, true, guardChange)

      await userEvent.click(screen.getByRole('button', { name: 'Set the October 2026 due date' }))

      expect(guardChange).toHaveBeenCalledTimes(1)
      expect(dueDateForm.open).not.toHaveBeenCalled()
    })

    it('limits the field to the month and offers Clear only when the row has a date', () => {
      const { rerenderWith } = renderTab({ dueDateForm: dueDateHandle({ form: dueDateFormState() }) })

      expect(screen.getByLabelText(/^Due date/)).toHaveAttribute('min', '2026-10-01')
      expect(screen.getByLabelText(/^Due date/)).toHaveAttribute('max', '2026-10-31')
      expect(screen.getByRole('button', { name: 'Clear due date' })).toBeInTheDocument()

      rerenderWith({ dueDateForm: dueDateHandle({ form: dueDateFormState({ statement: { ...OCTOBER, dueDate: null }, date: '' }) }) })
      expect(screen.queryByRole('button', { name: 'Clear due date' })).not.toBeInTheDocument()
    })

    async function openRealForm() {
      render(<RealTab onChanged={vi.fn()} />)
      await userEvent.click(await screen.findByRole('button', { name: 'Set the October 2026 due date' }))
    }

    it('shows the validation message and moves focus to the field after a failed submit', async () => {
      await openRealForm()
      fireEvent.change(screen.getByLabelText(/^Due date/), { target: { value: '2026-11-01' } })

      await userEvent.click(screen.getByRole('button', { name: 'Save due date' }))

      expect(screen.getByText('The due date must be in October 2026.')).toBeInTheDocument()
      expect(screen.getByLabelText(/^Due date/)).toHaveFocus()
      expect(setStatementDueDateMock).not.toHaveBeenCalled()
    })

    it('announces a server error in the form, keeps the value and moves focus to the message', async () => {
      setStatementDueDateMock.mockRejectedValue(new ApiError('Amex is inactive.', 400))
      await openRealForm()
      fireEvent.change(screen.getByLabelText(/^Due date/), { target: { value: '2026-10-20' } })

      await userEvent.click(screen.getByRole('button', { name: 'Save due date' }))

      expect(await findErrorAlert()).toHaveTextContent('Amex is inactive.')
      expect(screen.getByLabelText(/^Due date/)).toHaveValue('2026-10-20')
      expect(getErrorAlert()).toHaveFocus()
    })

    it.each([
      ['Save due date', 'Saving…', 'Clear due date'],
      ['Clear due date', 'Clearing…', 'Save due date'],
    ])('disables the form and the row actions while %s runs, keeping focus on the action', async (action, label, other) => {
      setStatementDueDateMock.mockReturnValue(never())
      await openRealForm()

      await userEvent.click(screen.getByRole('button', { name: action }))

      const pending = screen.getByRole('button', { name: label })
      expect(pending).toHaveAttribute('aria-disabled', 'true')
      expect(pending).toHaveFocus()
      expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()
      expect(screen.getByRole('button', { name: other })).toBeDisabled()
      expect(screen.getByLabelText(/^Due date/)).toBeDisabled()
      expect(screen.getByRole('button', { name: 'Set the October 2026 due date' })).toBeDisabled()
      expect(screen.getByRole('button', { name: 'Pay October 2026 statement' })).toBeDisabled()
    })

    it('places Clear due date after Cancel, apart from the save pair', () => {
      renderTab({ dueDateForm: dueDateHandle({ form: dueDateFormState() }) })

      const actions = within(screen.getByRole('form', { name: 'October 2026 due date' })).getAllByRole('button').map((button) => button.textContent)
      expect(actions).toEqual(['Save due date', 'Cancel', 'Clear due date'])
    })

    it('saves through the hook, and Cancel closes and returns focus to the row button', async () => {
      const dueDateForm = dueDateHandle({ form: dueDateFormState() })
      const statements = renderTab({ dueDateForm })

      await userEvent.click(screen.getByRole('button', { name: 'Save due date' }))
      expect(dueDateForm.save).toHaveBeenCalled()

      const opener = screen.getByRole('button', { name: 'Set the October 2026 due date' })
      await userEvent.click(opener)
      expect(dueDateForm.open).toHaveBeenCalledWith(OCTOBER)
      await userEvent.click(screen.getByRole('button', { name: 'Cancel' }))

      expect(statements.closeForms).toHaveBeenCalled()
      expect(opener).toHaveFocus()
    })
  })

  it('[AC P62-F02-investment-withdrawal-on-statement-payment-06] names what paying takes from each pot, on the chosen bank once there is one', () => {
    const withPots = { ...OCTOBER, potLinkedTotal: null, potWithdrawals: [INVESTIMENTO_WITHDRAWAL] }
    const payForm = { kind: 'pay' as const, statement: withPots, bankId: '', date: '2026-10-16', isSaving: false, error: null, fieldErrors: {} }
    const { rerenderWith } = renderTab({ payForm })

    expect(screen.getByText(potLine('Also takes £120.00 from Reserva (Investimento) on the paying bank.'))).toBeInTheDocument()

    rerenderWith({ payForm: { ...payForm, bankId: 'barclays' } })

    expect(screen.getByText(potLine('Also takes £120.00 from Reserva (Investimento) on Barclays.'))).toBeInTheDocument()
  })

  it('[AC P62-F02-investment-withdrawal-on-statement-payment-06] says how many investment withdrawals unmarking removes', () => {
    const withPots = {
      ...SEPTEMBER,
      potLinkedTotal: null, potWithdrawals: [
        INVESTIMENTO_WITHDRAWAL,
        { operationId: 'op2', potsAccountName: 'Reserva', potName: 'HouseTreats', amount: 30 },
      ],
    }

    renderTab({ unmark: { statement: withPots, isBusy: false, error: null } })

    expect(
      screen.getByText('Unmark September 2026 as paid? The payment will be deleted. This also removes 2 investment withdrawals.'),
    ).toBeInTheDocument()
  })

  describe('tracked card', () => {
    const PAYPAL_RULE: MinimumPaymentRule = { percentage: 2, lowestAmount: 5 }
    const TRACKED: TrackingProps = { tracksPartPayments: true, minimumPaymentRule: PAYPAL_RULE }
    const TRACKED_DECEMBER: AccountStatementDto = {
      ...NOVEMBER, month: 12, status: 'Open', dueDate: '2026-12-30', dueDateSource: 'Calculated',
      closingDate: '2026-12-05', standardBalance: 113.24, amountPaid: 0,
    }
    const TRACKED_NOVEMBER: StoredStatement = {
      ...OCTOBER, id: 's-nov', month: 11, status: 'Paid', dueDate: '2026-11-30', dueDateSource: 'Calculated',
      closingDate: '2026-11-05', statementBalance: 102.94, standardBalance: 0, minimumPayment: 5, minimumPaymentSource: 'Estimated',
      requiredAmount: 5, amountPaid: 5, remainingRequired: 0,
    }
    const TRACKED_OCTOBER: StoredStatement = {
      ...OCTOBER, status: 'Overdue', dueDate: '2026-10-30', dueDateSource: 'FromStatement',
      closingDate: '2026-10-05', statementBalance: 211.18, standardBalance: 113.24, minimumPayment: 7.5, minimumPaymentSource: 'FromStatement',
      requiredAmount: 113.24, amountPaid: 0, remainingRequired: 113.24,
    }
    const TRACKED_SEPTEMBER: StoredStatement = {
      ...TRACKED_NOVEMBER, id: 's-sep', month: 9, status: 'PaidLate', closingDate: '2026-09-05', dueDate: '2026-09-30',
    }
    const PRE_TRACKING_AUGUST: StoredStatement = { ...SEPTEMBER, id: 's-aug', month: 8, closingDate: '2026-08-31', amountPaid: 512.3, closedBeforeTracking: true }
    const ALL = [TRACKED_DECEMBER, TRACKED_NOVEMBER, TRACKED_OCTOBER, TRACKED_SEPTEMBER, PRE_TRACKING_AUGUST]

    function renderTracked(statements: AccountStatementDto[] = ALL, tracking: TrackingProps = TRACKED) {
      render(tabElement(cardStatements({ statements }), true, runAtOnce, tracking))
    }

    const cellOf = (month: string, column: string) =>
      within(rowOf(month)).getAllByRole('cell')[screen.getAllByRole('columnheader').findIndex((header) => header.textContent?.startsWith(column))]

    const renderUnmark = (statement: StoredStatement) =>
      render(tabElement(cardStatements({ unmark: { statement, isBusy: false, error: null } }), true, undefined, TRACKED))

    it.each([
      ['paid', SEPTEMBER, 'Unmark statement'],
      ['settled', { ...SEPTEMBER, status: 'Settled' as const, settledOn: '2026-10-01' }, 'Unmark settled statement'],
    ])('says why a %s statement with pot withdrawals cannot be unmarked, with nothing to confirm', (_, closed, title) => {
      renderUnmark({ ...closed, potWithdrawals: [INVESTIMENTO_WITHDRAWAL] })

      const dialog = screen.getByRole('dialog', { name: title })
      expect(within(dialog).getByText(/^This statement has pot withdrawals, and this card tracks part payments/)).toBeInTheDocument()
      expect(within(dialog).getAllByRole('button').map((button) => button.textContent)).toEqual(['Close'])
    })

    it('still confirms unmarking a statement without pot withdrawals', () => {
      renderUnmark(SEPTEMBER)

      expect(screen.getByText('Unmark September 2026 as paid? The payment will be deleted.')).toBeInTheDocument()
      expect(screen.getByRole('button', { name: 'Unmark' })).toBeEnabled()
    })

    it('shows the ten tracked columns in order, with every amount right-aligned', () => {
      renderTracked()

      const headers = screen.getAllByRole('columnheader').map((header) => header.textContent)
      expect(headers.slice(0, 10)).toEqual([
        'Statement', 'Closes', 'Due', 'Statement balance', 'Standard balance', 'Minimum', 'Required', 'Paid', 'Remaining', 'Status',
      ])
      for (const column of ['Statement balance', 'Standard balance', 'Minimum', 'Required', 'Paid', 'Remaining'])
        expect(cellOf('October 2026', column)).toHaveClass('data-table__col--numeric')
      expect(cellOf('October 2026', 'Closes')).toHaveTextContent('05/10/2026')
    })

    it('shows a closed statement’s figures', () => {
      renderTracked()

      expect(cellOf('October 2026', 'Statement balance')).toHaveTextContent('211.18')
      expect(cellOf('October 2026', 'Standard balance')).toHaveTextContent('113.24')
      expect(cellOf('October 2026', 'Required')).toHaveTextContent('113.24')
      expect(cellOf('October 2026', 'Paid')).toHaveTextContent('0.00')
      expect(cellOf('October 2026', 'Remaining')).toHaveTextContent('113.24')
    })

    it('shows the open statement’s closing date, due date and standard balance so far, with dashes for the rest and status Open', () => {
      renderTracked()

      expect(cellOf('December 2026', 'Closes')).toHaveTextContent('05/12/2026')
      expect(cellOf('December 2026', 'Due')).toHaveTextContent('30/12/2026')
      expect(cellOf('December 2026', 'Standard balance')).toHaveTextContent('113.24')
      for (const column of ['Statement balance', 'Minimum', 'Required', 'Remaining'])
        expect(within(cellOf('December 2026', column)).getByRole('img', { name: 'Not closed yet' })).toHaveTextContent('—')
      expect(cellOf('December 2026', 'Status')).toHaveTextContent('Open')
    })

    it('[AC P74-F03-part-payments-12] marks an estimated minimum and explains it from the rule', () => {
      renderTracked()

      const minimum = cellOf('November 2026', 'Minimum')
      expect(minimum).toHaveTextContent('5.00')
      expect(within(minimum).getByText('Estimated: 2.00% of £102.94, at least £5.00')).toBeInTheDocument()
    })

    it('[AC P74-F03-part-payments-13] explains an estimate without a percentage', () => {
      renderTracked(ALL, { tracksPartPayments: true, minimumPaymentRule: { percentage: null, lowestAmount: 5 } })

      expect(within(cellOf('November 2026', 'Minimum')).getByText('Estimated: At least £5.00, percentage unknown')).toBeInTheDocument()
    })

    it('says when an estimate is capped at a statement balance below the lowest amount', () => {
      renderTracked([{ ...TRACKED_NOVEMBER, statementBalance: 3.2, minimumPayment: 3.2 }])

      expect(within(cellOf('November 2026', 'Minimum')).getByText('Estimated: 2.00% of £3.20, at least £5.00, capped at the statement balance')).toBeInTheDocument()
    })

    it('says when the card has no minimum payment rule yet', () => {
      renderTracked(ALL, { tracksPartPayments: true, minimumPaymentRule: null })

      expect(within(cellOf('November 2026', 'Minimum')).getByText('Estimated: No minimum payment rule set')).toBeInTheDocument()
    })

    it('[AC P74-F03-part-payments-14] marks a minimum typed from the statement', () => {
      renderTracked()

      expect(cellOf('October 2026', 'Minimum')).toHaveTextContent('From statement7.50')
    })

    it.each([
      ['November 2026', 'Paid'],
      ['September 2026', 'Paid late'],
      ['October 2026', 'Overdue'],
    ])('[AC P74-F03-part-payments-10] [AC P74-F03-part-payments-11] shows %s as %s in words', (month, status) => {
      renderTracked()

      expect(cellOf(month, 'Status')).toHaveTextContent(new RegExp(`^Status:${status}$`))
    })

    it('[AC P74-F03-part-payments-19] offers no Pay on a tracked statement, only its due date', () => {
      renderTracked()

      expect(screen.queryByRole('button', { name: /^Pay / })).not.toBeInTheDocument()
      expect(within(rowOf('October 2026')).getByRole('button', { name: 'Set the October 2026 due date' })).toBeInTheDocument()
      expect(within(rowOf('October 2026')).queryByRole('button', { name: /Unmark/ })).not.toBeInTheDocument()
    })

    it.each([
      ['no Settle on a tracked card, whose server refuses it', TRACKED, 0],
      ['Settle on an untracked card', UNTRACKED, 1],
    ])('offers %s when a Nothing due statement has pending pot withdrawals', (_, tracking, buttons) => {
      renderTracked([{ ...TRACKED_NOVEMBER, status: 'NothingDue', potWithdrawals: [INVESTIMENTO_WITHDRAWAL] }], tracking)

      expect(screen.queryAllByRole('button', { name: 'Settle pot withdrawals for November 2026' })).toHaveLength(buttons)
    })

    it('keeps a statement closed before tracking as it was: its own payment, status and Unmark', () => {
      renderTracked()

      expect(cellOf('August 2026', 'Paid')).toHaveTextContent('512.30')
      expect(cellOf('August 2026', 'Status')).toHaveTextContent('Paid 512.30 on 12 Oct 2026 from Barclays')
      expect(within(cellOf('August 2026', 'Statement balance')).getByRole('img', { name: 'Closed before tracking' })).toBeInTheDocument()
      expect(within(rowOf('August 2026')).getByRole('button', { name: 'Unmark August 2026 statement' })).toBeInTheDocument()
    })

    it('[AC P74-F03-part-payments-18] keeps the untracked columns and Pay for a card that does not track part payments', () => {
      renderTracked([OCTOBER], UNTRACKED)

      expect(screen.getByRole('columnheader', { name: /To pay/ })).toBeInTheDocument()
      expect(screen.queryByRole('columnheader', { name: /Standard balance/ })).not.toBeInTheDocument()
      expect(screen.getByRole('button', { name: 'Pay October 2026 statement' })).toBeInTheDocument()
    })

    it('explains under the table what each kind of dash means, only for the rows shown', () => {
      renderTracked()

      expect(screen.getByText(/^Not closed yet: the statement hasn't closed/)).toBeInTheDocument()
      expect(screen.getByText(/^Closed before tracking: this statement was paid or settled/)).toBeInTheDocument()
    })

    it('shows no dash legend line when no row needs it', () => {
      renderTracked([TRACKED_OCTOBER])

      expect(screen.queryByText(/^Not closed yet:/)).not.toBeInTheDocument()
      expect(screen.queryByText(/^Closed before tracking:/)).not.toBeInTheDocument()
      expect(screen.queryByText('—')).not.toBeInTheDocument()
    })

    it('says what an inactive tracked card cannot do here, without mentioning Pay', () => {
      render(tabElement(cardStatements({ statements: ALL }), false, runAtOnce, TRACKED))

      expect(screen.getByText("This card is inactive, so its statements can't be unmarked or given a due date or minimum here.")).toBeInTheDocument()
    })

    describe('minimum payment', () => {
      const minimumButton = (month: string) => screen.queryByRole('button', { name: `Set the ${month} minimum payment` })
      const amountInput = () => screen.getByRole('textbox', { name: /^Minimum payment \(GBP\)/ })

      beforeEach(() => {
        getAccountsMock.mockReset().mockResolvedValue([])
        setStatementMinimumPaymentMock.mockReset().mockResolvedValue(undefined)
      })

      function RealTab({ onChanged }: { onChanged: (message: string) => void }) {
        return tabElement(useCardStatements('card-paypal', onChanged), true, runAtOnce, TRACKED)
      }

      it('offers Minimum only on statements closed since tracking started', () => {
        renderTracked()

        expect(minimumButton('November 2026')).toBeInTheDocument()
        expect(minimumButton('October 2026')).toBeInTheDocument()
        expect(minimumButton('December 2026')).not.toBeInTheDocument()
        expect(minimumButton('August 2026')).not.toBeInTheDocument()
      })

      it('offers no Minimum on an untracked card', () => {
        renderTracked([OCTOBER], UNTRACKED)

        expect(minimumButton('October 2026')).not.toBeInTheDocument()
      })

      it('[AC P74-F03-part-payments-14] replaces an estimate with the typed minimum and returns focus to the heading', async () => {
        getAccountStatementsMock.mockReset().mockResolvedValue([TRACKED_NOVEMBER])
        const onChanged = vi.fn()
        render(<RealTab onChanged={onChanged} />)

        await userEvent.click(await screen.findByRole('button', { name: 'Set the November 2026 minimum payment' }))
        expect(screen.getByRole('heading', { name: 'November 2026 minimum payment' })).toBeInTheDocument()
        expect(amountInput()).toHaveFocus()
        expect(amountInput()).toHaveValue('5.00')
        expect(screen.queryByRole('button', { name: 'Clear minimum' })).not.toBeInTheDocument()
        fireEvent.change(amountInput(), { target: { value: '7.50' } })
        await userEvent.click(screen.getByRole('button', { name: 'Save minimum' }))

        expect(setStatementMinimumPaymentMock).toHaveBeenCalledWith('card-paypal', 2026, 11, 7.5)
        await waitFor(() => expect(onChanged).toHaveBeenCalledWith('Minimum saved'))
        await waitFor(() => expect(getAccountStatementsMock).toHaveBeenCalledTimes(2))
        expect(screen.queryByRole('button', { name: 'Save minimum' })).not.toBeInTheDocument()
        expect(screen.getByRole('heading', { name: 'Statements' })).toHaveFocus()
      })

      it('[AC P74-F03-part-payments-14] clears a typed minimum', async () => {
        getAccountStatementsMock.mockReset().mockResolvedValue([TRACKED_OCTOBER])
        const onChanged = vi.fn()
        render(<RealTab onChanged={onChanged} />)

        await userEvent.click(await screen.findByRole('button', { name: 'Set the October 2026 minimum payment' }))
        await userEvent.click(screen.getByRole('button', { name: 'Clear minimum' }))

        expect(setStatementMinimumPaymentMock).toHaveBeenCalledWith('card-paypal', 2026, 10, null)
        await waitFor(() => expect(onChanged).toHaveBeenCalledWith('Minimum cleared'))
      })

      it('shows a refused save in the panel and keeps the amount for another try', async () => {
        getAccountStatementsMock.mockReset().mockResolvedValue([TRACKED_NOVEMBER])
        setStatementMinimumPaymentMock.mockRejectedValue(new ApiError('Paypal Credit is inactive.', 400))
        render(<RealTab onChanged={vi.fn()} />)

        await userEvent.click(await screen.findByRole('button', { name: 'Set the November 2026 minimum payment' }))
        fireEvent.change(amountInput(), { target: { value: '7.50' } })
        await userEvent.click(screen.getByRole('button', { name: 'Save minimum' }))

        expect(await findErrorAlert()).toHaveTextContent('Paypal Credit is inactive.')
        expect(amountInput()).toHaveValue('7.50')
        expect(screen.getByRole('button', { name: 'Save minimum' })).toBeEnabled()
      })

      it('shows the range message on the focused field, and Cancel returns focus to the row button', async () => {
        getAccountStatementsMock.mockReset().mockResolvedValue([TRACKED_NOVEMBER])
        render(<RealTab onChanged={vi.fn()} />)

        await userEvent.click(await screen.findByRole('button', { name: 'Set the November 2026 minimum payment' }))
        fireEvent.change(amountInput(), { target: { value: '10000.01' } })
        await userEvent.click(screen.getByRole('button', { name: 'Save minimum' }))

        expect(amountInput()).toHaveAccessibleDescription(
          'Enter an amount from 0.00 to 10,000.00 with up to 2 decimal places.',
        )
        expect(amountInput()).toHaveFocus()
        expect(setStatementMinimumPaymentMock).not.toHaveBeenCalled()
        await userEvent.click(screen.getByRole('button', { name: 'Cancel' }))
        expect(minimumButton('November 2026')).toHaveFocus()
      })

      it.each([
        ['save', 'Saving…', 'Clear minimum'],
        ['clear', 'Clearing…', 'Save minimum'],
      ] as const)('disables the field, the other actions and every row action during a %s', (pendingAction, label, other) => {
        const form = { statement: TRACKED_OCTOBER, amount: '7.50', pendingAction, error: null, amountError: undefined }
        render(tabElement(cardStatements({ statements: ALL, minimumPaymentForm: minimumPaymentHandle({ form }) }), true, runAtOnce, TRACKED))

        const pending = screen.getByRole('button', { name: label })
        const idle = screen.getByRole('button', { name: other })
        expect(amountInput()).toBeDisabled()
        expect(pending).toHaveAttribute('aria-disabled', 'true')
        expect(within(pending).getByRole('progressbar')).toBeInTheDocument()
        expect(idle).toBeDisabled()
        expect(within(idle).queryByRole('progressbar')).not.toBeInTheDocument()
        expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()
        expect(minimumButton('November 2026')).toBeDisabled()
        expect(screen.getByRole('button', { name: 'Set the November 2026 due date' })).toBeDisabled()
      })

      it('saves the minimum on submit without leaving the page', () => {
        const form = { statement: TRACKED_NOVEMBER, amount: '5.00', pendingAction: null, error: null, amountError: undefined }
        const minimumPaymentForm = minimumPaymentHandle({ form })
        render(tabElement(cardStatements({ statements: ALL, minimumPaymentForm }), true, runAtOnce, TRACKED))

        const notPrevented = fireEvent.submit(screen.getByRole('form', { name: 'November 2026 minimum payment' }))

        expect(notPrevented).toBe(false)
        expect(minimumPaymentForm.save).toHaveBeenCalledOnce()
      })
    })

    it('sorts the status by the words shown', async () => {
      renderTracked()

      await userEvent.click(screen.getByRole('button', { name: 'Status' }))

      expect(shownMonths().map((text) => text?.match(/[A-Z][a-z]+ \d{4}/)?.[0])).toEqual(['December 2026', 'October 2026', 'November 2026', 'August 2026', 'September 2026'])
    })

    it('spans the tracked columns with the loading skeleton and the empty message', () => {
      const { rerender } = render(tabElement(cardStatements({ statements: [], isLoading: true }), true, runAtOnce, TRACKED))
      expect(screen.getByLabelText('Loading statements').closest('td')).toHaveAttribute('colspan', '11')

      rerender(tabElement(cardStatements({ statements: [] }), true, runAtOnce, TRACKED))
      expect(screen.getByText('No statements yet.')).toHaveAttribute('colspan', '11')
    })
  })
})
