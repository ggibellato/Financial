import { useId, useRef } from 'react'
import { Button, Checkbox, Spinner, Table, TableBody, TableHeader, TableHeaderCell, TableRow, Text, makeStyles, tokens } from '@fluentui/react-components'
import { useFieldErrorSummary } from '../hooks/useFieldErrorSummary'
import type { RefundApplicationPanelState, RefundSave } from '../hooks/useRefundApplication'
import { formatCurrency, formatDayMonthYearUtc, inCurrency, SAVING_LABEL } from '../utils/formatters'
import { orMissing } from '../utils/orMissing'
import ActionErrorAlert from './ActionErrorAlert'
import ErrorState from './ErrorState'
import FieldErrorSummary from './FieldErrorSummary'
import { useFormPanelStyles } from './formPanelStyles'
import DataTableCell from './grid/DataTableCell'
import LoadingState from './LoadingState'
import NumberField from './NumberField'
import TruncatedText from './TruncatedText'

const useStyles = makeStyles({
  heading: { margin: 0 },
  tableScroll: { overflowX: 'auto' },
  table: {
    maxWidth: '800px',
    '@media (min-width: 600px)': { minWidth: '520px' },
  },
  targetColumn: { width: '40%' },
  includeColumn: { width: '72px' },
  amountField: { width: '100%', whiteSpace: 'normal', textAlign: 'left' },
  amountControl: { width: '100%' },
  amountInput: { width: '100%', textAlign: 'right', fontVariantNumeric: 'tabular-nums' },
  notApplied: { minHeight: tokens.lineHeightBase300 },
})

interface SaveButtonProps {
  action: RefundSave
  label: string
  busyLabel: string
  saving: RefundSave | null
  disabled?: boolean
  onClick?: () => void
}

function SaveButton({ action, label, busyLabel, saving, disabled = false, onClick }: SaveButtonProps) {
  const isRunning = saving === action
  const isSubmit = action === 'apply'
  return (
    <Button
      type={isSubmit ? 'submit' : 'button'}
      appearance={isSubmit ? 'primary' : 'secondary'}
      disabled={!isRunning && (disabled || saving !== null)}
      disabledFocusable={isRunning}
      icon={isRunning ? <Spinner size="tiny" /> : undefined}
      onClick={(event) => {
        event.currentTarget.focus()
        onClick?.()
      }}
    >
      {isRunning ? busyLabel : label}
    </Button>
  )
}

interface RefundApplicationPanelProps {
  panel: RefundApplicationPanelState
  onClose: () => void
}

function amountFieldId(idPrefix: string, key: string): string {
  return `${idPrefix}-${key}`
}

interface RefundTargetsProps {
  panel: RefundApplicationPanelState
  currency: string
  idPrefix: string
}

