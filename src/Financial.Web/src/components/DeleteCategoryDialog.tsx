import type { CategoryDto } from '../api/types'
import { categoryContentsLabel } from '../utils/categoryDelete'
import { DELETING_LABEL } from '../utils/formatters'
import ConfirmDialog from './ConfirmDialog'

interface DeleteCategoryDialogProps {
  category: CategoryDto
  destination: CategoryDto | undefined
  open: boolean
  isDeleting: boolean
  error: string | null
  onConfirm: () => void
  onCancel: () => void
}

function blockedMessage(category: CategoryDto): string | null {
  if (category.potsAccountName !== null) {
    return `${category.path} is the category of the account ${category.potsAccountName}. Choose another category for that account first.`
  }
  if (category.parentId !== null) return null
  if (category.expenseCount > 0) return `“${category.name}” is still used by a transaction and cannot be deleted.`
  if (category.subcategoryCount > 0) return `Delete or move the sub-categories of “${category.name}” first.`
  return null
}

function moveMessage(category: CategoryDto, parent: CategoryDto): string {
  const verb = category.expenseCount + category.subcategoryCount === 1 ? 'moves' : 'move'
  return `Delete ${category.path}? Its ${categoryContentsLabel(category)} ${verb} to ${parent.path}. ${parent.path}'s totals don't change. This can't be undone.`
}

export default function DeleteCategoryDialog({ category, destination, open, isDeleting, error, onConfirm, onCancel }: DeleteCategoryDialogProps) {
  const blocked = blockedMessage(category)
  const moveTo = blocked === null ? destination : undefined

  return (
    <ConfirmDialog
      open={open}
      title="Delete category"
      message={blocked ?? (moveTo ? moveMessage(category, moveTo) : `“${category.name}” will be permanently removed.`)}
      confirmLabel={moveTo ? `Move to ${moveTo.name} and delete` : 'Delete'}
      cancelLabel="Cancel"
      confirmDisabled={blocked !== null}
      focusesCancel={moveTo !== undefined}
      isBusy={isDeleting}
      busyAnnouncement={DELETING_LABEL}
      error={error}
      onConfirm={onConfirm}
      onCancel={onCancel}
    />
  )
}
