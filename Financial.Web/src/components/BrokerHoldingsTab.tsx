import { Fragment, useId, useMemo, type ReactNode } from 'react'
import { mergeClasses, Table, TableBody, TableHeader, TableHeaderCell, TableRow } from '@fluentui/react-components'
import ErrorState from './ErrorState'
import EmptyState from './EmptyState'
import MissingValue, { NOT_AVAILABLE } from './MissingValue'
import DashLegend, { NOT_APPLICABLE_MEANING } from './DashLegend'
import MarketStatusBadge from './MarketStatusBadge'
import LoadingState from './LoadingState'
import TruncatedText from './TruncatedText'
import DataTableCell from './grid/DataTableCell'
import SortableColumnHeader from './grid/SortableColumnHeader'
import { useBrokerHoldings } from '../hooks/useBrokerHoldings'
import { useVisuallyHiddenStyles } from '../styles/visuallyHidden'
import { useSortableRows, type SortAccessor, type SortDirection, type SortState } from '../hooks/useSortableRows'
import type { ArcaAllocationDto, BrokerHoldingsDto, HoldingRowDto, HoldingsGroupDto, HoldingsSegmentDto, HoldingsTotalsDto, MonthStartColumnDto } from '../api/types'
import { ARCA_BUCKET_LABELS, NOT_IN_ARCA } from '../utils/arcaBucket'
import { amountsCaption, incompleteTotalNotice } from '../utils/holdingsTotals'
import MonthStartValue from './MonthStartValue'
import { NO_SEGMENT } from '../utils/assetSegments'
import { pickSourceLabel } from '../utils/pickSource'
import { formatCreditMonth, parseCreditMonth } from '../utils/creditMonth'
import { formatDayMonthUtc, formatN2, formatN8, formatPercentN2, formatShortDate, formatSignedPercentN2, signClass } from '../utils/formatters'
import { orMissing, orNotApplicable } from '../utils/orMissing'
import { NOT_APPLICABLE_TRACKED_BY_BALANCE } from '../utils/trackingMode'
import './BrokerHoldingsTab.css'

interface GroupedRow {
  holding: HoldingRowDto
  sectionKey: string
}

type ColumnText = string | ((context: TableContext) => string)

interface HoldingColumn {
  key: string
  label: ColumnText
  cellLabel?: ColumnText
  text?: boolean
  sortValue: SortAccessor<HoldingRowDto>
  headerLabel?: (context: TableContext) => string
  render: (holding: HoldingRowDto, context: TableContext) => ReactNode
  total?: (totals: HoldingsTotalsDto, context: TableContext) => ReactNode
  shareOfGroup?: keyof ShareOfGroup
}

interface ShareOfGroup {
  invested: number | null
  market: number | null
}

interface TableContext {
  lastMonth: MonthStartColumnDto
  thisMonth: MonthStartColumnDto
  base: 'broker' | 'ARCA'
  groupSize?: number
}

const textOf = (value: ColumnText, context: TableContext) => (typeof value === 'string' ? value : value(context))

const NOT_PART_OF_ARCA = 'Not part of ARCA'
const shareOfBase = (value: number | null | undefined, context: TableContext) =>
  orMissing(value, formatPercentN2, context.base === 'ARCA' ? NOT_PART_OF_ARCA : undefined)

interface ColumnGroup {
  label: string | null
  columns: HoldingColumn[]
}

function signed(value: number, format: (v: number) => string): ReactNode {
  return <span className={signClass(value, 'broker-holdings__profit')}>{format(value)}</span>
}

function currentPrice(holding: HoldingRowDto): number | null {
  const { marketValue, currentQuantity } = holding.asset
  return marketValue === null || currentQuantity === null || currentQuantity <= 0 ? null : marketValue / currentQuantity
}

function lastCreditAmount(holding: HoldingRowDto): number | null {
  return holding.asset.lastCreditMonth === null ? null : holding.asset.lastMonthCredits
}

const ONLY_HOLDING = 'Only holding in the portfolio'
const missingShareOfGroup = (context: TableContext) => (context.groupSize === 1 ? ONLY_HOLDING : NOT_AVAILABLE)

const holdingsIn = (group: HoldingsGroupDto) =>
  group.segments.length === 0 ? group.holdings.length : group.segments.reduce((count, segment) => count + segment.holdings.length, 0)

