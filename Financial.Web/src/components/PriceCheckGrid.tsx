import { useMemo, useState, type ReactNode } from 'react'
import { Badge, mergeClasses, Table, TableBody, TableHeader, TableHeaderCell, TableRow, type BadgeProps } from '@fluentui/react-components'
import { ChevronDownRegular, ChevronRightRegular } from '@fluentui/react-icons'
import NumberField from './NumberField'
import DataTableCell from './grid/DataTableCell'
import { IconAction } from './grid/RowActionsCell'
import SortableColumnHeader from './grid/SortableColumnHeader'
import TruncatedText from './TruncatedText'
import { useSortableRows, type SortAccessor } from '../hooks/useSortableRows'
import { formatAmount, formatDateTime, formatShortDateUtc, inCurrency } from '../utils/formatters'
import { orMissing } from '../utils/orMissing'
import {
  acceptsManualPrice,
  groupByBroker,
  groupSummary,
  manualPriceError,
  sourceOf,
  STATUS_LABELS,
  statusOf,
  type PriceCheckRow,
  type PriceCheckStatus,
} from '../utils/priceCheck'
import { SOURCE_LABELS } from '../utils/priceSource'
import './PriceCheckGrid.css'

const STATUS_COLORS: Record<PriceCheckStatus, BadgeProps['color']> = {
  notChecked: 'informative',
  checking: 'informative',
  ready: 'success',
  failed: 'danger',
  manual: 'warning',
  saved: 'success',
}

const COLUMNS = [
  { key: 'asset', label: 'Asset' },
  { key: 'source', label: 'Source' },
  { key: 'status', label: 'Status' },
  { key: 'price', label: 'Price', numeric: true },
  { key: 'readAt', label: 'Read at' },
  { key: 'publishedOn', label: 'Published at' },
  { key: 'reason', label: 'Reason' },
]

// Typed prices are left out: a row must not move while its price is being typed.
const SORT_ACCESSORS: Record<string, SortAccessor<PriceCheckRow>> = {
  asset: (row) => row.asset.assetName,
  source: (row) => (row.quote?.source ? SOURCE_LABELS[row.quote.source] : null),
  status: (row) => STATUS_LABELS[statusOf({ ...row, isSaved: false, manualPrice: '' })],
  price: (row) => row.quote?.price,
  readAt: (row) => (row.quote?.price != null ? row.quote.readAt : null),
  publishedOn: (row) => row.quote?.publishedOn,
  reason: (row) => row.quote?.failureReason,
}

interface PriceCheckTableRowProps {
  row: PriceCheckRow
  isSaving: boolean
  onManualPriceChange: (key: string, value: string) => void
}

function PriceCheckTableRow({ row, isSaving, onManualPriceChange }: PriceCheckTableRowProps) {
  const { asset, quote } = row
  const status = statusOf(row)
  const error = manualPriceError(row)

  return (
    <TableRow>
      <DataTableCell label="Asset">
        <span className="price-check-grid__asset">
          {asset.assetName}
          {asset.ticker && asset.ticker !== asset.assetName && <span className="price-check-grid__ticker"> {asset.ticker}</span>}
        </span>
      </DataTableCell>
      <DataTableCell label="Source">{orMissing(sourceOf(row), (source) => SOURCE_LABELS[source])}</DataTableCell>
      <DataTableCell label="Status">
        <Badge appearance="tint" color={STATUS_COLORS[status]}>{STATUS_LABELS[status]}</Badge>
      </DataTableCell>
      <DataTableCell label="Price" className="price-check-grid__col--price data-table__col--numeric">
        {acceptsManualPrice(row) ? (
          <NumberField
            fieldClassName="price-check-grid__price-field"
            aria-label={`${asset.assetName} ${asset.isTrackedByBalance ? 'balance' : 'price'} in ${asset.currency}, ${asset.brokerName} ${asset.portfolioName}`}
            contentBefore={asset.currency}
            value={row.manualPrice}
            disabled={isSaving}
            validationState={error ? 'error' : 'none'}
            validationMessage={error}
            onValueChange={(value) => onManualPriceChange(row.key, value)}
          />
        ) : (
          orMissing(quote?.price, (price) => formatAmount(price, asset.currency))
        )}
      </DataTableCell>
      <DataTableCell label="Read at">{orMissing(quote?.price != null ? quote.readAt : null, formatDateTime)}</DataTableCell>
      <DataTableCell label="Published at">{orMissing(quote?.publishedOn, formatShortDateUtc)}</DataTableCell>
      <DataTableCell label="Reason" className="price-check-grid__col--reason">{orMissing(quote?.failureReason, (reason) => <TruncatedText text={reason} />)}</DataTableCell>
    </TableRow>
  )
}

