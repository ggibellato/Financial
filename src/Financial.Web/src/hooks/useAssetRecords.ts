import { useState } from 'react'
import { apiClient } from '../api/financialApiClient'
import type { AssetRecordDto, AssetRecordSummaryDto } from '../api/types'
import {
  activeAmounts,
  assetRecordFormErrors,
  assetRecordFormValues,
  hasAssetRecordErrors,
  newRecordDate,
  toAssetRecordSave,
  type AssetRecordFormErrors,
  type AssetRecordFormValues,
} from '../utils/assetRecordForm'
import { deleteFailedMessage, getSaveErrorMessage } from '../utils/formatters'
import { useAsyncResource } from './useAsyncResource'
import { useConfirmedDelete } from './useConfirmedDelete'
import { useSuccessToast } from './useSuccessToast'

export const NEW_RECORD = 'new'

const NO_RECORDS: AssetRecordSummaryDto[] = []
const NO_ERRORS: AssetRecordFormErrors = { amounts: {} }

interface OpenedRecord {
  target: string | null
}

function newestFirst(records: AssetRecordSummaryDto[]): AssetRecordSummaryDto[] {
  return records.toSorted((a, b) => b.date.localeCompare(a.date))
}

export function useAssetRecords() {
  const list = useAsyncResource(() => apiClient.getAssetRecords(), [], 'Unable to load the records.', { initialLoading: true })
  const records = list.data ?? NO_RECORDS
  const [opened, setOpened] = useState<OpenedRecord>({ target: null })
  const isListLoaded = list.data !== null
  const target = opened.target ?? records[0]?.id ?? null
  const opening = useAsyncResource<AssetRecordDto>(
    () => {
      if (!isListLoaded || target === null) return null
      return target === NEW_RECORD ? apiClient.getNewAssetRecord() : apiClient.getAssetRecord(target)
    },
    [opened, isListLoaded],
    'Unable to load the record.',
  )
  const record = opening.data
  const { showSuccess } = useSuccessToast()

  const [typed, setTyped] = useState<AssetRecordFormValues | null>(null)
  const [showsErrors, setShowsErrors] = useState(false)
  const [isSaving, setIsSaving] = useState(false)
  const [saveError, setSaveError] = useState<string | null>(null)
  const [lacksValue, setLacksValue] = useState(false)
  const [asksBeforeUpdate, setAsksBeforeUpdate] = useState(false)

  const savedValues = record && assetRecordFormValues(record)
  const values = typed ?? savedValues
  const errors = values ? assetRecordFormErrors(values, records.filter(({ id }) => id !== record?.id)) : NO_ERRORS

  const isDirty = JSON.stringify(values) !== JSON.stringify(savedValues)
  const hasStartingValues = record?.id === null && record.lines.some(({ value }) => value !== null)

  const forgetTyped = () => {
    setTyped(null)
    setShowsErrors(false)
    setSaveError(null)
    setLacksValue(false)
  }

  const open = (next: string | null) => {
    forgetTyped()
    setOpened({ target: next })
  }

  const setAmounts = (amounts: Record<string, string>) => {
    if (!values) return
    setTyped({ ...values, amounts: { ...values.amounts, ...amounts } })
    setLacksValue(false)
  }

  const deletion = useConfirmedDelete(
    (deleted: AssetRecordSummaryDto) => apiClient.deleteAssetRecord(deleted.id),
    () => deleteFailedMessage('record'),
    (deleted) => {
      list.setData((current) => current && current.filter(({ id }) => id !== deleted.id))
      open(null)
      showSuccess('Record deleted')
    },
  )

  const save = async () => {
    if (!record || !values || isSaving) return
    setShowsErrors(true)
    setSaveError(null)
    setLacksValue(errors.record !== undefined)
    if (hasAssetRecordErrors(errors)) return

    if (record.id && isDirty) setAsksBeforeUpdate(true)
    else await store(record.id, values)
  }

  const store = async (id: string | null, stored: AssetRecordFormValues) => {
    setAsksBeforeUpdate(false)
    setSaveError(null)
    setIsSaving(true)
    try {
      const request = toAssetRecordSave(stored)
      const saved = id ? await apiClient.updateAssetRecord(id, request) : await apiClient.createAssetRecord(request)
      const summary = { id: saved.id!, date: saved.date! }
      opening.setData(() => saved)
      list.setData((current) => newestFirst([...(current ?? []).filter(({ id }) => id !== summary.id), summary]))
      forgetTyped()
      showSuccess(id ? 'Record saved' : 'Record added')
    } catch (err: unknown) {
      setSaveError(getSaveErrorMessage(err, 'The record could not be saved. Try again.'))
    } finally {
      setIsSaving(false)
    }
  }

  const updateQuestion = () => {
    if (!record?.id || !record.date || !values) return null
    const { id, date: savedDate, lines } = record
    const dateOfNew = newRecordDate(record, values.date, records)
    return {
      isOpen: asksBeforeUpdate,
      savedDate,
      typedDate: values.date,
      newRecordDate: dateOfNew,
      leavesOutInactive: lines.some(({ assetLineId, isActive }) => !isActive && values.amounts[assetLineId].trim() !== ''),
      update: async () => {
        if (asksBeforeUpdate) await store(id, values)
      },
      addAsNew: async () => {
        if (asksBeforeUpdate && dateOfNew) await store(null, { date: dateOfNew, amounts: activeAmounts(lines, values.amounts) })
      },
      cancel: () => setAsksBeforeUpdate(false),
    }
  }

  return {
    records,
    record,
    selectedId: record ? (record.id ?? NEW_RECORD) : (target ?? ''),
    isListLoaded,
    isLoading: list.isLoading || (isListLoaded && target !== null && record === null && opening.error === null),
    error: list.error ?? opening.error,
    retry: list.error ? list.retry : opening.retry,
    values,
    errors: showsErrors ? { ...errors, record: lacksValue ? errors.record : undefined } : NO_ERRORS,
    isDirty,
    startedFrom: hasStartingValues ? (records[0]?.date ?? null) : null,
    isSaving,
    saveError,
    setDate: (date: string) => {
      if (values) setTyped({ ...values, date })
    },
    setAmounts,
    open,
    cancel: () => (record?.id ? forgetTyped() : open(null)),
    save,
    updateQuestion: updateQuestion(),
    deletion,
  }
}
