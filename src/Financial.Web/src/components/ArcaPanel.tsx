import { useId } from 'react'
import { Link, mergeClasses, Table, TableBody, TableHeader, TableHeaderCell, TableRow } from '@fluentui/react-components'
import ErrorState from './ErrorState'
import LoadingState from './LoadingState'
import DataTableCell from './grid/DataTableCell'
import { useBrokerArca } from '../hooks/useBrokerArca'
import type { ArcaAllocationDto, HoldingsTotalsDto, PortfolioBreakdownItemDto } from '../api/types'
import { arcaBucketLabel, type ArcaBucket } from '../utils/arcaBucket'
import { formatN2, formatPercentN2 } from '../utils/formatters'
import { amountsCaption, incompleteTotalNotice } from '../utils/holdingsTotals'
import { orMissing } from '../utils/orMissing'
import TruncatedText from './TruncatedText'
import './ArcaPanel.css'

const NOT_PART_OF_ARCA = 'Not part of the ARCA percentages'

interface PanelRow {
  label: string
  portfolioNames?: string | null
  totals: HoldingsTotalsDto
  outsideArca?: boolean
  opensBucket?: ArcaBucket | null
}

interface PanelRowCellsProps {
  row: PanelRow
  isOpen?: boolean
  onOpen?: () => void
}

function PanelRowCells({ row, isOpen = false, onOpen }: PanelRowCellsProps) {
  return (
    <TableRow
      className={mergeClasses(onOpen && 'arca-panel__row--opens', isOpen && 'arca-panel__row--open')}
      aria-current={isOpen ? 'true' : undefined}
      onClick={onOpen}
    >
      <TableHeaderCell scope="row">
        {onOpen ? <Link as="button" type="button">{row.label}</Link> : row.label}
      </TableHeaderCell>
      {row.portfolioNames === undefined ? (
        <DataTableCell label="Portfolios" className="data-table__cell--no-total" />
      ) : (
        <DataTableCell label="Portfolios">
          {orMissing(row.portfolioNames, names => <TruncatedText text={names} />)}
        </DataTableCell>
      )}
      <DataTableCell label="Current value" className="data-table__col--numeric">
        {orMissing(row.totals.marketValue, formatN2)}
      </DataTableCell>
      <DataTableCell label="% of current value" className="data-table__col--numeric">
        {orMissing(row.totals.marketShareOfBase, formatPercentN2, row.outsideArca ? NOT_PART_OF_ARCA : undefined)}
      </DataTableCell>
      <DataTableCell label="Value invested" className="data-table__col--numeric">
        {formatN2(row.totals.invested)}
      </DataTableCell>
      <DataTableCell label="% of value invested" className="data-table__col--numeric">
        {orMissing(row.totals.investedShareOfBase, formatPercentN2, row.outsideArca ? NOT_PART_OF_ARCA : undefined)}
      </DataTableCell>
    </TableRow>
  )
}

function bodyRows(arca: ArcaAllocationDto, portfolios: readonly PortfolioBreakdownItemDto[] | null): PanelRow[] {
  const namesIn = (bucket: ArcaBucket | null) =>
    portfolios?.filter(portfolio => portfolio.arcaBucket === bucket).map(portfolio => portfolio.portfolioName).join(', ') || null
  const bucketRow = (bucket: ArcaBucket | null, label: string, totals: HoldingsTotalsDto): PanelRow => {
    const portfolioNames = namesIn(bucket)
    return { label, portfolioNames, totals, opensBucket: portfolioNames ? bucket : null }
  }
  return [
    ...(arca.reserveFund ? [{ ...bucketRow('ReserveFund', 'Reserve fund (3–12 months of expenses)', arca.reserveFund), outsideArca: true }] : []),
    ...arca.buckets.map(bucket => bucketRow(bucket.bucket, arcaBucketLabel(bucket.bucket), bucket.totals)),
  ]
}

interface ArcaPanelProps {
  portfolios: readonly PortfolioBreakdownItemDto[] | null
  openBucket: ArcaBucket | null
  onOpenBucket: (bucket: ArcaBucket) => void
}

export default function ArcaPanel({ portfolios, openBucket, onOpenBucket }: ArcaPanelProps) {
  const { arca: response, isLoading, error, retry } = useBrokerArca()
  const headingId = useId()

  if (isLoading) return <LoadingState />
  if (error) return <ErrorState message="The ARCA allocation could not be loaded." onRetry={retry} />
  const arca = response?.arca
  if (!response || !arca) return null

  const notice = incompleteTotalNotice(arca.arcaAndReserveFundTotal)
  const hasValuedArca = arca.arcaTotal.holdingCount > arca.arcaTotal.unvaluedHoldingCount
  const footerRows: PanelRow[] = [
    { label: 'ARCA total', totals: arca.arcaTotal },
    { label: 'Grand total (ARCA + Reserve fund)', totals: arca.arcaAndReserveFundTotal, outsideArca: true },
  ]

  return (
    <section className="bordered-section arca-panel" aria-labelledby={headingId}>
      <h3 id={headingId} className="arca-panel__heading">ARCA allocation</h3>
      <p className="arca-panel__caption">{amountsCaption('Percentages are of the ARCA total', response.currencies)}</p>
      <p className="arca-panel__caption">Select a part to see its portfolios in the charts below.</p>
      <div role="status">
        {!hasValuedArca && <p className="arca-panel__notice">No valued holdings in ARCA.</p>}
        {notice && <p className="arca-panel__notice">{notice}</p>}
      </div>
      <div className="arca-panel__scroll" role="region" aria-labelledby={headingId} tabIndex={0}>
        <Table className="data-table data-table--fit-content data-table--value-share arca-panel__table" aria-labelledby={headingId}>
          <TableHeader>
            <TableRow>
              <TableHeaderCell>Bucket</TableHeaderCell>
              <TableHeaderCell>Portfolios</TableHeaderCell>
              <TableHeaderCell className="data-table__col--numeric">Current value</TableHeaderCell>
              <TableHeaderCell className="data-table__col--numeric" aria-label="% of current value">%</TableHeaderCell>
              <TableHeaderCell className="data-table__col--numeric">Value invested</TableHeaderCell>
              <TableHeaderCell className="data-table__col--numeric" aria-label="% of value invested">%</TableHeaderCell>
            </TableRow>
          </TableHeader>
          <TableBody>
            {bodyRows(arca, portfolios).map(row => {
              const bucket = row.opensBucket
              return (
                <PanelRowCells
                  key={row.label}
                  row={row}
                  isOpen={!!bucket && bucket === openBucket}
                  onOpen={bucket ? () => onOpenBucket(bucket) : undefined}
                />
              )
            })}
          </TableBody>
          <tfoot>
            {footerRows.map(row => <PanelRowCells key={row.label} row={row} />)}
          </tfoot>
        </Table>
      </div>
      {arca.notInArca && (
        <p className="arca-panel__caption">
          Portfolios not in ARCA ({orMissing(arca.notInArca.marketValue, formatN2)}) are left out of both totals.
        </p>
      )}
    </section>
  )
}
