import { Table, TableBody, TableHeader, TableHeaderCell, TableRow } from '@fluentui/react-components'
import EmptyState from './EmptyState'
import type { OpenLotDto } from '../api/types'
import DataTableCell from './grid/DataTableCell'
import ErrorState from './ErrorState'
import LoadingState from './LoadingState'
import NumberField from './NumberField'
import { formatN2, formatN8, formatShortDate, QUANTITY_DECIMALS } from '../utils/formatters'
import { isAllocationExact, isLotOverAllocated, sumAllocations } from '../utils/lotAllocation'
import './LotAllocationPicker.css'

interface LotAllocationPickerProps {
  openLots: OpenLotDto[]
  isLoading: boolean
  error: string | null
  onRetry: () => void
  saleQuantity: number
  allocations: Record<string, string>
  onChange: (sourceTransactionId: string, value: string) => void
  errorMessage: string | null
}

export default function LotAllocationPicker({
  openLots,
  isLoading,
  error,
  onRetry,
  saleQuantity,
  allocations,
  onChange,
  errorMessage,
}: LotAllocationPickerProps) {
  if (isLoading) {
    return <LoadingState message="Loading open lots…" />
  }

  if (error) {
    return <ErrorState message={error} onRetry={onRetry} />
  }

  if (openLots.length === 0) {
    return <EmptyState>No open lots available for this holding.</EmptyState>
  }

  const allocated = sumAllocations(allocations)
  const matches = isAllocationExact(allocated, saleQuantity)

  return (
    <div className="lot-allocation-picker">
      <Table className="lot-allocation-picker__table data-table" aria-label="Open lots">
        <TableHeader>
          <TableRow>
            <TableHeaderCell>Purchase date</TableHeaderCell>
            <TableHeaderCell className="data-table__col--numeric">Remaining</TableHeaderCell>
            <TableHeaderCell className="data-table__col--numeric">Unit cost</TableHeaderCell>
            <TableHeaderCell className="data-table__col--numeric">Allocate</TableHeaderCell>
          </TableRow>
        </TableHeader>
        <TableBody>
          {openLots.map((lot) => {
            const value = allocations[lot.sourceTransactionId] ?? ''
            const overAllocated = isLotOverAllocated(lot, value)
            const dateLabel = formatShortDate(lot.date)
            return (
              <TableRow key={lot.sourceTransactionId}>
                <DataTableCell label="Purchase date">{dateLabel}</DataTableCell>
                <DataTableCell label="Remaining" className="data-table__col--numeric">
                  {formatN8(lot.remainingQuantity)}
                </DataTableCell>
                <DataTableCell label="Unit cost" className="data-table__col--numeric">
                  {formatN2(lot.unitCost)}
                </DataTableCell>
                <DataTableCell label="Allocate" className="data-table__col--numeric">
                  <NumberField
                    decimals={QUANTITY_DECIMALS}
                    value={value}
                    onValueChange={(allocated) => onChange(lot.sourceTransactionId, allocated)}
                    aria-label={`Allocate quantity from the lot purchased ${dateLabel}`}
                    validationState={overAllocated ? 'error' : 'none'}
                    validationMessage={overAllocated ? `Exceeds the ${formatN8(lot.remainingQuantity)} remaining on this lot.` : undefined}
                  />
                </DataTableCell>
              </TableRow>
            )
          })}
        </TableBody>
      </Table>

      {saleQuantity <= 0 ? (
        <p className="lot-allocation-picker__summary--mismatch">Enter a sale quantity, then allocate it across the lots above.</p>
      ) : (
        <p className={matches ? 'lot-allocation-picker__summary--match' : 'lot-allocation-picker__summary--mismatch'}>
          Allocated {formatN8(allocated)} of {formatN8(saleQuantity)}
          {!matches && ` (${formatN8(Math.abs(saleQuantity - allocated))} ${allocated < saleQuantity ? 'remaining' : 'over'})`}
        </p>
      )}

      {errorMessage && <p className="lot-allocation-picker__error" role="alert">{errorMessage}</p>}
    </div>
  )
}
