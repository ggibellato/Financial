import {
  Bar,
  BarChart,
  CartesianGrid,
  LabelList,
  Legend,
  Line,
  LineChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts'
import { Button, Field, Input, Select, Table, TableBody, TableHeader, TableHeaderCell, TableRow, Text } from '@fluentui/react-components'
import { AddRegular } from '@fluentui/react-icons'
import { useId, useRef } from 'react'
import EmptyState from './EmptyState'
import type { CreditDto } from '../api/types'
import ActionErrorAlert from './ActionErrorAlert'
import ConfirmDeleteDialog from './ConfirmDeleteDialog'
import DiscardChangesDialog from './DiscardChangesDialog'
import DividendYieldTooltip from './DividendYieldTooltip'
import ErrorState from './ErrorState'
import FieldErrorSummary from './FieldErrorSummary'
import FilterTabList from './FilterTabList'
import FxProvenanceTooltip from './FxProvenanceTooltip'
import LoadingState from './LoadingState'
import DataTableCell from './grid/DataTableCell'
import SortableColumnHeader from './grid/SortableColumnHeader'
import { useFormPanelStyles } from './formPanelStyles'
import { useInlineFormDiscardGuard } from '../hooks/useInlineFormDiscardGuard'
import { usePendingDelete } from '../hooks/usePendingDelete'
import { useSortableRows, DATE_DESC_SORT, type SortAccessor } from '../hooks/useSortableRows'
import { useFieldError } from '../hooks/useFieldError'
import { useFieldErrorSummary } from '../hooks/useFieldErrorSummary'
import type { ChartType, CreditFormField, MonthBucket, ViewMode } from '../hooks/useCredits'
import { useCredits } from '../hooks/useCredits'
import { useRowFocusRecovery } from '../hooks/useRowFocusRecovery'
import { PERIOD_FILTER_OPTIONS } from '../utils/periodFilter'
import { formatAmount, formatN2, formatPercent1, formatShortDate, parseValidatedNumber, SAVING_LABEL } from '../utils/formatters'
import { optionalAmount } from '../utils/transactionTotal'
import CashTotalSummary from './CashTotalSummary'
import { orMissing } from '../utils/orMissing'
import ActionsColumnHeader from './grid/ActionsColumnHeader'
import RowActionsCell from './grid/RowActionsCell'
import { rowDeleteState, type RowDeleteState } from './grid/rowDeleteState'
import { generalErrorOf } from '../utils/fieldErrors'
import './CreditsTab.css'
import { CHART_TEXT_STYLE } from '../styles/chartText'
import ChartValueLabel from './ChartValueLabel'
import MonthChartBody from './MonthChartBody'

const CHART_TYPE_OPTIONS: { value: ChartType; label: string }[] = [
  { value: 'Bar', label: 'Bar' },
  { value: 'Line', label: 'Line' },
  { value: 'Table', label: 'Table' },
]

const VIEW_MODE_OPTIONS: { value: ViewMode; label: string }[] = [
  { value: 'Stacked', label: 'Stacked' },
  { value: 'Grouped', label: 'Grouped' },
]

const SINGLE_TYPE_COLOR = 'var(--colorBrandForeground1)'

const TYPE_COLORS: Record<string, string> = {
  Dividend: 'var(--credit-type-dividend)',
  SecuritiesLendingIncome: 'var(--credit-type-securities-lending-income)',
  JCP: 'var(--credit-type-jcp)',
  Coupon: 'var(--credit-type-coupon)',
}

function typeColor(type: string): string {
  return TYPE_COLORS[type] ?? SINGLE_TYPE_COLOR
}

const SORT_ACCESSORS: Record<string, SortAccessor<CreditDto>> = {
  date: (c) => new Date(c.date),
  type: (c) => c.type,
  value: (c) => c.value,
  withheld: (c) => c.withheld,
  intermediationFee: (c) => c.intermediationFee,
  netAmount: (c) => c.netAmount,
  yieldOnInvested: (c) => c.yieldOnInvested ?? -Infinity,
  yieldOnMarket: (c) => c.yieldOnMarket ?? -Infinity,
}

interface CreditRowProps {
  credit: CreditDto
  deleteState: RowDeleteState
  onEdit: (c: CreditDto) => void
  onDelete: (c: CreditDto) => void
}

const TYPE_CLASSES: Record<string, string> = {
  Dividend: 'credits-tab__type--dividend',
  SecuritiesLendingIncome: 'credits-tab__type--securities-lending-income',
  JCP: 'credits-tab__type--jcp',
  Coupon: 'credits-tab__type--coupon',
}

const TYPE_LABELS: Record<string, string> = {
  Dividend: 'Dividend',
  SecuritiesLendingIncome: 'Securities lending income',
  JCP: 'JCP',
  Coupon: 'Coupon',
}

const DEDUCTION_SIGN_HINT = 'For a correction (negative Value), enter it as a negative amount too.'

function typeLabel(type: string): string {
  return TYPE_LABELS[type] ?? type
}

function creditName(credit: CreditDto): string {
  return `credit ${typeLabel(credit.type)} ${formatAmount(credit.value, credit.currency)}, ${formatShortDate(credit.date)}`
}

function CreditRow({ credit, deleteState, onEdit, onDelete }: CreditRowProps) {
  const typeClass = TYPE_CLASSES[credit.type] ?? 'credits-tab__type--dividend'

  return (
    <TableRow>
      <DataTableCell label="Date">{formatShortDate(credit.date)}</DataTableCell>
      <DataTableCell label="Type" className={typeClass}>{typeLabel(credit.type)}</DataTableCell>
      <DataTableCell label="Value" className="data-table__col--numeric credits-tab__value">
        {formatN2(credit.value)}
      </DataTableCell>
      <DataTableCell label="Withheld" className="data-table__col--numeric">{formatN2(credit.withheld)}</DataTableCell>
      <DataTableCell label="Intermediation fee" className="data-table__col--numeric">{formatN2(credit.intermediationFee)}</DataTableCell>
      <DataTableCell label="Net" className="data-table__col--numeric credits-tab__value">
        {formatN2(credit.netAmount)}
      </DataTableCell>
      <DataTableCell label="Yield (Bought)" className="data-table__col--numeric">
        {orMissing(credit.yieldOnInvested, formatPercent1)}
      </DataTableCell>
      <DataTableCell label="Yield (Current)" className="data-table__col--numeric">
        {orMissing(credit.yieldOnMarket, formatPercent1)}
      </DataTableCell>
      <DataTableCell label="Yield details">
        <DividendYieldTooltip credit={credit} />
      </DataTableCell>
      <DataTableCell label="FX">
        <FxProvenanceTooltip currency={credit.currency} fxRateSnapshot={credit.fxRateSnapshot} />
      </DataTableCell>
      <RowActionsCell
        itemName={creditName(credit)}
        {...deleteState}
        onEdit={() => onEdit(credit)}
        onDelete={() => onDelete(credit)}
      />
    </TableRow>
  )
}

interface InlineFormProps {
  editingId: string | null
  formDate: string
  formType: string
  formValue: string
  formWithheld: string
  formIntermediationFee: string
  formSharesForDividend: string
  isSaving: boolean
  saveError: string | null
  saveErrorFields: Partial<Record<CreditFormField, string>>
  onFieldChange: (field: CreditFormField, value: string) => void
  onSave: () => void
  onCancel: () => void
}

function InlineForm({
  editingId,
  formDate,
  formType,
  formValue,
  formWithheld,
  formIntermediationFee,
  formSharesForDividend,
  isSaving,
  saveError,
  saveErrorFields,
  onFieldChange,
  onSave,
  onCancel,
}: InlineFormProps) {
  const styles = useFormPanelStyles()
  const fieldError = useFieldError(saveErrorFields)
  const formRef = useRef<HTMLFormElement | null>(null)
  const { summaryRef, summarizedErrors, submitWithSummary } = useFieldErrorSummary(formRef)
  const title = editingId ? 'Edit credit' : 'New credit'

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
              {Object.entries(TYPE_LABELS).map(([value, label]) => (
                <option key={value} value={value}>
                  {label}
                </option>
              ))}
            </Select>
          </Field>

          <Field
            label="Value"
            required
            hint="A negative value records a correction to a previous payment."
            validationState={fieldError('formValue') ? 'error' : 'none'}
            validationMessage={fieldError('formValue')}
          >
            <Input type="number" step="0.01" value={formValue} onChange={(e) => onFieldChange('formValue', e.target.value)} />
          </Field>

          <Field
            label="Withheld"
            hint={DEDUCTION_SIGN_HINT}
            validationState={fieldError('formWithheld') ? 'error' : 'none'}
            validationMessage={fieldError('formWithheld')}
          >
            <Input
              type="number"
              step="0.01"
              value={formWithheld}
              onChange={(e) => onFieldChange('formWithheld', e.target.value)}
            />
          </Field>

          <Field
            label="Intermediation fee"
            hint={`Optional. Kept separate from Withheld so brokerage fees and withheld tax stay distinguishable. ${DEDUCTION_SIGN_HINT}`}
            validationState={fieldError('formIntermediationFee') ? 'error' : 'none'}
            validationMessage={fieldError('formIntermediationFee')}
          >
            <Input
              type="number"
              step="0.01"
              value={formIntermediationFee}
              onChange={(e) => onFieldChange('formIntermediationFee', e.target.value)}
            />
          </Field>

          <Field
            label="Shares for this dividend"
            hint="Number of shares that earned this dividend. Leave blank if it applies to your entire position on this date."
            validationState={fieldError('formSharesForDividend') ? 'error' : 'none'}
            validationMessage={fieldError('formSharesForDividend')}
          >
            <Input
              type="number"
              step="1"
              min="0"
              value={formSharesForDividend}
              onChange={(e) => onFieldChange('formSharesForDividend', e.target.value)}
            />
          </Field>
        </div>

        <CashTotalSummary
          heading="Credit total"
          cashEffect="In"
          gross={{ label: 'Value', value: parseValidatedNumber(formValue), missing: 'the value' }}
          deductions={[
            { label: 'Withheld', value: optionalAmount(formWithheld, {}), missing: 'a valid withheld amount' },
            { label: 'Intermediation fee', value: optionalAmount(formIntermediationFee, {}), missing: 'a valid intermediation fee' },
          ]}
          currency={null}
        />

        <div className={styles.actions}>
          <Button type="submit" appearance="primary" disabled={isSaving}>
            {isSaving ? SAVING_LABEL : editingId ? 'Save' : 'Add credit'}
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

function typeValue(type: string) {
  return (bucket: MonthBucket) => bucket.byType[type] ?? 0
}

interface ChartPanelProps {
  chartData: ReturnType<typeof useCredits>['chartData']
  creditTypes: string[]
  selectedMode: ViewMode
  selectedChartType: ChartType
  compact?: boolean
}

function creditLabel(value: number): string {
  return value > 0 ? formatN2(value) : ''
}

function ChartPanel({ chartData, creditTypes, selectedMode, selectedChartType, compact }: ChartPanelProps) {
  const chartTitleId = useId()
  const isStacked = selectedMode === 'Stacked'

  const totalsColumns = [
    ...creditTypes.map((type) => ({ label: typeLabel(type), value: (row: MonthBucket) => row.byType[type] ?? 0 })),
    { label: 'Total', value: (row: MonthBucket) => row.total, isTotal: true },
  ]

  return (
    <div className={`credits-tab__chart-panel${compact ? ' credits-tab__chart-panel--compact' : ''}`}>
      <p id={chartTitleId} className="credits-tab__chart-title">Credits by month</p>
      <MonthChartBody title="Credits by month" rows={chartData} columns={totalsColumns} showTable={selectedChartType === 'Table'}>
        <div className="credits-tab__chart-container" role="img" aria-labelledby={chartTitleId}>
          <ResponsiveContainer width="100%" height="100%">
            {selectedChartType === 'Bar' ? (
              <BarChart accessibilityLayer={false} data={chartData} margin={{ top: 8, right: 16, left: 8, bottom: 8 }}>
                <CartesianGrid strokeDasharray="3 3" />
                <XAxis dataKey="month" tick={CHART_TEXT_STYLE} />
                <YAxis tickFormatter={formatN2} tick={CHART_TEXT_STYLE} width="auto" />
                <Tooltip formatter={(v) => (typeof v === 'number' ? formatN2(v) : v)} />
                <Legend />
                {creditTypes.map((type, index) => (
                  <Bar
                    key={type}
                    dataKey={typeValue(type)}
                    name={typeLabel(type)}
                    fill={typeColor(type)}
                    stackId={isStacked ? 'credits' : undefined}
                  >
                    {(!isStacked || index === creditTypes.length - 1) && (
                      <LabelList
                        dataKey={isStacked ? 'total' : typeValue(type)}
                        content={({ x, y, width, height, value }) => (
                          <ChartValueLabel x={x} y={y} width={width} height={height} value={value} formatValue={creditLabel} />
                        )}
                      />
                    )}
                  </Bar>
                ))}
              </BarChart>
            ) : (
              <LineChart accessibilityLayer={false} data={chartData} margin={{ top: 8, right: 16, left: 8, bottom: 8 }}>
                <CartesianGrid strokeDasharray="3 3" />
                <XAxis dataKey="month" tick={CHART_TEXT_STYLE} />
                <YAxis tickFormatter={formatN2} tick={CHART_TEXT_STYLE} width="auto" />
                <Tooltip formatter={(v) => (typeof v === 'number' ? formatN2(v) : v)} />
                <Legend />
                {isStacked ? (
                  creditTypes.map((type) => (
                    <Line
                      key={type}
                      type="monotone"
                      dataKey={typeValue(type)}
                      name={typeLabel(type)}
                      stroke={typeColor(type)}
                      strokeWidth={2}
                      dot={{ r: 3 }}
                    />
                  ))
                ) : (
                  <Line
                    type="monotone"
                    dataKey="total"
                    name="Total"
                    stroke={SINGLE_TYPE_COLOR}
                    strokeWidth={2}
                    dot={{ r: 3 }}
                  />
                )}
              </LineChart>
            )}
          </ResponsiveContainer>
        </div>
      </MonthChartBody>
    </div>
  )
}

export default function CreditsTab() {
  const {
    credits,
    chartData,
    creditTypes,
    isLoading,
    error,
    retry,
    selectedFilter,
    selectedMode,
    selectedChartType,
    setFilter,
    setMode,
    setChartType,
    isFormVisible,
    isDirty,
    editingId,
    formDate,
    formType,
    formValue,
    formWithheld,
    formIntermediationFee,
    formSharesForDividend,
    isSaving,
    saveError,
    saveErrorFields,
    deletingId,
    deleteError,
    nodeType,
    showNewForm,
    showEditForm,
    cancelForm,
    setFormField,
    saveForm,
    deleteCredit,
  } = useCredits()

  const { sortedRows, sortState, requestSort } = useSortableRows(credits, SORT_ACCESSORS, DATE_DESC_SORT)

  const deletion = usePendingDelete((row: CreditDto) => deleteCredit(row.id))
  const guard = useInlineFormDiscardGuard({ isDirty, editingId, showNewForm, showEditForm, cancelForm, requestDelete: deletion.request })
  const regionRef = useRef<HTMLDivElement | null>(null)
  const newCreditRef = useRef<HTMLButtonElement | null>(null)
  const recordRowFocus = useRowFocusRecovery(regionRef, newCreditRef, isLoading)

  if (isLoading) {
    return <LoadingState />
  }

  if (error) {
    return <ErrorState message={error} onRetry={retry} />
  }

  const isAsset = nodeType === 'Asset'

  const toolbar = (
    <div className="credits-tab__controls">
      <FilterTabList aria-label="Period" options={PERIOD_FILTER_OPTIONS} selected={selectedFilter} onSelect={setFilter} />
      <FilterTabList label="View:" options={CHART_TYPE_OPTIONS} selected={selectedChartType} onSelect={setChartType} />
      {selectedChartType !== 'Table' && (
        <FilterTabList label="Group:" options={VIEW_MODE_OPTIONS} selected={selectedMode} onSelect={setMode} />
      )}
    </div>
  )

  if (!isAsset) {
    return (
      <div className="credits-tab">
        {toolbar}
        <ChartPanel
          chartData={chartData}
          creditTypes={creditTypes}
          selectedMode={selectedMode}
          selectedChartType={selectedChartType}
        />
      </div>
    )
  }

  return (
    <div className="credits-tab">
      {toolbar}

      <ChartPanel
        chartData={chartData}
        creditTypes={creditTypes}
        selectedMode={selectedMode}
        selectedChartType={selectedChartType}
        compact
      />

      <div className="credits-tab__table-toolbar">
        <Button ref={newCreditRef} appearance="primary" icon={<AddRegular />} onClick={guard.openNewForm}>
          New credit
        </Button>
      </div>

      {isFormVisible && (
        <InlineForm
          editingId={editingId}
          formDate={formDate}
          formType={formType}
          formValue={formValue}
          formWithheld={formWithheld}
          formIntermediationFee={formIntermediationFee}
          formSharesForDividend={formSharesForDividend}
          isSaving={isSaving}
          saveError={saveError}
          saveErrorFields={saveErrorFields}
          onFieldChange={setFormField}
          onSave={saveForm}
          onCancel={guard.cancelForm}
        />
      )}

      {credits.length === 0 ? (
        <EmptyState className="credits-tab__empty">No credits yet — no dividend, JCP, coupon or lending income has been recorded for this holding.</EmptyState>
      ) : (
        <div ref={regionRef} className="credits-tab__table-wrapper" onFocus={recordRowFocus}>
          <Table className="credits-tab__table data-table" aria-label="Credits">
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
                  label="Value"
                  columnKey="value"
                  numeric
                  sortDirection={sortState?.columnKey === 'value' ? sortState.direction : undefined}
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
                  label="Intermediation fee"
                  columnKey="intermediationFee"
                  numeric
                  sortDirection={sortState?.columnKey === 'intermediationFee' ? sortState.direction : undefined}
                  onSort={requestSort}
                />
                <SortableColumnHeader
                  label="Net"
                  columnKey="netAmount"
                  numeric
                  sortDirection={sortState?.columnKey === 'netAmount' ? sortState.direction : undefined}
                  onSort={requestSort}
                />
                <SortableColumnHeader
                  label="Yield (Bought)"
                  columnKey="yieldOnInvested"
                  numeric
                  sortDirection={sortState?.columnKey === 'yieldOnInvested' ? sortState.direction : undefined}
                  onSort={requestSort}
                />
                <SortableColumnHeader
                  label="Yield (Current)"
                  columnKey="yieldOnMarket"
                  numeric
                  sortDirection={sortState?.columnKey === 'yieldOnMarket' ? sortState.direction : undefined}
                  onSort={requestSort}
                />
                <TableHeaderCell aria-label="Yield details" />
                <TableHeaderCell>FX</TableHeaderCell>
                <ActionsColumnHeader />
              </TableRow>
            </TableHeader>
            <TableBody>
              {sortedRows.map((c) => (
                <CreditRow
                  key={c.id}
                  credit={c}
                  deleteState={rowDeleteState(deletingId, c.id)}
                  onEdit={guard.openEditForm}
                  onDelete={guard.requestDelete}
                />
              ))}
            </TableBody>
          </Table>
        </div>
      )}

      <ActionErrorAlert message={deleteError} className="credits-tab__delete-error" />

      {deletion.pendingRow && (
        <ConfirmDeleteDialog
          entityLabel="credit"
          message={`Delete the ${creditName(deletion.pendingRow)}? This cannot be undone.`}
          onConfirm={deletion.confirm}
          onCancel={deletion.cancel}
        />
      )}

      <DiscardChangesDialog {...guard.dialogProps} />
    </div>
  )
}
