import { useState } from 'react'
import { Field, Input, Select, Switch, Textarea } from '@fluentui/react-components'
import type { AccountDto, AssetLineDto, AssetLineUpdateDto } from '../api/types'
import EntityFormDialog from './EntityFormDialog'
import ReadOnlyInput from './ReadOnlyInput'
import { useDialogSubmit } from '../hooks/useDialogSubmit'
import { useDuplicateNameField } from '../hooks/useDuplicateNameField'
import { useEntityForm } from '../hooks/useEntityForm'
import { assetLineSources } from '../utils/assetLineSources'
import { ASSET_SECTIONS, assetSection } from '../utils/assetSections'
import { inactiveMarked } from '../utils/selectableBanks'

const NAME_MAX_LENGTH = 100
const NOTE_MAX_LENGTH = 500
const LOCKED_HINT = "Can't change: this line has values in saved records."

interface AssetLineFormDialogProps {
  assetLine: AssetLineDto | null
  accounts: AccountDto[]
  onCancel: () => void
  onSubmit: (values: AssetLineUpdateDto) => Promise<unknown>
}

function nameProblem(name: string): string {
  if (name.length === 0) return 'Name is required.'
  return name.length > NAME_MAX_LENGTH ? `Name can have at most ${NAME_MAX_LENGTH} characters.` : ''
}

export default function AssetLineFormDialog({ assetLine, accounts, onCancel, onSubmit }: AssetLineFormDialogProps) {
  const isEditing = assetLine !== null
  const isLocked = assetLine?.hasValues === true
  const [name, setName] = useState(assetLine?.name ?? '')
  const [section, setSection] = useState(() => assetSection(assetLine?.section ?? ASSET_SECTIONS[0].value))
  const [currency, setCurrency] = useState(assetLine?.currency ?? section.initialCurrency)
  const [chosenSourceId, setChosenSourceId] = useState(assetLine?.sourceAccountId ?? '')
  const sources = assetLineSources(accounts, currency, assetLine?.sourceAccountId ?? undefined)
  const sourceAccountId = sources.some(({ id }) => id === chosenSourceId) ? chosenSourceId : ''
  const [note, setNote] = useState(assetLine?.note ?? '')
  const [isActive, setIsActive] = useState(assetLine?.isActive ?? true)
  const { isSaving, error, failure, submit } = useDialogSubmit('The asset line could not be saved.')
  const form = useEntityForm({ name, section: section.value, currency, sourceAccountId, note, isActive })

  const trimmedName = name.trim()
  const trimmedNote = note.trim()
  const { nameRef, nameError, summaryError } = useDuplicateNameField(failure, error, `${section.value}/${trimmedName}`)
  const nameValidationMessage = nameProblem(trimmedName)
  const nameMessage = form.shown(nameValidationMessage) || nameError
  const noteValidationMessage = trimmedNote.length > NOTE_MAX_LENGTH ? `Note can have at most ${NOTE_MAX_LENGTH} characters.` : ''

  const changeSection = (value: string) => {
    const next = assetSection(value)
    setSection(next)
    setCurrency(next.initialCurrency)
  }

  const handleSubmit = () => {
    form.revealValidation()
    if (nameValidationMessage || noteValidationMessage) return
    void submit(() =>
      onSubmit({
        name: trimmedName,
        section: section.value,
        currency,
        sourceAccountId: sourceAccountId || null,
        note: trimmedNote || null,
        isActive,
      }),
    )
  }

  return (
    <EntityFormDialog
      title={isEditing ? 'Edit asset line' : 'New asset line'}
      saveLabel={isEditing ? 'Save' : 'Add asset line'}
      error={summaryError}
      isSaving={isSaving}
      isDirty={form.isDirty}
      onSave={handleSubmit}
      onCancel={onCancel}
    >
      <Field label="Name" required validationState={nameMessage ? 'error' : 'none'} validationMessage={nameMessage}>
        <Input ref={nameRef} value={name} onChange={(e) => setName(e.target.value)} />
      </Field>

      {isLocked ? (
        <Field label="Section" hint={LOCKED_HINT}>
          <ReadOnlyInput value={section.label} />
        </Field>
      ) : (
        <Field label="Section" required>
          <Select value={section.value} onChange={(e) => changeSection(e.target.value)}>
            {ASSET_SECTIONS.map(({ value, label }) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </Select>
        </Field>
      )}

      {section.currencies.length > 1 && !isLocked ? (
        <Field label="Currency" required>
          <Select value={currency} onChange={(e) => setCurrency(e.target.value)}>
            {section.currencies.map((code) => (
              <option key={code} value={code}>
                {code}
              </option>
            ))}
          </Select>
        </Field>
      ) : (
        <Field label="Currency" hint={isLocked ? LOCKED_HINT : undefined}>
          <ReadOnlyInput value={currency} />
        </Field>
      )}

      {sources.length > 0 && (
        <Field label="Suggest value from">
          <Select value={sourceAccountId} onChange={(e) => setChosenSourceId(e.target.value)}>
            <option value="">None</option>
            {sources.map((account) => (
              <option key={account.id} value={account.id}>
                {inactiveMarked(account)}
              </option>
            ))}
          </Select>
        </Field>
      )}

      <Field label="Note" {...form.fieldValidation(noteValidationMessage)}>
        <Textarea value={note} onChange={(e) => setNote(e.target.value)} />
      </Field>

      <Field label="Active">
        <Switch checked={isActive} onChange={(e) => setIsActive(e.target.checked)} />
      </Field>
    </EntityFormDialog>
  )
}
