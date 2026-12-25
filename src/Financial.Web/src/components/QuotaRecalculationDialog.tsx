import { useEffect, useRef, type ReactNode } from 'react'
import {
  Checkbox,
  Field,
  Input,
  MessageBar,
  MessageBarBody,
  Table,
  TableBody,
  TableHeader,
  TableHeaderCell,
  TableRow,
  makeStyles,
  tokens,
} from '@fluentui/react-components'
import type { AssetDetailsDto } from '../api/types'
import EntityFormDialog from './EntityFormDialog'
import ErrorState from './ErrorState'
import LoadingState from './LoadingState'
import MissingValue from './MissingValue'
import DataTableCell from './grid/DataTableCell'
import { useQuotaRecalculation, type CurrentValue, type RecalculationRow, type SeriesFailure } from '../hooks/useQuotaRecalculation'
import { formatAmount, formatN2, formatN8, formatShortDateUtc } from '../utils/formatters'
import { QUOTA_LOOKUP_LOADING, QUOTA_VALUES_UNAVAILABLE, formatQuotaValue, fundHasSubclassesText } from '../utils/fundQuotas'

const useStyles = makeStyles({
  surface: {
    width: `calc(100vw - 2 * ${tokens.spacingHorizontalL})`,
    maxWidth: '960px',
  },
  content: {
    display: 'flex',
    flexDirection: 'column',
    gap: tokens.spacingVerticalM,
  },
  text: {
    margin: 0,
  },
  gridWrapper: {
    overflowX: 'auto',
  },
  quotaDate: {
    minWidth: '10rem',
  },
  competence: {
    color: tokens.colorNeutralForeground3,
  },
})

const NUMERIC = 'data-table__col--numeric'

interface QuotaRecalculationDialogProps {
  asset: AssetDetailsDto
  onCancel: () => void
  onRecalculated: (details: AssetDetailsDto, purchaseCount: number) => void
}

function loadFailureMessage(reason: SeriesFailure | null, cnpj: string | null): string {
  return reason === 'FundHasSubclasses' && cnpj ? fundHasSubclassesText(cnpj) : QUOTA_VALUES_UNAVAILABLE
}

function CurrentValueLine({ value, currency, brokerName }: { value: Exclude<CurrentValue, null>; currency: string; brokerName: string }) {
  if (value === 'noRecentQuote') return <>CVM has no recent quota value to compare with yet.</>
  return (
    <>
      Current value with new quotas: <strong>{formatAmount(value.amount, currency)}</strong> at the CVM quota value of{' '}
      {formatShortDateUtc(value.date)}. Compare it with {brokerName} before applying.
    </>
  )
}

function missingQuotaMessage(count: number): string {
  return count === 1
    ? '1 purchase has no CVM quota. Fix its date or enter it manually.'
    : `${count} purchases have no CVM quota. Fix their dates or enter them manually.`
}

function replaceLabel(count: number): string {
  return count === 1
    ? 'Also replace 1 hand-entered price recorded before today with its CVM quota value'
    : `Also replace ${count} hand-entered prices recorded before today with CVM quota values`
}

function deletionMessage(dates: string[]): string {
  const list = dates.map(formatShortDateUtc).join(', ')
  return dates.length === 1
    ? `This hand-entered price has no CVM quota and will be deleted: ${list}.`
    : `These hand-entered prices have no CVM quota and will be deleted: ${list}.`
}

interface PurchaseRowProps {
  row: RecalculationRow
  currency: string
  monthsFailed: boolean
  onQuotaDateChange: (id: string, date: string) => void
}

interface RowCells {
  newQuantity: ReactNode
  quotaValue: ReactNode
  message?: string
}

function cellsFor(row: RecalculationRow, currency: string, competenceClassName: string, monthsFailed: boolean): RowCells {
  const { quote } = row
  switch (quote.status) {
    case 'found':
      return {
        newQuantity: formatN8(quote.newQuantity),
        quotaValue: (
          <>
            {formatQuotaValue(quote.quote.price, currency)}
            {quote.quote.date !== row.quotaDate && <span className={competenceClassName}> from {formatShortDateUtc(quote.quote.date)}</span>}
          </>
        ),
      }
    case 'pending':
      return monthsFailed
        ? { newQuantity: <MissingValue />, quotaValue: <MissingValue /> }
        : { newQuantity: <MissingValue label="Loading" />, quotaValue: QUOTA_LOOKUP_LOADING }
    case 'missing':
      return { newQuantity: <MissingValue />, quotaValue: <MissingValue />, message: 'No CVM quota for this date.' }
    case 'invalid':
      return { newQuantity: <MissingValue />, quotaValue: <MissingValue />, message: quote.message }
  }
}

