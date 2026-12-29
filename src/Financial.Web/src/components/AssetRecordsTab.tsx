import { Fragment, useId, type CSSProperties } from 'react'
import { mergeClasses, Table, TableBody, TableHeader, TableHeaderCell, TableRow } from '@fluentui/react-components'
import { Link } from 'react-router-dom'
import type { AssetComparisonLineDto, AssetFigureDto, AssetRecordComparisonDto, AssetRecordSummaryDto } from '../api/types'
import { useCanSave } from '../context/AccessContext'
import { useAssetRecordComparison } from '../hooks/useAssetRecordComparison'
import { useVisuallyHiddenStyles } from '../styles/visuallyHidden'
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
const GROUP_END = 'asset-records-tab__group-end'
const BLANK = 'data-table__cell--no-total'
const NO_CHANGE = formatPercent1(0)
const MIN_NOTE_WIDTH = 60
const NOTE_CHARACTER_WIDTH = 7
const CELL_PADDING = 20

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

function noteColumnWidth(longestNote: number): number {
  return Math.max(longestNote * NOTE_CHARACTER_WIDTH + CELL_PADDING, MIN_NOTE_WIDTH)
}

const hasOneCurrency = (section: AssetSection) => section.currencies.length === 1

function ChangeCell({ label, percent }: { label: string; percent: number | null }) {
  const hidden = useVisuallyHiddenStyles()
  const isBlank = percent === null || formatPercent1(Math.abs(percent)) === NO_CHANGE
  return (
    <DataTableCell label={label} className={mergeClasses(NUMERIC, GROUP_END, isBlank && BLANK)}>
      {isBlank ? <span className={hidden.visuallyHidden}>{percent === null ? 'Change not available' : 'No change'}</span> : formatPercent1(percent)}
    </DataTableCell>
  )
}

function FigureCells({ columns, figures, missingAmount }: { columns: RecordColumn[]; figures: AssetFigureDto[]; missingAmount: string }) {
  return columns.map(({ id, date, changeLabel }, index) => (
    <Fragment key={id}>
      <DataTableCell label={date} className={mergeClasses(NUMERIC, !changeLabel && GROUP_END)}>
        {orMissing(figures[index].amount, formatN2, missingAmount)}
      </DataTableCell>
      {changeLabel && <ChangeCell label={changeLabel} percent={figures[index].changePercent} />}
    </Fragment>
  ))
}

function NoteCell({ note }: { note?: string | null }) {
  return (
    <DataTableCell label="Note" className={note ? 'asset-records-tab__note' : BLANK}>
      {note}
    </DataTableCell>
  )
}

interface LineRowProps {
  line: AssetComparisonLineDto
  section: AssetSection
  columns: RecordColumn[]
  hasNotes: boolean
}

function LineRow({ line, section, columns, hasNotes }: LineRowProps) {
  const currencyMark = hasOneCurrency(section) ? '' : inCurrency('', line.currency)
  const marks = inactiveMarked({ name: currencyMark, isActive: line.isActive })
  return (
    <TableRow>
      <DataTableCell label="Line" className="asset-records-tab__name-cell">
        <span className="asset-records-tab__name">
          <TruncatedText text={line.name} />
          {marks && <span className="asset-records-tab__name-marks">{marks}</span>}
        </span>
      </DataTableCell>
      <FigureCells columns={columns} figures={line.figures} missingAmount="No value" />
      {hasNotes && <NoteCell note={line.note} />}
    </TableRow>
  )
}

interface SectionTableProps {
  section: AssetSection
  comparison: AssetRecordComparisonDto
  columns: RecordColumn[]
  hasNotes: boolean
}

function SectionTable({ section, comparison, columns, hasNotes }: SectionTableProps) {
  const titleId = useId()
  const hidden = useVisuallyHiddenStyles()
  const lines = comparison.lines.filter((line) => line.section === section.value)
  const total = comparison.totals.find((candidate) => candidate.section === section.value)
  if (lines.length === 0) return null

  return (
    <section>
      <h2 id={titleId} className="asset-records-tab__title">
        {hasOneCurrency(section) ? inCurrency(section.label, section.currencies[0]) : section.label}
      </h2>
      <Table className="asset-records-tab__table data-table" aria-labelledby={titleId}>
        <colgroup>
          <col className="asset-records-tab__name-column" />
          {columns.map(({ id, changeLabel }) => (
            <Fragment key={id}>
              <col className="asset-records-tab__amount-column" />
              {changeLabel && <col className="asset-records-tab__change-column" />}
            </Fragment>
          ))}
          {hasNotes && <col />}
        </colgroup>
        <TableHeader>
          <TableRow>
            <TableHeaderCell className="asset-records-tab__name-cell">
              <span className={hidden.visuallyHidden}>Line</span>
            </TableHeaderCell>
            {columns.map(({ id, date, changeLabel }) => (
              <TableHeaderCell key={id} colSpan={changeLabel ? 2 : 1} className={mergeClasses('asset-records-tab__date', GROUP_END)}>
                {date}
                {changeLabel && <span className={hidden.visuallyHidden}>, amount and change</span>}
              </TableHeaderCell>
            ))}
            {hasNotes && <TableHeaderCell>Note</TableHeaderCell>}
          </TableRow>
        </TableHeader>
        <TableBody>
          {lines.map((line) => (
            <LineRow key={line.assetLineId} line={line} section={section} columns={columns} hasNotes={hasNotes} />
          ))}
        </TableBody>
        {total && (
          <tfoot>
            <TableRow>
              <DataTableCell label="Total" className="asset-records-tab__name-cell">
                Total {section.label}
              </DataTableCell>
              <FigureCells columns={columns} figures={total.figures} missingAmount="No values" />
              {hasNotes && <NoteCell />}
            </TableRow>
          </tfoot>
        )}
      </Table>
    </section>
  )
}

export default function AssetRecordsTab({ year }: { year: number }) {
  const canSave = useCanSave()
  const { comparison, isLoading, error, retry } = useAssetRecordComparison(year)

  if (isLoading) return <LoadingState />
  if (error) return <ErrorState message={error} onRetry={retry} />
  if (!comparison) return null
  if (comparison.records.length === 0) {
    return comparison.hasLaterRecords ? (
      <EmptyState>There are no records up to this year.</EmptyState>
    ) : (
      <EmptyState>
        No records yet.
        {canSave && (
          <>
            {' '}
            Add one in <Link to="/cashflow/assets-and-insurance">Assets and insurance</Link>.
          </>
        )}
      </EmptyState>
    )
  }

  const columns = toColumns(comparison.records)
  const longestNote = Math.max(...comparison.lines.map((line) => line.note?.length ?? 0))
  const hasNotes = longestNote > 0
  const widths = { '--record-count': columns.length, '--note-width': hasNotes ? `${noteColumnWidth(longestNote)}px` : '0px' } as CSSProperties
  return (
    <div className="asset-records-tab" role="region" aria-label="Records of assets and insurance" tabIndex={0}>
      <div className="asset-records-tab__sections" style={widths}>
        {ASSET_SECTIONS.map((section) => (
          <SectionTable key={section.value} section={section} comparison={comparison} columns={columns} hasNotes={hasNotes} />
        ))}
      </div>
    </div>
  )
}
