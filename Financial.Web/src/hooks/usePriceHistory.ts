import { useCallback, useEffect, useMemo, useReducer } from 'react'
import { apiClient } from '../api/financialApiClient'
import { isBadRequest } from '../api/apiError'
import type { AssetDetailsDto, AssetPriceSnapshotDto, TransactionDto } from '../api/types'
import { useSelectedNode } from '../context/SelectedNodeContext'
import { isAssetSelection } from '../utils/assetSelection'
import { buildSelectionKey } from './useCredits'
import type { PeriodFilterOption } from '../utils/periodFilter'
import { DEFAULT_FILTER, getPeriodFilterStartDate, isOnOrAfterPeriodStart } from '../utils/periodFilter'
import { deleteFailedMessage, getDeleteErrorMessage, getErrorMessage, todayIsoDate, toInputDate } from '../utils/formatters'
import { getStoredDefault, setStoredDefault } from '../utils/createFormDefaults'
import { hasChangedFields, openInlineForm, reduceInlineForm, snapshotFields, type InlineFormAction } from './inlineFormSlice'
import { createSelectionPrefsStore } from './selectionPrefsStore'
import { useSelectionGuard } from './useAsyncResource'
import { useSuccessToast } from './useSuccessToast'
import {
  HISTORY_COPY,
  historyModeOf,
  isReplacingAnotherEntry,
  validateHistoryEntry,
  type HistoryEntryField,
  type HistoryMode,
} from '../utils/balanceHistory'

export type PriceHistoryFormField = 'formDate' | 'formPrice' | 'formNote'

const EDITABLE_FIELDS = ['formDate', 'formPrice', 'formNote'] as const

const FORM_FIELD_OF: Record<HistoryEntryField, PriceHistoryFormField> = {
  date: 'formDate',
  value: 'formPrice',
  note: 'formNote',
}

const DATE_KEY = 'priceHistory.date'

interface PersistedPrefs {
  filter: PeriodFilterOption
}

const prefsStore = createSelectionPrefsStore<PersistedPrefs>({ filter: DEFAULT_FILTER })

interface AssetPriceHistoryResult {
  priceHistory: AssetPriceSnapshotDto[]
  transactions: TransactionDto[]
  isTrackedByBalance: boolean
  currency: string
}

function historyOf(details: AssetDetailsDto): AssetPriceHistoryResult {
  return {
    priceHistory: details.priceSnapshots,
    transactions: details.transactions,
    isTrackedByBalance: details.isTrackedByBalance,
    currency: details.currency,
  }
}

interface PriceHistoryState {
  entries: AssetPriceSnapshotDto[]
  transactions: TransactionDto[]
  isTrackedByBalance: boolean
  currency: string
  isLoading: boolean
  error: string | null
  retryCount: number
  selectedFilter: PeriodFilterOption
  filterPersistence: Map<string, PersistedPrefs>
  isFormVisible: boolean
  editingDate: string | null
  formDate: string
  formPrice: string
  formNote: string
  openedValues: Pick<PriceHistoryState, (typeof EDITABLE_FIELDS)[number]> | null
  pendingReplaceDate: string | null
  isSaving: boolean
  saveError: string | null
  saveErrorFields: Partial<Record<PriceHistoryFormField, string>>
  deletingDate: string | null
  deleteError: string | null
}

type PriceHistoryAction =
  | { type: 'RESET' }
  | { type: 'FETCH_START'; payload: { key: string } }
  | { type: 'FETCH_SUCCESS'; payload: AssetPriceHistoryResult }
  | { type: 'FETCH_ERROR'; payload: string }
  | { type: 'RETRY' }
  | { type: 'SET_FILTER'; payload: { filter: PeriodFilterOption; key: string } }
  | { type: 'SHOW_NEW_FORM'; payload: { date: string } }
  | { type: 'SHOW_EDIT_FORM'; payload: AssetPriceSnapshotDto }
  | { type: 'REQUEST_REPLACE'; payload: string }
  | { type: 'CANCEL_REPLACE' }
  | InlineFormAction<PriceHistoryFormField>
  | { type: 'SAVE_SUCCESS'; payload: AssetPriceHistoryResult }
  | { type: 'DELETE_START'; payload: string }
  | { type: 'DELETE_SUCCESS'; payload: AssetPriceHistoryResult }
  | { type: 'DELETE_ERROR'; payload: string }

