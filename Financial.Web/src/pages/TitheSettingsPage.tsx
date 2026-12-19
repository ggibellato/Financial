import { useRef, useState } from 'react'
import { Field, Input } from '@fluentui/react-components'
import ActionErrorAlert from '../components/ActionErrorAlert'
import ErrorState from '../components/ErrorState'
import FormSaveActions from '../components/FormSaveActions'
import LoadingState from '../components/LoadingState'
import { useSuccessToast } from '../hooks/useSuccessToast'
import { useTitheSettings } from '../hooks/useTitheSettings'
import './TitheSettingsPage.css'

export const IGNORED_THROUGH_HINT =
  'Investment income dated in or before this month is left out of the tithe; it counts from the month after. ' +
  'Leave it empty to count every month. This is a legacy setting for people who already had dividend records ' +
  'from before investment income counted in the tithe: set it to the last month you have already settled, ' +
  'instead of deleting those records.'

export const SAVED_MESSAGE = 'Tithe settings saved.'

function toMonthValue(date: string | null): string {
  return date ? date.slice(0, 7) : ''
}

function toDateValue(month: string): string | null {
  return month ? `${month}-01` : null
}

function TitheSettingsForm({ storedMonth, isSaving, saveError, onSave }: {
  storedMonth: string
  isSaving: boolean
  saveError: string | null
  onSave: (ignoredThrough: string | null) => Promise<boolean>
}) {
  const [month, setMonth] = useState(storedMonth)
  const monthRef = useRef<HTMLInputElement>(null)
  const { showSuccess } = useSuccessToast()
  const isDirty = month !== storedMonth

  const handleSubmit = async () => {
    if (!isDirty || isSaving) return
    if (await onSave(toDateValue(month))) {
      showSuccess(SAVED_MESSAGE)
      monthRef.current?.focus()
    }
  }

  return (
    <form
      className="tithe-settings-page__form"
      onSubmit={(event) => {
        event.preventDefault()
        void handleSubmit()
      }}
    >
      <Field label="Ignore investment income through" hint={IGNORED_THROUGH_HINT}>
        <Input
          ref={monthRef}
          className="tithe-settings-page__month"
          type="month"
          value={month}
          onChange={(_, data) => setMonth(data.value)}
        />
      </Field>
      <ActionErrorAlert message={saveError} />
      <FormSaveActions saveLabel="Save" isSaving={isSaving} isSaveDisabled={!isDirty} isBusy={isSaving} onCancel={() => setMonth(storedMonth)} />
    </form>
  )
}

export default function TitheSettingsPage() {
  const { ignoredThrough, isLoading, error, retry, isSaving, saveError, save } = useTitheSettings()

  if (isLoading) {
    return <LoadingState message="Loading the tithe settings…" />
  }

  if (error) {
    return <ErrorState message={error} onRetry={retry} />
  }

  return (
    <section className="tithe-settings-page">
      <header>
        <h2>Tithe settings</h2>
      </header>
      <TitheSettingsForm storedMonth={toMonthValue(ignoredThrough)} isSaving={isSaving} saveError={saveError} onSave={save} />
    </section>
  )
}