const NOT_PART_OF_ARCA_MEANING = 'In % of ARCA: not part of ARCA.'
const ONLY_HOLDING_MEANING = 'In % of group: the only holding in its portfolio.'

const hasNoShareOfBase = (holding: HoldingRowDto) => holding.investedShareOfBase === null || holding.marketShareOfBase === null
const hasNoShareOfGroup = (holding: HoldingRowDto) => holding.investedShareOfGroup === null || holding.marketShareOfGroup === null

function dashMeanings(holdings: BrokerHoldingsDto, rows: GroupedRow[]): string[] {
  const meanings: [boolean, string][] = [
    [rows.some(row => row.holding.asset.isTrackedByBalance), NOT_APPLICABLE_MEANING],
    [!!holdings.arca && rows.some(row => hasNoShareOfBase(row.holding)), NOT_PART_OF_ARCA_MEANING],
    [
      holdings.groups.some((group, index) => holdingsIn(group) === 1 && sectionRows(group, index).some(row => hasNoShareOfGroup(row.holding))),
      ONLY_HOLDING_MEANING,
    ],
  ]
  return meanings.filter(([shows]) => shows).map(([, meaning]) => meaning)
}

const percent = (value: number | null | undefined) => orMissing(value, formatPercentN2)
const amount = (value: number | null | undefined) => orMissing(value, formatN2)
const signedPercent = (value: number | null | undefined) => orMissing(value, v => signed(v, formatPercentN2))
const signedAmount = (value: number | null | undefined) => orMissing(value, v => signed(v, formatN2))
const monthChange = (value: number | null | undefined, isTrackedByBalance = false) =>
  orMissing(value, v => signed(v, formatSignedPercentN2), `No change: a month-start ${isTrackedByBalance ? 'balance' : 'price'} is missing`)

function monthStartNotice(totals: HoldingsTotalsDto): string | null {
  return totals.monthStartExcludedCount === 0
    ? null
    : `* Excludes ${totals.monthStartExcludedCount} holdings without both month-start prices`
}

function starredWhenExcluding(totals: HoldingsTotalsDto, content: ReactNode): ReactNode {
  return totals.monthStartExcludedCount === 0 ? content : <span>{content}<span aria-hidden="true">*</span></span>
}

