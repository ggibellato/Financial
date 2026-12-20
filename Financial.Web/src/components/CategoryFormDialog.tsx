import { useState } from 'react'
import { Field, Input, MessageBar, MessageBarBody, Select, Switch } from '@fluentui/react-components'
import type { CategoryDto } from '../api/types'
import EntityFormDialog from './EntityFormDialog'
import { useDialogSubmit } from '../hooks/useDialogSubmit'
import { useEntityForm } from '../hooks/useEntityForm'
import { useDuplicateNameField } from '../hooks/useDuplicateNameField'
import { descendantIds, parentOptions, topLevelName } from '../utils/categoryTree'

const TOP_LEVEL = ''

type FieldControl = HTMLInputElement & HTMLSelectElement

interface CategoryFormDialogProps {
  category: CategoryDto | null
  categories: CategoryDto[]
  initialParentId: string | null
  onCancel: () => void
  onSubmit: (name: string, active: boolean, isInvestment: boolean, isTithe: boolean, parentId: string | null) => Promise<unknown>
}

function subcategoryCountLabel(count: number): string {
  return count === 1 ? '1 sub-category' : `${count} sub-categories`
}

function moveNote(category: CategoryDto, categories: CategoryDto[], parent: CategoryDto | undefined): string {
  const subcategoryCount = descendantIds(categories, category.id).length
  const moved = subcategoryCount > 0 ? `this category and its ${subcategoryCountLabel(subcategoryCount)}` : 'this category'
  const destination = parent ? parent.name : 'the top level'
  const oldTop = topLevelName(category)
  const newTop = parent ? topLevelName(parent) : category.name
  const totals = oldTop === newTop ? oldTop : `${oldTop} and ${newTop}`
  return `Moves ${moved} to ${destination}. Totals of ${totals} will change for every month.`
}

export default function CategoryFormDialog({ category, categories, initialParentId, onCancel, onSubmit }: CategoryFormDialogProps) {
  const isEditing = category !== null
  const [name, setName] = useState(category?.name ?? '')
  const [parentId, setParentId] = useState(initialParentId)
  const [active, setActive] = useState(category?.active ?? true)
  const [ownIsInvestment, setOwnIsInvestment] = useState(category?.isInvestment ?? false)
  const [ownIsTithe, setOwnIsTithe] = useState(category?.isTithe ?? false)
  const { isSaving, error, failure, submit } = useDialogSubmit('The category could not be saved.')
  const form = useEntityForm({ name, parentId, active, ownIsInvestment, ownIsTithe })

  const parent = categories.find((option) => option.id === parentId)
  const isInvestment = parent ? parent.isInvestment : ownIsInvestment
  const isTithe = parent ? parent.isTithe : ownIsTithe
  const inheritedHint = parent ? `Inherited from ${topLevelName(parent)}` : undefined
  const isParentChanged = parentId !== initialParentId
  const showsMoveNote = isEditing && isParentChanged && (category.hasReferences || category.hasSubcategories)

  const trimmedName = name.trim()
  const { nameRef, nameError, summaryError } = useDuplicateNameField<FieldControl>(failure, error, JSON.stringify([parentId, trimmedName]))
  const validationMessage = trimmedName.length === 0 ? 'Name is required.' : ''
  const nameMessage = form.shown(validationMessage) || (isParentChanged ? null : nameError)
  const parentMessage = isParentChanged ? nameError : null
  const canSubmit = validationMessage.length === 0

  const handleSubmit = () => {
    form.revealValidation()
    if (!canSubmit) return
    void submit(() => onSubmit(trimmedName, active, isInvestment, isTithe, parentId))
  }

  return (
    <EntityFormDialog
      title={isEditing ? 'Edit category' : 'New category'}
      saveLabel={isEditing ? 'Save' : 'Add category'}
      error={summaryError}
      isSaving={isSaving}
      isDirty={form.isDirty}
      onSave={handleSubmit}
      onCancel={onCancel}
    >
      <Field
        label="Name"
        required
        validationState={nameMessage ? 'error' : 'none'}
        validationMessage={nameMessage}
      >
        <Input ref={isParentChanged ? undefined : nameRef} value={name} onChange={(e) => setName(e.target.value)} />
      </Field>

      <Field label="Parent" validationState={parentMessage ? 'error' : 'none'} validationMessage={parentMessage}>
        <Select
          ref={isParentChanged ? nameRef : undefined}
          value={parentId ?? TOP_LEVEL}
          onChange={(_, data) => setParentId(data.value === TOP_LEVEL ? null : data.value)}
        >
          <option value={TOP_LEVEL}>None (top level)</option>
          {parentOptions(categories, category?.id ?? null).map((option) => (
            <option key={option.id} value={option.id}>
              {option.path}
            </option>
          ))}
        </Select>
      </Field>

      <Field label="Active">
        <Switch checked={active} onChange={(e) => setActive(e.target.checked)} />
      </Field>

      <Field label="Investment" hint={inheritedHint}>
        <Switch checked={isInvestment} disabled={parent !== undefined} onChange={(e) => setOwnIsInvestment(e.target.checked)} />
      </Field>

      <Field label="Tithe" hint={inheritedHint}>
        <Switch checked={isTithe} disabled={parent !== undefined} onChange={(e) => setOwnIsTithe(e.target.checked)} />
      </Field>

      {showsMoveNote && (
        <MessageBar intent="info">
          <MessageBarBody>{moveNote(category, categories, parent)}</MessageBarBody>
        </MessageBar>
      )}
    </EntityFormDialog>
  )
}
