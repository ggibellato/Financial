import { formatDayMonthYearUtc } from '../utils/formatters'
import ConfirmDialog from './ConfirmDialog'

export interface UpdateAssetRecordDialogProps {
  open: boolean
  savedDate: string
  typedDate: string
  newRecordDate: string | null
  leavesOutInactive: boolean
  onUpdate: () => void
  onAddAsNew: () => void
  onCancel: () => void
}

function updateMessage(savedDate: string, typedDate: string): string {
  const saved = formatDayMonthYearUtc(savedDate)
  return typedDate === savedDate
    ? `Updating replaces the values saved for ${saved}.`
    : `Updating moves the record for ${saved} to ${formatDayMonthYearUtc(typedDate)} and replaces its saved values.`
}

function newRecordMessage(newRecordDate: string | null, leavesOutInactive: boolean): string {
  if (newRecordDate === null) return 'To keep them, cancel and change the date. You can then add a new record.'
  const leftOut = leavesOutInactive ? ', without the inactive lines' : ''
  return `To keep them, add these values as a new record for ${formatDayMonthYearUtc(newRecordDate)}${leftOut}.`
}

export default function UpdateAssetRecordDialog({
  open,
  savedDate,
  typedDate,
  newRecordDate,
  leavesOutInactive,
  onUpdate,
  onAddAsNew,
  onCancel,
}: UpdateAssetRecordDialogProps) {
  return (
    <ConfirmDialog
      open={open}
      title={`Update the record for ${formatDayMonthYearUtc(savedDate)}?`}
      message={`${updateMessage(savedDate, typedDate)} ${newRecordMessage(newRecordDate, leavesOutInactive)}`}
      confirmLabel={`Update ${formatDayMonthYearUtc(savedDate)}`}
      alternativeLabel={newRecordDate === null ? undefined : 'Add as new record'}
      cancelLabel="Cancel"
      focusesCancel
      onConfirm={onUpdate}
      onAlternative={onAddAsNew}
      onCancel={onCancel}
    />
  )
}
