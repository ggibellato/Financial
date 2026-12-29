import type { MouseEvent, ReactElement, ReactNode } from 'react'
import { Button, Spinner, Tooltip } from '@fluentui/react-components'
import { DeleteRegular, EditRegular } from '@fluentui/react-icons'
import { useCanSave } from '../../context/AccessContext'
import ActionsCell from './ActionsCell'

const OTHER_DELETE_RUNNING = 'Another delete is in progress.'

interface IconActionProps {
  label: string
  icon: ReactElement
  blockedReason?: string
  disabled?: boolean
  disabledFocusable?: boolean
  'aria-expanded'?: boolean
  'aria-controls'?: string
  onClick: (event: MouseEvent<HTMLButtonElement>) => void
}

export function IconAction({
  label,
  icon,
  blockedReason,
  disabled,
  disabledFocusable,
  'aria-expanded': ariaExpanded,
  'aria-controls': ariaControls,
  onClick,
}: IconActionProps) {
  return (
    <Tooltip
      content={blockedReason ?? label}
      relationship={blockedReason ? 'description' : 'inaccessible'}
      withArrow
    >
      <Button
        appearance="subtle"
        size="small"
        icon={icon}
        aria-label={label}
        aria-expanded={ariaExpanded}
        aria-controls={ariaControls}
        disabled={disabled}
        disabledFocusable={disabledFocusable}
        onClick={onClick}
      />
    </Tooltip>
  )
}

interface RowActionsCellProps {
  itemName: string
  editDisabled?: boolean
  editBlockedReason?: string
  deleteBlockedReason?: string
  isDeleting?: boolean
  isOtherDeleting?: boolean
  onEdit?: (button: HTMLButtonElement) => void
  onDelete?: () => void
  children?: ReactNode
  className?: string
}

export default function RowActionsCell({
  itemName,
  editDisabled,
  editBlockedReason,
  deleteBlockedReason,
  isDeleting = false,
  isOtherDeleting = false,
  onEdit,
  onDelete,
  children,
  className,
}: RowActionsCellProps) {
  const canSave = useCanSave()
  if (!canSave) return null

  const deleteReason = isOtherDeleting ? OTHER_DELETE_RUNNING : deleteBlockedReason
  return (
    <ActionsCell className={className}>
      {children}
      {(onEdit || editBlockedReason) && (
        <IconAction
          label={`Edit ${itemName}`}
          icon={<EditRegular />}
          blockedReason={editBlockedReason}
          disabled={editDisabled}
          disabledFocusable={!!editBlockedReason}
          onClick={(event) => onEdit?.(event.currentTarget)}
        />
      )}
      {(onDelete || deleteBlockedReason) && (
        <IconAction
          label={isDeleting ? `Deleting ${itemName}` : `Delete ${itemName}`}
          icon={isDeleting ? <Spinner size="tiny" /> : <DeleteRegular />}
          blockedReason={deleteReason}
          disabledFocusable={isDeleting || !!deleteReason}
          onClick={() => onDelete?.()}
        />
      )}
    </ActionsCell>
  )
}
