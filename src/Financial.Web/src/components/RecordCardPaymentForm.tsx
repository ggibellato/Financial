import { useId, useRef } from 'react'
import { Field, Input, Select, Text } from '@fluentui/react-components'
import { useFieldErrorSummary } from '../hooks/useFieldErrorSummary'
import type { RecordCardPaymentField, RecordCardPaymentForm as RecordCardPaymentFormState } from '../hooks/useRecordCardPaymentForm'
import { formatDayMonthYearUtc, todayIsoDate } from '../utils/formatters'
import { inactiveMarked, selectableBanks } from '../utils/selectableBanks'
import { ACTION_LABELS } from './accountActions'
import ActionErrorAlert from './ActionErrorAlert'
import ErrorState from './ErrorState'
import FieldErrorSummary from './FieldErrorSummary'
import FormSaveActions from './FormSaveActions'
import { useFormPanelStyles } from './formPanelStyles'
import LockedValue from './LockedValue'
import NumberField from './NumberField'
import StatusAnnouncement from './StatusAnnouncement'

const NOTE_MAX_LENGTH = 200

const offersFirstHint = (closingDate: string) =>
  `Paid before the statement closes, this goes to your 0% offers first. To clear the statement's standard balance, pay after ${formatDayMonthYearUtc(closingDate)}.`

interface RecordCardPaymentFormProps {
  paymentForm: RecordCardPaymentFormState
  onCancel: () => void
}

export default function RecordCardPaymentForm({ paymentForm, onCancel }: RecordCardPaymentFormProps) {
  const styles = useFormPanelStyles()
  const hintId = useId()
  const formRef = useRef<HTMLFormElement | null>(null)
  const amountRef = useRef<HTMLInputElement | null>(null)
  const { summaryRef, summarizedErrors, submitWithSummary } = useFieldErrorSummary(formRef)
  const { isEditing, cardName, currency, banks, openedBankId, values, offersFirstUntil, isLoading, loadError, retry, isSaving, saveError, fieldErrors, setField, submit } =
    paymentForm
  const payingBanks = selectableBanks(banks, values.bankId, openedBankId)
  const hasNoBank = payingBanks.length === 0
  const isLoadingAmount = isLoading && !isEditing && values.amount === ''
  const hint = offersFirstUntil ? offersFirstHint(offersFirstUntil) : ''
  const validation = (field: RecordCardPaymentField) => ({
    validationState: fieldErrors[field] ? ('error' as const) : ('none' as const),
    validationMessage: fieldErrors[field],
  })

  return (
    <form
      ref={formRef}
      className={styles.panel}
      noValidate
      aria-labelledby="record-card-payment-title"
      onSubmit={(event) => {
        event.preventDefault()
        submitWithSummary(submit)
      }}
    >
      <fieldset disabled={isSaving} className={styles.savingFieldset} role="presentation">
        <Text as="h2" id="record-card-payment-title" weight="semibold" size={400}>
          {isEditing ? 'Edit card payment' : ACTION_LABELS.RecordCardPayment}
        </Text>
        {summarizedErrors.length > 0 && <FieldErrorSummary ref={summaryRef} errors={summarizedErrors} />}
        <ActionErrorAlert message={saveError} />
        {loadError && (
          <ErrorState
            message={loadError}
            onRetry={() => {
              retry()
              amountRef.current?.focus()
            }}
          />
        )}
        <div className={styles.grid}>
          <Field label="Date" required {...validation('date')}>
            <Input
              type="date"
              max={todayIsoDate()}
              aria-describedby={hint ? hintId : undefined}
              value={values.date}
              onChange={(event) => setField('date', event.target.value)}
            />
          </Field>
          <Field label="From" required hint={hasNoBank ? `No active bank in ${currency} can pay this card.` : undefined} {...validation('bankId')}>
            <Select value={values.bankId} onChange={(event) => setField('bankId', event.target.value)}>
              <option value="">Select a bank</option>
              {payingBanks.map((bank) => (
                <option key={bank.id} value={bank.id}>
                  {inactiveMarked(bank)}
                </option>
              ))}
            </Select>
          </Field>
          <LockedValue label="To" value={cardName} />
          <NumberField
            ref={amountRef}
            label={`Amount (${currency})`}
            required
            {...validation('amount')}
            aria-busy={isLoadingAmount}
            placeholder={isLoadingAmount ? 'Loading…' : undefined}
            value={values.amount}
            onValueChange={(value) => setField('amount', value)}
          />
          {hint && (
            <Text id={hintId} size={200} className={styles.spanAll}>
              {hint}
            </Text>
          )}
          <Field label="Note" className={styles.spanAll}>
            <Input maxLength={NOTE_MAX_LENGTH} value={values.note} onChange={(event) => setField('note', event.target.value)} />
          </Field>
        </div>
        <StatusAnnouncement message={hint} />
      </fieldset>
      <FormSaveActions
        saveLabel={isEditing ? 'Save' : ACTION_LABELS.RecordCardPayment}
        isSaving={isSaving}
        isSaveDisabled={isLoadingAmount || hasNoBank}
        onCancel={onCancel}
      />
    </form>
  )
}
