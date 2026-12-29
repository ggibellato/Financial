import { describe, expect, it } from 'vitest'
import type { AccountStatementDto } from '../../api/types'
import { balanceLabel, formatLabelledBalance, formatOwedOrCredit, formatShownBalance, nothingDueText, statementStatusText } from '../owedBalance'
import { UNTRACKED_STATEMENT_FIGURES } from '../../test/statement'

describe('owedBalance', () => {
  it('labels an owed balance "Owed" and any other "Balance"', () => {
    expect(balanceLabel(true)).toBe('Owed')
    expect(balanceLabel(false)).toBe('Balance')
  })

  it('shows an owed balance negated in the usual number format', () => {
    expect(formatShownBalance(-1812.3, true)).toBe('1,812.30')
    expect(formatLabelledBalance(-812.33, true)).toBe('Owed 812.33')
  })

  it('shows nothing owed as 0.00, not -0.00', () => {
    expect(formatShownBalance(0, true)).toBe('0.00')
    expect(formatLabelledBalance(0, true)).toBe('Owed 0.00')
  })

  it('keeps a balance that is not owed as it is, with no label', () => {
    expect(formatShownBalance(-50, false)).toBe('-50.00')
    expect(formatLabelledBalance(2800.25, false)).toBe('2,800.25')
  })
})

describe('formatOwedOrCredit', () => {
  it('shows an amount owed as a plain figure', () => {
    expect(formatOwedOrCredit(3394.25)).toBe('3,394.25')
  })

  it('shows a negative total owed as credit', () => {
    expect(formatOwedOrCredit(-35)).toBe('Credit 35.00')
  })

  it('shows nothing owed as 0.00, never -0.00', () => {
    expect(formatOwedOrCredit(0)).toBe('0.00')
    expect(formatOwedOrCredit(-0)).toBe('0.00')
  })
})

describe('statementStatusText', () => {
  const statement = (overrides: Partial<AccountStatementDto>): AccountStatementDto => ({
    id: 's1', year: 2026, month: 11, total: 0, creditIn: 0, outstandingTotal: 0, creditCarried: 0, status: 'NothingDue', isPaid: false, settledOn: null, dueDate: null, dueDateSource: null, dueDateEarliest: null, dueDateLatest: null, paidOn: null, paidAmount: null, paidFromAccountName: null, ...overrides, potLinkedTotal: null, investmentWithdrawalCount: 0, ...UNTRACKED_STATEMENT_FIGURES,
  })

  it('names an unpaid statement Unpaid', () => {
    expect(statementStatusText(statement({ status: 'Unpaid' }))).toBe('Unpaid')
  })

  it('names a statement with nothing due, with any credit carried', () => {
    expect(statementStatusText(statement({ creditCarried: 35 }))).toBe('Nothing due · 35.00 credit carried')
  })

  it('names a statement settled for its pot withdrawals only', () => {
    expect(statementStatusText(statement({ settledOn: '2026-11-03' }))).toBe('Settled 3 Nov 2026 — pot withdrawals only')
  })

  it('names a paid statement Paid, with the date when known', () => {
    expect(statementStatusText(statement({ status: 'Paid', isPaid: true, paidOn: '2026-11-12' }))).toBe('Paid 12 Nov 2026')
    expect(statementStatusText(statement({ status: 'Paid', isPaid: true }))).toBe('Paid')
  })

  it('shows an unknown status as a dash, never as Paid', () => {
    expect(statementStatusText(statement({ status: 'Disputed', paidOn: '2026-11-12' }))).toBe('—')
  })
})

describe('nothingDueText', () => {
  it('says only Nothing due with no credit', () => {
    expect(nothingDueText(0)).toBe('Nothing due')
  })

  it('names the credit carried', () => {
    expect(nothingDueText(35)).toBe('Nothing due · 35.00 credit carried')
  })
})
