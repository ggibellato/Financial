import { useRef } from 'react'
import { Field, Input, Select, Text } from '@fluentui/react-components'
import type { RecordCardPaymentField, RecordCardPaymentForm as RecordCardPaymentFormState } from '../hooks/useRecordCardPaymentForm'
import { formatDayMonthYearUtc, todayIsoDate } from '../utils/formatters'
import { inactiveMarked, selectableBanks } from '../utils/selectableBanks'
import { ACTION_LABELS } from './accountActions'
import ActionErrorAlert from './ActionErrorAlert'
import ErrorState from './ErrorState'
import FormSaveActions from './FormSaveActions'
import { useFormPanelStyles } from './formPanelStyles'
import LockedValue from './LockedValue'
import NumberField from './NumberField'

const NOTE_MAX_LENGTH = 200

const offersFirstHint = (closingDate: string) =>
  `Paid before the statement closes, this goes to your 0% offers first. To clear the statement's standard balance, pay after ${formatDayMonthYearUtc(closingDate)}.`

interface RecordCardPaymentFormProps {
  paymentForm: RecordCardPaymentFormState
  onCancel: () => void
}

export default function RecordCardPaymentForm({ paymentForm, onCancel }: RecordCardPaymentFormProps) {
  const styles = useFormPanelStyles()
  const dateRef = useRef<HTMLInputElement | null>(null)
  const amountRef = useRef<HTMLInputElement | null>(null)
  const bankRef = useRef<HTMLSelectElement | null>(null)
  const noteRef = useRef<HTMLInputElement | null>(null)
  const { isEditing, cardName, currency, banks, openedBankId, values, offersFirstUntil, isLoading, loadError, retry, isSaving, saveError, fieldErrors, setField, submit } =
    paymentForm
  const fieldRefs: Record<RecordCardPaymentField, { current: HTMLElement | null }> = { date: dateRef, amount: amountRef, bankId: bankRef, note: noteRef }
  const payingBanks = selectableBanks(banks, values.bankId, openedBankId)
  const validation = (field: RecordCardPaymentField) => ({
    validationState: fieldErrors[field] ? ('error' as const) : ('none' as const),
    validationMessage: fieldErrors[field],
  })

  return (
    <form
      className={styles.panel}
      noValidate
      aria-labelledby="record-card-payment-title"
      onSubmit={(event) => {
        event.preventDefault()
        const firstInvalid = submit()
        if (firstInvalid) fieldRefs[firstInvalid].current?.focus()
      }}
    >
      <fieldset disabled={isSaving} className={styles.savingFieldset} role="presentation">
        <Text as="h2" id="record-card-payment-title" weight="semibold" size={400}>
          {isEditing ? 'Edit payment' : ACTION_LABELS.RecordCardPayment}
        </Text>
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
          <Field label="Date" required hint={offersFirstUntil ? offersFirstHint(offersFirstUntil) : undefined} {...validation('date')}>
            <Input ref={dateRef} type="date" max={todayIsoDate()} value={values.date} onChange={(event) => setField('date', event.target.value)} />
          </Field>
          <Field label="From" required hint={banks.length === 0 ? `No bank in ${currency} can pay this card.` : undefined} {...validation('bankId')}>
            <Select ref={bankRef} value={values.bankId} onChange={(event) => setField('bankId', event.target.value)}>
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
            placeholder={isLoading && !isEditing ? 'Loading…' : undefined}
            value={values.amount}
            onValueChange={(value) => setField('amount', value)}
          />
          <Field label="Note" className={styles.spanAll} {...validation('note')}>
            <Input ref={noteRef} maxLength={NOTE_MAX_LENGTH} value={values.note} onChange={(event) => setField('note', event.target.value)} />
          </Field>
        </div>
      </fieldset>
      <FormSaveActions saveLabel={isEditing ? 'Save' : ACTION_LABELS.RecordCardPayment} isSaving={isSaving} onCancel={onCancel} />
    </form>
  )
}