const BLANK_FORM = {
  isFormVisible: false,
  editingDate: null,
  formDate: '',
  formPrice: '',
  formNote: '',
  openedValues: null,
  pendingReplaceDate: null,
  isSaving: false,
  saveError: null,
  saveErrorFields: {},
} as const

const INITIAL_STATE: PriceHistoryState = {
  entries: [],
  transactions: [],
  isTrackedByBalance: false,
  currency: '',
  isLoading: false,
  error: null,
  retryCount: 0,
  selectedFilter: DEFAULT_FILTER,
  filterPersistence: new Map(),
  ...BLANK_FORM,
  deletingDate: null,
  deleteError: null,
}

function historyFields(result: AssetPriceHistoryResult) {
  return {
    entries: result.priceHistory,
    transactions: result.transactions,
    isTrackedByBalance: result.isTrackedByBalance,
    currency: result.currency,
  }
}

function withOpenedValues(state: PriceHistoryState): PriceHistoryState {
  return { ...state, openedValues: snapshotFields(state, EDITABLE_FIELDS) }
}

function reducer(state: PriceHistoryState, action: PriceHistoryAction): PriceHistoryState {
  switch (action.type) {
    case 'RESET':
      return { ...INITIAL_STATE, filterPersistence: state.filterPersistence }
    case 'FETCH_START': {
      const prefs = prefsStore.restore(state.filterPersistence, action.payload.key)
      return {
        ...INITIAL_STATE,
        isLoading: true,
        retryCount: state.retryCount,
        filterPersistence: state.filterPersistence,
        selectedFilter: prefs.filter,
      }
    }
    case 'FETCH_SUCCESS':
      return { ...state, ...historyFields(action.payload), isLoading: false }
    case 'FETCH_ERROR':
      return { ...state, isLoading: false, error: action.payload }
    case 'RETRY':
      return { ...state, retryCount: state.retryCount + 1, error: null }
    case 'SET_FILTER':
      return {
        ...state,
        selectedFilter: action.payload.filter,
        filterPersistence: prefsStore.remember(state.filterPersistence, action.payload.key, {
          filter: action.payload.filter,
        }),
      }
    case 'SHOW_NEW_FORM':
      return withOpenedValues(
        openInlineForm(state, {
          editingDate: null,
          formDate: action.payload.date,
          formPrice: '',
          formNote: '',
          pendingReplaceDate: null,
        }),
      )
    case 'SHOW_EDIT_FORM': {
      const entry = action.payload
      return withOpenedValues(
        openInlineForm(state, {
          editingDate: entry.date,
          formDate: toInputDate(entry.date),
          formPrice: String(entry.price),
          formNote: entry.sourceReference ?? '',
          pendingReplaceDate: null,
        }),
      )
    }
    case 'REQUEST_REPLACE':
      return { ...state, pendingReplaceDate: action.payload, saveError: null, saveErrorFields: {} }
    case 'CANCEL_REPLACE':
      return { ...state, pendingReplaceDate: null }
    case 'CANCEL_FORM':
    case 'SET_FORM_FIELD':
    case 'SAVE_START':
    case 'SAVE_ERROR':
      return reduceInlineForm(state, action, BLANK_FORM)
    case 'SAVE_SUCCESS':
      return {
        ...state,
        ...BLANK_FORM,
        ...historyFields(action.payload),
        deleteError: null,
      }
    case 'DELETE_START':
      return { ...state, deletingDate: action.payload, deleteError: null }
    case 'DELETE_SUCCESS':
      return {
        ...state,
        ...(state.deletingDate !== null && state.editingDate === state.deletingDate ? BLANK_FORM : {}),
        ...historyFields(action.payload),
        deletingDate: null,
        deleteError: null,
      }
    case 'DELETE_ERROR':
      return { ...state, deletingDate: null, deleteError: action.payload }
    default:
      return state
  }
}

