import { useRef, type ReactNode } from 'react'
import { useNavigate } from 'react-router-dom'
import { apiClient } from '../api/financialApiClient'
import { useAccountRowDelete } from '../hooks/useAccountRowDelete'
import { useConfirmedDelete } from '../hooks/useConfirmedDelete'
import { useFocusReloadedContent } from '../hooks/useFocusReloadedContent'
import { useRowFocusRecovery } from '../hooks/useRowFocusRecovery'
import { useSuccessToast } from '../hooks/useSuccessToast'
import {
  Badge,
  Skeleton,
  SkeletonItem,
  Table,
  TableBody,
  TableCell,
  TableHeader,
  TableRow,
  makeStyles,
  tokens,
} from '@fluentui/react-components'
import type { MonthTransactionDto } from '../api/types'
import { NO_FILTER_MATCH_MESSAGE, useColumnFilters } from '../hooks/useColumnFilters'
import { useColumnFilterAddress } from '../hooks/useColumnFilterAddress'
import { DATE_DESC_SORT, useSortableRows, type SortAccessor } from '../hooks/useSortableRows'
import { deleteFailedMessage, formatLongMonthYear, formatMonthInputValue, formatN2, formatShortDateUtc, formatSignedN2 } from '../utils/formatters'
import { monthTransactionTotals } from '../utils/monthTransactionTotals'
import ConfirmDeleteDialog from './ConfirmDeleteDialog'
import ErrorState from './ErrorState'
import ActionsColumnHeader from './grid/ActionsColumnHeader'
import { useActionsColumnCount } from '../hooks/useActionsColumnCount'
import ClearFiltersToolbar from './grid/ClearFiltersToolbar'
import { focusFilterTrigger } from './grid/columnFilterText'
import ColumnHeaderFilter, { type ColumnFilterKind } from './grid/ColumnHeaderFilter'
import DataTableCell from './grid/DataTableCell'
import FilteredRowsNotice from './grid/FilteredRowsNotice'
import RowActionsCell from './grid/RowActionsCell'
import SortableColumnHeader from './grid/SortableColumnHeader'
import TruncatedText from './TruncatedText'
import ChargeDescription from './ChargeDescription'
import SettlementEntryDescription from './SettlementEntryDescription'
import {
  deleteConfirmation,
  deletedMessage,
  rowKindLabel,
  monthRowEdit,
  operationDeleteConfirmation,
  operationDeletedMessage,
  operationNoun,
  recordNoun,
  rowDeleteBlockedReason,
  shownDescription,
  transactionRowName,
  type PotOperationNoun,
} from './accountActions'

const useStyles = makeStyles({
  account: {
    display: 'inline-flex',
    alignItems: 'center',
    flexWrap: 'wrap',
    maxWidth: '100%',
    gap: tokens.spacingHorizontalS,
  },
})

interface Column {
  key: string
  header: string
  numeric?: boolean
  className?: string
  accessor: SortAccessor<MonthTransactionDto>
}

const NO_BANK = 'No bank'

const accountName = (row: MonthTransactionDto) => row.accountName ?? NO_BANK
const typeLabel = (row: MonthTransactionDto) => rowKindLabel(row.transaction)
const categoryPath = (row: MonthTransactionDto) => row.transaction.categoryPath

const CATEGORY_HEADER = 'Category'

const COLUMNS: Column[] = [
  { key: 'date', header: 'Date', accessor: (row) => row.transaction.date },
  { key: 'account', header: 'Account', className: 'data-table__col--text-short', accessor: accountName },
  { key: 'kind', header: 'Type', accessor: typeLabel },
  { key: 'description', header: 'Description', className: 'data-table__col--text', accessor: (row) => row.transaction.description },
  { key: 'category', header: CATEGORY_HEADER, className: 'data-table__col--text-long', accessor: categoryPath },
  { key: 'amount', header: 'Amount', numeric: true, accessor: (row) => row.transaction.amount },
]

const SORT_ACCESSORS = Object.fromEntries(COLUMNS.map((column) => [column.key, column.accessor]))

const FILTER_ACCESSORS = { account: accountName, kind: typeLabel, category: categoryPath }

const TEXT_FILTER_ACCESSORS = { description: (row: MonthTransactionDto) => shownDescription(row.transaction) }

const FILTER_KINDS: Record<string, ColumnFilterKind> = {
  ...Object.fromEntries(Object.keys(FILTER_ACCESSORS).map((key) => [key, 'values'])),
  ...Object.fromEntries(Object.keys(TEXT_FILTER_ACCESSORS).map((key) => [key, 'text'])),
  category: 'categories',
}

const FILTER_KEYS = Object.keys(FILTER_KINDS)

const GRID_LABEL = 'All transactions'

