import { Button, Checkbox, makeStyles, Spinner, Table, TableBody, TableHeader, TableHeaderCell, TableRow, Text, tokens } from '@fluentui/react-components'
import { type ReactNode, useId } from 'react'
import type { TitheMonthDto, TitheSummaryDto } from '../api/types'
import { useCanSave } from '../context/AccessContext'
import { TITHE_DETAIL_LOAD_ERROR, TITHE_HISTORY_LOAD_ERROR, useTithe } from '../hooks/useTithe'
import { formatLongMonthYear, formatMonthInputValue, formatN2, formatSignedN2, SAVING_LABEL, sumPence } from '../utils/formatters'
import type { SectionTotalItem } from '../utils/currencyFooterItems'
import ActionErrorAlert from './ActionErrorAlert'
import CalculationCard, { type CalculationResult } from './CalculationCard'
import DataTableCell from './grid/DataTableCell'
import ErrorState from './ErrorState'
import LoadingState from './LoadingState'
import SummarySection from './SummarySection'
import MissingValue from './MissingValue'

type TitheCarryForwardDto = NonNullable<TitheSummaryDto['carryForward']>

const useStyles = makeStyles({
  carryForward: {
    display: 'flex',
    flexWrap: 'wrap',
    alignItems: 'center',
    columnGap: tokens.spacingHorizontalM,
    marginTop: tokens.spacingVerticalS,
  },
  detail: {
    flexShrink: 0,
    alignSelf: 'flex-start',
  },
  historyScroll: {
    flex: 1,
    minHeight: 0,
    overflow: 'auto',
  },
})

interface TitheTabProps {
  year: number
  month: number
  onSelectMonth: (monthInputValue: string) => void
}

function balanceSuffix(balance: number): 'owed' | 'in credit' | null {
  if (balance > 0) return 'owed'
  if (balance < 0) return 'in credit'
  return null
}

function titheBalanceText(balance: number): string {
  const suffix = balanceSuffix(balance)
  return suffix ? `${formatN2(Math.abs(balance))} ${suffix}` : formatN2(0)
}

function carryInLine(carryForward: TitheCarryForwardDto): SectionTotalItem {
  return {
    label: `Carry-in from ${formatLongMonthYear(carryForward.fromYear, carryForward.fromMonth)}`,
    value: carryForward.included ? formatSignedN2(carryForward.amount) : 'Not included',
  }
}

const BALANCE_TONES = { owed: 'negative', 'in credit': 'positive' } as const

function balanceResult(balance: number): CalculationResult {
  const suffix = balanceSuffix(balance)
  return suffix
    ? { label: `Balance ${suffix}`, value: formatN2(Math.abs(balance)), tone: BALANCE_TONES[suffix] }
    : { label: 'Balance', value: formatN2(0) }
}

function includedCell(carryForward: TitheCarryForwardDto | null | undefined): ReactNode {
  if (!carryForward) return <MissingValue label="No carry-in" />
  return carryForward.included ? 'Yes' : 'No'
}

function TitheDetail({ summary, monthLabel, carryForwardUpdating, carryForwardError, onToggleCarryForward }: {
  summary: TitheSummaryDto
  monthLabel: string
  carryForwardUpdating: boolean
  carryForwardError: string | null
  onToggleCarryForward: (included: boolean) => void
}) {
  const styles = useStyles()
  const canSave = useCanSave()
  const carryForward = summary.carryForward
  return (
    <CalculationCard
      heading={`Tithe for ${monthLabel}`}
      lines={[
        { label: 'Income', value: formatN2(summary.income) },
        { label: 'Investment income', value: formatN2(summary.investmentIncome) },
        { label: 'Income base', value: formatN2(summary.incomeBase), isSubtotal: true },
        { label: 'Tithe (10%)', value: formatN2(summary.calculatedTithe), startsGroup: true },
        { label: 'Tithe paid', value: formatSignedN2(-summary.tithePaid) },
        ...(carryForward ? [carryInLine(carryForward)] : []),
      ]}
      result={balanceResult(summary.titheBalance)}
    >
      {summary.incomeBase === 0 && <Text>No income this month.</Text>}
      <ActionErrorAlert message={carryForwardError} />
      {canSave && carryForward && (
        <div className={styles.carryForward}>
          <Checkbox
            label={`Include ${formatLongMonthYear(carryForward.fromYear, carryForward.fromMonth)}'s balance of ${formatN2(carryForward.amount)}`}
            checked={carryForward.included}
            aria-disabled={carryForwardUpdating}
            onChange={(_, data) => {
              if (!carryForwardUpdating) onToggleCarryForward(data.checked === true)
            }}
          />
          {carryForwardUpdating && <Spinner size="tiny" label={SAVING_LABEL} labelPosition="after" />}
        </div>
      )}
    </CalculationCard>
  )
}

function emphasise(content: ReactNode, isCurrent: boolean): ReactNode {
  return isCurrent ? <strong>{content}</strong> : content
}

interface HistoryColumn {
  label: string
  numeric: boolean
  render: (summary: TitheSummaryDto) => ReactNode
  total?: (summary: TitheSummaryDto) => number
}

