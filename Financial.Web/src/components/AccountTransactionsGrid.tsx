import { useEffect, useRef, type ReactNode } from 'react'
import {
  Badge,
  Button,
  makeStyles,
  Skeleton,
  SkeletonItem,
  Table,
  TableBody,
  TableCell,
  TableHeader,
  TableRow,
  tokens,
  Tooltip,
} from '@fluentui/react-components'
import { CalendarArrowRightRegular } from '@fluentui/react-icons'
import type { AccountTransactionDto, AccountTransactionOperationDto } from '../api/types'
import { NO_FILTER_MATCH_MESSAGE, useColumnFilters } from '../hooks/useColumnFilters'
import type { ShowLinkedRow } from '../hooks/useAccountScreen'
import { DATE_DESC_SORT, useSortableRows, type SortAccessor } from '../hooks/useSortableRows'
import { formatAmount, formatCurrency, formatDayMonthYearUtc, formatN2, formatShortDateUtc, formatSignedN2 } from '../utils/formatters'
import ClearFiltersToolbar from './grid/ClearFiltersToolbar'
import { focusFilterTrigger } from './grid/columnFilterText'
import ColumnHeaderFilter, { type ColumnFilterKind } from './grid/ColumnHeaderFilter'
import DataTableCell from './grid/DataTableCell'
import FilteredRowsNotice from './grid/FilteredRowsNotice'
import RowActionsCell from './grid/RowActionsCell'
import SortableColumnHeader from './grid/SortableColumnHeader'
import TruncatedText from './TruncatedText'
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

interface TransactionColumn {
  key: string
  header: string
  numeric?: boolean
  accessor: SortAccessor<AccountTransactionDto>
  render: (row: AccountTransactionDto) => ReactNode
  filter?: ColumnFilterKind
}

const DATE_COLUMN: TransactionColumn = { key: 'date', header: 'Date', accessor: (row) => row.date, render: (row) => formatShortDateUtc(row.date) }

const useOfferDescriptionStyles = makeStyles({
  cell: {
    display: 'flex',
    flexWrap: 'wrap',
    alignItems: 'center',
    columnGap: tokens.spacingHorizontalS,
    rowGap: tokens.spacingVerticalXXS,
    minWidth: 0,
  },
  text: { minWidth: 0 },
  badge: { maxWidth: '100%', height: 'auto', whiteSpace: 'normal' },
})

function DescriptionWithOffer({ text, offerEndDate }: { text: string | null | undefined; offerEndDate: string }) {
  const styles = useOfferDescriptionStyles()
  return (
    <span className={styles.cell}>
      <TruncatedText text={text} className={styles.text} />
      <Badge appearance="outline" color="informative" className={styles.badge}>
        0% until {formatDayMonthYearUtc(offerEndDate)}
      </Badge>
    </span>
  )
}

const DESCRIPTION_COLUMN: TransactionColumn = {
  key: 'description',
  header: 'Description',
  accessor: shownDescription,
  render: (row) =>
    row.expense?.offerEndDate ? (
      <DescriptionWithOffer text={shownDescription(row)} offerEndDate={row.expense.offerEndDate} />
    ) : (
      <TruncatedText text={shownDescription(row)} />
    ),
  filter: 'text',
}