const COLUMN_GROUPS: ColumnGroup[] = [
  {
    label: null,
    columns: [
      {
        key: 'pick', label: 'Pick', text: true,
        sortValue: h => pickSourceLabel(h.asset.pickSource),
        render: h => orMissing(pickSourceLabel(h.asset.pickSource), v => v),
      },
      {
        key: 'firstPurchase', label: 'First purchase', text: true,
        sortValue: h => (h.asset.firstInvestmentDate === null ? null : new Date(h.asset.firstInvestmentDate)),
        render: h => orMissing(h.asset.firstInvestmentDate, formatShortDate, 'No purchase'),
      },
      {
        key: 'quantity', label: 'Quantity',
        sortValue: h => h.asset.currentQuantity,
        render: h => orNotApplicable(h.asset.currentQuantity, formatN8),
      },
    ],
  },
  {
    label: 'Invested',
    columns: [
      {
        key: 'invested', label: 'Invested',
        sortValue: h => h.asset.totalInvested,
        render: h => formatN2(h.asset.totalInvested),
        total: t => formatN2(t.invested),
      },
      {
        key: 'investedShareOfGroup', label: '% of group', cellLabel: 'Invested % of group',
        sortValue: h => h.investedShareOfGroup,
        render: (h, c) => orMissing(h.investedShareOfGroup, formatPercentN2, missingShareOfGroup(c)),
        shareOfGroup: 'invested',
      },
      {
        key: 'investedShareOfBase', label: c => `% of ${c.base}`, cellLabel: c => `Invested % of ${c.base}`,
        sortValue: h => h.investedShareOfBase,
        render: (h, c) => shareOfBase(h.investedShareOfBase, c),
        total: (t, c) => shareOfBase(t.investedShareOfBase, c),
      },
    ],
  },
  {
    label: 'Market',
    columns: [
      {
        key: 'currentPrice', label: 'Current price',
        sortValue: currentPrice,
        render: h =>
          h.asset.isTrackedByBalance ? (
            <MissingValue label={NOT_APPLICABLE_TRACKED_BY_BALANCE} />
          ) : (
            <>
              {amount(currentPrice(h))}
              <MarketStatusBadge holding={h.asset} className="broker-holdings__price-badge" />
            </>
          ),
      },
      {
        key: 'currentValue', label: 'Current value',
        sortValue: h => h.asset.marketValue,
        render: h => (
          <>
            {amount(h.asset.marketValue)}
            {h.asset.isTrackedByBalance && <MarketStatusBadge holding={h.asset} className="broker-holdings__price-badge" />}
          </>
        ),
        total: t => amount(t.marketValue),
      },
      {
        key: 'marketShareOfGroup', label: '% of group', cellLabel: 'Market % of group',
        sortValue: h => h.marketShareOfGroup,
        render: (h, c) => orMissing(h.marketShareOfGroup, formatPercentN2, missingShareOfGroup(c)),
        shareOfGroup: 'market',
      },
      {
        key: 'marketShareOfBase', label: c => `% of ${c.base}`, cellLabel: c => `Market % of ${c.base}`,
        sortValue: h => h.marketShareOfBase,
        render: (h, c) => shareOfBase(h.marketShareOfBase, c),
        total: (t, c) => shareOfBase(t.marketShareOfBase, c),
      },
    ],
  },
  {
    label: 'Month',
    columns: [
      {
        key: 'lastMonthStart', label: 'Start of last month',
        headerLabel: m => formatDayMonthUtc(m.lastMonth.date),
        sortValue: h => h.lastMonthStart.value,
        render: (h, m) => <MonthStartValue value={h.lastMonthStart} column={m.lastMonth} isTrackedByBalance={h.asset.isTrackedByBalance} />,
        total: t => starredWhenExcluding(t, amount(t.lastMonthStartValue)),
      },
      {
        key: 'thisMonthStart', label: 'Start of this month',
        headerLabel: m => formatDayMonthUtc(m.thisMonth.date),
        sortValue: h => h.thisMonthStart.value,
        render: (h, m) => <MonthStartValue value={h.thisMonthStart} column={m.thisMonth} isTrackedByBalance={h.asset.isTrackedByBalance} />,
        total: t => starredWhenExcluding(t, amount(t.thisMonthStartValue)),
      },
      {
        key: 'monthChange', label: 'Change %', cellLabel: 'Month change %',
        sortValue: h => h.monthChangePercent,
        render: h => monthChange(h.monthChangePercent, h.asset.isTrackedByBalance),
        total: t => starredWhenExcluding(t, monthChange(t.monthChangePercent)),
      },
    ],
  },
  {
    label: 'Profit',
    columns: [
      {
        key: 'profitPercent', label: '%', cellLabel: 'Profit %',
        sortValue: h => h.asset.resultPercent,
        render: h => signedPercent(h.asset.resultPercent),
        total: t => signedPercent(t.profitPercent),
      },
      {
        key: 'profitAmount', label: 'Amount', cellLabel: 'Profit amount',
        sortValue: h => h.asset.unrealisedGain,
        render: h => signedAmount(h.asset.unrealisedGain),
        total: t => signedAmount(t.profitAmount),
      },
      {
        key: 'profitWithCreditsPercent', label: '% with credits', cellLabel: 'Profit % with credits',
        sortValue: h => h.asset.resultWithCreditsPercent,
        render: h => signedPercent(h.asset.resultWithCreditsPercent),
        total: t => signedPercent(t.profitWithCreditsPercent),
      },
    ],
  },
  {
    label: 'Credits',
    columns: [
      {
        key: 'totalCredits', label: 'Total', cellLabel: 'Total credits',
        sortValue: h => h.asset.totalCredits,
        render: h => formatN2(h.asset.totalCredits),
        total: t => formatN2(t.totalCredits),
      },
      {
        key: 'creditsPercent', label: '% of invested', cellLabel: 'Credits % of invested',
        sortValue: h => h.asset.creditsPercentOfInvested,
        render: h => percent(h.asset.creditsPercentOfInvested),
        total: t => percent(t.creditsPercentOfInvested),
      },
      {
        key: 'monthlyYield', label: 'Monthly yield',
        sortValue: h => h.asset.monthlyYieldPercent,
        render: h => percent(h.asset.monthlyYieldPercent),
      },
      {
        key: 'apr', label: 'APR',
        sortValue: h => h.asset.aprPercent,
        render: h => percent(h.asset.aprPercent),
      },
    ],
  },
  {
    label: 'Last credit',
    columns: [
      {
        key: 'lastCreditAmount', label: 'Amount', cellLabel: 'Last credit amount',
        sortValue: lastCreditAmount,
        render: h => orMissing(lastCreditAmount(h), formatN2, 'None'),
        total: t => formatN2(t.lastCreditAmount),
      },
      {
        key: 'lastCreditMonth', label: 'Month', cellLabel: 'Last credit month',
        sortValue: h => (h.asset.lastCreditMonth === null ? null : parseCreditMonth(h.asset.lastCreditMonth)),
        render: h => orMissing(h.asset.lastCreditMonth, formatCreditMonth, 'None'),
      },
      {
        key: 'lastCreditPercent', label: '% of market value', cellLabel: 'Last credit % of market value',
        sortValue: h => h.asset.lastCreditPercentOfMarketValue,
        render: h => percent(h.asset.lastCreditPercentOfMarketValue),
        total: t => percent(t.lastCreditPercentOfMarketValue),
      },
    ],
  },
]

