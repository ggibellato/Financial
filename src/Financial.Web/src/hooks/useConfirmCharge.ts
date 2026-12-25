import { useState } from 'react'
import { apiClient } from '../api/financialApiClient'
import type { AccountTransactionDto } from '../api/types'
import { getSaveErrorMessage } from '../utils/formatters'

const CONFIRM_FAILED_MESSAGE = "The charge couldn't be confirmed. Try again."

type ShownRows = readonly AccountTransactionDto[] | null

export function useConfirmCharge(shownRows: ShownRows, onConfirmed: () => Promise<void>) {
  const [confirmingId, setConfirmingId] = useState<string | null>(null)
  const [failure, setFailure] = useState<{ rows: ShownRows; message: string } | null>(null)
  if (failure && failure.rows !== shownRows) setFailure(null)

  const confirm = (chargeId: string) => {
    if (confirmingId !== null) return
    setConfirmingId(chargeId)
    setFailure(null)
    void apiClient
      .confirmExpense(chargeId)
      .then(onConfirmed)
      .catch((err: unknown) => setFailure({ rows: shownRows, message: getSaveErrorMessage(err, CONFIRM_FAILED_MESSAGE) }))
      .finally(() => setConfirmingId(null))
  }

  return { confirmingId, error: failure?.message ?? null, confirm }
}
