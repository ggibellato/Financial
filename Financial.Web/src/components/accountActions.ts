import type { AccountTransactionDto, AccountTransactionOperationDto, AccountTransactionStatementDto, MonthTransactionDto } from '../api/types'
import { isLockedByPaidStatement } from '../utils/expensePaymentStatus'
import { formatMonthInputValue, formatShortDateUtc } from '../utils/formatters'

export type AccountFormAction =
  | 'AddExpense'
  | 'AddCharge'
  | 'AddRefund'
  | 'RecordCardPayment'
  | 'RefundCreditToBank'
  | 'ReceiveCardCredit'
  | 'AddIncome'
  | 'AddInterest'
  | 'TransferTo'
  | 'TransferFrom'
  | 'PayRecurringBill'
  | 'PayCardStatement'
  | 'Reconcile'
  | 'PayIn'
  | 'PayOut'
  | 'Deposit'
  | 'Withdraw'
  | 'ManagePots'
  | 'WithdrawFromPots'
  | 'AddEntry'
  | 'Settle'

export const ACTION_LABELS: Record<AccountFormAction, string> = {
  AddExpense: 'New expense',
  AddCharge: 'New charge',
  AddRefund: 'New refund',
  RecordCardPayment: 'Record payment',
  RefundCreditToBank: 'Refund credit to bank',
  ReceiveCardCredit: 'Receive card credit',
  AddIncome: 'New income',
  AddInterest: 'Add interest',
  TransferTo: 'Transfer to',
  TransferFrom: 'Transfer from',
  PayRecurringBill: 'Pay recurring bill',
  PayCardStatement: 'Pay card statement',
  Reconcile: 'Adjust balance',
  PayIn: 'Pay in',
  PayOut: 'Pay out',
  Deposit: 'New deposit',
  Withdraw: 'New withdrawal',
  ManagePots: 'Manage pots',
  WithdrawFromPots: 'Withdraw from pots',
  AddEntry: 'New entry',
  Settle: 'Settle',
}

const TRANSFER_ACTIONS: readonly AccountFormAction[] = ['TransferTo', 'TransferFrom']
const ACTIONS_WITHOUT_FORM_OPTIONS: readonly AccountFormAction[] = ['PayCardStatement', 'RecordCardPayment', 'ManagePots', 'RefundCreditToBank', 'ReceiveCardCredit', 'AddEntry', 'Settle', 'PayIn', 'PayOut']

const KIND_LABELS: Record<string, string> = {
  CardCharge: 'Card charge',
  CardRefund: 'Refund',
  CardPayment: 'Card payment',
  CardPartPayment: 'Card payment',
  CardCreditRefund: 'Card credit refund',
  TransferIn: 'Transfer in',
  TransferOut: 'Transfer out',
  Adjustment: 'Balance adjustment',
  PotTransaction: 'Pot transaction',
  SettlementEntry: 'Settlement entry',
  Interest: 'Interest',
  RoundUp: 'Round-up',
  Cashback: 'Cashback',
  PayIn: 'Pay in',
  PayOut: 'Pay out',
}

const RECORD_NOUNS: Record<string, string> = {
  Expense: 'expense',
  CardCharge: 'card charge',
  CardRefund: 'refund',
  CardPayment: 'card payment',
  CardPartPayment: 'card payment',
  CardCreditRefund: 'credit refund',
  Income: 'income',
  TransferIn: 'transfer',
  TransferOut: 'transfer',
  Adjustment: 'balance adjustment',
  PotTransaction: 'pot transaction',
  SettlementEntry: 'entry',
  Interest: 'interest',
  RoundUp: 'round-up',
  Cashback: 'cashback',
  PayIn: 'pay-in',
  PayOut: 'pay-out',
}

export function isFormAction(action: string): action is AccountFormAction {
  return Object.hasOwn(ACTION_LABELS, action)
}

export function formActionsOf(allowedActions: readonly string[]): AccountFormAction[] {
  return allowedActions.filter(isFormAction)
}

export function opensDialog(action: AccountFormAction): boolean {
  return action === 'ManagePots'
}

export function needsFormOptions(action: AccountFormAction): boolean {
  return !ACTIONS_WITHOUT_FORM_OPTIONS.includes(action)
}

export function isTransferAction(action: AccountFormAction): boolean {
  return TRANSFER_ACTIONS.includes(action)
}

export function canTransfer(allowedActions: readonly string[]): boolean {
  return formActionsOf(allowedActions).some(isTransferAction)
}

export function kindLabel(kind: string): string {
  return Object.hasOwn(KIND_LABELS, kind) ? KIND_LABELS[kind] : kind
}

type TransactionKindSource = Pick<AccountTransactionDto, 'kind' | 'isInterest'>

const rowKind = (row: TransactionKindSource): string => (row.isInterest ? 'Interest' : row.kind)

export function rowKindLabel(row: TransactionKindSource): string {
  return kindLabel(rowKind(row))
}