const COLUMNS = COLUMN_GROUPS.flatMap(g => g.columns)

const cellLabelOf = (column: HoldingColumn, context: TableContext) =>
  column.headerLabel
    ? `${textOf(column.label, context)} (${column.headerLabel(context)})`
    : textOf(column.cellLabel ?? column.label, context)
const headerLabelOf = (column: HoldingColumn, context: TableContext) => column.headerLabel?.(context) ?? textOf(column.label, context)
const headerAriaLabelOf = (column: HoldingColumn, context: TableContext) =>
  column.headerLabel
    ? `${column.headerLabel(context)}, ${textOf(column.label, context).toLowerCase()}`
    : cellLabelOf(column, context)
const numericClass = (column: HoldingColumn) => (column.text ? undefined : 'data-table__col--numeric')
const COLUMN_COUNT = COLUMNS.length + 1

const SORT_ACCESSORS: Record<string, SortAccessor<GroupedRow>> = Object.fromEntries([
  ['assetName', (r: GroupedRow) => r.holding.asset.assetName],
  ...COLUMNS.map(c => [c.key, (r: GroupedRow) => c.sortValue(r.holding)]),
])

const FIRST_PURCHASE_DESC: SortState = { columnKey: 'firstPurchase', direction: 'descending' }


function groupRows(rows: GroupedRow[]): Map<string, GroupedRow[]> {
  const bySection = new Map<string, GroupedRow[]>()
  for (const row of rows) {
    bySection.set(row.sectionKey, [...(bySection.get(row.sectionKey) ?? []), row])
  }
  return bySection
}

function sectionRows(group: HoldingsGroupDto, groupIndex: number): GroupedRow[] {
  return group.segments.length === 0
    ? group.holdings.map(holding => ({ holding, sectionKey: `${groupIndex}` }))
    : group.segments.flatMap((segment, segmentIndex) =>
        segment.holdings.map(holding => ({ holding, sectionKey: `${groupIndex}:${segmentIndex}` })),
      )
}


interface TotalsRowProps {
  label: string
  totals: HoldingsTotalsDto
  context: TableContext
  shareOfGroup?: ShareOfGroup
  className?: string
}

function totalCell(column: HoldingColumn, totals: HoldingsTotalsDto, context: TableContext, shareOfGroup?: ShareOfGroup): ReactNode | undefined {
  if (column.shareOfGroup && shareOfGroup) return percent(shareOfGroup[column.shareOfGroup])
  return column.total?.(totals, context)
}

function TotalsRow({ label, totals, context, shareOfGroup, className }: TotalsRowProps) {
  const notices = [incompleteTotalNotice(totals), monthStartNotice(totals)].filter(notice => notice !== null)
  return (
    <TableRow className={mergeClasses('broker-holdings__totals-row', className)}>
      <TableHeaderCell scope="row" className="broker-holdings__name-cell">
        <span>{label}</span>
        {notices.map(notice => (
          <span key={notice} className="broker-holdings__notice">{notice}</span>
        ))}
      </TableHeaderCell>
      {COLUMNS.map(column => {
        const value = totalCell(column, totals, context, shareOfGroup)
        return (
          <DataTableCell
            key={column.key}
            label={cellLabelOf(column, context)}
            className={mergeClasses(numericClass(column), value === undefined && 'data-table__cell--no-total')}
          >
            {value}
          </DataTableCell>
        )
      })}
    </TableRow>
  )
}

