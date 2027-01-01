import { useEffect, useId, useLayoutEffect, useRef, useState, type MouseEvent, type ReactNode } from 'react'
import {
  Button,
  Dialog,
  DialogBody,
  DialogContent,
  DialogSurface,
  DialogTitle,
  Spinner,
  mergeClasses,
} from '@fluentui/react-components'
import ActionErrorAlert from './ActionErrorAlert'
import { useFormPanelStyles } from './formPanelStyles'
import StatusAnnouncement from './StatusAnnouncement'
import { focusOrigin } from '../utils/focusOrigin'
import { SAVING_LABEL } from '../utils/formatters'

export interface ConfirmDialogProps {
  open: boolean
  title: string
  message: ReactNode
  confirmLabel?: string
  alternativeLabel?: string
  cancelLabel: string
  confirmDisabled?: boolean
  focusesCancel?: boolean
  isBusy?: boolean
  busyAnnouncement?: string
  error?: string | null
  onConfirm: () => void
  onAlternative?: () => void
  onCancel: () => void
}

export default function ConfirmDialog({
  open,
  title,
  message,
  confirmLabel,
  alternativeLabel,
  cancelLabel,
  confirmDisabled,
  focusesCancel = false,
  isBusy = false,
  busyAnnouncement = SAVING_LABEL,
  error,
  onConfirm,
  onAlternative,
  onCancel,
}: ConfirmDialogProps) {
  const styles = useFormPanelStyles()
  const descriptionId = useId()
  const cancelRef = useRef<HTMLButtonElement | null>(null)
  const restoreFocusTarget = useRef<HTMLElement | null>(null)
  const [shownContent, setShownContent] = useState({ message, error })
  if (open && (shownContent.message !== message || shownContent.error !== error)) setShownContent({ message, error })

  useLayoutEffect(() => {
    if (open) restoreFocusTarget.current = focusOrigin()
  }, [open])

  useEffect(() => {
    if (!open) return
    const target = restoreFocusTarget.current
    return () => {
      if (target?.isConnected) target.focus()
    }
  }, [open])

  useEffect(() => {
    if (open && focusesCancel) cancelRef.current?.focus()
  }, [open, focusesCancel])

  const confirm = (event: MouseEvent<HTMLButtonElement>) => {
    event.currentTarget.focus()
    onConfirm()
  }

  return (
    <Dialog
      open={open}
      onOpenChange={(_, data) => {
        if (!data.open && !isBusy) onCancel()
      }}
    >
      <DialogSurface aria-describedby={descriptionId}>
        <DialogBody>
          <DialogTitle>{title}</DialogTitle>
          <DialogContent>
            <p id={descriptionId}>{shownContent.message}</p>
            <ActionErrorAlert message={shownContent.error} />
          </DialogContent>
          <div className={mergeClasses(styles.actions, styles.spanAll)}>
            {confirmLabel && (
              <Button
                appearance="primary"
                onClick={isBusy ? undefined : confirm}
                disabled={!isBusy && confirmDisabled}
                disabledFocusable={isBusy}
                icon={isBusy ? <Spinner size="tiny" /> : undefined}
              >
                {confirmLabel}
              </Button>
            )}
            {alternativeLabel && (
              <Button appearance="primary" onClick={onAlternative} disabled={isBusy}>
                {alternativeLabel}
              </Button>
            )}
            <Button ref={cancelRef} appearance="secondary" onClick={onCancel} disabled={isBusy}>
              {cancelLabel}
            </Button>
            <StatusAnnouncement message={isBusy ? busyAnnouncement : ''} />
          </div>
        </DialogBody>
      </DialogSurface>
    </Dialog>
  )
}
