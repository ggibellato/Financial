import type { AccountStatementDto } from '../api/types'
import { formatDayMonthYearUtc, formatN2, MISSING_VALUE_PLACEHOLDER } from './formatters'

const OWED_LABEL = 'Owed'

export const UNPAID_STATEMENT_STATUS = 'Unpaid'
const NOTHING_DUE_STATEMENT_STATUS = 'NothingDue'
const PAID_STATEMENT_STATUS = 'Paid'
const PAID_LATE_STATEMENT_STATUS = 'PaidLate'
const OVERDUE_STATEMENT_STATUS = 'Overdue'

const TRACKED_STATUS_TEXT: Record<string, string> = {
  Open: 'Open',
  [NOTHING_DUE_STATEMENT_STATUS]: 'Nothing due',
  [PAID_STATEMENT_STATUS]: 'Paid',
  [PAID_LATE_STATEMENT_STATUS]: 'Paid late',
  [UNPAID_STATEMENT_STATUS]: 'Unpaid',
  [OVERDUE_STATEMENT_STATUS]: 'Overdue',
}

export function balanceLabel(balanceIsOwed: boolean): string {
  return balanceIsOwed ? OWED_LABEL : 'Balance'
}

export function formatShownBalance(balance: number, balanceIsOwed: boolean): string {
  return formatN2(balanceIsOwed && balance !== 0 ? -balance : balance)
}

export function formatLabelledBalance(balance: number, balanceIsOwed: boolean): string {
  const amount = formatShownBalance(balance, balanceIsOwed)
  return balanceIsOwed ? `${OWED_LABEL} ${amount}` : amount
}

export function formatOwedOrCredit(totalOwed: number): string {
  if (totalOwed < 0) return `Credit ${formatN2(-totalOwed)}`
  return formatN2(totalOwed === 0 ? 0 : totalOwed)
}

export function nothingDueText(creditCarried: number): string {
  return creditCarried > 0 ? `Nothing due · ${formatN2(creditCarried)} credit carried` : 'Nothing due'
}

export function isSettledStatement(statement: AccountStatementDto): boolean {
  return Boolean(statement.settledOn)
}

export function isClosedStatement(statement: AccountStatementDto): boolean {
  return statement.isPaid || isSettledStatement(statement)
}

export function canSettleStatement(statement: AccountStatementDto): boolean {
  return statement.status === NOTHING_DUE_STATEMENT_STATUS && !isSettledStatement(statement) && statement.potWithdrawals.length > 0
}

export function isStatementDue(statement: AccountStatementDto): boolean {
  return statement.status === UNPAID_STATEMENT_STATUS || statement.status === OVERDUE_STATEMENT_STATUS
}

export function statementAmount(statement: AccountStatementDto): number {
  if (statement.status !== PAID_STATEMENT_STATUS && statement.status !== PAID_LATE_STATEMENT_STATUS) return statement.outstandingTotal
  return statement.amountPaid ?? statement.paidAmount ?? 0
}

export function trackedStatusText(statement: AccountStatementDto): string | undefined {
  return statement.closedBeforeTracking ? undefined : TRACKED_STATUS_TEXT[statement.status]
}

export function statementStatusText(statement: AccountStatementDto): string {
  if (statement.settledOn) return `Settled ${formatDayMonthYearUtc(statement.settledOn)} — pot withdrawals only`
  if (statement.status === UNPAID_STATEMENT_STATUS) return 'Unpaid'
  if (statement.status === NOTHING_DUE_STATEMENT_STATUS) return nothingDueText(statement.creditCarried)
  if (statement.status !== PAID_STATEMENT_STATUS) return MISSING_VALUE_PLACEHOLDER
  return statement.paidOn ? `Paid ${formatDayMonthYearUtc(statement.paidOn)}` : 'Paid'
}
