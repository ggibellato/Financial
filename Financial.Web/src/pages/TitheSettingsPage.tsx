import { useState } from 'react'
import { Button, Field, Input, Spinner } from '@fluentui/react-components'
import ActionErrorAlert from '../components/ActionErrorAlert'
import ErrorState from '../components/ErrorState'
import LoadingState from '../components/LoadingState'
import { useTitheSettings } from '../hooks/useTitheSettings'
import { SAVING_LABEL } from '../utils/formatters'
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

function TitheSettingsForm({ storedMonth, isSaving, saveError, onSave, onEdit }: {
  storedMonth: string
  isSaving: boolean
  saveError: string | null
  onSave: (ignoredThrough: string | null) => void
  onEdit: () => void
}) {
  const [month, setMonth] = useState(storedMonth)
  const isDirty = month !== storedMonth

  return (
    <form
      className="tithe-settings-page__form"
      onSubmit={(event) => {
        event.preventDefault()
        if (isDirty && !isSaving) onSave(toDateValue(month))
      }}
    >
      <Field label="Ignore investment income through" hint={IGNORED_THROUGH_HINT}>
        <Input
          type="month"
          value={month}
          onChange={(_, data) => {
            setMonth(data.value)
            onEdit()
          }}
        />
      </Field>
      <div className="tithe-settings-page__actions">
        <Button appearance="primary" type="submit" disabled={!isDirty || isSaving}>
          Save
        </Button>
        {isSaving && <Spinner size="tiny" label={SAVING_LABEL} labelPosition="after" />}
      </div>
      <ActionErrorAlert message={saveError} />
    </form>
  )
}

export default function TitheSettingsPage() {
  const { ignoredThrough, isLoading, error, retry, isSaving, saveError, save } = useTitheSettings()
  const [savedMessage, setSavedMessage] = useState<string | undefined>(undefined)

  const handleSave = async (value: string | null) => {
    setSavedMessage(undefined)
    if (await save(value)) setSavedMessage(SAVED_MESSAGE)
  }

  if (isLoading) {
    return <LoadingState message="Loading the tithe settings…" />
  }

  if (error) {
    return <ErrorState message={error} onRetry={retry} />
  }

  const storedMonth = toMonthValue(ignoredThrough)
  return (
    <section className="tithe-settings-page">
      <header>
        <h2>Tithe</h2>
      </header>
      <TitheSettingsForm
        key={storedMonth}
        storedMonth={storedMonth}
        isSaving={isSaving}
        saveError={saveError}
        onSave={(value) => void handleSave(value)}
        onEdit={() => setSavedMessage(undefined)}
      />
      <p role="status" className="tithe-settings-page__saved">
        {savedMessage}
      </p>
    </section>
  )
}
