import { memo, useEffect, useLayoutEffect, useMemo, useRef, type ReactNode, type RefObject } from 'react'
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
import { NO_FILTER_MATCH_MESSAGE, useColumnFilters, type ColumnFilterControls } from '../hooks/useColumnFilters'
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
} from './accountActions'
import ActionsColumnHeader from './grid/ActionsColumnHeader'
import { useActionsColumnCount } from '../hooks/useActionsColumnCount'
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

interface LinkedRowAndLoading {
  highlightedChargeId?: string | null
  showLinkedRow?: ShowLinkedRow | null
  isLoading?: boolean
}

type AccountTransactionsGridProps = TransactionColumnsAndActions &
  LinkedRowAndLoading & {
    transactions: AccountTransactionDto[]
    emptyMessage: string
  }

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
      sortState={sortState}
      onSort={requestSort}
    />
  )
}

type AccountTransactionsTableProps = TransactionColumnsAndActions &
  LinkedRowAndLoading & {
    label: string
    rows: AccountTransactionDto[]
    emptyMessage: string | null
    filters: ColumnFilterControls
    sortState: SortState | null
    onSort?: (columnKey: string) => void
    children?: ReactNode
  }

type RowHandlers = Pick<
  TransactionColumnsAndActions,
  'onEdit' | 'onDelete' | 'onMove' | 'onApplyRefund' | 'onConfirmCharge' | 'onOpenStatement' | 'onOpenOperation' | 'onDeleteOperation'
>

const headerOf = (column: TransactionColumn, dateHeader: string) => (column.key === 'date' ? dateHeader : column.header)

interface TransactionRowProps {
  row: AccountTransactionDto
  columns: TransactionColumn[]
  dateHeader: string
  highlightRef: RefObject<HTMLTableRowElement | null> | null
  accountId: string
  accountIsActive: boolean
  actionClassName: string
  isEditDisabled: boolean
  isMoveDisabled: boolean
  isConfirming: boolean
  isOtherConfirming: boolean
  canMove: boolean
  canConfirm: boolean
  canApplyRefund: boolean
  handlers: RefObject<RowHandlers>
}

// Thousands of rows can be loaded, so a row must not render again while the user types in a form or a filter.
const TransactionRow = memo(function TransactionRow({
  row,
  columns,
  dateHeader,
  highlightRef,
  accountId,
  accountIsActive,
  actionClassName,
  isEditDisabled,
  isMoveDisabled,
  isConfirming,
  isOtherConfirming,
  canMove,
  canConfirm,
  canApplyRefund,
  handlers,
}: TransactionRowProps) {
  const { expense, operation } = row
  const name = transactionRowName(row)
  const edit = rowEdit(row, accountId, accountIsActive)
  const deleteBlockedReason = rowDeleteBlockedReason(row, accountId, accountIsActive)
  const applyRefundBlockedReason = !accountIsActive && row.refund?.status === UNDECIDED_REFUND ? deleteBlockedReason : undefined
  const openEdit = (button: HTMLButtonElement) => {
    if (edit.kind === 'record') handlers.current.onEdit(row, button)
    else if (edit.kind === 'statement') handlers.current.onOpenStatement(statementPath(edit.statement))
    else if (edit.kind === 'operation') handlers.current.onOpenOperation(edit.operation, button)
  }
  const requestDelete = () => {
    if (operation) handlers.current.onDeleteOperation(operation, operationNoun(operation))
    else handlers.current.onDelete(row)
  }

  return (
    <TableRow
      ref={highlightRef ?? undefined}
      aria-current={highlightRef ? 'true' : undefined}
      className={highlightRef ? 'account-screen__row--viewed' : undefined}
    >
      {columns.map((column) => (
        <DataTableCell key={column.key} label={headerOf(column, dateHeader)} className={column.numeric ? 'data-table__col--numeric' : column.className}>
          {column.render(row)}
        </DataTableCell>
      ))}
      <RowActionsCell
        className={actionClassName}
        itemName={name}
        editDisabled={(edit.kind === 'record' || edit.kind === 'operation') && isEditDisabled}
        editBlockedReason={edit.kind === 'blocked' ? edit.reason : isConfirming ? CONFIRM_RUNNING : undefined}
        deleteBlockedReason={deleteBlockedReason}
        onEdit={openEdit}
        onDelete={requestDelete}
      >
        {canConfirm && expense?.isPending && (
          <IconAction
            label={`${isConfirming ? 'Confirming' : 'Confirm'} ${name}`}
            icon={isConfirming ? <Spinner size="tiny" /> : <CheckmarkRegular />}
            blockedReason={isOtherConfirming ? OTHER_CONFIRM_RUNNING : undefined}
            disabledFocusable={isConfirming || isOtherConfirming}
            onClick={() => handlers.current.onConfirmCharge?.(expense.id)}
          />
        )}
        {canApplyRefund && row.refund && (
          <IconAction
            label={`Apply ${name}`}
            icon={<MoneyHandRegular />}
            blockedReason={applyRefundBlockedReason}
            disabled={isMoveDisabled}
            disabledFocusable={!!applyRefundBlockedReason}
            onClick={(event) => handlers.current.onApplyRefund?.(row, event.currentTarget)}
          />
        )}
        {canMove && edit.kind === 'record' && canMoveToStatement(row) && (
          <Tooltip content="Move to a later statement" relationship="inaccessible">
            <Button
              appearance="subtle"
              size="small"
              icon={<CalendarArrowRightRegular />}
              aria-label={`Move ${name} to a later statement`}
              disabled={isMoveDisabled}
              onClick={(event) => handlers.current.onMove?.(row, event.currentTarget)}
            />
          </Tooltip>
        )}
      </RowActionsCell>
    </TableRow>
  )
})

