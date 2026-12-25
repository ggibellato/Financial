import { useEffect, useRef, type ReactNode } from 'react'
import {
  Badge,
  Button,
  Skeleton,
  SkeletonItem,
  Spinner,
  Table,
  TableBody,
  TableCell,
  TableHeader,
  TableRow,
  Tooltip,
  makeStyles,
  mergeClasses,
  tokens,
} from '@fluentui/react-components'
import { CalendarArrowRightRegular, CheckmarkRegular, MoneyHandRegular, WarningRegular } from '@fluentui/react-icons'
import type { AccountTransactionDto, AccountTransactionOperationDto, AccountTransactionRefundDto } from '../api/types'
import { NO_FILTER_MATCH_MESSAGE, useColumnFilters, type ColumnFilterControls, type FilterSummary } from '../hooks/useColumnFilters'
import type { ShowLinkedRow } from '../hooks/useAccountScreen'
import { UNDECIDED_REFUND } from '../hooks/useRefundApplication'
import { DATE_DESC_SORT, useSortableRows, type SortAccessor, type SortState } from '../hooks/useSortableRows'
import { formatAmount, formatCurrency, formatN2, formatShortDateUtc, formatSignedN2 } from '../utils/formatters'
import ClearFiltersToolbar from './grid/ClearFiltersToolbar'
import { focusFilterTrigger } from './grid/columnFilterText'
import ColumnHeaderFilter, { type ColumnFilterKind } from './grid/ColumnHeaderFilter'
import DataTableCell from './grid/DataTableCell'
import FilteredRowsNotice from './grid/FilteredRowsNotice'
import RowActionsCell, { IconAction } from './grid/RowActionsCell'
import SortableColumnHeader from './grid/SortableColumnHeader'
import TruncatedText from './TruncatedText'
import ChargeDescription from './ChargeDescription'
import SettlementEntryDescription from './SettlementEntryDescription'
import { paidByLabel } from '../utils/paidBy'
import {
  canMoveToStatement,
  rowKindLabel,
  operationNoun,
  rowDeleteBlockedReason,
  rowEdit,
  rowKey,
  shownDescription,
  statementPath,
  transactionRowName,
  type PotOperationNoun,
  type RowEdit,
} from './accountActions'
import ActionsColumnHeader from './grid/ActionsColumnHeader'
import MissingValue from './MissingValue'
import { orMissing } from '../utils/orMissing'

const useStyles = makeStyles({
  refund: {
    display: 'flex',
    flexWrap: 'wrap',
    alignItems: 'center',
    columnGap: tokens.spacingHorizontalS,
    rowGap: tokens.spacingVerticalXXS,
    minWidth: 0,
  },
  badge: { maxWidth: '100%', height: 'auto', whiteSpace: 'normal', borderRadius: tokens.borderRadiusMedium },
  check: { color: tokens.colorStatusWarningForeground1 },
})

const REFUND_TO_CHECK = 'Check'

function refundStatusText({ status, notApplied }: AccountTransactionRefundDto, currency: string | null | undefined): string {
  switch (status) {
    case UNDECIDED_REFUND:
      return 'Not decided'
    case 'PartlyApplied':
      return `Partly applied (${formatAmount(notApplied, currency)} not applied)`
    case 'NotApplied':
      return 'Not applied'
    case REFUND_TO_CHECK:
      return 'Check refund'
    default:
      return status
  }
}

function DescriptionCell({ row }: { row: AccountTransactionDto }) {
  const styles = useStyles()
  const { refund, expense, currency } = row
  const description = <ChargeDescription text={shownDescription(row)} expense={expense} />
  if (!refund) return description
  const needsCheck = refund.status === REFUND_TO_CHECK
  return (
    <span className={styles.refund}>
      {description}
      <Badge
        appearance="outline"
        color={needsCheck ? 'warning' : 'informative'}
        icon={needsCheck ? <WarningRegular /> : undefined}
        className={mergeClasses(styles.badge, needsCheck && styles.check)}
      >
        {refundStatusText(refund, currency)}
      </Badge>
    </span>
  )
}

