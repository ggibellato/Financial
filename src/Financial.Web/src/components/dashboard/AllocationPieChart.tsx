import { Cell, Legend, Pie, PieChart, ResponsiveContainer, Tooltip } from 'recharts'
import { Badge, mergeClasses, Table, TableBody, TableHeader, TableHeaderCell, TableRow } from '@fluentui/react-components'
import DataTableCell from '../grid/DataTableCell'
import TruncatedText from '../TruncatedText'
import { formatN2, formatPercent1 } from '../../utils/formatters'
import { orMissing } from '../../utils/orMissing'
import { sumKnown } from '../../utils/sumKnown'
import './AllocationPieChart.css'

// Fluent palette hues chosen because each clears 3:1 against the page background in both themes.
const CATEGORICAL_PALETTE = [
  'var(--colorPaletteBlueBorderActive)',
  'var(--colorPaletteTealBorderActive)',
  'var(--colorPaletteBrassBorderActive)',
  'var(--colorPaletteGreenBorderActive)',
  'var(--colorPaletteLavenderBorderActive)',
  'var(--colorPaletteRedBorderActive)',
  'var(--colorPalettePinkBorderActive)',
  'var(--colorPalettePumpkinBorderActive)',
]

function sliceColor(index: number): string {
  return CATEGORICAL_PALETTE[index % CATEGORICAL_PALETTE.length]
}

export interface AllocationChartEntry {
  label: string
  tag?: string
  marketValue: number | null
  percentage: number | null
  invested?: { value: number; percentage: number }
}

export type AllocationBasis = 'market' | 'invested'

interface AllocationTooltipEntry {
  name: string
  value: number
  percentage: number
}

interface AllocationTooltipContentProps extends AllocationTooltipEntry {
  valueLabel: string
  percentageLabel: string
}

function AllocationTooltipContent({ name, value, percentage, valueLabel, percentageLabel }: AllocationTooltipContentProps) {
  return (
    <div className="allocation-chart__tooltip">
      <div className="allocation-chart__tooltip-name">{name}</div>
      <div className="allocation-chart__tooltip-value">
        {valueLabel}: {formatN2(value)}
      </div>
      <div className="allocation-chart__tooltip-percent">
        {percentageLabel}: {formatPercent1(percentage)}
      </div>
    </div>
  )
}

// recharts' Pie tooltip payload entry doesn't carry our own fields itself —
// they surface under `.payload`, the original datum object.
function readAllocationTooltipEntry(entry: unknown): AllocationTooltipEntry {
  const record = entry as { payload?: { name?: unknown; value?: unknown; percentage?: unknown } }
  const source = record.payload ?? {}
  return {
    name: typeof source.name === 'string' ? source.name : '',
    value: typeof source.value === 'number' ? source.value : 0,
    percentage: typeof source.percentage === 'number' ? source.percentage : 0,
  }
}

interface AllocationPieChartProps {
  title: string
  entries: AllocationChartEntry[]
  headingLevel?: 'h4' | 'h5'
  valueLabel?: string
  investedLabel?: string
  investedPercentageLabel?: string
  totalLabel?: string
  basis?: AllocationBasis
  investedOnly?: boolean
  showsLegend?: boolean
  shortPercentageHeaders?: boolean
}

