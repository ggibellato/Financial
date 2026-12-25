import { useState } from 'react'
import { isBadRequest } from '../api/apiError'
import { apiClient } from '../api/financialApiClient'
import type { ExpenseDto, RefundApplicationDto, RefundApplicationTargetDto } from '../api/types'
import { formatCurrency, formatDayMonthYearUtc, formatLongMonthYear, formatMonthInputValue, hasAtMostTwoDecimals, positiveAmount, sumPence, toPence } from '../utils/formatters'
import { hasChangedFields } from './inlineFormSlice'
import { useAsyncResource, useLatestRequestGuard } from './useAsyncResource'
import { breakdownStatementName } from './useCardBreakdown'

const LOAD_ERROR = "Couldn't load where this refund can go."
const APPLY_FAILED_MESSAGE = "The refund couldn't be applied. Try again."
const REMOVE_FAILED_MESSAGE = "The refund's choice couldn't be removed. Try again."
const ROW_AMOUNT_MESSAGE = 'Enter an amount greater than 0, or untick the row.'
export const UNDECIDED_REFUND = 'NotDecided'
const EDITABLE_FIELDS = ['amount', 'included'] as const

export type RefundSave = 'apply' | 'leave' | 'remove'

interface RowValues {
  amount: string
  included: boolean
}

interface RefundTargetRow extends RowValues {
  key: string
  name: string
  target: RefundApplicationTargetDto
  error?: string
}

function targetKey({ chargeId, year, month }: RefundApplicationTargetDto): string {
  if (chargeId) return chargeId
  return year && month ? formatMonthInputValue(year, month) : 'credit'
}

function targetName(target: RefundApplicationTargetDto, hasSeveralOpenStatements: boolean): string {
  const { kind, year, month, description, offerEndDate } = target
  switch (kind) {
    case 'Statement':
      return year && month ? breakdownStatementName(year, month) : 'Statement'
    case 'Offer':
      return `${description ?? '0% offer'}${offerEndDate ? ` (0% until ${formatDayMonthYearUtc(offerEndDate)})` : ''}`
    case 'NewPurchases':
      return hasSeveralOpenStatements && year && month ? `Not yet on a statement (${formatLongMonthYear(year, month)})` : 'Not yet on a statement'
    case 'Credit':
      return 'Card credit'
    default:
      return 'Other'
  }
}

function loadedValues({ appliedAmount, suggestedAmount }: RefundApplicationTargetDto, hasChoice: boolean): RowValues {
  return {
    amount: (appliedAmount ?? suggestedAmount).toFixed(2),
    included: hasChoice ? appliedAmount != null : suggestedAmount > 0,
  }
}

function rowError({ amount, name, target: { owed } }: RefundTargetRow, currency: string): string | undefined {
  const value = positiveAmount(amount)
  if (value === null || !hasAtMostTwoDecimals(amount)) return ROW_AMOUNT_MESSAGE
  return owed != null && toPence(value) > toPence(owed) ? `${name} only owes ${formatCurrency(owed, currency)}.` : undefined
}

export function useRefundApplication(onSaved: (message: string) => void) {
  const [refund, setRefund] = useState<ExpenseDto | null>(null)
  const [edits, setEdits] = useState<Record<string, Partial<RowValues>>>({})
  const [rowErrors, setRowErrors] = useState<Record<string, string | undefined>>({})
  const [saveError, setSaveError] = useState<string | null>(null)
  const [saving, setSaving] = useState<RefundSave | null>(null)
  const beginSave = useLatestRequestGuard()
  const loaded = useAsyncResource<RefundApplicationDto>(() => (refund ? apiClient.getRefundApplication(refund.id) : null), [refund], LOAD_ERROR)

  const application = refund && loaded.data?.expenseId === refund.id ? loaded.data : null
  const targets = application?.targets ?? []
  const currency = application?.currency ?? ''
  const hasChoice = application !== null && application.status !== UNDECIDED_REFUND
  const hasSeveralOpenStatements = targets.filter(({ kind }) => kind === 'NewPurchases').length > 1
  const rows = targets.map((target): RefundTargetRow => {
    const key = targetKey(target)
    return { key, target, name: targetName(target, hasSeveralOpenStatements), error: rowErrors[key], ...loadedValues(target, hasChoice), ...edits[key] }
  })
  const includedRows = rows.filter((row) => row.included)
  const refundPence = toPence(application?.refundAmount ?? 0)
  const includedPence = sumPence(includedRows, (row) => positiveAmount(row.amount) ?? 0)

  const show = (next: ExpenseDto | null) => {
    beginSave()
    setRefund(next)
    setEdits({})
    setRowErrors({})
    setSaveError(null)
    setSaving(null)
  }

  const editRow = (key: string, change: Partial<RowValues>) => {
    setEdits((current) => ({ ...current, [key]: { ...current[key], ...change } }))
    setRowErrors((current) => ({ ...current, [key]: undefined }))
    setSaveError(null)
  }

  const save = (action: RefundSave, request: Promise<RefundApplicationDto>, savedMessage: string) => {
    const isCurrent = beginSave()
    setSaving(action)
    setSaveError(null)
    setRowErrors({})
    request
      .then(() => {
        if (isCurrent()) show(null)
        onSaved(savedMessage)
      })
      .catch(async (err: unknown) => {
        const isRefused = isBadRequest(err)
        if (isRefused && isCurrent()) await loaded.refresh()
        if (!isCurrent()) return
        setSaveError(isRefused ? err.message : action === 'remove' ? REMOVE_FAILED_MESSAGE : APPLY_FAILED_MESSAGE)
        setSaving(null)
      })
  }

  const apply = () => {
    if (!application || saving) return
    const errors = Object.fromEntries(includedRows.map((row) => [row.key, rowError(row, currency)]))
    if (Object.values(errors).some(Boolean)) {
      setRowErrors(errors)
      setSaveError(null)
      return
    }
    if (includedPence > refundPence) {
      setSaveError(`You can apply at most ${formatCurrency(application.refundAmount, currency)} of this refund.`)
      return
    }
    const chosen = includedRows.map(({ amount, target: { kind, year, month, chargeId } }) => ({ kind, year, month, chargeId, amount: Number(amount) }))
    save('apply', apiClient.applyRefund(application.expenseId, { targets: chosen }), 'Refund applied')
  }

  const leaveNotApplied = () => {
    if (application && !saving) save('leave', apiClient.applyRefund(application.expenseId, { targets: [] }), 'Refund left not applied')
  }

  const removeChoice = () => {
    if (application && !saving) save('remove', apiClient.removeRefundChoice(application.expenseId), 'Refund choice removed')
  }

  return {
    isOpen: refund !== null,
    refundId: refund?.id ?? null,
    description: refund?.description ?? '',
    date: refund?.date ?? '',
    application,
    hasChoice,
    rows,
    includedCount: includedRows.length,
    notApplied: Math.max(0, refundPence - includedPence) / 100,
    loadError: loaded.error,
    retry: loaded.retry,
    saving,
    saveError,
    isDirty: rows.some((row) => hasChangedFields(row, loadedValues(row.target, hasChoice), EDITABLE_FIELDS)),
    open: (next: ExpenseDto) => show(next),
    close: () => show(null),
    setAmount: (key: string, amount: string) => editRow(key, { amount }),
    setIncluded: (key: string, included: boolean) => editRow(key, { included }),
    apply,
    leaveNotApplied,
    removeChoice,
  }
}

export type RefundApplicationPanelState = ReturnType<typeof useRefundApplication>