interface TransactionColumn {
  key: string
  header: string
  numeric?: boolean
  className?: string
  accessor: SortAccessor<AccountTransactionDto>
  render: (row: AccountTransactionDto) => ReactNode
  filter?: ColumnFilterKind
}

const DATE_COLUMN: TransactionColumn = { key: 'date', header: 'Date', accessor: (row) => row.date, render: (row) => formatShortDateUtc(row.date) }

const DESCRIPTION_COLUMN: TransactionColumn = {
  key: 'description',
  header: 'Description',
  className: 'data-table__col--text',
  accessor: shownDescription,
  render: (row) => <DescriptionCell row={row} />,
  filter: 'text',
}

const COUNTERPART_COLUMN: TransactionColumn = {
  key: 'counterpart',
  header: 'Counterpart',
  className: 'data-table__col--text-short',
  accessor: (row) => row.counterpart,
  render: (row) => <TruncatedText text={row.counterpart} />,
}

const AMOUNT_COLUMN: TransactionColumn = {
  key: 'amount',
  header: 'Amount',
  numeric: true,
  accessor: (row) => row.amount,
  render: (row) => formatSignedN2(row.amount),
}

const ACCOUNT_COLUMNS: TransactionColumn[] = [
  DATE_COLUMN,
  DESCRIPTION_COLUMN,
  {
    key: 'kind',
    header: 'Type',
    accessor: rowKindLabel,
    render: rowKindLabel,
    filter: 'values',
  },
  {
    key: 'category',
    header: 'Category',
    className: 'data-table__col--text-long',
    accessor: (row) => row.categoryPath,
    render: (row) => <TruncatedText text={row.categoryPath} />,
    filter: 'categories',
  },
  COUNTERPART_COLUMN,
  AMOUNT_COLUMN,
]

const ROUND_UP_COLUMN: TransactionColumn = {
  key: 'roundUp',
  header: 'Round-up',
  numeric: true,
  accessor: (row) => row.roundUp,
  render: (row) => orMissing(row.roundUp, formatSignedN2, 'None'),
}

const CASHBACK_COLUMN: TransactionColumn = {
  key: 'cashback',
  header: 'Cashback',
  numeric: true,
  accessor: (row) => row.cashback,
  render: (row) => orMissing(row.cashback, formatN2, 'None'),
}

const POT_COLUMNS: TransactionColumn[] = [DATE_COLUMN, { ...COUNTERPART_COLUMN, header: 'Pot' }, DESCRIPTION_COLUMN, AMOUNT_COLUMN]

const CONVERTED_COLUMN: TransactionColumn = {
  key: 'converted',
  header: 'Converted',
  numeric: true,
  accessor: (row) => row.settlement?.convertedValue,
  render: ({ settlement }) =>
    settlement?.convertedValue != null && settlement.convertedCurrency
      ? formatCurrency(settlement.convertedValue, settlement.convertedCurrency)
      : <MissingValue />,
}

const SETTLEMENT_DESCRIPTION_COLUMN: TransactionColumn = {
  ...DESCRIPTION_COLUMN,
  render: (row) => <SettlementEntryDescription text={shownDescription(row)} date={row.date} />,
}

function settlementColumns(otherParticipant: string, showsConverted: boolean): TransactionColumn[] {
  const paidByOf = (row: AccountTransactionDto) => paidByLabel(row.settlement?.paidBy, otherParticipant)
  return [
    DATE_COLUMN,
    SETTLEMENT_DESCRIPTION_COLUMN,
    { key: 'paidBy', header: 'Paid by', className: 'data-table__col--text-short', accessor: paidByOf, render: (row) => <TruncatedText text={paidByOf(row)} /> },
    {
      ...AMOUNT_COLUMN,
      accessor: (row) => Math.abs(row.amount),
      render: (row) => formatAmount(Math.abs(row.amount), row.currency),
    },
    ...(showsConverted ? [CONVERTED_COLUMN] : []),
    { key: 'note', header: 'Note', className: 'data-table__col--text', accessor: (row) => row.settlement?.note || null, render: (row) => <TruncatedText text={row.settlement?.note} /> },
  ]
}