function PurchaseRow({ row, currency, monthsFailed, onQuotaDateChange }: PurchaseRowProps) {
  const styles = useStyles()
  const cells = cellsFor(row, currency, styles.competence, monthsFailed)

  return (
    <TableRow>
      <DataTableCell label="Date">{formatShortDateUtc(row.date)}</DataTableCell>
      <DataTableCell label={`Amount (${currency})`} className={NUMERIC}>{formatN2(row.amount)}</DataTableCell>
      <DataTableCell label={`Fees (${currency})`} className={NUMERIC}>{formatN2(row.fees)}</DataTableCell>
      <DataTableCell label="Current quantity" className={NUMERIC}>{formatN8(row.quantity)}</DataTableCell>
      <DataTableCell label="New quantity" className={NUMERIC}>{cells.newQuantity}</DataTableCell>
      <DataTableCell label="Quota value" className={NUMERIC}>{cells.quotaValue}</DataTableCell>
      <DataTableCell label="Quota date used">
        <Field validationState={cells.message ? 'error' : 'none'} validationMessage={cells.message}>
          <Input
            type="date"
            className={styles.quotaDate}
            aria-label={`Quota date for the purchase of ${formatShortDateUtc(row.date)}`}
            value={row.quotaDate}
            onChange={(event) => onQuotaDateChange(row.id, event.target.value)}
          />
        </Field>
      </DataTableCell>
    </TableRow>
  )
}

export default function QuotaRecalculationDialog({ asset, onCancel, onRecalculated }: QuotaRecalculationDialogProps) {
  const styles = useStyles()
  const recalculation = useQuotaRecalculation(asset, onRecalculated)
  const gridRef = useRef<HTMLDivElement | null>(null)
  const isReady = recalculation.status === 'ready'

  useEffect(() => {
    if (isReady) gridRef.current?.querySelector<HTMLInputElement>('input[type="date"]')?.focus()
  }, [isReady])

  return (
    <EntityFormDialog
      title="Recalculate quotas from CVM"
      saveLabel="Recalculate quotas"
      error={recalculation.applyError}
      isSaving={recalculation.isApplying}
      canSave={recalculation.canApply}
      isDirty={recalculation.isDirty}
      surfaceClassName={styles.surface}
      onSave={recalculation.apply}
      onCancel={onCancel}
    >
      {recalculation.status === 'loading' && <LoadingState message="Getting quota values from CVM…" />}
      {recalculation.status === 'loadError' && (
        <ErrorState
          message={loadFailureMessage(recalculation.loadFailure, asset.cnpj)}
          onRetry={recalculation.loadFailure === 'FundHasSubclasses' ? undefined : recalculation.retryLoad}
        />
      )}
      {isReady && (
        <div className={styles.content}>
          <p className={styles.text}>
            Each purchase keeps its date, amount and fees. Its quantity becomes the amount divided by the CVM quota value on its quota date.
          </p>
          {recalculation.monthsFailed && <ErrorState message={QUOTA_VALUES_UNAVAILABLE} onRetry={recalculation.retryLoad} />}
          <div ref={gridRef} className={styles.gridWrapper}>
            <Table className="data-table data-table--fit-content" aria-label="Purchases to recalculate">
              <TableHeader>
                <TableRow>
                  <TableHeaderCell>Date</TableHeaderCell>
                  <TableHeaderCell className={NUMERIC}>Amount ({asset.currency})</TableHeaderCell>
                  <TableHeaderCell className={NUMERIC}>Fees ({asset.currency})</TableHeaderCell>
                  <TableHeaderCell className={NUMERIC}>Current quantity</TableHeaderCell>
                  <TableHeaderCell className={NUMERIC}>New quantity</TableHeaderCell>
                  <TableHeaderCell className={NUMERIC}>Quota value</TableHeaderCell>
                  <TableHeaderCell>Quota date used</TableHeaderCell>
                </TableRow>
              </TableHeader>
              <TableBody>
                {recalculation.rows.map((row) => (
                  <PurchaseRow key={row.id} row={row} currency={asset.currency} monthsFailed={recalculation.monthsFailed} onQuotaDateChange={recalculation.setQuotaDate} />
                ))}
              </TableBody>
            </Table>
          </div>
          {recalculation.currentValue && (
            <p className={styles.text}>
              <CurrentValueLine value={recalculation.currentValue} currency={asset.currency} brokerName={asset.brokerName} />
            </p>
          )}
          {recalculation.manualPriceCount > 0 && (
            <Checkbox
              label={replaceLabel(recalculation.manualPriceCount)}
              checked={recalculation.replaceManualPrices}
              onChange={(_, data) => recalculation.setReplaceManualPrices(data.checked === true)}
            />
          )}
          {recalculation.pricesToDelete.length > 0 && (
            <MessageBar intent="warning">
              <MessageBarBody>{deletionMessage(recalculation.pricesToDelete)}</MessageBarBody>
            </MessageBar>
          )}
          <p role="status" className={styles.text}>
            {recalculation.missingCount > 0 ? missingQuotaMessage(recalculation.missingCount) : ''}
          </p>
        </div>
      )}
    </EntityFormDialog>
  )
}