export function recordNoun(kind: string): string {
  return Object.hasOwn(RECORD_NOUNS, kind) ? RECORD_NOUNS[kind] : 'record'
}

export function recordTitle(kind: string): string {
  const noun = recordNoun(kind)
  return noun.charAt(0).toUpperCase() + noun.slice(1)
}

function linesDeletedWith(row: AccountTransactionDto): number {
  return row.movement?.splitLineCount ?? 1
}

export function isCreditRefund(row: AccountTransactionDto): boolean {
  return row.kind === 'CardCreditRefund'
}

export function isRecordedCardPayment(row: AccountTransactionDto): boolean {
  return row.kind === 'CardPartPayment'
}

export function deleteConfirmation(row: AccountTransactionDto): string {
  const question = `Delete this ${recordNoun(rowKind(row))}?`
  if (isCreditRefund(row)) return `${question} The card's credit returns.`
  const lines = linesDeletedWith(row)
  return lines > 1
    ? `${question} It is part of a split, so all ${lines} lines will be deleted. This cannot be undone.`
    : `${question} This cannot be undone.`
}

export function deletedMessage(row: AccountTransactionDto): string {
  const lines = linesDeletedWith(row)
  const kind = rowKind(row)
  return lines > 1 ? `${lines} ${recordNoun(kind)} lines deleted` : `${recordTitle(kind)} deleted`
}

export function isOlderIncomeLine(row: AccountTransactionDto): boolean {
  return row.movement?.incomeId != null && !row.operation
}

function isCardChargeRow(row: AccountTransactionDto): boolean {
  return row.kind === 'CardCharge' || row.kind === 'CardRefund'
}

function isChargeOnPaidStatement(row: AccountTransactionDto): boolean {
  return isCardChargeRow(row) && row.expense != null && isLockedByPaidStatement(row.expense.paymentStatus)
}

export function canMoveToStatement(row: AccountTransactionDto): boolean {
  return isCardChargeRow(row) && !isChargeOnPaidStatement(row)
}

export function transactionsPath(accountId: string, year: number, month: number): string {
  return `/cashflow/accounts/${accountId}?month=${formatMonthInputValue(year, month)}`
}

export function statementPath({ accountId, year, month }: AccountTransactionStatementDto): string {
  return `${transactionsPath(accountId, year, month)}&tab=statements`
}

export function chargePath(accountId: string, year: number, month: number, chargeId: string): string {
  return `${transactionsPath(accountId, year, month)}&charge=${chargeId}`
}

function isOnPotsScreen(operation: AccountTransactionOperationDto, screenAccountId: string): boolean {
  return operation.potsAccountId.toLowerCase() === screenAccountId.toLowerCase()
}

export function operationPath(operation: AccountTransactionOperationDto, screenAccountId: string, allTransactionsMonth: string | null = null): string {
  const staysOnScreen = operation.incomeId != null || isOnPotsScreen(operation, screenAccountId)
  if (allTransactionsMonth !== null && staysOnScreen)
    return `/cashflow/accounts/${screenAccountId}?month=${allTransactionsMonth}&tab=all&operation=${operation.operationId}`
  const month = formatMonthInputValue(operation.year, operation.month)
  return operation.incomeId != null && !isOnPotsScreen(operation, screenAccountId)
    ? `/cashflow/accounts/${screenAccountId}?month=${month}&operation=${operation.operationId}`
    : `/cashflow/accounts/${operation.potsAccountId}?month=${month}&tab=transactions&operation=${operation.operationId}`
}

export const BLANK_OPERATION_DESCRIPTION = 'Deposit from an income'

export type PotOperationNoun = 'deposit' | 'withdrawal'

const STATEMENT_PAYMENT_DELETE_REASON = 'Unmark the statement to remove this payment.'
const INACTIVE_ACCOUNT_REASON = 'This account is inactive, so its rows cannot be changed.'
const INCOME_LINE_EDIT_REASON = 'Edit from the income.'
const CREDIT_REFUND_EDIT_REASON = 'A credit refund cannot be edited. Delete it and refund the credit again.'
const PAID_STATEMENT_REASON = 'Its card statement is paid. Unmark the statement to change it.'
const PAID_STATEMENT_DELETE_REASON = 'Its card statement is paid. Unmark the statement to delete it.'
const READ_ONLY_REASON = 'This row cannot be changed here.'
const INCOME_DEPOSIT_DELETE_REASON = 'Delete the income to remove this deposit.'
const OTHER_SCREEN_OPERATION_DELETE_REASON = 'Delete it from the pots account.'

function operationDeleteBlockedReason(operation: AccountTransactionOperationDto, screenAccountId: string): string | undefined {
  if (operation.incomeId != null) return INCOME_DEPOSIT_DELETE_REASON
  return isOnPotsScreen(operation, screenAccountId) ? undefined : OTHER_SCREEN_OPERATION_DELETE_REASON
}

