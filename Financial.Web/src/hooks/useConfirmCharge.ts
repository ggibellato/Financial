import { useState } from 'react'
import { apiClient } from '../api/financialApiClient'
import { getSaveErrorMessage } from '../utils/formatters'

const CONFIRM_FAILED_MESSAGE = "The charge couldn't be confirmed. Try again."

export function useConfirmCharge(screenKey: string, onConfirmed: () => Promise<void>) {
  const [confirmingId, setConfirmingId] = useState<string | null>(null)
  const [failure, setFailure] = useState<{ screenKey: string; message: string } | null>(null)

  const confirm = (chargeId: string) => {
    if (confirmingId !== null) return
    setConfirmingId(chargeId)
    setFailure(null)
    void apiClient
      .confirmExpense(chargeId)
      .then(onConfirmed)
      .catch((err: unknown) => setFailure({ screenKey, message: getSaveErrorMessage(err, CONFIRM_FAILED_MESSAGE) }))
      .finally(() => setConfirmingId(null))
  }

  return { confirmingId, error: failure?.screenKey === screenKey ? failure.message : null, confirm }
}