export default function AllocationPieChart({
  title,
  entries,
  headingLevel: Heading = 'h4',
  valueLabel = 'Market value',
  investedLabel = 'Invested value',
  investedPercentageLabel = '% of invested',
  totalLabel = 'Total (priced holdings)',
  basis = 'market',
  investedOnly = false,
  showsLegend = true,
  shortPercentageHeaders = false,
}: AllocationPieChartProps) {
  const showsMarket = !investedOnly
  const showsInvested = entries.some((entry) => entry.invested)
  const percentageLabel = showsInvested ? `% of ${valueLabel.toLowerCase()}` : 'Percentage'
  const sized = basis === 'invested'
    ? { valueLabel: investedLabel, percentageLabel: investedPercentageLabel, amountsOf: (entry: AllocationChartEntry) => entry.invested }
    : { valueLabel, percentageLabel, amountsOf: (entry: AllocationChartEntry) => ({ value: entry.marketValue, percentage: entry.percentage }) }
  const sliceData = entries
    .map((entry, index) => ({
      name: entry.label,
      value: sized.amountsOf(entry)?.value ?? 0,
      percentage: sized.amountsOf(entry)?.percentage ?? 0,
      color: sliceColor(index),
    }))
    .filter((slice) => slice.value > 0)
  const percentageHeader = (label: string) => (shortPercentageHeaders ? '%' : label)
  const titleId = `allocation-chart-title-${title.toLowerCase().replace(/\s+/g, '-')}`

  const legendTable = (
    <Table
      className={mergeClasses(
        'allocation-chart__legend',
        'data-table',
        showsInvested && 'data-table--fit-content',
        shortPercentageHeaders && 'data-table--value-share',
      )}
      aria-labelledby={titleId}
    >
      <TableHeader>
        <TableRow>
          <TableHeaderCell>Label</TableHeaderCell>
          {showsMarket && (
            <>
              <TableHeaderCell className="data-table__col--numeric">{valueLabel}</TableHeaderCell>
              <TableHeaderCell className="data-table__col--numeric" aria-label={percentageLabel}>{percentageHeader(percentageLabel)}</TableHeaderCell>
            </>
          )}
          {showsInvested && (
            <>
              <TableHeaderCell className="data-table__col--numeric">{investedLabel}</TableHeaderCell>
              <TableHeaderCell className="data-table__col--numeric" aria-label={investedPercentageLabel}>{percentageHeader(investedPercentageLabel)}</TableHeaderCell>
            </>
          )}
        </TableRow>
      </TableHeader>
      <TableBody>
        {entries.map((entry, index) => (
          <TableRow key={entry.label}>
            <DataTableCell label="Label">
              <span className="allocation-chart__label">
                <span className="allocation-chart__swatch" style={{ background: sliceColor(index) }} aria-hidden="true" />
                <TruncatedText text={entry.label} />
                {entry.tag && <Badge appearance="outline" color="brand">{entry.tag}</Badge>}
              </span>
            </DataTableCell>
            {showsMarket && (
              <>
                <DataTableCell label={valueLabel} className="data-table__col--numeric">
                  {orMissing(entry.marketValue, formatN2)}
                </DataTableCell>
                <DataTableCell label={percentageLabel} className="data-table__col--numeric">
                  {orMissing(entry.percentage, formatPercent1)}
                </DataTableCell>
              </>
            )}
            {entry.invested && (
              <>
                <DataTableCell label={investedLabel} className="data-table__col--numeric">
                  {formatN2(entry.invested.value)}
                </DataTableCell>
                <DataTableCell label={investedPercentageLabel} className="data-table__col--numeric">
                  {formatPercent1(entry.invested.percentage)}
                </DataTableCell>
              </>
            )}
          </TableRow>
        ))}
      </TableBody>
      {showsInvested && (
        <tfoot>
          <TableRow>
            <DataTableCell label="Total">{totalLabel}</DataTableCell>
            {showsMarket && (
              <>
                <DataTableCell label={valueLabel} className="data-table__col--numeric">
                  {orMissing(sumKnown(entries.map((entry) => entry.marketValue)), formatN2)}
                </DataTableCell>
                <DataTableCell label={percentageLabel} className="data-table__cell--no-total" />
              </>
            )}
            <DataTableCell label={investedLabel} className="data-table__col--numeric">
              {orMissing(sumKnown(entries.map((entry) => entry.invested?.value)), formatN2)}
            </DataTableCell>
            <DataTableCell label={investedPercentageLabel} className="data-table__cell--no-total" />
          </TableRow>
        </tfoot>
      )}
    </Table>
  )

  return (
    <div className={mergeClasses('allocation-chart', showsInvested && 'allocation-chart--wide')}>
      <Heading id={titleId} className="allocation-chart__title">
        {title}
      </Heading>
      <div className="allocation-chart__grid">
        {sliceData.length === 0 && entries.length > 0 ? (
          <p className="allocation-chart__empty">No {sized.valueLabel.toLowerCase()} to chart.</p>
        ) : (
          <div className="allocation-chart__graphic" role="img" aria-labelledby={titleId}>
            <ResponsiveContainer width="100%" height={showsLegend ? 280 : 168}>
              <PieChart accessibilityLayer={false}>
                <Pie data={sliceData} isAnimationActive={false} dataKey="value" nameKey="name" cx="50%" cy="50%" outerRadius={showsLegend ? 90 : 80}>
                  {sliceData.map((slice) => (
                    <Cell key={slice.name} fill={slice.color} />
                  ))}
                </Pie>
                <Tooltip
                  content={({ active, payload }) => {
                    if (!active || !payload || payload.length === 0) {
                      return null
                    }
                    return (
                      <AllocationTooltipContent
                        {...readAllocationTooltipEntry(payload[0])}
                        valueLabel={sized.valueLabel}
                        percentageLabel={sized.percentageLabel}
                      />
                    )
                  }}
                />
                {showsLegend && <Legend />}
              </PieChart>
            </ResponsiveContainer>
          </div>
        )}
        {showsInvested ? (
          <div className="allocation-chart__legend-scroll" role="region" aria-labelledby={titleId} tabIndex={0}>
            {legendTable}
          </div>
        ) : (
          legendTable
        )}
      </div>
    </div>
  )
}