const WITHDRAWAL_OPERATION_KIND = 'Withdrawal'

export function operationNoun({ kind }: AccountTransactionOperationDto): PotOperationNoun {
  return kind === WITHDRAWAL_OPERATION_KIND ? 'withdrawal' : 'deposit'
}

export function rowKey(row: AccountTransactionDto): string {
  return `${row.kind}-${row.id}`
}

export function operationDeleteConfirmation(noun: PotOperationNoun): string {
  return `Delete this ${noun}? Its pot lines and any bank expenses are deleted with it. This cannot be undone.`
}

const OPERATION_TITLES: Record<PotOperationNoun, string> = { deposit: 'Deposit', withdrawal: 'Withdrawal' }

export function operationDeletedMessage(noun: PotOperationNoun): string {
  return `${OPERATION_TITLES[noun]} deleted`
}

export function shownDescription(row: AccountTransactionDto): string | null {
  return row.description || (row.operation ? BLANK_OPERATION_DESCRIPTION : null)
}

export function transactionRowName(row: AccountTransactionDto): string {
  const kind = row.operation ? operationNoun(row.operation) : recordNoun(rowKind(row))
  const description = shownDescription(row)
  const pot = row.kind === 'PotTransaction' ? row.counterpart : null
  return [description ? `${kind} ${description}` : kind, pot, formatShortDateUtc(row.date)].filter(Boolean).join(', ')
}

export type RowEdit =
  | { kind: 'record' }
  | { kind: 'statement'; statement: AccountTransactionStatementDto }
  | { kind: 'operation'; operation: AccountTransactionOperationDto; accountId: string }
  | { kind: 'blocked'; reason: string }

export function rowEdit(row: AccountTransactionDto, accountId: string | null, accountIsActive: boolean): RowEdit {
  if (row.statement) return { kind: 'statement', statement: row.statement }
  if (!accountIsActive) return { kind: 'blocked', reason: INACTIVE_ACCOUNT_REASON }
  if (row.operation && accountId) return { kind: 'operation', operation: row.operation, accountId }
  if (row.canEdit) return { kind: 'record' }
  if (isOlderIncomeLine(row)) return { kind: 'blocked', reason: INCOME_LINE_EDIT_REASON }
  if (isCreditRefund(row)) return { kind: 'blocked', reason: CREDIT_REFUND_EDIT_REASON }
  return { kind: 'blocked', reason: readOnlyReason(row, accountId) }
}

const ROUTED_KINDS: readonly string[] = ['RoundUp', 'Cashback']

const isRoutedRow = (row: AccountTransactionDto) => ROUTED_KINDS.includes(row.kind)

function routedRowReason({ counterpart }: AccountTransactionDto): string {
  return counterpart ? `Change it on the expense in ${counterpart}'s transactions.` : 'Change it on the expense.'
}

function readOnlyReason(row: AccountTransactionDto, accountId: string | null): string {
  if (isRoutedRow(row)) return routedRowReason(row)
  const { expense } = row
  if (!isCardChargeRow(row) || !expense) return READ_ONLY_REASON
  if (expense.creditCardId && accountId && expense.creditCardId.toLowerCase() !== accountId.toLowerCase()) {
    const card = expense.creditCardName ?? 'card'
    return `Its ${card} statement is paid. Unmark it on the ${card} account to change it.`
  }
  return PAID_STATEMENT_REASON
}

export function rowDeleteBlockedReason(row: AccountTransactionDto, accountId: string | null, accountIsActive: boolean): string | undefined {
  if (row.statement) return STATEMENT_PAYMENT_DELETE_REASON
  if (!accountIsActive) return INACTIVE_ACCOUNT_REASON
  if (row.operation && accountId) return operationDeleteBlockedReason(row.operation, accountId)
  if (row.canEdit && isChargeOnPaidStatement(row)) return PAID_STATEMENT_DELETE_REASON
  if (row.canEdit || isCreditRefund(row)) return undefined
  return isOlderIncomeLine(row) ? INCOME_DEPOSIT_DELETE_REASON : readOnlyReason(row, accountId)
}

interface MonthRowEdit {
  path?: string
  blockedReason?: string
}

export function monthRowEdit({ accountId, accountIsActive, transaction: row }: MonthTransactionDto, month: string): MonthRowEdit {
  const edit = rowEdit(row, accountId, accountIsActive)
  switch (edit.kind) {
    case 'statement':
      return { path: statementPath(edit.statement) }
    case 'operation':
      return { path: operationPath(edit.operation, edit.accountId) }
    case 'record':
      return {
        path: accountId
          ? `/cashflow/accounts/${accountId}?month=${month}&tab=transactions&edit=${rowKey(row)}`
          : `/cashflow/accounts?month=${month}&tab=income&edit=${row.id}`,
      }
    default:
      return { blockedReason: edit.reason }
  }
}
