import type { ReactNode } from 'react'
import { Badge, Tooltip } from '@fluentui/react-components'
import {
  CheckmarkCircleRegular,
  CircleRegular,
  ClockRegular,
  ErrorCircleRegular,
  SubtractCircleRegular,
  WarningRegular,
} from '@fluentui/react-icons'
import type { AccountStatementDto } from '../api/types'
import type { SortAccessor } from '../hooks/useSortableRows'
import { DUE_DATE_SOURCE } from '../hooks/useStatementDueDateForm'
import { formatCurrency, formatDayMonthYearUtc, formatLongMonthYear, formatN2, formatPercentN2, formatShortDateUtc } from '../utils/formatters'
import { isSettledStatement, statementStatusText } from '../utils/owedBalance'
import MissingValue from './MissingValue'
import TruncatedText from './TruncatedText'

export interface MinimumPaymentRule {
  percentage: number | null
  lowestAmount: number
}

export interface StatementRowContext {
  isViewed: boolean
  currency: string
  minimumPaymentRule: MinimumPaymentRule | null
  visuallyHiddenClassName: string
  badgeTriggerClassName: string
}

export interface StatementColumn {
  key: string
  header: string
  numeric?: boolean
  accessor: SortAccessor<AccountStatementDto>
  render: (statement: AccountStatementDto, context: StatementRowContext) => ReactNode
}

const DUE_DATE_SOURCE_LABELS: Record<string, string> = {
  [DUE_DATE_SOURCE.calculated]: 'Calculated',
  [DUE_DATE_SOURCE.fromStatement]: 'From statement',
}

const ESTIMATED_MINIMUM_SOURCE = 'Estimated'
const NOT_CLOSED_YET = 'Not closed yet'
const CLOSED_BEFORE_TRACKING = 'Closed before tracking'
const DASH_MEANINGS = {
  notClosedYet: `${NOT_CLOSED_YET}: the statement hasn't closed, so its balance, minimum and required amount aren't known yet.`,
  closedBeforeTracking: `${CLOSED_BEFORE_TRACKING}: this statement was paid or settled before part payments were tracked.`,
}

const STATUS_CELL = 'card-statements__with-badge'

const TRACKED_STATUSES: Record<string, { text: string; icon: ReactNode; className: string }> = {
  Open: { text: 'Open', icon: <ClockRegular />, className: STATUS_CELL },
  NothingDue: { text: 'Nothing due', icon: <SubtractCircleRegular />, className: STATUS_CELL },
  Paid: { text: 'Paid', icon: <CheckmarkCircleRegular />, className: `${STATUS_CELL} card-statements__status--paid` },
  PaidLate: { text: 'Paid late', icon: <WarningRegular />, className: `${STATUS_CELL} card-statements__status--late` },
  Unpaid: { text: 'Unpaid', icon: <CircleRegular />, className: STATUS_CELL },
  Overdue: { text: 'Overdue', icon: <ErrorCircleRegular />, className: `${STATUS_CELL} card-statements__status--overdue` },
}

export function monthOf(statement: AccountStatementDto): string {
  return formatLongMonthYear(statement.year, statement.month)
}

function statusOf(statement: AccountStatementDto): string {
  if (!statement.isPaid) return statementStatusText(statement)
  const paidOn = statement.paidOn ? ` on ${formatDayMonthYearUtc(statement.paidOn)}` : ''
  const paidFrom = statement.paidFromAccountName ? ` from ${statement.paidFromAccountName}` : ''
  return `Paid ${formatN2(statement.paidAmount ?? 0)}${paidOn}${paidFrom}`
}

function trackedAmount(amount: number | null | undefined, statement: AccountStatementDto): ReactNode {
  if (amount != null) return formatN2(amount)
  return <MissingValue label={statement.closedBeforeTracking ? CLOSED_BEFORE_TRACKING : NOT_CLOSED_YET} />
}

function estimatedMinimumText(statement: AccountStatementDto, { currency, minimumPaymentRule }: StatementRowContext): string {
  if (!minimumPaymentRule) return 'No minimum payment rule set'
  const lowest = formatCurrency(minimumPaymentRule.lowestAmount, currency)
  const rule =
    minimumPaymentRule.percentage === null
      ? `At least ${lowest}, percentage unknown`
      : `${formatPercentN2(minimumPaymentRule.percentage)} of ${formatCurrency(statement.statementBalance ?? 0, currency)}, at least ${lowest}`
  const isCapped = (statement.minimumPayment ?? 0) < minimumPaymentRule.lowestAmount
  return isCapped ? `${rule}, capped at the statement balance` : rule
}

function minimumCell(statement: AccountStatementDto, context: StatementRowContext): ReactNode {
  if (statement.minimumPayment == null) return trackedAmount(null, statement)
  const estimate = statement.minimumPaymentSource === ESTIMATED_MINIMUM_SOURCE ? estimatedMinimumText(statement, context) : null
  return (
    <span className="card-statements__with-badge">
      {estimate !== null ? (
        <Tooltip content={estimate} relationship="inaccessible" withArrow>
          <span className={context.badgeTriggerClassName} tabIndex={0}>
            <Badge appearance="outline" color="informative" aria-hidden="true">
              Estimated
            </Badge>
            <span className={context.visuallyHiddenClassName}>Estimated: {estimate}</span>
          </span>
        </Tooltip>
      ) : (
        <Badge appearance="outline" color="informative">
          From statement
        </Badge>
      )}
      <span>{formatN2(statement.minimumPayment)}</span>
    </span>
  )
}

