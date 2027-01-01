import { Cell, Legend, Pie, PieChart, ResponsiveContainer, Tooltip } from 'recharts'
import { mergeClasses, Table, TableBody, TableHeader, TableHeaderCell, TableRow } from '@fluentui/react-components'
import DataTableCell from '../grid/DataTableCell'
import TruncatedText from '../TruncatedText'
import { formatN2, formatPercent1 } from '../../utils/formatters'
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

const INVESTED_VALUE_LABEL = 'Invested value'
const INVESTED_PERCENTAGE_LABEL = '% of invested'

function sliceColor(index: number): string {
  return CATEGORICAL_PALETTE[index % CATEGORICAL_PALETTE.length]
}

export interface AllocationChartEntry {
  label: string
  marketValue: number
  percentage: number
  invested?: { value: number; percentage: number }
}

function sumOf(entries: AllocationChartEntry[], amount: (entry: AllocationChartEntry) => number): number {
  return entries.reduce((sum, entry) => sum + amount(entry), 0)
}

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
  headingLevel?: 'h3' | 'h4'
  valueLabel?: string
}

export default function AllocationPieChart({
  title,
  entries,
  headingLevel: Heading = 'h4',
  valueLabel = 'Market value',
}: AllocationPieChartProps) {
  const sliceData = entries.map((entry) => ({
    name: entry.label,
    value: entry.marketValue,
    percentage: entry.percentage,
  }))
  const showsInvested = entries.some((entry) => entry.invested)
  const percentageLabel = showsInvested ? `% of ${valueLabel.toLowerCase()}` : 'Percentage'
  const titleId = `allocation-chart-title-${title.toLowerCase().replace(/\s+/g, '-')}`

  const legendTable = (
    <Table
      className={mergeClasses('allocation-chart__legend', 'data-table', showsInvested && 'data-table--fit-content')}
      aria-labelledby={titleId}
    >
      <TableHeader>
        <TableRow>
          <TableHeaderCell>Label</TableHeaderCell>
          <TableHeaderCell className="data-table__col--numeric">{valueLabel}</TableHeaderCell>
          <TableHeaderCell className="data-table__col--numeric">{percentageLabel}</TableHeaderCell>
          {showsInvested && (
            <>
              <TableHeaderCell className="data-table__col--numeric">{INVESTED_VALUE_LABEL}</TableHeaderCell>
              <TableHeaderCell className="data-table__col--numeric">{INVESTED_PERCENTAGE_LABEL}</TableHeaderCell>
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
              </span>
            </DataTableCell>
            <DataTableCell label={valueLabel} className="data-table__col--numeric">
              {formatN2(entry.marketValue)}
            </DataTableCell>
            <DataTableCell label={percentageLabel} className="data-table__col--numeric">
              {formatPercent1(entry.percentage)}
            </DataTableCell>
            {entry.invested && (
              <>
                <DataTableCell label={INVESTED_VALUE_LABEL} className="data-table__col--numeric">
                  {formatN2(entry.invested.value)}
                </DataTableCell>
                <DataTableCell label={INVESTED_PERCENTAGE_LABEL} className="data-table__col--numeric">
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
            <DataTableCell label="Total">Total (priced holdings)</DataTableCell>
            <DataTableCell label={valueLabel} className="data-table__col--numeric">
              {formatN2(sumOf(entries, (entry) => entry.marketValue))}
            </DataTableCell>
            <DataTableCell label={percentageLabel} className="data-table__cell--no-total" />
            <DataTableCell label={INVESTED_VALUE_LABEL} className="data-table__col--numeric">
              {formatN2(sumOf(entries, (entry) => entry.invested?.value ?? 0))}
            </DataTableCell>
            <DataTableCell label={INVESTED_PERCENTAGE_LABEL} className="data-table__cell--no-total" />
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
        <div className="allocation-chart__graphic" role="img" aria-labelledby={titleId}>
          <ResponsiveContainer width="100%" height={280}>
            <PieChart accessibilityLayer={false}>
              <Pie data={sliceData} dataKey="value" nameKey="name" cx="50%" cy="50%" outerRadius={90}>
                {sliceData.map((slice, index) => (
                  <Cell key={slice.name} fill={sliceColor(index)} />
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
                      valueLabel={valueLabel}
                      percentageLabel={percentageLabel}
                    />
                  )
                }}
              />
              <Legend />
            </PieChart>
          </ResponsiveContainer>
        </div>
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