function RefundTargets({ panel, currency, idPrefix }: RefundTargetsProps) {
  const styles = useStyles()
  const { rows, saving, setAmount, setIncluded } = panel
  const amountHeader = inCurrency('Amount', currency)

  return (
    <Table className={`data-table ${styles.table}`} aria-label="Where this refund goes">
      <TableHeader>
        <TableRow>
          <TableHeaderCell className={styles.targetColumn}>Target</TableHeaderCell>
          <TableHeaderCell className="data-table__col--numeric">Still owes</TableHeaderCell>
          <TableHeaderCell className="data-table__col--numeric">{amountHeader}</TableHeaderCell>
          <TableHeaderCell className={styles.includeColumn}>Include</TableHeaderCell>
        </TableRow>
      </TableHeader>
      <TableBody>
        {rows.map(({ key, name, target, amount, included, error }) => (
          <TableRow key={key}>
            <DataTableCell label="Target">
              <TruncatedText text={name} />
            </DataTableCell>
            <DataTableCell label="Still owes" className="data-table__col--numeric">
              {orMissing(target.owed, (owed) => formatCurrency(owed, currency), 'Not applicable')}
            </DataTableCell>
            <DataTableCell label={amountHeader} className="data-table__col--numeric">
              <NumberField
                id={amountFieldId(idPrefix, key)}
                aria-label={`Amount for ${name}`}
                fieldClassName={styles.amountField}
                className={styles.amountControl}
                input={{ className: styles.amountInput }}
                value={amount}
                disabled={saving !== null}
                showsInvalidNumberMessage={included}
                validationState={error ? 'error' : 'none'}
                validationMessage={error}
                onValueChange={(value) => setAmount(key, value)}
              />
            </DataTableCell>
            <DataTableCell label="Include">
              <Checkbox
                aria-label={`Include ${name}`}
                checked={included}
                disabled={saving !== null}
                onChange={(_, data) => setIncluded(key, data.checked === true)}
              />
            </DataTableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  )
}

export default function RefundApplicationPanel({ panel, onClose }: RefundApplicationPanelProps) {
  const formStyles = useFormPanelStyles()
  const styles = useStyles()
  const titleId = useId()
  const idPrefix = useId()
  const formRef = useRef<HTMLFormElement | null>(null)
  const { summaryRef, summarizedErrors, submitWithSummary } = useFieldErrorSummary(formRef)
  const { application, loadError, hasChoice, includedCount, notApplied, saving, saveError } = panel
  const shown = loadError ? null : application
  const namedErrors = summarizedErrors.map(({ fieldId, message }) => {
    const name = panel.rows.find(({ key }) => amountFieldId(idPrefix, key) === fieldId)?.name
    return { fieldId, message: name && !message.startsWith(name) ? `${name}: ${message}` : message }
  })

  return (
    <form
      ref={formRef}
      className={formStyles.panel}
      noValidate
      aria-labelledby={titleId}
      onSubmit={(event) => {
        event.preventDefault()
        submitWithSummary(panel.apply)
      }}
    >
      <Text as="h2" id={titleId} tabIndex={-1} weight="semibold" size={400} className={styles.heading}>
        Apply refund
      </Text>
      {summarizedErrors.length > 0 && <FieldErrorSummary ref={summaryRef} errors={namedErrors} />}
      {loadError && <ErrorState message={loadError} onRetry={panel.retry} />}
      {!loadError && !application && <LoadingState message="Loading where this refund can go…" />}
      {shown && (
        <>
          <Text>
            {[panel.description, formatDayMonthYearUtc(panel.date)].filter(Boolean).join(', ')}: <strong>{formatCurrency(shown.refundAmount, shown.currency)}</strong>
          </Text>
          <Text size={200}>Still owes shows each amount on that date, before this refund.</Text>
          <div className={styles.tableScroll}>
            <RefundTargets panel={panel} currency={shown.currency} idPrefix={idPrefix} />
          </div>
          <div role="status" className={styles.notApplied}>
            {notApplied > 0 && (
              <Text>
                <strong>{formatCurrency(notApplied, shown.currency)}</strong> not applied
              </Text>
            )}
          </div>
        </>
      )}
      <ActionErrorAlert message={saveError} />
      <div className={formStyles.actions}>
        {shown && (
          <>
            <SaveButton
              action="apply"
              label={`Apply ${includedCount} ${includedCount === 1 ? 'suggestion' : 'suggestions'}`}
              busyLabel="Applying…"
              saving={saving}
              disabled={includedCount === 0}
            />
            <SaveButton action="leave" label="Leave not applied" busyLabel={SAVING_LABEL} saving={saving} onClick={panel.leaveNotApplied} />
            {hasChoice && <SaveButton action="remove" label="Remove choice" busyLabel="Removing…" saving={saving} onClick={panel.removeChoice} />}
          </>
        )}
        <Button appearance="secondary" disabled={saving !== null} onClick={onClose}>
          {shown && !hasChoice ? 'Decide later' : 'Close'}
        </Button>
      </div>
    </form>
  )
}
