import { useEffect, useMemo, useRef } from 'react'
import { Button, Table, TableBody, TableHeader, TableRow } from '@fluentui/react-components'
import { AddRegular } from '@fluentui/react-icons'
import type { TransactionDto } from '../api/types'
import ActionErrorAlert from './ActionErrorAlert'
import BalanceTransactionForm from './BalanceTransactionForm'
import ConfirmDeleteDialog from './ConfirmDeleteDialog'
import DiscardChangesDialog from './DiscardChangesDialog'
import EmptyState from './EmptyState'
import ErrorState from './ErrorState'
import LoadingState from './LoadingState'
import MissingValue from './MissingValue'
import ActionsColumnHeader from './grid/ActionsColumnHeader'
import DataTableCell from './grid/DataTableCell'
import RowActionsCell from './grid/RowActionsCell'
import SortableColumnHeader from './grid/SortableColumnHeader'
import { rowDeleteState, type RowDeleteState } from './grid/rowDeleteState'
import { useBalanceTransactions } from '../hooks/useBalanceTransactions'
import { useDiscardPrompt } from '../hooks/useDiscardPrompt'
import { usePendingDelete } from '../hooks/usePendingDelete'
import { useRowFocusRecovery } from '../hooks/useRowFocusRecovery'
import { DATE_DESC_SORT, useSortableRows, type SortAccessor } from '../hooks/useSortableRows'
import { isFocusLost } from '../utils/focus'
import { formatN2, formatShortDateUtc, formatSignedN2, inCurrency } from '../utils/formatters'
import { orMissing } from '../utils/orMissing'
import { BALANCE_TRANSACTION_COPY, deleteMessage, type BalanceTransactionType } from '../utils/balanceTransactions'
import './BalanceTransactionsTab.css'

const NUMERIC = 'data-table__col--numeric balance-transactions-tab__numeric'
const NOT_FOR_A_DEPOSIT = 'Not applicable for a deposit'

function typeOf(transaction: TransactionDto): BalanceTransactionType {
  return transaction.type as BalanceTransactionType
}

function feesOrWithheld(transaction: TransactionDto): number {
  return typeOf(transaction) === 'Deposit' ? transaction.fees : transaction.withheld
}

function sortAccessors(netGains: Map<string, number>): Record<string, SortAccessor<TransactionDto>> {
  return {
    date: (t) => new Date(t.date),
    type: (t) => t.type,
    amount: (t) => t.amount ?? 0,
    feesOrWithheld,
    balanceBefore: (t) => t.balanceBefore,
    realisedGain: (t) => t.realisedGain,
    netOfIr: (t) => netGains.get(t.id),
  }
}

function rowName(transaction: TransactionDto): string {
  return `${BALANCE_TRANSACTION_COPY.noun[typeOf(transaction)]} ${formatShortDateUtc(transaction.date)} ${orMissing(transaction.amount, formatN2)}`
}

interface RowProps {
  transaction: TransactionDto
  netGain: number | undefined
  currency: string
  deleteState: RowDeleteState
  onEdit: (transaction: TransactionDto) => void
  onDelete: (transaction: TransactionDto) => void
}

function BalanceTransactionRow({ transaction, netGain, currency, deleteState, onEdit, onDelete }: RowProps) {
  const labelOf = (label: string) => inCurrency(label, currency)
  const isDeposit = typeOf(transaction) === 'Deposit'
  const depositDash = <MissingValue label={NOT_FOR_A_DEPOSIT} />
  return (
    <TableRow>
      <DataTableCell label="Date">{formatShortDateUtc(transaction.date)}</DataTableCell>
      <DataTableCell label="Type">{transaction.type}</DataTableCell>
      <DataTableCell label={labelOf('Amount')} className={NUMERIC}>
        {orMissing(transaction.amount, formatN2)}
      </DataTableCell>
      <DataTableCell label={labelOf('Fees / IR withheld')} className={NUMERIC}>
        {formatN2(feesOrWithheld(transaction))}
      </DataTableCell>
      <DataTableCell label={labelOf('Balance before')} className={NUMERIC}>
        {isDeposit ? depositDash : orMissing(transaction.balanceBefore, formatN2)}
      </DataTableCell>
      <DataTableCell label={labelOf('Realised gain')} className={NUMERIC}>
        {isDeposit ? depositDash : orMissing(transaction.realisedGain, formatSignedN2)}
      </DataTableCell>
      <DataTableCell label={labelOf('Net of IR')} className={NUMERIC}>
        {isDeposit ? depositDash : orMissing(netGain, formatSignedN2)}
      </DataTableCell>
      <RowActionsCell
        itemName={rowName(transaction)}
        {...deleteState}
        onEdit={() => onEdit(transaction)}
        onDelete={() => onDelete(transaction)}
      />
    </TableRow>
  )
}