export function AccountTransactionsTable({
  accountId,
  label,
  rows,
  filters,
  sortState,
  onSort,
  children,
  highlightedChargeId = null,
  showLinkedRow = null,
  isLoading = false,
  emptyMessage,
  dateHeader = 'Date',
  isEditDisabled,
  accountIsActive,
  isMoveDisabled = false,
  confirmingChargeId = null,
  onEdit,
  onDelete,
  onMove,
  onApplyRefund,
  onConfirmCharge,
  onOpenStatement,
  onOpenOperation,
  onDeleteOperation,
  ...columnSelection
}: AccountTransactionsTableProps) {
  const rowHandlers: RowHandlers = { onEdit, onDelete, onMove, onApplyRefund, onConfirmCharge, onOpenStatement, onOpenOperation, onDeleteOperation }
  const selectionKey = JSON.stringify(columnSelection)
  // eslint-disable-next-line react-hooks/exhaustive-deps -- selectionKey stands for columnSelection, a new object on every render
  const columns = useMemo(() => columnsOf(columnSelection), [selectionKey])
  const columnCount = columns.length + useActionsColumnCount()
  const { filterSummary } = filters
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
  const handlers = useRef<RowHandlers>(rowHandlers)
  useLayoutEffect(() => {
    handlers.current = rowHandlers
  })
  const canMove = rowHandlers.onMove !== undefined
  const canConfirm = accountIsActive && rowHandlers.onConfirmCharge !== undefined
  const canApplyRefund = rowHandlers.onApplyRefund !== undefined
  const actionClassName = actionColumnClass(canMove, canConfirm || canApplyRefund)

  return (
    <div className="account-screen__grid">
      <FilteredRowsNotice {...filterSummary} tableRef={tableRef} />
      <ClearFiltersToolbar isFiltered={filters.isFiltered} onClearFilters={clearAllFilters} rowCount={filterSummary.isFiltered ? filterSummary : undefined} />
      <div className="account-screen__grid-scroll">
        <Table ref={tableRef} tabIndex={-1} className="data-table data-table--shared-text" aria-label={label}>
          <TableHeader>
            <TableRow>
              {columns.map((column) => (
                <SortableColumnHeader
                  key={column.key}
                  label={headerOf(column, dateHeader)}
                  columnKey={column.key}
                  numeric={column.numeric}
                  className={column.className}
                  sortDirection={sortState?.columnKey === column.key ? sortState.direction : undefined}
                  onSort={onSort}
                >
                  <ColumnHeaderFilter columnKey={column.key} label={headerOf(column, dateHeader)} kind={column.filter} filters={filters} />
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
                const isConfirming = row.expense != null && row.expense.id === confirmingChargeId
                return (
                  <TransactionRow
                    key={rowKey(row)}
                    row={row}
                    columns={columns}
                    dateHeader={dateHeader}
                    highlightRef={row.id === highlightedChargeId ? highlightedRowRef : null}
                    accountId={accountId}
                    accountIsActive={accountIsActive}
                    actionClassName={actionClassName}
                    isEditDisabled={isEditDisabled?.(row) ?? false}
                    isMoveDisabled={isMoveDisabled}
                    isConfirming={isConfirming}
                    isOtherConfirming={confirmingChargeId !== null && !isConfirming}
                    canMove={canMove}
                    canConfirm={canConfirm}
                    canApplyRefund={canApplyRefund}
                    handlers={handlers}
                  />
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
