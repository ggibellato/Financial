import { useCallback, useEffect, useMemo, useReducer, useRef } from 'react'
import { apiClient } from '../api/financialApiClient'
import type { InvestmentSnapshotDto } from '../api/types'
import { rememberCashFlowMonth, rememberedOrCurrentCashFlowMonth } from '../utils/cashFlowMonth'
import { getErrorMessage, parseValidatedNumber } from '../utils/formatters'
import { useLatestRequestGuard } from './useAsyncResource'
import { useMonthSelection } from './useMonthSelection'

export type SnapshotEditField = 'editValue'

interface InvestmentSnapshotsState {
  snapshots: InvestmentSnapshotDto[]
  isLoading: boolean
  error: string | null
  retryCount: number
  editingSnapshot: InvestmentSnapshotDto | null
  editValue: string
  isSaving: boolean
  saveError: string | null
  saveErrorFields: Partial<Record<SnapshotEditField, string>>
}

type InvestmentSnapshotsAction =
  | { type: 'FETCH_START' }
  | { type: 'FETCH_SUCCESS'; payload: InvestmentSnapshotDto[] }
  | { type: 'FETCH_ERROR'; payload: string }
  | { type: 'RETRY' }
  | { type: 'SHOW_EDIT_FORM'; payload: InvestmentSnapshotDto }
  | { type: 'CANCEL_EDIT' }
  | { type: 'SET_EDIT_VALUE'; payload: string }
  | { type: 'SAVE_START' }
  | { type: 'SAVE_SUCCESS' }
  | { type: 'SAVE_ERROR'; payload: { message: string | null; fields: Partial<Record<SnapshotEditField, string>> } }

const INITIAL_STATE: InvestmentSnapshotsState = {
  snapshots: [],
  isLoading: true,
  error: null,
  retryCount: 0,
  editingSnapshot: null,
  editValue: '',
  isSaving: false,
  saveError: null,
  saveErrorFields: {},
}

function reducer(state: InvestmentSnapshotsState, action: InvestmentSnapshotsAction): InvestmentSnapshotsState {
  switch (action.type) {
    case 'FETCH_START':
      return { ...state, isLoading: true, error: null }
    case 'FETCH_SUCCESS':
      return { ...state, isLoading: false, error: null, snapshots: action.payload }
    case 'FETCH_ERROR':
      return { ...state, isLoading: false, error: action.payload }
    case 'RETRY':
      return { ...state, retryCount: state.retryCount + 1 }
    case 'SHOW_EDIT_FORM':
      return {
        ...state,
        editingSnapshot: action.payload,
        editValue: String(action.payload.value),
        saveError: null,
        saveErrorFields: {},
      }
    case 'CANCEL_EDIT':
      return { ...state, editingSnapshot: null, editValue: '', saveError: null, saveErrorFields: {} }
    case 'SET_EDIT_VALUE':
      return { ...state, editValue: action.payload }
    case 'SAVE_START':
      return { ...state, isSaving: true, saveError: null, saveErrorFields: {} }
    case 'SAVE_SUCCESS':
      return { ...state, isSaving: false, editingSnapshot: null, editValue: '' }
    case 'SAVE_ERROR':
      return { ...state, isSaving: false, saveError: action.payload.message, saveErrorFields: action.payload.fields }
    default:
      return state
  }
}

export interface InvestmentSnapshotsData {
  year: number
  month: number
  monthInputValue: string
  setMonthInputValue: (value: string) => void
  snapshots: InvestmentSnapshotDto[]
  totalValue: number
  isLoading: boolean
  error: string | null
  retry: () => void
  refresh: () => void
  editingSnapshot: InvestmentSnapshotDto | null
  editValue: string
  isSaving: boolean
  saveError: string | null
  saveErrorFields: Partial<Record<SnapshotEditField, string>>
  setEditValue: (value: string) => void
  showEditForm: (snapshot: InvestmentSnapshotDto) => void
  cancelEdit: () => void
  saveEdit: () => void
}

export function useInvestmentSnapshots(): InvestmentSnapshotsData {
  const { year, month, monthInputValue, setMonthInputValue } = useMonthSelection(rememberedOrCurrentCashFlowMonth)
  const [state, dispatch] = useReducer(reducer, INITIAL_STATE)
  const selectedMonth = useRef({ year, month })

  useEffect(() => {
    selectedMonth.current = { year, month }
  })

  useEffect(() => rememberCashFlowMonth(year, month), [year, month])

  const beginRequest = useLatestRequestGuard()

  const fetchSnapshots = useCallback((year: number, month: number) => {
    const isLatest = beginRequest()
    return apiClient
      .getInvestmentSnapshots(year, month)
      .then((snapshots) => {
        if (isLatest()) dispatch({ type: 'FETCH_SUCCESS', payload: snapshots })
      })
      .catch((err: unknown) => {
        if (!isLatest()) return
        dispatch({
          type: 'FETCH_ERROR',
          payload: getErrorMessage(err, 'Unable to load investment snapshots.'),
        })
      })
  }, [beginRequest])

  useEffect(() => {
    dispatch({ type: 'FETCH_START' })
    void fetchSnapshots(year, month)
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [year, month, state.retryCount])

  // Re-fetches after a mutation without flipping isLoading, so the table's own sort state
  // (owned by useSortableRows in the page component) survives the refresh.
  const refreshSilently = useCallback(
    () => fetchSnapshots(selectedMonth.current.year, selectedMonth.current.month),
    [fetchSnapshots],
  )

  const totalValue = useMemo(
    () => state.snapshots.reduce((sum, s) => sum + (s.isLiability ? -s.value : s.value), 0),
    [state.snapshots],
  )

  const retry = useCallback(() => dispatch({ type: 'RETRY' }), [])

  const setEditValue = useCallback((value: string) => dispatch({ type: 'SET_EDIT_VALUE', payload: value }), [])

  const showEditForm = useCallback(
    (snapshot: InvestmentSnapshotDto) => dispatch({ type: 'SHOW_EDIT_FORM', payload: snapshot }),
    [],
  )

  const cancelEdit = useCallback(() => dispatch({ type: 'CANCEL_EDIT' }), [])

  function saveEdit() {
    if (!state.editingSnapshot) return

    const value = parseValidatedNumber(state.editValue)
    if (value === null) {
      dispatch({
        type: 'SAVE_ERROR',
        payload: {
          message: 'Value must be a number.',
          fields: { editValue: 'Value must be a number.' },
        },
      })
      return
    }

    dispatch({ type: 'SAVE_START' })

    const { year, month, accountId } = state.editingSnapshot
    void apiClient
      .saveInvestmentSnapshotValue(year, month, accountId, { value })
      .then(() => {
        dispatch({ type: 'SAVE_SUCCESS' })
        void refreshSilently()
      })
      .catch((err: unknown) => {
        dispatch({
          type: 'SAVE_ERROR',
          payload: { message: getErrorMessage(err, 'Failed to update snapshot.'), fields: {} },
        })
      })
  }

  return {
    year,
    month,
    monthInputValue,
    setMonthInputValue,
    snapshots: state.snapshots,
    totalValue,
    isLoading: state.isLoading,
    error: state.error,
    retry,
    refresh: refreshSilently,
    editingSnapshot: state.editingSnapshot,
    editValue: state.editValue,
    isSaving: state.isSaving,
    saveError: state.saveError,
    saveErrorFields: state.saveErrorFields,
    setEditValue,
    showEditForm,
    cancelEdit,
    saveEdit,
  }
}
