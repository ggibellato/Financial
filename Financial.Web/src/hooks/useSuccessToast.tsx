import { useCallback } from 'react'
import { Toast, ToastTitle, useToastController } from '@fluentui/react-components'

export const APP_TOASTER_ID = 'app-toaster'
export const SUCCESS_TOAST_MS = 7000

export function useSuccessToast() {
  const { dispatchToast } = useToastController(APP_TOASTER_ID)

  const showSuccess = useCallback(
    (message: string) =>
      dispatchToast(
        <Toast>
          <ToastTitle>{message}</ToastTitle>
        </Toast>,
        { intent: 'success', timeout: SUCCESS_TOAST_MS },
      ),
    [dispatchToast],
  )

  return { showSuccess }
}
