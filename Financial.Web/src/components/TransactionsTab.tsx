import { useId, useRef, useState } from 'react'
import {
  Bar,
  BarChart,
  CartesianGrid,
  LabelList,
  Line,
  LineChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts'
import { Button, Field, Input, Radio, RadioGroup, Select, Table, TableBody, TableHeader, TableHeaderCell, TableRow, Text } from '@fluentui/react-components'
import { AddRegular } from '@fluentui/react-icons'
import EmptyState from './EmptyState'
import type { AssetDetailsDto, TransactionDto } from '../api/types'
import ActionErrorAlert from './ActionErrorAlert'
import ConfirmDeleteDialog from './ConfirmDeleteDialog'
import DiscardChangesDialog from './DiscardChangesDialog'
import ErrorState from './ErrorState'
import FieldErrorSummary from './FieldErrorSummary'
import FilterTabList from './FilterTabList'
import FxProvenanceTooltip from './FxProvenanceTooltip'
import LoadingState from './LoadingState'
import LotAllocationPicker from './LotAllocationPicker'
import QuotaRecalculationDialog from './QuotaRecalculationDialog'
import DataTableCell from './grid/DataTableCell'
import SortableColumnHeader from './grid/SortableColumnHeader'
import { useFormPanelStyles } from './formPanelStyles'
import { useInlineFormDiscardGuard } from '../hooks/useInlineFormDiscardGuard'
import { usePendingDelete } from '../hooks/usePendingDelete'
import { useSortableRows, DATE_DESC_SORT, type SortAccessor } from '../hooks/useSortableRows'
import { useFieldError } from '../hooks/useFieldError'
import { useFieldErrorSummary } from '../hooks/useFieldErrorSummary'
import { useOpenLots } from '../hooks/useOpenLots'
import { useRowFocusRecovery } from '../hooks/useRowFocusRecovery'
import { useSuccessToast } from '../hooks/useSuccessToast'
import type { ChartDisplayMode, EntryMode, TransactionFormField, TransactionMonthBucket } from '../hooks/useTransactions'
import { useTransactions } from '../hooks/useTransactions'
import { PERIOD_FILTER_OPTIONS } from '../utils/periodFilter'
import type { PeriodFilterOption } from '../utils/periodFilter'
import { formatAmount, formatN2, formatN8, formatShortDate, formatShortDateUtc, parseValidatedNumber, SAVING_LABEL } from '../utils/formatters'
import { hasOverAllocatedLot, isAllocationExact, sumAllocations } from '../utils/lotAllocation'
import ActionsColumnHeader from './grid/ActionsColumnHeader'
import RowActionsCell from './grid/RowActionsCell'
import { rowDeleteState, type RowDeleteState } from './grid/rowDeleteState'
import { generalErrorOf } from '../utils/fieldErrors'
import {
  QUOTA_LOOKUP_FAILED,
  formatQuotaValue,
  quotaCountPrompt,
  quotaDateError,
  quotaLookupText,
  type AmountEntry,
  type QuotaLookup,
} from '../utils/fundQuotas'
import { optionalAmount, positiveGross, type CashEffect } from '../utils/transactionTotal'
import CashTotalSummary from './CashTotalSummary'
import './TransactionsTab.css'
import { CHART_TEXT_STYLE } from '../styles/chartText'
import ChartValueLabel from './ChartValueLabel'
import MonthChartBody from './MonthChartBody'

// Matches the blue already established by CreditsTab/PriceHistoryTab
// (docs/ui/forms-data-and-visualisations.md's "Series color" rule) — not a
// neutral/grey, single-series charts are blue on both platforms.
const CHART_COLOR = 'var(--colorBrandForeground1)'

const CHART_MODE_OPTIONS: { value: ChartDisplayMode; label: string }[] = [
  { value: 'Bar', label: 'Bar' },
  { value: 'Line', label: 'Line' },
  { value: 'Table', label: 'Table' },
]

const TRANSACTION_TYPE_OPTIONS = [
  { value: 'Buy', label: 'Buy' },
  { value: 'Sell', label: 'Sell' },
  { value: 'Fee', label: 'Fee' },
  { value: 'Redemption', label: 'Redemption' },
  { value: 'TransferIn', label: 'Transfer in' },
  { value: 'TransferOut', label: 'Transfer out' },
  { value: 'CapitalCall', label: 'Capital call' },
  { value: 'ReturnOfCapital', label: 'Return of capital' },
]

const ENTRY_MODE_OPTIONS: { value: EntryMode; label: string }[] = [
  { value: 'Amount', label: 'Amount' },
  { value: 'QuantityAndPrice', label: 'Quantity and price' },
]

function isEntryMode(value: string): value is EntryMode {
  return ENTRY_MODE_OPTIONS.some((option) => option.value === value)
}

interface QuotaStatusLineProps {
  lookup: QuotaLookup
  entry: AmountEntry | null
  formAmount: string
  formFees: string
  quotaDate: string
  currency: string | null | undefined
  cnpj: string | null | undefined
}

function QuotaStatusLine({ lookup, entry, formAmount, formFees, quotaDate, currency, cnpj }: QuotaStatusLineProps) {
  const styles = useFormPanelStyles()
  if (lookup.status === 'idle') return null
  if (lookup.status === 'error') return <ErrorState message={QUOTA_LOOKUP_FAILED} onRetry={lookup.retry} />

  return (
    <div className={styles.actions}>
      <Text role="status">
        {lookup.status === 'found' ? (
          <>
            Quota value <strong>{formatQuotaValue(lookup.quote.price, currency)}</strong> on{' '}
            <strong>{formatShortDateUtc(lookup.quote.date)}</strong> (CVM)
          </>
        ) : (
          quotaLookupText(lookup, quotaDate, cnpj)
        )}
      </Text>
      {lookup.status === 'found' &&
        (entry ? (
          <Text>
            → <strong>{formatN8(entry.quotas)}</strong> quotas
          </Text>
        ) : (
          <Text>{quotaCountPrompt({ formAmount, formFees }, entry)}</Text>
        ))}
    </div>
  )
}

interface TransactionTotalProps {
  cashEffect: CashEffect
  hasQuantityEffect: boolean
  quantity: string
  unitPrice: string
  fees: string
  withheld: string
  currency: string | null | undefined
}

function TransactionTotal({ cashEffect, hasQuantityEffect, quantity, unitPrice, fees, withheld, currency }: TransactionTotalProps) {
  const feesPart = { label: 'Fees', value: optionalAmount(fees), missing: 'valid fees' }
  if (cashEffect === 'None') {
    // Mirrors Transaction.NetCash: a type with no cash effect of its own still pays its fee, and withheld tax is not applied.
    return <CashTotalSummary heading="Transaction total" cashEffect="Out" gross={null} deductions={[feesPart]} currency={currency} />
  }

  const gross = hasQuantityEffect
    ? { label: 'Quantity × unit price', value: positiveGross(quantity, unitPrice), missing: 'the quantity and unit price' }
    : null
  const withheldPart = { label: 'Withheld', value: optionalAmount(withheld), missing: 'a valid withheld amount' }
  return (
    <CashTotalSummary
      heading="Transaction total"
      cashEffect={cashEffect}
      gross={gross}
      deductions={[feesPart, withheldPart]}
      currency={currency}
    />
  )
}

const SORT_ACCESSORS: Record<string, SortAccessor<TransactionDto>> = {
  date: (t) => new Date(t.date),
  type: (t) => t.type,
  quantity: (t) => t.quantity,
  unitPrice: (t) => t.unitPrice,
  fees: (t) => t.fees,
  withheld: (t) => t.withheld,
  total: (t) => t.netCash,
}

// Purely a display grouping (color coding), independent of the server's TransactionTypeEffect
// table: an outflow-typed transaction reads as "buy-like", an inflow-typed one as "sell-like",
// and a type with no cash effect of its own (a Transfer) as neutral.
const OUTFLOW_TYPES = new Set(['Buy', 'Fee', 'CapitalCall'])
const INFLOW_TYPES = new Set(['Sell', 'Redemption', 'ReturnOfCapital'])

function typeDisplayClass(type: string): string {
  if (OUTFLOW_TYPES.has(type)) return 'transactions-tab__type--buy'
  if (INFLOW_TYPES.has(type)) return 'transactions-tab__type--sell'
  return 'transactions-tab__type--neutral'
}

function typeDisplayLabel(type: string): string {
  return TRANSACTION_TYPE_OPTIONS.find((o) => o.value === type)?.label ?? type
}

function transactionName(transaction: TransactionDto): string {
  return `transaction ${typeDisplayLabel(transaction.type)} ${formatAmount(transaction.netCash, transaction.currency)}, ${formatShortDate(transaction.date)}`
}

interface TransactionRowProps {
  transaction: TransactionDto
  deleteState: RowDeleteState
  onEdit: (t: TransactionDto) => void
  onDelete: (t: TransactionDto) => void
}

function TransactionRow({ transaction, deleteState, onEdit, onDelete }: TransactionRowProps) {
  const date = formatShortDate(transaction.date)
  const typeLabel = typeDisplayLabel(transaction.type)
  const net = formatN2(transaction.netCash)

  return (
    <TableRow>
      <DataTableCell label="Date">{date}</DataTableCell>
      <DataTableCell label="Type" className={typeDisplayClass(transaction.type)}>
        {typeLabel}
      </DataTableCell>
      <DataTableCell label="Quantity" className="data-table__col--numeric">{formatN8(transaction.quantity)}</DataTableCell>
      <DataTableCell label="Unit price" className="data-table__col--numeric">{formatN2(transaction.unitPrice)}</DataTableCell>
      <DataTableCell label="Fees" className="data-table__col--numeric">{formatN2(transaction.fees)}</DataTableCell>
      <DataTableCell label="Withheld" className="data-table__col--numeric">{formatN2(transaction.withheld)}</DataTableCell>
      <DataTableCell label="Net" className="data-table__col--numeric transactions-tab__total">
        {net}
      </DataTableCell>
      <DataTableCell label="FX">
        <FxProvenanceTooltip currency={transaction.currency} fxRateSnapshot={transaction.fxRateSnapshot} />
      </DataTableCell>
      <RowActionsCell
        itemName={transactionName(transaction)}
        {...deleteState}
        onEdit={() => onEdit(transaction)}
        onDelete={() => onDelete(transaction)}
      />
    </TableRow>
  )
}

interface InlineFormProps {
  editingId: string | null
  formDate: string
  formType: string
  formQuantity: string
  formUnitPrice: string
  formFees: string
  formWithheld: string
  formLotAllocations: Record<string, string>
  formTypeHasQuantityEffect: boolean
  formTypeCashEffect: CashEffect | undefined
  typeEffectsLoaded: boolean
  typeEffectsError: string | null
  onRetryTypeEffects: () => void
  requiresLotAllocation: boolean
  isEntryByAmountOffered: boolean
  entryMode: EntryMode
  formAmount: string
  formQuotaDate: string
  quotaLookup: QuotaLookup
  amountEntry: AmountEntry | null
  currency: string | null | undefined
  cnpj: string | null | undefined
  onEntryModeChange: (mode: EntryMode) => void
  isSaving: boolean
  saveError: string | null
  saveErrorFields: Partial<Record<TransactionFormField, string>>
  onFieldChange: (field: TransactionFormField, value: string) => void
  onLotAllocationChange: (sourceTransactionId: string, value: string) => void
  onSave: () => void
  onCancel: () => void
}

function InlineForm({
  editingId,
  formDate,
  formType,
  formQuantity,
  formUnitPrice,
  formFees,
  formWithheld,
  formLotAllocations,
  formTypeHasQuantityEffect,
  formTypeCashEffect,
  typeEffectsLoaded,
  typeEffectsError,
  onRetryTypeEffects,
  requiresLotAllocation,
  isEntryByAmountOffered,
  entryMode,
  formAmount,
  formQuotaDate,
  quotaLookup,
  amountEntry,
  currency,
  cnpj,
  onEntryModeChange,
  isSaving,
  saveError,
  saveErrorFields,
  onFieldChange,
  onLotAllocationChange,
  onSave,
  onCancel,
}: InlineFormProps) {
  const { openLots, isLoading: isLoadingOpenLots, error: openLotsError, retry: retryOpenLots } =
    useOpenLots(requiresLotAllocation)
  const styles = useFormPanelStyles()
  const fieldError = useFieldError(saveErrorFields)
  const title = editingId ? 'Edit transaction' : 'New transaction'

  const saleQuantity = parseValidatedNumber(formQuantity) ?? 0
  const allocatedTotal = sumAllocations(formLotAllocations)
  const allocationSatisfied =
    !requiresLotAllocation ||
    (isAllocationExact(allocatedTotal, saleQuantity) && !hasOverAllocatedLot(openLots, formLotAllocations))
  const formRef = useRef<HTMLFormElement | null>(null)
  const { summaryRef, summarizedErrors, submitWithSummary } = useFieldErrorSummary(formRef)
  const isAmountMode = isEntryByAmountOffered && entryMode === 'Amount'
  const quotaDateMessage = fieldError('formQuotaDate') ?? quotaDateError(formQuotaDate)
  const isWaitingForQuota = isAmountMode && ['loading', 'unavailable', 'error'].includes(quotaLookup.status)
  const withCurrency = (label: string) => (isAmountMode && currency ? `${label} (${currency})` : label)

  if (typeEffectsError) {
    return (
      <div className={styles.panel}>
        <Text as="h2" weight="semibold" size={400}>
          {title}
        </Text>
        <ErrorState message={typeEffectsError} onRetry={onRetryTypeEffects} />
        <div className={styles.actions}>
          <Button appearance="secondary" onClick={onCancel}>
            Cancel
          </Button>
        </div>
      </div>
    )
  }

  return (
    <form
      ref={formRef}
      className={styles.panel}
      noValidate
      onSubmit={(event) => {
        event.preventDefault()
        submitWithSummary(onSave)
      }}
    >
      <fieldset disabled={isSaving} className={styles.savingFieldset} role="presentation">
        <Text as="h2" weight="semibold" size={400}>
          {title}
        </Text>

        {summarizedErrors.length > 0 && <FieldErrorSummary ref={summaryRef} errors={summarizedErrors} />}

        <div className={styles.grid}>
          <Field
            label="Date"
            required
            validationState={fieldError('formDate') ? 'error' : 'none'}
            validationMessage={fieldError('formDate')}
          >
            <Input type="date" value={formDate} onChange={(e) => onFieldChange('formDate', e.target.value)} />
          </Field>

          <Field label="Type">
            <Select value={formType} onChange={(e) => onFieldChange('formType', e.target.value)}>
              {TRANSACTION_TYPE_OPTIONS.map((option) => (
                <option key={option.value} value={option.value}>
                  {option.label}
                </option>
              ))}
            </Select>
          </Field>

          {isEntryByAmountOffered && (
            <Field label="Enter by">
              <RadioGroup
                layout="horizontal"
                className={styles.radioRow}
                value={entryMode}
                onChange={(_event, data) => {
                  if (isEntryMode(data.value)) onEntryModeChange(data.value)
                }}
              >
                {ENTRY_MODE_OPTIONS.map((option) => (
                  <Radio key={option.value} value={option.value} label={option.label} />
                ))}
              </RadioGroup>
            </Field>
          )}

          {isAmountMode && (
            <>
              <Field
                label={withCurrency('Amount')}
                required
                hint="The total paid, including fees."
                validationState={fieldError('formAmount') ? 'error' : 'none'}
                validationMessage={fieldError('formAmount')}
              >
                <Input
                  type="number"
                  step="0.01"
                  min="0"
                  value={formAmount}
                  onChange={(e) => onFieldChange('formAmount', e.target.value)}
                />
              </Field>

              <Field
                label="Quota date"
                required
                hint={
                  <>
                    The fund's conversion date (<span lang="pt-BR">data de cotização</span>). It can be a few business days after the
                    order date.
                  </>
                }
                validationState={quotaDateMessage ? 'error' : 'none'}
                validationMessage={quotaDateMessage}
              >
                <Input type="date" value={formQuotaDate} onChange={(e) => onFieldChange('formQuotaDate', e.target.value)} />
              </Field>
            </>
          )}

          {formTypeHasQuantityEffect && !isAmountMode && (
            <>
              <Field
                label="Quantity"
                required
                validationState={fieldError('formQuantity') ? 'error' : 'none'}
                validationMessage={fieldError('formQuantity')}
              >
                <Input
                  type="number"
                  step="any"
                  min="0"
                  value={formQuantity}
                  onChange={(e) => onFieldChange('formQuantity', e.target.value)}
                />
              </Field>

              <Field
                label="Unit price"
                required
                validationState={fieldError('formUnitPrice') ? 'error' : 'none'}
                validationMessage={fieldError('formUnitPrice')}
              >
                <Input
                  type="number"
                  step="any"
                  min="0"
                  value={formUnitPrice}
                  onChange={(e) => onFieldChange('formUnitPrice', e.target.value)}
                />
              </Field>
            </>
          )}

          <Field
            label={withCurrency('Fees')}
            validationState={fieldError('formFees') ? 'error' : 'none'}
            validationMessage={fieldError('formFees')}
          >
            <Input
              type="number"
              step={isAmountMode ? '0.01' : '0.0001'}
              min="0"
              value={formFees}
              onChange={(e) => onFieldChange('formFees', e.target.value)}
            />
          </Field>

          {!isAmountMode && (
            <Field
              label="Withheld"
              validationState={fieldError('formWithheld') ? 'error' : 'none'}
              validationMessage={fieldError('formWithheld')}
            >
              <Input
                type="number"
                step="0.0001"
                min="0"
                value={formWithheld}
                onChange={(e) => onFieldChange('formWithheld', e.target.value)}
              />
            </Field>
          )}
        </div>

        {isAmountMode && (
          <QuotaStatusLine
            lookup={quotaLookup}
            entry={amountEntry}
            formAmount={formAmount}
            formFees={formFees}
            quotaDate={formQuotaDate}
            currency={currency}
            cnpj={cnpj}
          />
        )}

        {requiresLotAllocation && (
          <LotAllocationPicker
            openLots={openLots}
            isLoading={isLoadingOpenLots}
            error={openLotsError}
            onRetry={retryOpenLots}
            saleQuantity={saleQuantity}
            allocations={formLotAllocations}
            onChange={onLotAllocationChange}
            errorMessage={fieldError('formLotAllocations')}
          />
        )}

        {formTypeCashEffect && !isAmountMode && (
          <TransactionTotal
            cashEffect={formTypeCashEffect}
            hasQuantityEffect={formTypeHasQuantityEffect}
            quantity={formQuantity}
            unitPrice={formUnitPrice}
            fees={formFees}
            withheld={formWithheld}
            currency={currency}
          />
        )}

        <div className={styles.actions}>
          <Button type="submit" appearance="primary" disabled={isSaving || !typeEffectsLoaded || !allocationSatisfied || isWaitingForQuota}>
            {isSaving ? SAVING_LABEL : editingId ? 'Save' : 'Add transaction'}
          </Button>
          <Button type="button" appearance="secondary" onClick={onCancel}>
            Cancel
          </Button>
        </div>
      </fieldset>

      <ActionErrorAlert message={generalErrorOf(saveError, saveErrorFields)} />
    </form>
  )
}

interface TransactionsChartProps {
  chartData: TransactionMonthBucket[]
  selectedFilter: PeriodFilterOption
  selectedChartMode: ChartDisplayMode
  setFilter: (filter: PeriodFilterOption) => void
  setChartMode: (mode: ChartDisplayMode) => void
  compact?: boolean
}

function netInvestedLabel(value: number): string {
  return value !== 0 ? formatN2(value) : ''
}

const NET_INVESTED_COLUMNS = [{ label: 'Net invested', value: (row: TransactionMonthBucket) => row.netInvested }]

function TransactionsChart({
  chartData,
  selectedFilter,
  selectedChartMode,
  setFilter,
  setChartMode,
  compact,
}: TransactionsChartProps) {
  const chartTitleId = useId()
  return (
    <div
      className={`transactions-tab__chart-panel${compact ? ' transactions-tab__chart-panel--compact' : ''}`}
    >
      <div className="transactions-tab__controls">
        <FilterTabList aria-label="Period" options={PERIOD_FILTER_OPTIONS} selected={selectedFilter} onSelect={setFilter} />
        <FilterTabList
          label="View:"
          options={CHART_MODE_OPTIONS}
          selected={selectedChartMode}
          onSelect={setChartMode}
        />
      </div>
      <p id={chartTitleId} className="transactions-tab__chart-title">Net invested by month</p>
      <MonthChartBody title="Net invested by month" rows={chartData} columns={NET_INVESTED_COLUMNS} showTable={selectedChartMode === 'Table'}>
        <div className="transactions-tab__chart-container" role="img" aria-labelledby={chartTitleId}>
          <ResponsiveContainer width="100%" height="100%">
            {selectedChartMode === 'Bar' ? (
              <BarChart accessibilityLayer={false} data={chartData} margin={{ top: 8, right: 16, left: 8, bottom: 8 }}>
                <CartesianGrid strokeDasharray="3 3" />
                <XAxis dataKey="month" tick={CHART_TEXT_STYLE} />
                <YAxis tickFormatter={formatN2} tick={CHART_TEXT_STYLE} width="auto" />
                <Tooltip formatter={(v) => (typeof v === 'number' ? formatN2(v) : v)} />
                <Bar dataKey="netInvested" fill={CHART_COLOR}>
                  <LabelList
                    dataKey="netInvested"
                    content={({ x, y, width, height, value }) => (
                      <ChartValueLabel x={x} y={y} width={width} height={height} value={value} formatValue={netInvestedLabel} />
                    )}
                  />
                </Bar>
              </BarChart>
            ) : (
              <LineChart accessibilityLayer={false} data={chartData} margin={{ top: 8, right: 16, left: 8, bottom: 8 }}>
                <CartesianGrid strokeDasharray="3 3" />
                <XAxis dataKey="month" tick={CHART_TEXT_STYLE} />
                <YAxis tickFormatter={formatN2} tick={CHART_TEXT_STYLE} width="auto" />
                <Tooltip formatter={(v) => (typeof v === 'number' ? formatN2(v) : v)} />
                <Line
                  type="monotone"
                  dataKey="netInvested"
                  stroke={CHART_COLOR}
                  strokeWidth={2}
                  dot={{ r: 3 }}
                />
              </LineChart>
            )}
          </ResponsiveContainer>
        </div>
      </MonthChartBody>
    </div>
  )
}

export default function TransactionsTab() {
  const {
    asset,
    isLoading,
    error,
    retry,
    transactions,
    chartData,
    selectedFilter,
    selectedChartMode,
    setFilter,
    setChartMode,
    isFormVisible,
    isDirty,
    editingId,
    formDate,
    formType,
    formQuantity,
    formUnitPrice,
    formFees,
    formWithheld,
    formLotAllocations,
    formTypeHasQuantityEffect,
    formTypeCashEffect,
    typeEffectsLoaded,
    typeEffectsError,
    retryTypeEffects,
    requiresLotAllocation,
    isEntryByAmountOffered,
    entryMode,
    formAmount,
    formQuotaDate,
    quotaLookup,
    amountEntry,
    setEntryMode,
    isSaving,
    saveError,
    saveErrorFields,
    deletingId,
    deleteError,
    nodeType,
    showNewForm,
    showEditForm,
    cancelForm,
    replaceAsset,
    setFormField,
    setLotAllocation,
    saveForm,
    deleteTransaction,
  } = useTransactions()
  const [isRecalculating, setIsRecalculating] = useState(false)
  const recalculateBlockedId = useId()
  const { showSuccess } = useSuccessToast()

  const finishRecalculation = (details: AssetDetailsDto, purchaseCount: number) => {
    replaceAsset(details)
    setIsRecalculating(false)
    showSuccess(`Quotas recalculated for ${purchaseCount === 1 ? '1 purchase' : `${purchaseCount} purchases`}`)
  }

  const { sortedRows, sortState, requestSort } = useSortableRows(transactions, SORT_ACCESSORS, DATE_DESC_SORT)

  const deletion = usePendingDelete((row: TransactionDto) => deleteTransaction(row.id))
  const guard = useInlineFormDiscardGuard({ isDirty, editingId, showNewForm, showEditForm, cancelForm, requestDelete: deletion.request })
  const regionRef = useRef<HTMLDivElement | null>(null)
  const newTransactionRef = useRef<HTMLButtonElement | null>(null)
  const recordRowFocus = useRowFocusRecovery(regionRef, newTransactionRef, isLoading)

  if (isLoading) {
    return <LoadingState />
  }

  if (error) {
    return <ErrorState message={error} onRetry={retry} />
  }

  if (nodeType !== 'Asset') {
    return (
      <div className="transactions-tab">
        <TransactionsChart
          chartData={chartData}
          selectedFilter={selectedFilter}
          selectedChartMode={selectedChartMode}
          setFilter={setFilter}
          setChartMode={setChartMode}
        />
      </div>
    )
  }

  return (
    <div className="transactions-tab">
      <TransactionsChart
        chartData={chartData}
        selectedFilter={selectedFilter}
        selectedChartMode={selectedChartMode}
        setFilter={setFilter}
        setChartMode={setChartMode}
        compact
      />

      <div className="transactions-tab__toolbar">
        <Button ref={newTransactionRef} appearance="primary" icon={<AddRegular />} onClick={guard.openNewForm}>
          New transaction
        </Button>
        {asset?.canRecalculateQuotas && (
          <>
            <Button
              appearance="primary"
              aria-haspopup="dialog"
              disabledFocusable={isFormVisible}
              aria-describedby={isFormVisible ? recalculateBlockedId : undefined}
              onClick={() => setIsRecalculating(true)}
            >
              Recalculate quotas from CVM
            </Button>
            {isFormVisible && <Text id={recalculateBlockedId}>Save or cancel the open transaction first.</Text>}
          </>
        )}
      </div>

      {isRecalculating && asset && (
        <QuotaRecalculationDialog asset={asset} onCancel={() => setIsRecalculating(false)} onRecalculated={finishRecalculation} />
      )}

      {isFormVisible && (
        <InlineForm
          editingId={editingId}
          formDate={formDate}
          formType={formType}
          formQuantity={formQuantity}
          formUnitPrice={formUnitPrice}
          formFees={formFees}
          formWithheld={formWithheld}
          formLotAllocations={formLotAllocations}
          formTypeHasQuantityEffect={formTypeHasQuantityEffect}
          formTypeCashEffect={formTypeCashEffect}
          typeEffectsLoaded={typeEffectsLoaded}
          typeEffectsError={typeEffectsError}
          onRetryTypeEffects={retryTypeEffects}
          requiresLotAllocation={requiresLotAllocation}
          isEntryByAmountOffered={isEntryByAmountOffered}
          entryMode={entryMode}
          formAmount={formAmount}
          formQuotaDate={formQuotaDate}
          quotaLookup={quotaLookup}
          amountEntry={amountEntry}
          currency={asset?.currency}
          cnpj={asset?.cnpj}
          onEntryModeChange={setEntryMode}
          isSaving={isSaving}
          saveError={saveError}
          saveErrorFields={saveErrorFields}
          onFieldChange={setFormField}
          onLotAllocationChange={setLotAllocation}
          onSave={saveForm}
          onCancel={guard.cancelForm}
        />
      )}

      {transactions.length === 0 ? (
        <EmptyState className="transactions-tab__empty">No transactions yet — nothing has been bought or sold in this holding.</EmptyState>
      ) : (
        <div ref={regionRef} className="transactions-tab__table-wrapper" onFocus={recordRowFocus}>
          <Table className="transactions-tab__table data-table data-table--fit-content" aria-label="Transactions">
            <TableHeader>
              <TableRow>
                <SortableColumnHeader
                  label="Date"
                  columnKey="date"
                  sortDirection={sortState?.columnKey === 'date' ? sortState.direction : undefined}
                  onSort={requestSort}
                />
                <SortableColumnHeader
                  label="Type"
                  columnKey="type"
                  sortDirection={sortState?.columnKey === 'type' ? sortState.direction : undefined}
                  onSort={requestSort}
                />
                <SortableColumnHeader
                  label="Quantity"
                  columnKey="quantity"
                  numeric
                  sortDirection={sortState?.columnKey === 'quantity' ? sortState.direction : undefined}
                  onSort={requestSort}
                />
                <SortableColumnHeader
                  label="Unit price"
                  columnKey="unitPrice"
                  numeric
                  sortDirection={sortState?.columnKey === 'unitPrice' ? sortState.direction : undefined}
                  onSort={requestSort}
                />
                <SortableColumnHeader
                  label="Fees"
                  columnKey="fees"
                  numeric
                  sortDirection={sortState?.columnKey === 'fees' ? sortState.direction : undefined}
                  onSort={requestSort}
                />
                <SortableColumnHeader
                  label="Withheld"
                  columnKey="withheld"
                  numeric
                  sortDirection={sortState?.columnKey === 'withheld' ? sortState.direction : undefined}
                  onSort={requestSort}
                />
                <SortableColumnHeader
                  label="Net"
                  columnKey="total"
                  numeric
                  sortDirection={sortState?.columnKey === 'total' ? sortState.direction : undefined}
                  onSort={requestSort}
                />
                <TableHeaderCell>FX</TableHeaderCell>
                <ActionsColumnHeader />
              </TableRow>
            </TableHeader>
            <TableBody>
              {sortedRows.map((t) => (
                <TransactionRow
                  key={t.id}
                  transaction={t}
                  deleteState={rowDeleteState(deletingId, t.id)}
                  onEdit={guard.openEditForm}
                  onDelete={guard.requestDelete}
                />
              ))}
            </TableBody>
          </Table>
        </div>
      )}

      <ActionErrorAlert message={deleteError} className="transactions-tab__delete-error" />

      {deletion.pendingRow && (
        <ConfirmDeleteDialog
          entityLabel="transaction"
          message={`Delete the ${transactionName(deletion.pendingRow)}? This cannot be undone.`}
          onConfirm={deletion.confirm}
          onCancel={deletion.cancel}
        />
      )}

      <DiscardChangesDialog {...guard.dialogProps} />
    </div>
  )
}