const HISTORY_COLUMNS: HistoryColumn[] = [
  { label: 'Income', numeric: true, render: (s) => formatN2(s.income), total: (s) => s.income },
  { label: 'Investment income', numeric: true, render: (s) => formatN2(s.investmentIncome), total: (s) => s.investmentIncome },
  { label: 'Income base', numeric: true, render: (s) => formatN2(s.incomeBase), total: (s) => s.incomeBase },
  { label: 'Tithe (10%)', numeric: true, render: (s) => formatN2(s.calculatedTithe), total: (s) => s.calculatedTithe },
  { label: 'Tithe paid', numeric: true, render: (s) => formatN2(s.tithePaid), total: (s) => s.tithePaid },
  { label: 'Carry-in', numeric: true, render: (s) => formatN2(s.carryForward?.amount ?? 0) },
  { label: 'Included', numeric: false, render: (s) => includedCell(s.carryForward) },
  { label: 'Balance', numeric: true, render: (s) => titheBalanceText(s.titheBalance) },
]

function columnClass({ numeric }: HistoryColumn): string | undefined {
  return numeric ? 'data-table__col--numeric' : undefined
}

function sumInPounds(rows: TitheMonthDto[], value: (summary: TitheSummaryDto) => number): number {
  return sumPence(rows, (row) => value(row.summary)) / 100
}

function TitheHistory({ year, month, rows, labelId, onSelectMonth }: { year: number; month: number; rows: TitheMonthDto[]; labelId: string; onSelectMonth: (monthInputValue: string) => void }) {
  const styles = useStyles()
  return (
    <div className={styles.historyScroll}>
      <Table className="data-table data-table--fit-content" aria-labelledby={labelId}>
        <TableHeader>
          <TableRow>
            <TableHeaderCell>Month</TableHeaderCell>
            {HISTORY_COLUMNS.map((column) => (
              <TableHeaderCell key={column.label} className={columnClass(column)}>
                {column.label}
              </TableHeaderCell>
            ))}
          </TableRow>
        </TableHeader>
        <TableBody>
          {rows.map((row) => {
            const isCurrent = row.year === year && row.month === month
            const monthLabel = formatLongMonthYear(row.year, row.month)
            return (
              <TableRow key={row.month} aria-current={isCurrent ? 'date' : undefined}>
                <DataTableCell label="Month">
                  <Button appearance="transparent" size="small" aria-label={`Show ${monthLabel}`} aria-current={isCurrent ? 'date' : undefined} onClick={() => onSelectMonth(formatMonthInputValue(row.year, row.month))}>
                    {emphasise(monthLabel, isCurrent)}
                  </Button>
                </DataTableCell>
                {HISTORY_COLUMNS.map((column) => (
                  <DataTableCell key={column.label} label={column.label} className={columnClass(column)}>
                    {emphasise(column.render(row.summary), isCurrent)}
                  </DataTableCell>
                ))}
              </TableRow>
            )
          })}
        </TableBody>
        <tfoot>
          <TableRow>
            <DataTableCell label="Total">Total</DataTableCell>
            {HISTORY_COLUMNS.map((column) =>
              column.total ? (
                <DataTableCell key={column.label} label={column.label} className={columnClass(column)}>
                  {formatN2(sumInPounds(rows, column.total))}
                </DataTableCell>
              ) : (
                <DataTableCell key={column.label} label={column.label}>
                  <MissingValue label="Not totalled" />
                </DataTableCell>
              ),
            )}
          </TableRow>
        </tfoot>
      </Table>
    </div>
  )
}

export default function TitheTab({ year, month, onSelectMonth }: TitheTabProps) {
  const styles = useStyles()
  const { detail, history, carryForwardUpdating, carryForwardError, updateCarryForwardInclusion } = useTithe(year, month)
  const monthLabel = formatLongMonthYear(year, month)
  const historyHeadingId = useId()

  return (
    <div className="monthly-page__summary-groups">
      <div className="monthly-page__grids-row">
        <div className={styles.detail}>
          {(detail.isLoading || detail.error || !detail.data) && (
            <Text as="h2" weight="semibold" size={400}>
              Tithe for {monthLabel}
            </Text>
          )}
          {detail.isLoading ? (
            <LoadingState message="Loading the tithe…" />
          ) : detail.error || !detail.data ? (
            <ErrorState message={TITHE_DETAIL_LOAD_ERROR} onRetry={detail.retry} />
          ) : (
            <TitheDetail
              summary={detail.data}
              monthLabel={monthLabel}
              carryForwardUpdating={carryForwardUpdating}
              carryForwardError={carryForwardError}
              onToggleCarryForward={updateCarryForwardInclusion}
            />
          )}
        </div>
        <SummarySection heading={`Tithe by month, ${year}`} headingId={historyHeadingId}>
          {history.isLoading ? (
            <LoadingState message="Loading the tithe history…" />
          ) : history.error || !history.data ? (
            <ErrorState message={TITHE_HISTORY_LOAD_ERROR} onRetry={history.retry} />
          ) : (
            <TitheHistory year={year} month={month} rows={history.data} labelId={historyHeadingId} onSelectMonth={onSelectMonth} />
          )}
        </SummarySection>
      </div>
    </div>
  )
}