const COUNTERPART_COLUMN: TransactionColumn = {
  key: 'counterpart',
  header: 'Counterpart',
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
    accessor: (row) => row.categoryName,
    render: (row) => <TruncatedText text={row.categoryName} />,
    filter: 'values',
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
    { key: 'paidBy', header: 'Paid by', accessor: paidByOf, render: (row) => <TruncatedText text={paidByOf(row)} /> },
    {
      ...AMOUNT_COLUMN,
      accessor: (row) => Math.abs(row.amount),
      render: (row) => formatAmount(Math.abs(row.amount), row.currency),
    },
    ...(showsConverted ? [CONVERTED_COLUMN] : []),
    { key: 'note', header: 'Note', accessor: (row) => row.settlement?.note || null, render: (row) => <TruncatedText text={row.settlement?.note} /> },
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

function actionColumnClass(hasMove: boolean): string {
  return hasMove ? 'data-table__col--action data-table__col--action-triple' : 'data-table__col--action'
}

type AccountTransactionsGridProps = ColumnSelection & {
  accountId: string
  transactions: AccountTransactionDto[]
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
  onOpenStatement: (path: string) => void
  onOpenOperation: (operation: AccountTransactionOperationDto, button: HTMLButtonElement) => void
  onDeleteOperation: (operation: AccountTransactionOperationDto, noun: PotOperationNoun) => void
}

export default function AccountTransactionsGrid({
  accountId,
  transactions,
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
  onOpenStatement,
  onOpenOperation,
  onDeleteOperation,
  ...columnSelection
}: AccountTransactionsGridProps) {
  const columns = columnsOf(columnSelection)
  const columnCount = columns.length + 1
  const accessors = Object.fromEntries(columns.map((column) => [column.key, column.accessor]))
  const accessorsOf = (kind: ColumnFilterKind) =>
    Object.fromEntries(columns.filter((column) => column.filter === kind).map((column) => [column.key, filterTextOf(column.accessor)]))
  const filters = useColumnFilters(transactions, accessorsOf('values'), undefined, accessorsOf('text'))
  const { filteredRows, isFiltered, clearFilters, filterSummary } = filters
  const { sortedRows, sortState, requestSort } = useSortableRows(filteredRows, accessors, DATE_DESC_SORT)
  const tableRef = useRef<HTMLTableElement>(null)
  const highlightedRowRef = useRef<HTMLTableRowElement | null>(null)
  const shownChargeIdRef = useRef<string | null>(null)

  useEffect(() => {
    if (!showLinkedRow || highlightedChargeId === shownChargeIdRef.current || !highlightedRowRef.current) return
    shownChargeIdRef.current = highlightedChargeId
    showLinkedRow(highlightedRowRef.current)
  }, [sortedRows, isLoading, highlightedChargeId, showLinkedRow])

  const clearAllFilters = () => {
    clearFilters()
    focusFilterTrigger(tableRef.current, DESCRIPTION_COLUMN.header)
  }
  const headerOf = (column: TransactionColumn) => (column.key === 'date' ? dateHeader : column.header)
  const actionClassName = actionColumnClass(onMove !== undefined)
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
  const renderActions = (row: AccountTransactionDto) => {
    const name = transactionRowName(row)
    const edit = rowEdit(row, accountId, accountIsActive)
    const deleteBlockedReason = rowDeleteBlockedReason(row, accountId, accountIsActive)
    return (
      <RowActionsCell
        className={actionClassName}
        itemName={name}
        editDisabled={(edit.kind === 'record' || edit.kind === 'operation') && isEditDisabled?.(row)}
        editBlockedReason={edit.kind === 'blocked' ? edit.reason : undefined}
        deleteBlockedReason={deleteBlockedReason}
        onEdit={editHandler(edit, row)}
        onDelete={deleteHandler(row)}
      >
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
      <FilteredRowsNotice {...filterSummary} tableRef={tableRef} />
      <ClearFiltersToolbar isFiltered={isFiltered} onClearFilters={clearAllFilters} rowCount={filterSummary} />
      <div className="account-screen__grid-scroll">
        <Table ref={tableRef} tabIndex={-1} className="data-table" aria-label="Transactions">
          <TableHeader>
            <TableRow>
              {columns.map((column) => (
                <SortableColumnHeader
                  key={column.key}
                  label={headerOf(column)}
                  columnKey={column.key}
                  numeric={column.numeric}
                  sortDirection={sortState?.columnKey === column.key ? sortState.direction : undefined}
                  onSort={requestSort}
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
            ) : sortedRows.length === 0 ? (
              <TableRow>
                <TableCell className="data-table__cell--message" colSpan={columnCount}>
                  {transactions.length === 0 ? emptyMessage : NO_FILTER_MATCH_MESSAGE}
                </TableCell>
              </TableRow>
            ) : (
              sortedRows.map((row) => {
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
                        className={column.numeric ? 'data-table__col--numeric' : undefined}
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
      </div>
    </div>
  )
}