function trackedStatusOf(statement: AccountStatementDto) {
  return statement.closedBeforeTracking ? undefined : TRACKED_STATUSES[statement.status]
}

function trackedStatusText(statement: AccountStatementDto): string {
  return trackedStatusOf(statement)?.text ?? statusOf(statement)
}

export function trackedDashMeanings(statements: readonly AccountStatementDto[]): string[] {
  return [
    ...(statements.some((statement) => statement.status === 'Open') ? [DASH_MEANINGS.notClosedYet] : []),
    ...(statements.some((statement) => statement.closedBeforeTracking) ? [DASH_MEANINGS.closedBeforeTracking] : []),
  ]
}

function trackedStatus(statement: AccountStatementDto): ReactNode {
  const status = trackedStatusOf(statement)
  if (!status) return <TruncatedText text={statusOf(statement)} />
  return (
    <span className={status.className}>
      <span aria-hidden="true" className="card-statements__status-icon">
        {status.icon}
      </span>
      <span>{status.text}</span>
    </span>
  )
}

function monthColumn(header: string): StatementColumn {
  return {
    key: 'month',
    header,
    accessor: (statement) => statement.year * 100 + statement.month,
    render: (statement, { isViewed }) => (
      <span className="card-statements__month">
        {monthOf(statement)}
        {isViewed && (
          <Badge appearance="outline" color="brand">
            Viewed month
          </Badge>
        )}
      </span>
    ),
  }
}

function dueDateColumn(header: string): StatementColumn {
  return {
    key: 'dueDate',
    header,
    accessor: (statement) => statement.dueDate,
    render: (statement) => {
      if (!statement.dueDate) return <MissingValue label="None" />
      const sourceLabel = DUE_DATE_SOURCE_LABELS[statement.dueDateSource ?? '']
      return (
        <span className="card-statements__with-badge">
          <span>{formatShortDateUtc(statement.dueDate)}</span>
          {sourceLabel && (
            <Badge appearance="outline" color="informative">
              {sourceLabel}
            </Badge>
          )}
        </span>
      )
    },
  }
}

function trackedAmountColumn(key: string, header: string, amountOf: (statement: AccountStatementDto) => number | null | undefined): StatementColumn {
  return { key, header, numeric: true, accessor: amountOf, render: (statement) => trackedAmount(amountOf(statement), statement) }
}

function accessorsOf(columns: StatementColumn[]): Record<string, SortAccessor<AccountStatementDto>> {
  return Object.fromEntries(columns.map((column) => [column.key, column.accessor]))
}

const STATEMENT_COLUMNS: StatementColumn[] = [
  monthColumn('Month'),
  { key: 'total', header: 'Total', numeric: true, accessor: (statement) => statement.total, render: (statement) => formatN2(statement.total) },
  {
    key: 'creditIn',
    header: 'Credit in',
    numeric: true,
    accessor: (statement) => statement.creditIn,
    render: (statement) => (statement.creditIn === 0 ? <MissingValue label="None" /> : formatN2(statement.creditIn)),
  },
  {
    key: 'toPay',
    header: 'To pay',
    numeric: true,
    accessor: (statement) => statement.outstandingTotal,
    render: (statement) => formatN2(statement.outstandingTotal),
  },
  dueDateColumn('Due date'),
  {
    key: 'status',
    header: 'Status',
    accessor: (statement) => `${isSettledStatement(statement) ? 'Settled' : statement.status} ${statement.paidOn ?? statement.settledOn ?? ''}`,
    render: (statement) => <TruncatedText text={statusOf(statement)} />,
  },
]

const TRACKED_STATEMENT_COLUMNS: StatementColumn[] = [
  monthColumn('Statement'),
  {
    key: 'closingDate',
    header: 'Closes',
    accessor: (statement) => statement.closingDate,
    render: (statement) => (statement.closingDate ? formatShortDateUtc(statement.closingDate) : <MissingValue label="None" />),
  },
  dueDateColumn('Due'),
  trackedAmountColumn('statementBalance', 'Statement balance', (statement) => statement.statementBalance),
  trackedAmountColumn('standardBalance', 'Standard balance', (statement) => statement.standardBalance),
  {
    key: 'minimumPayment',
    header: 'Minimum',
    numeric: true,
    accessor: (statement) => statement.minimumPayment,
    render: minimumCell,
  },
  trackedAmountColumn('requiredAmount', 'Required', (statement) => statement.requiredAmount),
  trackedAmountColumn('amountPaid', 'Paid', (statement) => statement.amountPaid),
  trackedAmountColumn('remainingRequired', 'Remaining', (statement) => statement.remainingRequired),
  {
    key: 'status',
    header: 'Status',
    accessor: trackedStatusText,
    render: trackedStatus,
  },
]

const STATEMENT_TABLE = { columns: STATEMENT_COLUMNS, accessors: accessorsOf(STATEMENT_COLUMNS) }

const TRACKED_STATEMENT_TABLE = { columns: TRACKED_STATEMENT_COLUMNS, accessors: accessorsOf(TRACKED_STATEMENT_COLUMNS) }

export function statementTableFor(tracksPartPayments: boolean) {
  return tracksPartPayments ? TRACKED_STATEMENT_TABLE : STATEMENT_TABLE
}