interface GroupHeadingRowProps {
  className?: string
  label: ReactNode
  contentLabel: string
  summary: string
  isExpanded: boolean
  onToggle: () => void
}

function GroupHeadingRow({ className, label, contentLabel, summary, isExpanded, onToggle }: GroupHeadingRowProps) {
  return (
    <TableRow className={mergeClasses('price-check-grid__group-row', className)}>
      <TableHeaderCell scope="rowgroup" colSpan={COLUMNS.length} className="price-check-grid__group-cell">
        <span className="price-check-grid__group-heading">
          <IconAction
            label={`${isExpanded ? 'Hide' : 'Show'} ${contentLabel}`}
            icon={isExpanded ? <ChevronDownRegular /> : <ChevronRightRegular />}
            aria-expanded={isExpanded}
            onClick={onToggle}
          />
          <span>{label}</span>
          <span className="price-check-grid__group-summary">{summary}</span>
        </span>
      </TableHeaderCell>
    </TableRow>
  )
}

interface PriceCheckGridProps {
  rows: PriceCheckRow[]
  isSaving: boolean
  onManualPriceChange: (key: string, value: string) => void
}

export default function PriceCheckGrid({ rows, isSaving, onManualPriceChange }: PriceCheckGridProps) {
  const { sortedRows, sortState, requestSort } = useSortableRows(rows, SORT_ACCESSORS)
  const brokers = useMemo(() => groupByBroker(sortedRows), [sortedRows])
  const [collapsedKeys, setCollapsedKeys] = useState<ReadonlySet<string>>(new Set())

  const toggle = (key: string) =>
    setCollapsedKeys((current) => {
      const next = new Set(current)
      if (!next.delete(key)) next.add(key)
      return next
    })

  return (
    <div className="price-check-grid">
      <Table className="data-table data-table--fit-content" aria-label="Current prices">
        <TableHeader>
          <TableRow>
            {COLUMNS.map(({ key, label, numeric }) => (
              <SortableColumnHeader
                key={key}
                label={label}
                columnKey={key}
                numeric={numeric}
                sortDirection={sortState?.columnKey === key ? sortState.direction : undefined}
                onSort={requestSort}
              />
            ))}
          </TableRow>
        </TableHeader>
        {brokers.map((broker) => {
          const isBrokerExpanded = !collapsedKeys.has(broker.key)
          return [
            <TableBody key={broker.key}>
              <GroupHeadingRow
                className="price-check-grid__broker-row"
                label={inCurrency(broker.name, broker.currency)}
                contentLabel={`portfolios of ${broker.name}`}
                summary={groupSummary(broker.rows)}
                isExpanded={isBrokerExpanded}
                onToggle={() => toggle(broker.key)}
              />
            </TableBody>,
            ...(isBrokerExpanded ? broker.portfolios : []).map((portfolio) => {
              const isExpanded = !collapsedKeys.has(portfolio.key)
              return (
                <TableBody key={portfolio.key}>
                  <GroupHeadingRow
                    className="price-check-grid__portfolio-row"
                    label={portfolio.name}
                    contentLabel={`assets of ${broker.name}, ${portfolio.name}`}
                    summary={groupSummary(portfolio.rows)}
                    isExpanded={isExpanded}
                    onToggle={() => toggle(portfolio.key)}
                  />
                  {isExpanded &&
                    portfolio.rows.map((row) => (
                      <PriceCheckTableRow key={row.key} row={row} isSaving={isSaving} onManualPriceChange={onManualPriceChange} />
                    ))}
                </TableBody>
              )
            }),
          ]
        })}
      </Table>
    </div>
  )
}