function SegmentSection({ segment, rows, context }: { segment: HoldingsSegmentDto; rows: GroupedRow[]; context: TableContext }) {
  const name = segment.name ?? NO_SEGMENT
  const hidden = useVisuallyHiddenStyles()
  return (
    <>
      <TableRow className="broker-holdings__segment-row">
        <TableHeaderCell scope="row" colSpan={COLUMN_COUNT} className="broker-holdings__group-cell">
          <span className="broker-holdings__group-name">Segment: {name}</span>
        </TableHeaderCell>
      </TableRow>
      {rows.map(row => (
        <HoldingRow
          key={row.holding.asset.assetName}
          holding={row.holding}
          context={context}
          segmentLabel={<span className={hidden.visuallyHidden}>Segment {name}: </span>}
        />
      ))}
      <TotalsRow
        label={`Segment subtotal: ${name}`}
        totals={segment.subtotal}
        context={context}
        shareOfGroup={{ invested: segment.investedShareOfGroup, market: segment.marketShareOfGroup }}
      />
    </>
  )
}

function HoldingRow({ holding, context, segmentLabel }: { holding: HoldingRowDto; context: TableContext; segmentLabel?: ReactNode }) {
  return (
    <TableRow>
      <DataTableCell label="Asset name" className="broker-holdings__name-cell">
        {segmentLabel}
        <TruncatedText text={holding.asset.assetName} />
      </DataTableCell>
      {COLUMNS.map(column => (
        <DataTableCell key={column.key} label={cellLabelOf(column, context)} className={numericClass(column)}>
          {column.render(holding, context)}
        </DataTableCell>
      ))}
    </TableRow>
  )
}

interface PortfolioGroupProps {
  group: HoldingsGroupDto
  groupIndex: number
  rowsBySection: Map<string, GroupedRow[]>
  context: TableContext
}

function PortfolioGroup({ group, groupIndex, rowsBySection, context }: PortfolioGroupProps) {
  const hidden = useVisuallyHiddenStyles()
  const bucketLabel = group.arcaSection === 'Arca' && group.arcaBucket ? ARCA_BUCKET_LABELS[group.arcaBucket] : null
  const groupContext: TableContext = { ...context, groupSize: holdingsIn(group) }
  return (
    <TableBody>
      <TableRow className="broker-holdings__group-row">
        <TableHeaderCell scope="rowgroup" colSpan={COLUMN_COUNT} className="broker-holdings__group-cell">
          <span className="broker-holdings__group-name">
            {group.name}
            {bucketLabel && (
              <span className="broker-holdings__bucket">
                <span aria-hidden="true"> · </span>
                <span className={hidden.visuallyHidden}>, </span>
                {bucketLabel}
              </span>
            )}
          </span>
        </TableHeaderCell>
      </TableRow>
      {group.segments.length === 0
        ? (rowsBySection.get(`${groupIndex}`) ?? []).map(row => (
            <HoldingRow key={row.holding.asset.assetName} holding={row.holding} context={groupContext} />
          ))
        : group.segments.map((segment, segmentIndex) => (
            <SegmentSection
              key={segmentIndex}
              segment={segment}
              rows={rowsBySection.get(`${groupIndex}:${segmentIndex}`) ?? []}
              context={groupContext}
            />
          ))}
      <TotalsRow label={`Subtotal ${group.name}`} totals={group.subtotal} context={context} />
    </TableBody>
  )
}

interface ArcaSectionLayout {
  section: HoldingsGroupDto['arcaSection']
  title: string
  totalLabel: string
  totals: HoldingsTotalsDto
}

function arcaSections(arca: ArcaAllocationDto): ArcaSectionLayout[] {
  const sections: (Omit<ArcaSectionLayout, 'totals'> & { totals: HoldingsTotalsDto | null | undefined })[] = [
    { section: 'Arca', title: 'ARCA', totalLabel: 'ARCA total', totals: arca.arcaTotal },
    { section: 'ReserveFund', title: 'Reserve fund', totalLabel: 'Subtotal Reserve fund', totals: arca.reserveFund },
    { section: 'NotInArca', title: NOT_IN_ARCA, totalLabel: `Subtotal ${NOT_IN_ARCA}`, totals: arca.notInArca },
  ]
  return sections.flatMap(s => (s.totals ? [{ ...s, totals: s.totals }] : []))
}