function rowKey(row: MonthTransactionDto): string {
  return `${row.accountId ?? NO_BANK}-${row.transaction.kind}-${row.transaction.id}`
}

const rowName = (row: MonthTransactionDto) =>
  [transactionRowName(row.transaction), accountName(row), categoryPath(row)].filter(Boolean).join(', ')

interface OperationDeleteTarget {
  operationId: string
  noun: PotOperationNoun
}

interface MonthTransactionsGridProps {
  year: number
  month: number
  rows: MonthTransactionDto[]
  isLoading: boolean
  error: string | null
  onRetry: () => void
  onDeleted: () => void
}

export default function MonthTransactionsGrid({ year, month, rows, isLoading, error, onRetry, onDeleted }: MonthTransactionsGridProps) {
  const styles = useStyles()
  const columnCount = COLUMNS.length + useActionsColumnCount()
  const navigate = useNavigate()
  const { showSuccess } = useSuccessToast()
  const gridRef = useRef<HTMLElement>(null)
  useFocusReloadedContent(gridRef, isLoading)
  const tableRef = useRef<HTMLTableElement>(null)
  const recordRowFocus = useRowFocusRecovery(gridRef, tableRef, isLoading)
  const notifyDeleted = (message: string) => {
    showSuccess(message)
    onDeleted()
  }
  const rowDelete = useAccountRowDelete((transaction) => notifyDeleted(deletedMessage(transaction)))
  const operationDelete = useConfirmedDelete<OperationDeleteTarget>(
    ({ operationId }) => apiClient.deletePotOperation(operationId),
    ({ noun }) => deleteFailedMessage(noun),
    ({ noun }) => notifyDeleted(operationDeletedMessage(noun)),
  )
  const isAnyDeleting = rowDelete.isDeleting || operationDelete.isDeleting
  const isDeletingRow = ({ transaction }: MonthTransactionDto) =>
    (rowDelete.isDeleting && rowDelete.row === transaction) ||
    (operationDelete.isDeleting && operationDelete.target?.operationId === transaction.operation?.operationId)
  const filters = useColumnFilters(rows, FILTER_ACCESSORS, useColumnFilterAddress(FILTER_KEYS), TEXT_FILTER_ACCESSORS)
  const { filteredRows, isColumnFiltered, isFiltered, clearFilters, filterSummary } = filters
  const { sortedRows, sortState, requestSort } = useSortableRows(filteredRows, SORT_ACCESSORS, DATE_DESC_SORT)
  const monthValue = formatMonthInputValue(year, month)

  if (error) return <ErrorState message={error} onRetry={onRetry} />

  const clearAllFilters = () => {
    clearFilters()
    focusFilterTrigger(gridRef.current, CATEGORY_HEADER)
  }

  const renderCell = (column: Column, row: MonthTransactionDto): ReactNode => {
    const { transaction } = row
    switch (column.key) {
      case 'date':
        return formatShortDateUtc(transaction.date)
      case 'account':
        if (row.accountId == null) return NO_BANK
        return (
          <span className={styles.account}>
            <TruncatedText text={row.accountName} to={`/cashflow/accounts/${row.accountId}?month=${monthValue}&tab=transactions`} />
            {!row.accountIsActive && (
              <Badge appearance="outline" color="informative">
                Inactive
              </Badge>
            )}
          </span>
        )
      case 'kind':
        return typeLabel(row)
      case 'description':
        return transaction.kind === 'SettlementEntry'
          ? <SettlementEntryDescription text={shownDescription(transaction)} date={transaction.date} />
          : <ChargeDescription text={shownDescription(transaction)} expense={transaction.expense} />
      case 'category':
        return <TruncatedText text={transaction.categoryPath} />
      default:
        return `${formatSignedN2(transaction.amount)} ${transaction.currency ?? ''}`.trimEnd()
    }
  }

  const requestDelete = (row: MonthTransactionDto) => {
    const { operation } = row.transaction
    if (operation) operationDelete.request({ operationId: operation.operationId, noun: operationNoun(operation) })
    else rowDelete.requestDelete(row.transaction)
  }

  const renderActions = (row: MonthTransactionDto) => {
    const { path, blockedReason: editBlockedReason } = monthRowEdit(row, monthValue)
    const deleteBlockedReason = rowDeleteBlockedReason(row.transaction, row.accountId, row.accountIsActive)
    const isDeleting = isDeletingRow(row)
    return (
      <RowActionsCell
        itemName={rowName(row)}
        editBlockedReason={editBlockedReason}
        deleteBlockedReason={deleteBlockedReason}
        isDeleting={isDeleting}
        isOtherDeleting={isAnyDeleting && !isDeleting}
        onEdit={path ? () => navigate(path) : undefined}
        onDelete={() => requestDelete(row)}
      />
    )
  }

  const renderMessage = (message: string) => (
    <TableRow>
      <TableCell className="data-table__cell--message" colSpan={columnCount}>
        {message}
      </TableCell>
    </TableRow>
  )

  const renderBody = () => {
    if (isLoading) {
      return (
        <TableRow>
          <TableCell colSpan={columnCount}>
            <Skeleton aria-label="Loading transactions">
              <SkeletonItem />
              <SkeletonItem />
              <SkeletonItem />
            </Skeleton>
          </TableCell>
        </TableRow>
      )
    }
    if (rows.length === 0) return renderMessage(`No transactions in ${formatLongMonthYear(year, month)}.`)
    if (sortedRows.length === 0) return renderMessage(NO_FILTER_MATCH_MESSAGE)
    return sortedRows.map((row) => (
      <TableRow key={rowKey(row)}>
        {COLUMNS.map((column) => (
          <DataTableCell key={column.key} label={column.header} className={column.numeric ? 'data-table__col--numeric' : column.className}>
            {renderCell(column, row)}
          </DataTableCell>
        ))}
        {renderActions(row)}
      </TableRow>
    ))
  }

  return (
    <section ref={gridRef} className="monthly-page__section monthly-page__section--grid" onFocus={recordRowFocus}>
      <FilteredRowsNotice {...filterSummary} tableRef={tableRef} />
      <ClearFiltersToolbar isFiltered={isFiltered} onClearFilters={clearAllFilters} />
      <div className="monthly-page__table-scroll">
        <Table ref={tableRef} tabIndex={-1} className="data-table data-table--shared-text" aria-label={GRID_LABEL}>
          <TableHeader>
            <TableRow>
              {COLUMNS.map((column) => (
                <SortableColumnHeader
                  key={column.key}
                  label={column.header}
                  columnKey={column.key}
                  numeric={column.numeric}
                  className={column.className}
                  sortDirection={sortState?.columnKey === column.key ? sortState.direction : undefined}
                  onSort={requestSort}
                >
                  <ColumnHeaderFilter columnKey={column.key} label={column.header} kind={FILTER_KINDS[column.key]} filters={filters} />
                </SortableColumnHeader>
              ))}
              <ActionsColumnHeader />
            </TableRow>
          </TableHeader>
          <TableBody>{renderBody()}</TableBody>
        </Table>
      </div>
      {!isLoading && sortedRows.length > 0 && (
        <MonthTransactionsFooter
          rows={sortedRows}
          allRowCount={rows.length}
          isFiltered={isFiltered}
          showsSpend={isColumnFiltered('category')}
        />
      )}
      <ConfirmDeleteDialog
        open={rowDelete.isOpen}
        entityLabel={recordNoun(rowDelete.row?.kind ?? '')}
        message={rowDelete.row ? deleteConfirmation(rowDelete.row) : ''}
        isBusy={rowDelete.isDeleting}
        error={rowDelete.error}
        onConfirm={rowDelete.confirm}
        onCancel={rowDelete.cancel}
      />
      <ConfirmDeleteDialog
        open={operationDelete.isOpen}
        entityLabel={operationDelete.target?.noun ?? ''}
        message={operationDelete.target ? operationDeleteConfirmation(operationDelete.target.noun) : ''}
        isBusy={operationDelete.isDeleting}
        error={operationDelete.error}
        onConfirm={operationDelete.confirm}
        onCancel={operationDelete.cancel}
      />
    </section>
  )
}

interface MonthTransactionsFooterProps {
  rows: MonthTransactionDto[]
  allRowCount: number
  isFiltered: boolean
  showsSpend: boolean
}

function MonthTransactionsFooter({ rows, allRowCount, isFiltered, showsSpend }: MonthTransactionsFooterProps) {
  const totals = monthTransactionTotals(rows)
  return (
    <p className="monthly-page__section-total" role="group" aria-label={`Totals for ${GRID_LABEL}`}>
      <strong>{rows.length}</strong>
      {isFiltered && (
        <>
          {' of '}
          <strong>{allRowCount}</strong>
        </>
      )}
      {allRowCount === 1 ? ' row' : ' rows'}
      {totals.map(({ currency, total }) => (
        <span key={`total-${currency ?? NO_BANK}`}>
          {` · ${currency ? 'Total' : 'Total (no bank)'} `}
          <strong>{formatSignedN2(total)}</strong>{currency && ` ${currency}`}
        </span>
      ))}
      {showsSpend &&
        totals.filter(({ currency }) => currency).map(({ currency, spend }) => (
          <span key={`spend-${currency}`}>
            {' · Spend '}
            <strong>{formatN2(spend)}</strong> {currency}
          </span>
        ))}
    </p>
  )
}
