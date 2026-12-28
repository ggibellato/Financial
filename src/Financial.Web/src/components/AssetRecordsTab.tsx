import { Fragment, useId, type CSSProperties } from 'react'
import { InfoLabel, Table, TableBody, TableHeader, TableHeaderCell, TableRow } from '@fluentui/react-components'
import { Link } from 'react-router-dom'
import type { AssetComparisonLineDto, AssetFigureDto, AssetRecordComparisonDto, AssetRecordSummaryDto } from '../api/types'
import { useAssetRecordComparison } from '../hooks/useAssetRecordComparison'
import { ASSET_SECTIONS, type AssetSection } from '../utils/assetSections'
import { formatDayMonthYearUtc, formatN2, formatPercent1, inCurrency } from '../utils/formatters'
import { orMissing } from '../utils/orMissing'
import { inactiveMarked } from '../utils/selectableBanks'
import EmptyState from './EmptyState'
import ErrorState from './ErrorState'
import DataTableCell from './grid/DataTableCell'
import LoadingState from './LoadingState'
import TruncatedText from './TruncatedText'
import './AssetRecordsTab.css'

const NUMERIC = 'data-table__col--numeric'

interface RecordColumn {
  id: string
  date: string
  changeLabel: string | null
}

function toColumns(records: AssetRecordSummaryDto[]): RecordColumn[] {
  const oldest = records.length - 1
  return records.map((record, index) => {
    const date = formatDayMonthYearUtc(record.date)
    return { id: record.id, date, changeLabel: index < oldest ? `Change, ${date}` : null }
  })
}

const hasOneCurrency = (section: AssetSection) => section.currencies.length === 1

function FigureCells({ columns, figures, missingAmount }: { columns: RecordColumn[]; figures: AssetFigureDto[]; missingAmount: string }) {
  return columns.map(({ id, date, changeLabel }, index) => (
    <Fragment key={id}>
      <DataTableCell label={date} className={NUMERIC}>
        {orMissing(figures[index].amount, formatN2, missingAmount)}
      </DataTableCell>
      {changeLabel && (
        <DataTableCell label={changeLabel} className={NUMERIC}>
          {orMissing(figures[index].changePercent, formatPercent1)}
        </DataTableCell>
      )}
    </Fragment>
  ))
}

function LineRow({ line, section, columns }: { line: AssetComparisonLineDto; section: AssetSection; columns: RecordColumn[] }) {
  const currencyMark = hasOneCurrency(section) ? '' : inCurrency('', line.currency)
  const marks = inactiveMarked({ name: currencyMark, isActive: line.isActive })
  return (
    <TableRow>
      <DataTableCell label="Line" className="asset-records-tab__name-cell">
        <InfoLabel
          className="asset-records-tab__name"
          label={{ className: 'asset-records-tab__name-text' }}
          infoButton={line.note ? { info: line.note, inline: false } : undefined}
        >
          <TruncatedText text={line.name} />
          {marks && <span className="asset-records-tab__name-marks">{marks}</span>}
        </InfoLabel>
      </DataTableCell>
      <FigureCells columns={columns} figures={line.figures} missingAmount="No value" />
    </TableRow>
  )
}

function SectionTable({ section, comparison, columns }: { section: AssetSection; comparison: AssetRecordComparisonDto; columns: RecordColumn[] }) {
  const titleId = useId()
  const lines = comparison.lines.filter((line) => line.section === section.value)
  const total = comparison.totals.find((candidate) => candidate.section === section.value)
  if (lines.length === 0) return null

  return (
    <section>
      <h2 id={titleId} className="asset-records-tab__title">
        {hasOneCurrency(section) ? inCurrency(section.label, section.currencies[0]) : section.label}
      </h2>
      <Table className="asset-records-tab__table data-table" aria-labelledby={titleId}>
        <TableHeader>
          <TableRow>
            <TableHeaderCell className="asset-records-tab__name-cell">Line</TableHeaderCell>
            {columns.map(({ id, date, changeLabel }) => (
              <Fragment key={id}>
                <TableHeaderCell className={`${NUMERIC} asset-records-tab__amount-column`}>{date}</TableHeaderCell>
                {changeLabel && (
                  <TableHeaderCell className={`${NUMERIC} asset-records-tab__change-column`} aria-label={changeLabel}>
                    Change
                  </TableHeaderCell>
                )}
              </Fragment>
            ))}
          </TableRow>
        </TableHeader>
        <TableBody>
          {lines.map((line) => (
            <LineRow key={line.assetLineId} line={line} section={section} columns={columns} />
          ))}
        </TableBody>
        {total && (
          <tfoot>
            <TableRow>
              <DataTableCell label="Total" className="asset-records-tab__name-cell">
                Total {section.label}
              </DataTableCell>
              <FigureCells columns={columns} figures={total.figures} missingAmount="No values" />
            </TableRow>
          </tfoot>
        )}
      </Table>
    </section>
  )
}

export default function AssetRecordsTab({ year }: { year: number }) {
  const { comparison, isLoading, error, retry } = useAssetRecordComparison(year)

  if (isLoading) return <LoadingState />
  if (error) return <ErrorState message={error} onRetry={retry} />
  if (!comparison) return null
  if (comparison.records.length === 0) {
    return comparison.hasLaterRecords ? (
      <EmptyState>There are no records up to this year.</EmptyState>
    ) : (
      <EmptyState>
        No records yet. Add one in <Link to="/cashflow/assets-and-insurance">Assets and insurance</Link>.
      </EmptyState>
    )
  }

  const columns = toColumns(comparison.records)
  return (
    <div className="asset-records-tab" role="region" aria-label="Records of assets and insurance" tabIndex={0}>
      <div className="asset-records-tab__sections" style={{ '--record-count': columns.length } as CSSProperties}>
        {ASSET_SECTIONS.map((section) => (
          <SectionTable key={section.value} section={section} comparison={comparison} columns={columns} />
        ))}
      </div>
    </div>
  )
}