type ColumnSelection =
  | { columns?: 'account'; showsRoundUp?: boolean; showsCashback?: boolean }
  | { columns: 'pots' }
  | { columns: 'settlement'; otherParticipant: string; showsConverted: boolean }

function columnsOf(selection: ColumnSelection): TransactionColumn[] {
  if (selection.columns === 'settlement') return settlementColumns(selection.otherParticipant, selection.showsConverted)
  if (selection.columns === 'pots') return POT_COLUMNS
  return [
    ...ACCOUNT_COLUMNS,
    ...(selection.showsRoundUp ? [ROUND_UP_COLUMN] : []),
    ...(selection.showsCashback ? [CASHBACK_COLUMN] : []),
  ]
}

function filterTextOf(accessor: SortAccessor<AccountTransactionDto>) {
  return (row: AccountTransactionDto) => {
    const value = accessor(row)
    return value == null ? null : String(value)
  }
}

const CONFIRM_RUNNING = 'This charge is being confirmed.'
const OTHER_CONFIRM_RUNNING = 'Another charge is being confirmed.'

function actionColumnClass(hasMove: boolean, hasFourthAction: boolean): string {
  if (hasFourthAction) return 'data-table__col--action data-table__col--action-quadruple'
  return hasMove ? 'data-table__col--action data-table__col--action-triple' : 'data-table__col--action'
}

export type TransactionColumnsAndActions = ColumnSelection & {
  accountId: string
  highlightedChargeId?: string | null
  showLinkedRow?: ShowLinkedRow | null
  isLoading?: boolean
  emptyMessage: string
  dateHeader?: string
  isEditDisabled?: (row: AccountTransactionDto) => boolean
  onEdit: (row: AccountTransactionDto, button: HTMLButtonElement) => void
  onDelete: (row: AccountTransactionDto) => void
  accountIsActive: boolean
  onMove?: (row: AccountTransactionDto, button: HTMLButtonElement) => void
  isMoveDisabled?: boolean
  onApplyRefund?: (row: AccountTransactionDto, button: HTMLButtonElement) => void
  onConfirmCharge?: (chargeId: string) => void
  confirmingChargeId?: string | null
  onOpenStatement: (path: string) => void
  onOpenOperation: (operation: AccountTransactionOperationDto, button: HTMLButtonElement) => void
  onDeleteOperation: (operation: AccountTransactionOperationDto, noun: PotOperationNoun) => void
}

type AccountTransactionsGridProps = TransactionColumnsAndActions & { transactions: AccountTransactionDto[] }

export default function AccountTransactionsGrid({ transactions, emptyMessage, ...table }: AccountTransactionsGridProps) {
  const columns = columnsOf(table)
  const accessors = Object.fromEntries(columns.map((column) => [column.key, column.accessor]))
  const accessorsOf = (...kinds: ColumnFilterKind[]) =>
    Object.fromEntries(columns.filter(({ filter }) => filter && kinds.includes(filter)).map((column) => [column.key, filterTextOf(column.accessor)]))
  const filters = useColumnFilters(transactions, accessorsOf('values', 'categories'), undefined, accessorsOf('text'))
  const { sortedRows, sortState, requestSort } = useSortableRows(filters.filteredRows, accessors, DATE_DESC_SORT)

  return (
    <AccountTransactionsTable
      {...table}
      label="Transactions"
      rows={sortedRows}
      emptyMessage={transactions.length === 0 ? emptyMessage : NO_FILTER_MATCH_MESSAGE}
      filters={filters}
      rowCount={filters.filterSummary}
      sortState={sortState}
      onSort={requestSort}
    />
  )
}

