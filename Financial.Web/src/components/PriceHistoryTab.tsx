import { useEffect, useId, useMemo, useRef } from 'react'
import {
  CartesianGrid,
  DefaultLegendContent,
  Legend,
  Line,
  LineChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts'
import type { DefaultLegendContentProps } from 'recharts'
import { Button, Field, Input, Table, TableBody, TableHeader, TableRow, Text } from '@fluentui/react-components'
import { AddRegular } from '@fluentui/react-icons'
import EmptyState from './EmptyState'
import TruncatedText from './TruncatedText'
import type { AssetPriceSnapshotDto, TransactionDto } from '../api/types'
import ActionErrorAlert from './ActionErrorAlert'
import ConfirmDeleteDialog from './ConfirmDeleteDialog'
import ConfirmDialog from './ConfirmDialog'
import DiscardChangesDialog from './DiscardChangesDialog'
import ErrorState from './ErrorState'
import FilterTabList from './FilterTabList'
import LoadingState from './LoadingState'
import SplitPanel from './SplitPanel'
import DataTableCell from './grid/DataTableCell'
import SortableColumnHeader from './grid/SortableColumnHeader'
import { useFormPanelStyles } from './formPanelStyles'
import { useDiscardPrompt } from '../hooks/useDiscardPrompt'
import { usePendingDelete } from '../hooks/usePendingDelete'
import { useSortableRows, DATE_DESC_SORT, type SortAccessor } from '../hooks/useSortableRows'
import { useFieldError } from '../hooks/useFieldError'
import type { PriceHistoryData, PriceHistoryFormField } from '../hooks/usePriceHistory'
import { usePriceHistory } from '../hooks/usePriceHistory'
import { useRowFocusRecovery } from '../hooks/useRowFocusRecovery'
import { PERIOD_FILTER_OPTIONS } from '../utils/periodFilter'
import {
  formatN2,
  formatShortDate,
  formatSignedN2,
  formatSignedPercentN2,
  MISSING_VALUE_PLACEHOLDER,
  SAVING_LABEL,
} from '../utils/formatters'
import { changesSincePrevious, HISTORY_COPY, MAX_NOTE_LENGTH, type BalanceChange, type HistoryCopy, type HistoryMode } from '../utils/balanceHistory'
import { buildChartData, type ChartPoint } from '../utils/priceHistoryChartData'
import ActionsColumnHeader from './grid/ActionsColumnHeader'
import RowActionsCell from './grid/RowActionsCell'
import { rowDeleteState, type RowDeleteState } from './grid/rowDeleteState'
import { generalErrorOf } from '../utils/fieldErrors'
import './PriceHistoryTab.css'
import { CHART_TEXT_STYLE } from '../styles/chartText'

const DEFAULT_LEFT_WIDTH: Record<HistoryMode, number> = { price: 400, balance: 640 }
const MIN_LEFT_WIDTH = 200
const LINE_COLOR = 'var(--colorBrandForeground1)'
const MANUAL_DOT_COLOR = 'var(--colorStatusWarningForeground3)'
const AUTOMATIC_DOT_COLOR = 'var(--colorBrandForeground1)'
// Same Buy/Sell colors as TransactionsTab.css - keep the two in sync.
const BUY_COLOR = 'var(--colorStatusSuccessForeground1)'
const SELL_COLOR = 'var(--colorStatusDangerForeground3)'
const MARKER_RADIUS = 4

const SOURCE_LABELS: Record<AssetPriceSnapshotDto['source'], string> = {
  Unknown: 'Unknown',
  Manual: 'Manual',
  ProviderValuation: 'Provider valuation',
  Google: 'Google',
  Yahoo: 'Yahoo',
  StatusInvest: 'StatusInvest',
  DicionarioDoInvestidor: 'Dicionario do Investidor',
  Redentia: 'Redentia',
  TesouroTransparente: 'Tesouro Transparente',
}

const PRICE_SORT_ACCESSORS: Record<string, SortAccessor<AssetPriceSnapshotDto>> = {
  date: (entry) => new Date(entry.date),
  price: (entry) => entry.price,
  source: (entry) => SOURCE_LABELS[entry.source],
}

function balanceSortAccessors(changes: Map<string, BalanceChange>): Record<string, SortAccessor<AssetPriceSnapshotDto>> {
  return {
    date: (entry) => new Date(entry.date),
    price: (entry) => entry.price,
    change: (entry) => changes.get(entry.date)?.change,
    changePercent: (entry) => changes.get(entry.date)?.changePercent,
    netFlows: (entry) => entry.netFlowsSincePrevious,
    note: (entry) => entry.sourceReference,
  }
}

interface ColumnDefinition {
  key: string
  label: string
  numeric?: boolean
}

const COLUMNS: Record<HistoryMode, ColumnDefinition[]> = {
  price: [
    { key: 'date', label: 'Date' },
    { key: 'price', label: 'Price', numeric: true },
    { key: 'source', label: 'Source' },
  ],
  balance: [
    { key: 'date', label: 'Date' },
    { key: 'price', label: 'Balance', numeric: true },
    { key: 'change', label: 'Change', numeric: true },
    { key: 'changePercent', label: 'Change %', numeric: true },
    { key: 'netFlows', label: 'Net deposits/withdrawals', numeric: true },
    { key: 'note', label: 'Note' },
  ],
}

function inCurrency(label: string, currency: string): string {
  return currency ? `${label} (${currency})` : label
}

function entryName(copy: HistoryCopy, entry: AssetPriceSnapshotDto): string {
  return `${copy.entryNoun} ${formatShortDate(entry.date)}`
}

function signedOrMissing(value: number | null | undefined, format: (value: number) => string): string {
  return value == null ? MISSING_VALUE_PLACEHOLDER : format(value)
}

interface PriceRowProps {
  mode: HistoryMode
  currency: string
  entry: AssetPriceSnapshotDto
  change: BalanceChange | undefined
  deleteState: RowDeleteState
  onEdit: (entry: AssetPriceSnapshotDto) => void
  onDelete: (entry: AssetPriceSnapshotDto) => void
}

function PriceRow({ mode, currency, entry, change, deleteState, onEdit, onDelete }: PriceRowProps) {
  const copy = HISTORY_COPY[mode]
  return (
    <TableRow>
      <DataTableCell label="Date">{formatShortDate(entry.date)}</DataTableCell>
      <DataTableCell label={inCurrency(copy.valueLabel, currency)} className="data-table__col--numeric price-history-tab__price">
        {formatN2(entry.price)}
      </DataTableCell>
      {mode === 'balance' ? (
        <>
          <DataTableCell label="Change" className="data-table__col--numeric price-history-tab__numeric">
            {signedOrMissing(change?.change, formatSignedN2)}
          </DataTableCell>
          <DataTableCell label="Change %" className="data-table__col--numeric price-history-tab__numeric">
            {signedOrMissing(change?.changePercent, formatSignedPercentN2)}
          </DataTableCell>
          <DataTableCell label="Net deposits/withdrawals" className="data-table__col--numeric price-history-tab__numeric">
            {signedOrMissing(entry.netFlowsSincePrevious, formatSignedN2)}
          </DataTableCell>
          <DataTableCell label="Note" className="price-history-tab__note-cell">
            <TruncatedText text={entry.sourceReference} />
          </DataTableCell>
        </>
      ) : (
        <DataTableCell
          label="Source"
          className={entry.isManual ? 'price-history-tab__source--manual' : 'price-history-tab__source--automatic'}
        >
          <span title={entry.sourceReference ?? undefined}>{SOURCE_LABELS[entry.source]}</span>
        </DataTableCell>
      )}
      <RowActionsCell
        itemName={entryName(copy, entry)}
        {...deleteState}
        onEdit={entry.isManual ? () => onEdit(entry) : undefined}
        onDelete={entry.isManual ? () => onDelete(entry) : undefined}
      />
    </TableRow>
  )
}

interface InlineFormProps {
  mode: HistoryMode
  currency: string
  editingDate: string | null
  formDate: string
  formPrice: string
  formNote: string
  isSaving: boolean
  saveError: string | null
  saveErrorFields: Partial<Record<PriceHistoryFormField, string>>
  onFieldChange: (field: PriceHistoryFormField, value: string) => void
  onSave: () => PriceHistoryFormField | null
  onCancel: () => void
}

function InlineForm({
  mode,
  currency,
  editingDate,
  formDate,
  formPrice,
  formNote,
  isSaving,
  saveError,
  saveErrorFields,
  onFieldChange,
  onSave,
  onCancel,
}: InlineFormProps) {
  const styles = useFormPanelStyles()
  const fieldError = useFieldError(saveErrorFields)
  const copy = HISTORY_COPY[mode]
  const title = editingDate ? copy.editFormTitle : copy.newFormTitle
  const dateRef = useRef<HTMLInputElement | null>(null)
  const valueRef = useRef<HTMLInputElement | null>(null)
  const noteRef = useRef<HTMLInputElement | null>(null)
  const fieldRefs: Record<PriceHistoryFormField, { current: HTMLElement | null }> = {
    formDate: dateRef,
    formPrice: valueRef,
    formNote: noteRef,
  }

  const save = () => {
    const firstInvalid = onSave()
    if (firstInvalid) fieldRefs[firstInvalid].current?.focus()
  }

  useEffect(() => {
    dateRef.current?.focus()
  }, [])

  return (
    <div className={styles.panel}>
      <Text as="h2" weight="semibold" size={400}>
        {title}
      </Text>

      <div className={styles.grid}>
        <Field
          label="Date"
          required
          validationState={fieldError('formDate') ? 'error' : 'none'}
          validationMessage={fieldError('formDate')}
        >
          <Input ref={dateRef} type="date" value={formDate} onChange={(e) => onFieldChange('formDate', e.target.value)} />
        </Field>

        <Field
          label={inCurrency(copy.valueLabel, currency)}
          required
          validationState={fieldError('formPrice') ? 'error' : 'none'}
          validationMessage={fieldError('formPrice')}
        >
          <Input
            ref={valueRef}
            type="number"
            step="0.01"
            min="0"
            value={formPrice}
            onChange={(e) => onFieldChange('formPrice', e.target.value)}
          />
        </Field>

        {mode === 'balance' && (
          <Field
            label="Note"
            hint="For example, XP app 01/11."
            validationState={fieldError('formNote') ? 'error' : 'none'}
            validationMessage={fieldError('formNote')}
          >
            <Input
              ref={noteRef}
              maxLength={MAX_NOTE_LENGTH}
              value={formNote}
              onChange={(e) => onFieldChange('formNote', e.target.value)}
            />
          </Field>
        )}
      </div>

      <div className={styles.actions}>
        <Button appearance="primary" disabled={isSaving} onClick={save}>
          {isSaving ? SAVING_LABEL : editingDate ? 'Save' : copy.addSubmit}
        </Button>
        <Button appearance="secondary" onClick={onCancel}>
          Cancel
        </Button>
      </div>

      <ActionErrorAlert message={generalErrorOf(saveError, saveErrorFields)} />
    </div>
  )
}

interface DotProps {
  cx?: number
  cy?: number
  payload?: ChartPoint
  key?: React.Key | null
}

const DOT_LABELS: Record<ChartPoint['kind'], string> = {
  automatic: 'Automatic',
  manual: 'Manual',
  buy: 'Buy',
  sell: 'Sell',
}

function ChartDot({ cx, cy, payload }: DotProps) {
  if (cx === undefined || cy === undefined || !payload) return <g />
  const r = MARKER_RADIUS
  switch (payload.kind) {
    case 'automatic':
      return <circle className="chart-marker" cx={cx} cy={cy} r={3} fill={AUTOMATIC_DOT_COLOR} />
    case 'manual':
      return <rect className="chart-marker" x={cx - 3} y={cy - 3} width={6} height={6} fill={MANUAL_DOT_COLOR} />
    case 'buy':
      return <polygon className="chart-marker" points={`${cx},${cy - r} ${cx - r},${cy + r} ${cx + r},${cy + r}`} fill={BUY_COLOR} />
    case 'sell':
      return <polygon className="chart-marker" points={`${cx},${cy + r} ${cx - r},${cy - r} ${cx + r},${cy - r}`} fill={SELL_COLOR} />
  }
}

interface ChartTooltipProps {
  active?: boolean
  payload?: { payload: ChartPoint }[]
}

function ChartTooltip({ active, payload }: ChartTooltipProps) {
  const point = active ? payload?.[0]?.payload : undefined
  if (!point) return null

  return (
    <div className="price-history-tab__tooltip">
      <p>{DOT_LABELS[point.kind]}</p>
      <p>{point.date}</p>
      <p>{formatN2(point.value)}</p>
    </div>
  )
}

const LEGEND_PAYLOAD = [
  { value: 'Automatic', type: 'circle' as const, color: AUTOMATIC_DOT_COLOR },
  { value: 'Manual', type: 'square' as const, color: MANUAL_DOT_COLOR },
  { value: 'Buy', type: 'triangle' as const, color: BUY_COLOR },
  { value: 'Sell', type: 'diamond' as const, color: SELL_COLOR },
]

// recharts' <Legend> clones a `content` *element* and injects its own auto-computed payload
// (derived from the chart's Line series) into it, overriding any payload we set on the element
// ourselves. Passing `content` as a function instead lets us apply our payload last.
function ChartLegendContent(props: DefaultLegendContentProps) {
  return <DefaultLegendContent {...props} payload={LEGEND_PAYLOAD} />
}

interface ChartPanelProps {
  copy: HistoryCopy
  entries: AssetPriceSnapshotDto[]
  transactions: TransactionDto[]
}

function ChartPanel({ copy, entries, transactions }: ChartPanelProps) {
  const chartTitleId = useId()
  const chartData = useMemo(() => buildChartData(entries, transactions), [entries, transactions])

  return (
    <div className="price-history-tab__chart-panel">
      <p id={chartTitleId} className="price-history-tab__chart-title">{copy.tabTitle}</p>
      <div className="price-history-tab__chart-container" role="img" aria-labelledby={chartTitleId}>
        <ResponsiveContainer width="100%" height="100%">
          <LineChart accessibilityLayer={false} data={chartData} margin={{ top: 8, right: 16, left: 8, bottom: 8 }}>
            <CartesianGrid strokeDasharray="3 3" />
            <XAxis dataKey="date" tick={CHART_TEXT_STYLE} />
            <YAxis tickFormatter={formatN2} tick={CHART_TEXT_STYLE} width="auto" />
            <Tooltip content={<ChartTooltip />} />
            <Legend content={ChartLegendContent} />
            <Line
              type="monotone"
              dataKey="value"
              name={copy.valueLabel}
              stroke={LINE_COLOR}
              strokeWidth={2}
              dot={(props: DotProps) => <ChartDot key={props.key} {...props} />}
            />
          </LineChart>
        </ResponsiveContainer>
      </div>
    </div>
  )
}

function deleteMessage(mode: HistoryMode, entry: AssetPriceSnapshotDto, isLastEntryOfHoldingWithTransactions: boolean): string {
  if (mode === 'price') return `Delete the ${entryName(HISTORY_COPY.price, entry)}? This cannot be undone.`
  const warning = isLastEntryOfHoldingWithTransactions ? ' This holding will have no current value until you add a balance.' : ''
  return `Delete the balance of ${formatShortDate(entry.date)}?${warning} This cannot be undone.`
}

function PriceHistoryView({ history }: { history: PriceHistoryData }) {
  const {
    mode,
    currency,
    entries,
    hasTransactions,
    filteredEntries,
    filteredTransactions,
    isLoading,
    error,
    retry,
    selectedFilter,
    setFilter,
    isFormVisible,
    editingDate,
    formDate,
    formPrice,
    formNote,
    isDirty,
    pendingReplaceDate,
    isSaving,
    saveError,
    saveErrorFields,
    deletingDate,
    deleteError,
    showNewForm,
    showEditForm,
    cancelForm,
    setFormField,
    saveForm,
    confirmReplace,
    cancelReplace,
    deleteEntry,
  } = history

  const copy = HISTORY_COPY[mode]
  const changes = useMemo(() => changesSincePrevious(entries), [entries])
  const sortAccessors = useMemo(
    () => (mode === 'balance' ? balanceSortAccessors(changes) : PRICE_SORT_ACCESSORS),
    [mode, changes],
  )
  const { sortedRows, sortState, requestSort } = useSortableRows(entries, sortAccessors, DATE_DESC_SORT)
  const discardPrompt = useDiscardPrompt(isDirty)

  const deletion = usePendingDelete((row: AssetPriceSnapshotDto) => deleteEntry(row.date))
  const regionRef = useRef<HTMLDivElement | null>(null)
  const newPriceRef = useRef<HTMLButtonElement | null>(null)
  const recordRowFocus = useRowFocusRecovery(regionRef, newPriceRef, isLoading)
  const wasFormVisible = useRef(isFormVisible)

  useEffect(() => {
    const formJustClosed = wasFormVisible.current && !isFormVisible
    wasFormVisible.current = isFormVisible
    if (formJustClosed && (document.activeElement === null || document.activeElement === document.body)) {
      newPriceRef.current?.focus()
    }
  }, [isFormVisible])

  const openNewForm = () => discardPrompt.confirmDiscard(showNewForm)
  const openEditForm = (entry: AssetPriceSnapshotDto) => discardPrompt.confirmDiscard(() => showEditForm(entry))

  if (isLoading) {
    return <LoadingState />
  }

  if (error) {
    return <ErrorState message={error} onRetry={retry} />
  }

  const toolbar = (
    <div className="price-history-tab__controls">
      <FilterTabList aria-label="Period" options={PERIOD_FILTER_OPTIONS} selected={selectedFilter} onSelect={setFilter} />
    </div>
  )

  const leftPanel = (
    <div className="price-history-tab__left">
      <div className="price-history-tab__table-toolbar">
        <Button ref={newPriceRef} appearance="primary" icon={<AddRegular />} onClick={openNewForm}>
          {copy.addButton}
        </Button>
      </div>

      {isFormVisible && (
        <InlineForm
          mode={mode}
          currency={currency}
          editingDate={editingDate}
          formDate={formDate}
          formPrice={formPrice}
          formNote={formNote}
          isSaving={isSaving}
          saveError={saveError}
          saveErrorFields={saveErrorFields}
          onFieldChange={setFormField}
          onSave={saveForm}
          onCancel={() => discardPrompt.confirmDiscard(cancelForm)}
        />
      )}

      {entries.length === 0 ? (
        <div className="price-history-tab__empty">
          <EmptyState>{copy.emptyText}</EmptyState>
          {mode === 'balance' && !isFormVisible && (
            <Button appearance="primary" icon={<AddRegular />} onClick={openNewForm}>
              {copy.addButton}
            </Button>
          )}
        </div>
      ) : (
        <div ref={regionRef} className="price-history-tab__table-wrapper" onFocus={recordRowFocus}>
          <Table
            className={`price-history-tab__table data-table${mode === 'balance' ? ' data-table--fit-content' : ''}`}
            aria-label={copy.tabTitle}
          >
            <TableHeader>
              <TableRow>
                {COLUMNS[mode].map((column) => (
                  <SortableColumnHeader
                    key={column.key}
                    label={column.numeric && column.key === 'price' ? inCurrency(column.label, currency) : column.label}
                    columnKey={column.key}
                    numeric={column.numeric}
                    sortDirection={sortState?.columnKey === column.key ? sortState.direction : undefined}
                    onSort={requestSort}
                  />
                ))}
                <ActionsColumnHeader />
              </TableRow>
            </TableHeader>
            <TableBody>
              {sortedRows.map((entry) => (
                <PriceRow
                  key={entry.date}
                  mode={mode}
                  currency={currency}
                  entry={entry}
                  change={changes.get(entry.date)}
                  deleteState={rowDeleteState(deletingDate, entry.date)}
                  onEdit={openEditForm}
                  onDelete={deletion.request}
                />
              ))}
            </TableBody>
          </Table>
        </div>
      )}

      <ActionErrorAlert message={deleteError} className="price-history-tab__delete-error" />

      {deletion.pendingRow && (
        <ConfirmDeleteDialog
          entityLabel={copy.entryNoun}
          message={deleteMessage(mode, deletion.pendingRow, entries.length === 1 && hasTransactions)}
          onConfirm={deletion.confirm}
          onCancel={deletion.cancel}
        />
      )}

      <ConfirmDialog
        open={pendingReplaceDate !== null}
        title="Replace balance"
        message={`A balance for ${formatShortDate(pendingReplaceDate)} already exists. Replace it?`}
        confirmLabel="Replace"
        cancelLabel="Cancel"
        onConfirm={confirmReplace}
        onCancel={cancelReplace}
      />

      <DiscardChangesDialog
        open={discardPrompt.isPromptOpen}
        onKeepEditing={discardPrompt.keepEditing}
        onDiscard={discardPrompt.discard}
      />
    </div>
  )

  const rightPanel = (
    <div className="price-history-tab__right">
      <ChartPanel copy={copy} entries={filteredEntries} transactions={filteredTransactions} />
    </div>
  )

  return (
    <div className="price-history-tab">
      {toolbar}
      <div className="price-history-tab__split">
        <SplitPanel
          left={leftPanel}
          right={rightPanel}
          defaultWidth={Math.min(DEFAULT_LEFT_WIDTH[mode], window.innerWidth / 2)}
          minWidth={MIN_LEFT_WIDTH}
        />
      </div>
    </div>
  )
}

export default function PriceHistoryTab() {
  const history = usePriceHistory()
  return <PriceHistoryView key={history.mode} history={history} />
}