function SectionHeading({ title }: { title: string }) {
  return (
    <TableBody>
      <TableRow className="broker-holdings__section-row">
        <TableHeaderCell colSpan={COLUMN_COUNT} className="broker-holdings__group-cell">
          <span role="heading" aria-level={3} className="broker-holdings__group-name">{title}</span>
        </TableHeaderCell>
      </TableRow>
    </TableBody>
  )
}

export default function BrokerHoldingsTab() {
  const { holdings, isLoading, error, retry } = useBrokerHoldings()
  const captionId = useId()

  const rows = useMemo<GroupedRow[]>(
    () => (holdings?.groups ?? []).flatMap(sectionRows),
    [holdings],
  )
  const { sortedRows, sortState, requestSort } = useSortableRows(rows, SORT_ACCESSORS, FIRST_PURCHASE_DESC)
  const rowsBySection = useMemo(() => groupRows(sortedRows), [sortedRows])
  const sortDirectionFor = (columnKey: string): SortDirection | undefined =>
    sortState?.columnKey === columnKey ? sortState.direction : undefined

  if (isLoading) return <LoadingState />
  if (error) return <ErrorState message={error} onRetry={retry} />
  if (!holdings) return null
  if (holdings.groups.length === 0) {
    return <EmptyState className="broker-holdings__empty">This broker has no active holdings.</EmptyState>
  }
  const context: TableContext = {
    lastMonth: holdings.lastMonthStart,
    thisMonth: holdings.thisMonthStart,
    base: holdings.arca ? 'ARCA' : 'broker',
  }
  const groupsIn = (section: HoldingsGroupDto['arcaSection']) =>
    holdings.groups.flatMap((group, groupIndex) =>
      group.arcaSection === section
        ? [<PortfolioGroup key={group.name} group={group} groupIndex={groupIndex} rowsBySection={rowsBySection} context={context} />]
        : [],
    )

  return (
    <div className="broker-holdings">
      <p id={captionId} className="broker-holdings__caption">{amountsCaption('Holdings', holdings.currencies)}</p>
      <DashLegend meanings={dashMeanings(holdings, rows)} />
      <div className="broker-holdings__table-section">
        <Table className="broker-holdings__table data-table data-table--fit-content" aria-labelledby={captionId}>
          <TableHeader>
            <TableRow>
              <SortableColumnHeader rowSpan={2} label="Asset name" columnKey="assetName" sortDirection={sortDirectionFor('assetName')} onSort={requestSort} className="broker-holdings__name-cell" />
              {COLUMN_GROUPS.map(group =>
                group.label === null
                  ? group.columns.map(column => (
                      <SortableColumnHeader key={column.key} rowSpan={2} numeric={!column.text} label={headerLabelOf(column, context)} columnKey={column.key} sortDirection={sortDirectionFor(column.key)} onSort={requestSort} />
                    ))
                  : (
                      <TableHeaderCell key={group.label} scope="colgroup" colSpan={group.columns.length} className="broker-holdings__group-header">
                        {group.label}
                      </TableHeaderCell>
                    ),
              )}
            </TableRow>
            <TableRow>
              {COLUMN_GROUPS.filter(group => group.label !== null).flatMap(group =>
                group.columns.map(column => (
                  <SortableColumnHeader key={column.key} numeric={!column.text} label={headerLabelOf(column, context)} ariaLabel={headerAriaLabelOf(column, context)} columnKey={column.key} sortDirection={sortDirectionFor(column.key)} onSort={requestSort} />
                )),
              )}
            </TableRow>
          </TableHeader>
          {holdings.arca
            ? arcaSections(holdings.arca).map(section => (
                <Fragment key={section.title}>
                  <SectionHeading title={section.title} />
                  {groupsIn(section.section)}
                  <TableBody>
                    <TotalsRow label={section.totalLabel} totals={section.totals} context={context} className="broker-holdings__section-total" />
                  </TableBody>
                </Fragment>
              ))
            : groupsIn(null)}
          <tfoot>
            <TotalsRow label={holdings.arca ? 'Grand total' : 'Broker total'} totals={holdings.total} context={context} />
          </tfoot>
        </Table>
      </div>
    </div>
  )
}