type AccountTransactionsTableProps = Omit<TransactionColumnsAndActions, 'emptyMessage'> & ColumnSelection & {
  emptyMessage: string | null
  label: string
  rows: AccountTransactionDto[]
  filters: ColumnFilterControls
  rowCount: FilterSummary
  sortState: SortState | null
  onSort?: (columnKey: string) => void
  children?: ReactNode
}

export function AccountTransactionsTable({
  accountId,
  label,
  rows,
  filters,
  rowCount,
  sortState,
  onSort,
  children,
  highlightedChargeId = null,
  showLinkedRow = null,
  isLoading = false,
  emptyMessage,
  dateHeader = 'Date',
  isEditDisabled,
  onEdit,
  onDelete,
  accountIsActive,
  onMove,
  isMoveDisabled = false,
  onApplyRefund,
  onConfirmCharge,
  confirmingChargeId = null,
  onOpenStatement,
  onOpenOperation,
  onDeleteOperation,
  ...columnSelection
}: AccountTransactionsTableProps) {
  const columns = columnsOf(columnSelection)
  const columnCount = columns.length + 1
  const tableRef = useRef<HTMLTableElement>(null)
  const highlightedRowRef = useRef<HTMLTableRowElement | null>(null)
  const shownChargeIdRef = useRef<string | null>(null)

  useEffect(() => {
    if (!showLinkedRow || highlightedChargeId === shownChargeIdRef.current || !highlightedRowRef.current) return
    shownChargeIdRef.current = highlightedChargeId
    showLinkedRow(highlightedRowRef.current)
  }, [rows, isLoading, highlightedChargeId, showLinkedRow])

  const clearAllFilters = () => {
    filters.clearFilters()
    focusFilterTrigger(tableRef.current, DESCRIPTION_COLUMN.header)
  }
  const headerOf = (column: TransactionColumn) => (column.key === 'date' ? dateHeader : column.header)
  const confirmCharge = accountIsActive ? onConfirmCharge : undefined
  const isConfirming = ({ expense }: AccountTransactionDto) => expense != null && expense.id === confirmingChargeId
  const actionClassName = actionColumnClass(onMove !== undefined, confirmCharge !== undefined || onApplyRefund !== undefined)
  const editHandler = (edit: RowEdit, row: AccountTransactionDto): ((button: HTMLButtonElement) => void) | undefined => {
    switch (edit.kind) {
      case 'record':
        return (button) => onEdit(row, button)
      case 'statement':
        return () => onOpenStatement(statementPath(edit.statement))
      case 'operation':
        return (button) => onOpenOperation(edit.operation, button)
      default:
        return undefined
    }
  }
  const deleteHandler = (row: AccountTransactionDto) => {
    const { operation } = row
    return operation ? () => onDeleteOperation(operation, operationNoun(operation)) : () => onDelete(row)
  }
  const renderConfirm = (row: AccountTransactionDto, name: string) => {
    const { expense } = row
    if (!confirmCharge || !expense?.isPending) return null
    const isRunning = isConfirming(row)
    const isOtherConfirming = confirmingChargeId !== null && !isRunning
    return (
      <IconAction
        label={`${isRunning ? 'Confirming' : 'Confirm'} ${name}`}
        icon={isRunning ? <Spinner size="tiny" /> : <CheckmarkRegular />}
        blockedReason={isOtherConfirming ? OTHER_CONFIRM_RUNNING : undefined}
        disabledFocusable={confirmingChargeId !== null}
        onClick={() => confirmCharge(expense.id)}
      />
    )
  }
  const renderActions = (row: AccountTransactionDto) => {
    const name = transactionRowName(row)
    const edit = rowEdit(row, accountId, accountIsActive)
    const deleteBlockedReason = rowDeleteBlockedReason(row, accountId, accountIsActive)
    const applyRefundBlockedReason = !accountIsActive && row.refund?.status === UNDECIDED_REFUND ? deleteBlockedReason : undefined
    return (
      <RowActionsCell
        className={actionClassName}
        itemName={name}
        editDisabled={(edit.kind === 'record' || edit.kind === 'operation') && isEditDisabled?.(row)}
        editBlockedReason={edit.kind === 'blocked' ? edit.reason : isConfirming(row) ? CONFIRM_RUNNING : undefined}
        deleteBlockedReason={deleteBlockedReason}
        onEdit={editHandler(edit, row)}
        onDelete={deleteHandler(row)}
      >
        {renderConfirm(row, name)}
        {onApplyRefund && row.refund && (
          <IconAction
            label={`Apply ${name}`}
            icon={<MoneyHandRegular />}
            blockedReason={applyRefundBlockedReason}
            disabled={isMoveDisabled}
            disabledFocusable={!!applyRefundBlockedReason}
            onClick={(event) => onApplyRefund(row, event.currentTarget)}
          />
        )}
        {onMove && edit.kind === 'record' && canMoveToStatement(row) && (
          <Tooltip content="Move to a later statement" relationship="inaccessible">
            <Button
              appearance="subtle"
              size="small"
              icon={<CalendarArrowRightRegular />}
              aria-label={`Move ${name} to a later statement`}
              disabled={isMoveDisabled}
              onClick={(event) => onMove(row, event.currentTarget)}
            />
          </Tooltip>
        )}
      </RowActionsCell>
    )
  }

  return (
    <div className="account-screen__grid">
      <FilteredRowsNotice {...rowCount} tableRef={tableRef} />
      <ClearFiltersToolbar isFiltered={filters.isFiltered} onClearFilters={clearAllFilters} rowCount={rowCount.isFiltered ? rowCount : undefined} />
      <div className="account-screen__grid-scroll">
        <Table ref={tableRef} tabIndex={-1} className="data-table data-table--shared-text" aria-label={label}>
          <TableHeader>
            <TableRow>
              {columns.map((column) => (
                <SortableColumnHeader
                  key={column.key}
                  label={headerOf(column)}
                  columnKey={column.key}
                  numeric={column.numeric}
                  className={column.className}
                  sortDirection={sortState?.columnKey === column.key ? sortState.direction : undefined}
                  onSort={onSort}
                >
                  <ColumnHeaderFilter columnKey={column.key} label={headerOf(column)} kind={column.filter} filters={filters} />
                </SortableColumnHeader>
              ))}
              <ActionsColumnHeader className={actionClassName} />
            </TableRow>
          </TableHeader>
          <TableBody>
            {isLoading ? (
              <TableRow>
                <TableCell colSpan={columnCount}>
                  <Skeleton aria-label="Loading transactions" className="account-screen__grid-skeleton">
                    <SkeletonItem />
                    <SkeletonItem />
                    <SkeletonItem />
                  </Skeleton>
                </TableCell>
              </TableRow>
            ) : rows.length === 0 ? (
              emptyMessage && (
                <TableRow>
                  <TableCell className="data-table__cell--message" colSpan={columnCount}>
                    {emptyMessage}
                  </TableCell>
                </TableRow>
              )
            ) : (
              rows.map((row) => {
                const isHighlighted = row.id === highlightedChargeId
                return (
                  <TableRow
                    key={rowKey(row)}
                    ref={isHighlighted ? highlightedRowRef : undefined}
                    aria-current={isHighlighted ? 'true' : undefined}
                    className={isHighlighted ? 'account-screen__row--viewed' : undefined}
                  >
                    {columns.map((column) => (
                      <DataTableCell
                        key={column.key}
                        label={headerOf(column)}
                        className={column.numeric ? 'data-table__col--numeric' : column.className}
                      >
                        {column.render(row)}
                      </DataTableCell>
                    ))}
                    {renderActions(row)}
                  </TableRow>
                )
              })
            )}
          </TableBody>
        </Table>
        {children}
      </div>
    </div>
  )
}