export default function BalanceTransactionsTab() {
  const balance = useBalanceTransactions()
  const { transactions, netGainByTransactionId, currency, isLoading, error, retry, isFormVisible, isDirty } = balance

  const accessors = useMemo(() => sortAccessors(netGainByTransactionId), [netGainByTransactionId])
  const { sortedRows, sortState, requestSort } = useSortableRows(transactions, accessors, DATE_DESC_SORT)
  const discardPrompt = useDiscardPrompt(isDirty)
  const deletion = usePendingDelete((row: TransactionDto) => balance.deleteTransaction(row.id))
  const regionRef = useRef<HTMLDivElement | null>(null)
  const newButtonRef = useRef<HTMLButtonElement | null>(null)
  const recordRowFocus = useRowFocusRecovery(regionRef, newButtonRef, isLoading)
  const wasFormVisible = useRef(isFormVisible)
  const labelOf = (label: string) => inCurrency(label, currency)

  useEffect(() => {
    const formJustClosed = wasFormVisible.current && !isFormVisible
    wasFormVisible.current = isFormVisible
    if (formJustClosed && isFocusLost()) {
      newButtonRef.current?.focus()
    }
  }, [isFormVisible])

  if (isLoading) {
    return <LoadingState />
  }

  if (error) {
    return <ErrorState message={error} onRetry={retry} />
  }

  const openNewForm = () => discardPrompt.confirmDiscard(balance.showNewForm)
  const openEditForm = (transaction: TransactionDto) => discardPrompt.confirmDiscard(() => balance.showEditForm(transaction))
  const requestDelete = (transaction: TransactionDto) =>
    transaction.id === balance.editingId ? discardPrompt.confirmDiscard(() => deletion.request(transaction)) : deletion.request(transaction)
  const columns = [
    { key: 'date', label: 'Date' },
    { key: 'type', label: 'Type' },
    { key: 'amount', label: labelOf('Amount'), numeric: true },
    { key: 'feesOrWithheld', label: labelOf('Fees / IR withheld'), numeric: true },
    { key: 'balanceBefore', label: labelOf('Balance before'), numeric: true },
    { key: 'realisedGain', label: labelOf('Realised gain'), numeric: true },
    { key: 'netOfIr', label: labelOf('Net of IR'), numeric: true },
  ]

  return (
    <div className="balance-transactions-tab">
      <div className="balance-transactions-tab__toolbar">
        <Button ref={newButtonRef} appearance="primary" icon={<AddRegular />} onClick={openNewForm}>
          New transaction
        </Button>
      </div>

      {isFormVisible && <BalanceTransactionForm {...balance} onCancel={() => discardPrompt.confirmDiscard(balance.cancelForm)} />}

      {transactions.length === 0 ? (
        <div className="balance-transactions-tab__empty">
          <EmptyState>{BALANCE_TRANSACTION_COPY.emptyText}</EmptyState>
        </div>
      ) : (
        <div ref={regionRef} className="balance-transactions-tab__table-wrapper" onFocus={recordRowFocus}>
          <Table className="data-table data-table--fit-content" aria-label="Deposits and withdrawals">
            <TableHeader>
              <TableRow>
                {columns.map((column) => (
                  <SortableColumnHeader
                    key={column.key}
                    label={column.label}
                    columnKey={column.key}
                    numeric={column.numeric}
                    sortDirection={sortState?.columnKey === column.key ? sortState.direction : undefined}
                    onSort={requestSort}
                  />
                ))}
                <ActionsColumnHeader />
              </TableRow>
            </TableHeader>
            <TableBody>
              {sortedRows.map((transaction) => (
                <BalanceTransactionRow
                  key={transaction.id}
                  transaction={transaction}
                  netGain={netGainByTransactionId.get(transaction.id)}
                  currency={currency}
                  deleteState={rowDeleteState(balance.deletingId, transaction.id)}
                  onEdit={openEditForm}
                  onDelete={requestDelete}
                />
              ))}
            </TableBody>
          </Table>
        </div>
      )}

      <ActionErrorAlert message={balance.deleteError} className="balance-transactions-tab__delete-error" />

      {deletion.pendingRow && (
        <ConfirmDeleteDialog
          entityLabel={BALANCE_TRANSACTION_COPY.noun[typeOf(deletion.pendingRow)]}
          message={deleteMessage(typeOf(deletion.pendingRow))}
          onConfirm={deletion.confirm}
          onCancel={deletion.cancel}
        />
      )}

      <DiscardChangesDialog
        open={discardPrompt.isPromptOpen}
        onKeepEditing={discardPrompt.keepEditing}
        onDiscard={discardPrompt.discard}
      />
    </div>
  )
}