export interface PriceHistoryData {
  mode: HistoryMode
  currency: string
  entries: AssetPriceSnapshotDto[]
  hasTransactions: boolean
  filteredEntries: AssetPriceSnapshotDto[]
  filteredTransactions: TransactionDto[]
  isLoading: boolean
  error: string | null
  retry: () => void
  selectedFilter: PeriodFilterOption
  setFilter: (filter: PeriodFilterOption) => void
  isFormVisible: boolean
  editingDate: string | null
  formDate: string
  formPrice: string
  formNote: string
  isDirty: boolean
  pendingReplaceDate: string | null
  isSaving: boolean
  saveError: string | null
  saveErrorFields: Partial<Record<PriceHistoryFormField, string>>
  deletingDate: string | null
  deleteError: string | null
  showNewForm: () => void
  showEditForm: (entry: AssetPriceSnapshotDto) => void
  cancelForm: () => void
  setFormField: (field: PriceHistoryFormField, value: string) => void
  saveForm: () => PriceHistoryFormField | null
  confirmReplace: () => void
  cancelReplace: () => void
  deleteEntry: (date: string) => void
}

// Price History is asset-only (no Broker/Portfolio aggregate view - a portfolio's price history
// has no single meaningful series to chart), so unlike useCredits, this only ever fetches when
// the selected node is an Asset.
export function usePriceHistory(): PriceHistoryData {
  const { selectedNode, scope } = useSelectedNode()
  const [state, dispatch] = useReducer(reducer, INITIAL_STATE)
  const { beginSelection, dispatchForCurrentSelection } = useSelectionGuard(dispatch)
  const { showSuccess } = useSuccessToast()
  const mode = historyModeOf(state.isTrackedByBalance)
  const copy = HISTORY_COPY[mode]

  useEffect(() => {
    const settle = beginSelection()
    if (!isAssetSelection(selectedNode)) {
      dispatch({ type: 'RESET' })
      return
    }

    const key = buildSelectionKey(selectedNode)
    dispatch({ type: 'FETCH_START', payload: { key } })

    void apiClient
      .getAssetDetails(selectedNode.brokerName, selectedNode.portfolioName, selectedNode.assetName, scope)
      .then((result) => settle({ type: 'FETCH_SUCCESS', payload: historyOf(result) }))
      .catch((err: unknown) => {
        settle({
          type: 'FETCH_ERROR',
          payload: getErrorMessage(err, HISTORY_COPY[historyModeOf(selectedNode.isTrackedByBalance)].loadFallback),
        })
      })
  }, [selectedNode, scope, state.retryCount, beginSelection])

  const entries = state.entries

  const filteredEntries = useMemo(() => {
    const start = getPeriodFilterStartDate(state.selectedFilter, new Date())
    return entries.filter((entry) => isOnOrAfterPeriodStart(entry.date, start))
  }, [entries, state.selectedFilter])

  const filteredTransactions = useMemo(() => {
    const start = getPeriodFilterStartDate(state.selectedFilter, new Date())
    return state.transactions.filter((transaction) => isOnOrAfterPeriodStart(transaction.date, start))
  }, [state.transactions, state.selectedFilter])

  const retry = useCallback(() => dispatch({ type: 'RETRY' }), [])

  const setFilter = useCallback(
    (filter: PeriodFilterOption) => {
      if (!selectedNode) return
      dispatch({ type: 'SET_FILTER', payload: { filter, key: buildSelectionKey(selectedNode) } })
    },
    [selectedNode],
  )

  const showNewForm = useCallback(
    () =>
      dispatch({
        type: 'SHOW_NEW_FORM',
        payload: { date: mode === 'balance' ? todayIsoDate() : (getStoredDefault(DATE_KEY) ?? todayIsoDate()) },
      }),
    [mode],
  )

  const showEditForm = useCallback(
    (entry: AssetPriceSnapshotDto) => dispatch({ type: 'SHOW_EDIT_FORM', payload: entry }),
    [],
  )

  const cancelForm = useCallback(() => dispatch({ type: 'CANCEL_FORM' }), [])

  const setFormField = useCallback((field: PriceHistoryFormField, value: string) => {
    dispatch({ type: 'SET_FORM_FIELD', payload: { field, value } })
  }, [])

  const persist = useCallback(() => {
    if (!selectedNode?.portfolioName || !selectedNode.assetName) return

    const { formDate, formPrice, formNote } = state
    const note = formNote.trim()
    dispatch({ type: 'SAVE_START' })
    const settle = dispatchForCurrentSelection()

    void apiClient
      .setAssetPrice({
        brokerName: selectedNode.brokerName,
        portfolioName: selectedNode.portfolioName,
        assetName: selectedNode.assetName,
        date: formDate,
        price: Number(formPrice),
        currency: null,
        sourceReference: mode === 'balance' && note ? note : null,
      })
      .then((result) => {
        if (mode === 'balance') showSuccess('Balance saved')
        else setStoredDefault(DATE_KEY, formDate)
        settle({ type: 'SAVE_SUCCESS', payload: historyOf(result) })
      })
      .catch((err: unknown) => {
        const message =
          mode === 'balance'
            ? isBadRequest(err) ? err.message : copy.saveFallback
            : getErrorMessage(err, copy.saveFallback)
        settle({ type: 'SAVE_ERROR', payload: { message, fields: {} } })
      })
  }, [selectedNode, state, mode, copy, showSuccess, dispatchForCurrentSelection])

  const saveForm = useCallback((): PriceHistoryFormField | null => {
    if (!selectedNode?.portfolioName || !selectedNode.assetName) return null

    const { formDate, formPrice, formNote, editingDate } = state
    const errors = validateHistoryEntry(mode, { date: formDate, value: formPrice, note: formNote }, todayIsoDate())
    const fields: Partial<Record<PriceHistoryFormField, string>> = Object.fromEntries(
      Object.entries(errors).map(([field, message]) => [FORM_FIELD_OF[field as HistoryEntryField], message]),
    )
    const firstInvalid = EDITABLE_FIELDS.find((field) => fields[field]) ?? null
    if (firstInvalid) {
      dispatch({ type: 'SAVE_ERROR', payload: { message: fields[firstInvalid] ?? null, fields } })
      return firstInvalid
    }

    if (mode === 'balance' && isReplacingAnotherEntry(state.entries, formDate, editingDate)) {
      dispatch({ type: 'REQUEST_REPLACE', payload: formDate })
      return null
    }

    persist()
    return null
  }, [selectedNode, state, mode, persist])

  const confirmReplace = useCallback(() => {
    dispatch({ type: 'CANCEL_REPLACE' })
    persist()
  }, [persist])

  const cancelReplace = useCallback(() => dispatch({ type: 'CANCEL_REPLACE' }), [])

  const deleteEntry = useCallback(
    (date: string) => {
      if (!selectedNode?.portfolioName || !selectedNode.assetName || state.deletingDate !== null) return

      dispatch({ type: 'DELETE_START', payload: date })
      const settle = dispatchForCurrentSelection()
      void apiClient
        .deleteAssetPrice({
          brokerName: selectedNode.brokerName,
          portfolioName: selectedNode.portfolioName,
          assetName: selectedNode.assetName,
          date,
        })
        .then((result) => settle({ type: 'DELETE_SUCCESS', payload: historyOf(result) }))
        .catch((err: unknown) => {
          settle({
            type: 'DELETE_ERROR',
            payload: getDeleteErrorMessage(err, deleteFailedMessage(copy.entryNoun)),
          })
        })
    },
    [selectedNode, state.deletingDate, copy, dispatchForCurrentSelection],
  )

  return {
    mode,
    currency: state.currency,
    entries,
    hasTransactions: state.transactions.length > 0,
    filteredEntries,
    filteredTransactions,
    isLoading: state.isLoading,
    error: state.error,
    retry,
    selectedFilter: state.selectedFilter,
    setFilter,
    isFormVisible: state.isFormVisible,
    editingDate: state.editingDate,
    formDate: state.formDate,
    formPrice: state.formPrice,
    formNote: state.formNote,
    isDirty: state.isFormVisible && hasChangedFields(state, state.openedValues, EDITABLE_FIELDS),
    pendingReplaceDate: state.pendingReplaceDate,
    isSaving: state.isSaving,
    saveError: state.saveError,
    saveErrorFields: state.saveErrorFields,
    deletingDate: state.deletingDate,
    deleteError: state.deleteError,
    showNewForm,
    showEditForm,
    cancelForm,
    setFormField,
    saveForm,
    confirmReplace,
    cancelReplace,
    deleteEntry,
  }
}
