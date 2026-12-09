import { useCallback, useEffect, useMemo, useReducer } from 'react'
import { apiClient } from '../api/financialApiClient'
import type { CreditDto, SelectedNode } from '../api/types'
import { useSelectedNode } from '../context/SelectedNodeContext'
import type { PeriodFilterOption } from '../utils/periodFilter'
import { DEFAULT_FILTER, getPeriodFilterStartDate, isOnOrAfterPeriodStart } from '../utils/periodFilter'
import { deleteFailedMessage, formatMonthKey, getDeleteErrorMessage, getErrorMessage, parseValidatedNumber, toInputDate } from '../utils/formatters'
import { INVALID_NUMBER_MESSAGE } from '../utils/numberInput'
import { optionalAmount } from '../utils/transactionTotal'
import { getCreateFormDate, getStoredDefault, INVESTMENT_DATE_KEY, setStoredDefault } from '../utils/createFormDefaults'
import { hasChangedFields, openInlineForm, reduceInlineForm, snapshotFields, type InlineFormAction } from './inlineFormSlice'
import { createSelectionPrefsStore } from './selectionPrefsStore'
import { useSelectionGuard } from './useAsyncResource'

export type ViewMode = 'Stacked' | 'Grouped'
export type ChartType = 'Bar' | 'Line' | 'Table'
export type CreditFormField = 'formDate' | 'formType' | 'formValue' | 'formWithheld' | 'formIntermediationFee' | 'formSharesForDividend'

const TYPE_KEY = 'investmentCredit.type'
const TYPES = ['Dividend', 'SecuritiesLendingIncome', 'JCP', 'Coupon']
const EDITABLE_FIELDS = ['formDate', 'formType', 'formValue', 'formWithheld', 'formIntermediationFee', 'formSharesForDividend'] as const

export interface MonthBucket {
  month: string
  total: number
  byType: Record<string, number>
}

interface PersistedPrefs {
  filter: PeriodFilterOption
  mode: ViewMode
  chartType: ChartType
}

const DEFAULT_MODE: ViewMode = 'Stacked'
const DEFAULT_CHART_TYPE: ChartType = 'Bar'

const prefsStore = createSelectionPrefsStore<PersistedPrefs>({
  filter: DEFAULT_FILTER,
  mode: DEFAULT_MODE,
  chartType: DEFAULT_CHART_TYPE,
})

interface CreditsState {
  credits: CreditDto[]
  isLoading: boolean
  error: string | null
  retryCount: number
  selectedFilter: PeriodFilterOption
  selectedMode: ViewMode
  selectedChartType: ChartType
  filterPersistence: Map<string, PersistedPrefs>
  isFormVisible: boolean
  editingId: string | null
  formDate: string
  formType: string
  formValue: string
  formWithheld: string
  formIntermediationFee: string
  formSharesForDividend: string
  openedValues: Pick<CreditsState, (typeof EDITABLE_FIELDS)[number]> | null
  isSaving: boolean
  saveError: string | null
  saveErrorFields: Partial<Record<CreditFormField, string>>
  deletingId: string | null
  deleteError: string | null
}

type CreditsAction =
  | { type: 'RESET' }
  | { type: 'FETCH_START'; payload: { key: string } }
  | { type: 'FETCH_SUCCESS'; payload: CreditDto[] }
  | { type: 'FETCH_ERROR'; payload: string }
  | { type: 'RETRY' }
  | { type: 'SET_FILTER'; payload: { filter: PeriodFilterOption; key: string } }
  | { type: 'SET_MODE'; payload: { mode: ViewMode; key: string } }
  | { type: 'SET_CHART_TYPE'; payload: { chartType: ChartType; key: string } }
  | { type: 'SHOW_NEW_FORM'; payload: { date: string; type: string } }
  | { type: 'SHOW_EDIT_FORM'; payload: CreditDto }
  | InlineFormAction<CreditFormField>
  | { type: 'SAVE_SUCCESS'; payload: CreditDto[] }
  | { type: 'DELETE_START'; payload: string }
  | { type: 'DELETE_SUCCESS'; payload: CreditDto[] }
  | { type: 'DELETE_ERROR'; payload: string }

const BLANK_FORM = {
  isFormVisible: false,
  editingId: null,
  formDate: '',
  formType: 'Dividend',
  formValue: '',
  formWithheld: '',
  formIntermediationFee: '',
  formSharesForDividend: '',
  openedValues: null,
  isSaving: false,
  saveError: null,
  saveErrorFields: {},
} as const

const INITIAL_STATE: CreditsState = {
  credits: [],
  isLoading: false,
  error: null,
  retryCount: 0,
  selectedFilter: DEFAULT_FILTER,
  selectedMode: DEFAULT_MODE,
  selectedChartType: DEFAULT_CHART_TYPE,
  filterPersistence: new Map(),
  ...BLANK_FORM,
  deletingId: null,
  deleteError: null,
}

function rememberPrefs(state: CreditsState, key: string): CreditsState {
  return {
    ...state,
    filterPersistence: prefsStore.remember(state.filterPersistence, key, {
      filter: state.selectedFilter,
      mode: state.selectedMode,
      chartType: state.selectedChartType,
    }),
  }
}

function withOpenedValues(state: CreditsState): CreditsState {
  return { ...state, openedValues: snapshotFields(state, EDITABLE_FIELDS) }
}

function isWithinValue(value: number, deduction: number): boolean {
  return value > 0 ? deduction >= 0 && deduction <= value : deduction <= 0 && deduction >= value
}

function deductionError(value: number, deduction: number, label: string): string | undefined {
  return isWithinValue(value, deduction) ? undefined : `${label} must have the same sign as Value and not exceed it.`
}

function reducer(state: CreditsState, action: CreditsAction): CreditsState {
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
        selectedMode: prefs.mode,
        selectedChartType: prefs.chartType,
      }
    }
    case 'FETCH_SUCCESS':
      return { ...state, isLoading: false, credits: action.payload }
    case 'FETCH_ERROR':
      return { ...state, isLoading: false, error: action.payload }
    case 'RETRY':
      return { ...state, retryCount: state.retryCount + 1, error: null }
    case 'SET_FILTER':
      return rememberPrefs({ ...state, selectedFilter: action.payload.filter }, action.payload.key)
    case 'SET_MODE':
      return rememberPrefs({ ...state, selectedMode: action.payload.mode }, action.payload.key)
    case 'SET_CHART_TYPE':
      return rememberPrefs({ ...state, selectedChartType: action.payload.chartType }, action.payload.key)
    case 'SHOW_NEW_FORM':
      return withOpenedValues(openInlineForm(state, {
        editingId: null,
        formDate: action.payload.date,
        formType: action.payload.type,
        formValue: '',
        formWithheld: '',
        formIntermediationFee: '',
        formSharesForDividend: '',
      }))
    case 'SHOW_EDIT_FORM': {
      const c = action.payload
      return withOpenedValues(openInlineForm(state, {
        editingId: c.id,
        formDate: toInputDate(c.date),
        formType: c.type,
        formValue: String(c.value),
        formWithheld: String(c.withheld),
        formIntermediationFee: String(c.intermediationFee),
        formSharesForDividend: c.sharesForDividend == null ? '' : String(c.sharesForDividend),
      }))
    }
    case 'CANCEL_FORM':
    case 'SET_FORM_FIELD':
    case 'SAVE_START':
    case 'SAVE_ERROR':
      return reduceInlineForm(state, action, BLANK_FORM)
    case 'SAVE_SUCCESS':
      return { ...state, ...BLANK_FORM, credits: action.payload, deleteError: null }
    case 'DELETE_START':
      return { ...state, deletingId: action.payload, deleteError: null }
    case 'DELETE_SUCCESS':
      return {
        ...state,
        ...(state.deletingId !== null && state.editingId === state.deletingId ? BLANK_FORM : {}),
        credits: action.payload,
        deletingId: null,
        deleteError: null,
      }
    case 'DELETE_ERROR':
      return { ...state, deletingId: null, deleteError: action.payload }
    default:
      return state
  }
}

export function buildSelectionKey(node: SelectedNode): string {
  if (node.nodeType === 'Asset') {
    return `Asset|${node.brokerName}|${node.portfolioName ?? ''}|${node.assetName ?? ''}`
  }
  if (node.nodeType === 'Portfolio') {
    return `Portfolio|${node.brokerName}|${node.portfolioName ?? ''}`
  }
  return `Broker|${node.brokerName}`
}

function aggregateByMonth(credits: CreditDto[]): MonthBucket[] {
  const map = new Map<string, MonthBucket>()
  for (const c of credits) {
    const key = formatMonthKey(new Date(c.date))
    const existing = map.get(key) ?? { month: key, total: 0, byType: {} }
    const byType = { ...existing.byType }
    byType[c.type] = (byType[c.type] ?? 0) + c.value
    map.set(key, { month: key, total: existing.total + c.value, byType })
  }
  return [...map.values()].sort((a, b) => {
    const [am, ay] = a.month.split('/').map(Number)
    const [bm, by] = b.month.split('/').map(Number)
    if (ay !== by) return ay - by
    return am - bm
  })
}

function computeCreditTypes(buckets: MonthBucket[]): string[] {
  const types = new Set<string>()
  for (const bucket of buckets) {
    for (const type of Object.keys(bucket.byType)) types.add(type)
  }
  return [...types].sort()
}

export interface CreditsData {
  credits: CreditDto[]
  chartData: MonthBucket[]
  creditTypes: string[]
  isLoading: boolean
  error: string | null
  retry: () => void
  selectedFilter: PeriodFilterOption
  selectedMode: ViewMode
  selectedChartType: ChartType
  setFilter: (filter: PeriodFilterOption) => void
  setMode: (mode: ViewMode) => void
  setChartType: (chartType: ChartType) => void
  isFormVisible: boolean
  isDirty: boolean
  editingId: string | null
  formDate: string
  formType: string
  formValue: string
  formWithheld: string
  formIntermediationFee: string
  formSharesForDividend: string
  isSaving: boolean
  saveError: string | null
  saveErrorFields: Partial<Record<CreditFormField, string>>
  deletingId: string | null
  deleteError: string | null
  nodeType: string | undefined
  showNewForm: () => void
  showEditForm: (credit: CreditDto) => void
  cancelForm: () => void
  setFormField: (field: CreditFormField, value: string) => void
  saveForm: () => void
  deleteCredit: (id: string) => void
}

export function useCredits(): CreditsData {
  const { selectedNode, scope } = useSelectedNode()
  const [state, dispatch] = useReducer(reducer, INITIAL_STATE, (initial) => ({ ...initial, isLoading: selectedNode !== null }))
  const { beginSelection, dispatchForCurrentSelection } = useSelectionGuard(dispatch)

  useEffect(() => {
    const settle = beginSelection()
    if (!selectedNode) {
      dispatch({ type: 'RESET' })
      return
    }

    const key = buildSelectionKey(selectedNode)
    dispatch({ type: 'FETCH_START', payload: { key } })

    const { nodeType, brokerName, portfolioName, assetName } = selectedNode

    if (nodeType === 'Asset' && portfolioName && assetName) {
      void apiClient
        .getAssetDetails(brokerName, portfolioName, assetName, scope)
        .then((result) => settle({ type: 'FETCH_SUCCESS', payload: result.credits }))
        .catch((err: unknown) => {
          settle({
            type: 'FETCH_ERROR',
            payload: getErrorMessage(err, 'Unable to load credits.'),
          })
        })
    } else if (nodeType === 'Broker') {
      void apiClient
        .getCreditsByBroker(brokerName, scope)
        .then((result) => settle({ type: 'FETCH_SUCCESS', payload: result }))
        .catch((err: unknown) => {
          settle({
            type: 'FETCH_ERROR',
            payload: getErrorMessage(err, 'Unable to load credits.'),
          })
        })
    } else if (nodeType === 'Portfolio' && portfolioName) {
      void apiClient
        .getCreditsByPortfolio(brokerName, portfolioName, scope)
        .then((result) => settle({ type: 'FETCH_SUCCESS', payload: result }))
        .catch((err: unknown) => {
          settle({
            type: 'FETCH_ERROR',
            payload: getErrorMessage(err, 'Unable to load credits.'),
          })
        })
    }
  }, [selectedNode, scope, state.retryCount, beginSelection])

  const credits = state.credits

  const filteredCredits = useMemo(() => {
    const start = getPeriodFilterStartDate(state.selectedFilter, new Date())
    return credits.filter((credit) => isOnOrAfterPeriodStart(credit.date, start))
  }, [credits, state.selectedFilter])

  const chartData = useMemo(() => aggregateByMonth(filteredCredits), [filteredCredits])
  const creditTypes = useMemo(() => computeCreditTypes(chartData), [chartData])

  const retry = useCallback(() => dispatch({ type: 'RETRY' }), [])

  const setFilter = useCallback(
    (filter: PeriodFilterOption) => {
      if (!selectedNode) return
      dispatch({ type: 'SET_FILTER', payload: { filter, key: buildSelectionKey(selectedNode) } })
    },
    [selectedNode],
  )

  const setMode = useCallback(
    (mode: ViewMode) => {
      if (!selectedNode) return
      dispatch({ type: 'SET_MODE', payload: { mode, key: buildSelectionKey(selectedNode) } })
    },
    [selectedNode],
  )

  const setChartType = useCallback(
    (chartType: ChartType) => {
      if (!selectedNode) return
      dispatch({ type: 'SET_CHART_TYPE', payload: { chartType, key: buildSelectionKey(selectedNode) } })
    },
    [selectedNode],
  )

  const showNewForm = useCallback(() => {
    const storedType = getStoredDefault(TYPE_KEY)
    dispatch({
      type: 'SHOW_NEW_FORM',
      payload: {
        date: getCreateFormDate(INVESTMENT_DATE_KEY),
        type: storedType && TYPES.includes(storedType) ? storedType : 'Dividend',
      },
    })
  }, [])

  const showEditForm = useCallback(
    (credit: CreditDto) => dispatch({ type: 'SHOW_EDIT_FORM', payload: credit }),
    [],
  )

  const cancelForm = useCallback(() => dispatch({ type: 'CANCEL_FORM' }), [])

  const setFormField = useCallback((field: CreditFormField, value: string) => {
    dispatch({ type: 'SET_FORM_FIELD', payload: { field, value } })
  }, [])

  const saveForm = useCallback(() => {
    if (!selectedNode?.portfolioName || !selectedNode.assetName) return

    const { formDate, formType, formValue, formWithheld, formIntermediationFee, formSharesForDividend, editingId } = state
    const errors: Partial<Record<CreditFormField, string>> = {}

    if (!formDate.trim()) {
      errors.formDate = 'Date is required.'
    }

    const value = parseValidatedNumber(formValue)
    if (value === null || value === 0) {
      errors.formValue = 'Value must not be zero (negative is a correction).'
    }

    const withheld = optionalAmount(formWithheld, {})
    const intermediationFee = optionalAmount(formIntermediationFee, {})
    if (withheld === null) errors.formWithheld = INVALID_NUMBER_MESSAGE
    if (intermediationFee === null) errors.formIntermediationFee = INVALID_NUMBER_MESSAGE
    if (value !== null && value !== 0 && withheld !== null && intermediationFee !== null) {
      const withheldError = deductionError(value, withheld, 'Withheld')
      const feeError = deductionError(value, intermediationFee, 'Intermediation fee')
      if (withheldError) errors.formWithheld = withheldError
      if (feeError) errors.formIntermediationFee = feeError
      else if (!withheldError && !isWithinValue(value, withheld + intermediationFee)) {
        errors.formIntermediationFee = 'Withheld and intermediation fee together must not exceed Value.'
      }
    }

    let sharesForDividend: number | null = null
    if (formSharesForDividend.trim() !== '') {
      const parsedShares = parseValidatedNumber(formSharesForDividend)
      if (parsedShares === null || parsedShares <= 0) {
        errors.formSharesForDividend = 'Shares must be greater than zero.'
      } else {
        sharesForDividend = parsedShares
      }
    }

    if (Object.keys(errors).length > 0 || value === null || withheld === null || intermediationFee === null) {
      dispatch({ type: 'SAVE_ERROR', payload: { message: Object.values(errors)[0] ?? null, fields: errors } })
      return
    }

    dispatch({ type: 'SAVE_START' })
    const settle = dispatchForCurrentSelection()

    const base = {
      brokerName: selectedNode.brokerName,
      portfolioName: selectedNode.portfolioName,
      assetName: selectedNode.assetName,
      scope,
      date: formDate,
      type: formType,
      value,
      withheld,
      intermediationFee,
      sharesForDividend,
    }

    const call = editingId
      ? apiClient.updateCredit({ ...base, id: editingId })
      : apiClient.addCredit(base)

    void call
      .then((result) => {
        if (!editingId) setStoredDefault(INVESTMENT_DATE_KEY, formDate)
        setStoredDefault(TYPE_KEY, formType)
        settle({ type: 'SAVE_SUCCESS', payload: result.credits })
      })
      .catch((err: unknown) => {
        settle({
          type: 'SAVE_ERROR',
          payload: { message: getErrorMessage(err, 'Failed to save credit.'), fields: {} },
        })
      })
  }, [selectedNode, scope, state, dispatchForCurrentSelection])

  const deleteCredit = useCallback(
    (id: string) => {
      if (!selectedNode?.portfolioName || !selectedNode.assetName || state.deletingId !== null) return

      dispatch({ type: 'DELETE_START', payload: id })
      const settle = dispatchForCurrentSelection()
      void apiClient
        .deleteCredit({
          brokerName: selectedNode.brokerName,
          portfolioName: selectedNode.portfolioName,
          assetName: selectedNode.assetName,
          scope,
          id,
        })
        .then((result) => settle({ type: 'DELETE_SUCCESS', payload: result.credits }))
        .catch((err: unknown) => {
          settle({
            type: 'DELETE_ERROR',
            payload: getDeleteErrorMessage(err, deleteFailedMessage('credit')),
          })
        })
    },
    [selectedNode, scope, state.deletingId, dispatchForCurrentSelection],
  )

  return {
    credits,
    chartData,
    creditTypes,
    isLoading: state.isLoading,
    error: state.error,
    retry,
    selectedFilter: state.selectedFilter,
    selectedMode: state.selectedMode,
    selectedChartType: state.selectedChartType,
    setFilter,
    setMode,
    setChartType,
    isFormVisible: state.isFormVisible,
    isDirty: state.isFormVisible && hasChangedFields(state, state.openedValues, EDITABLE_FIELDS),
    editingId: state.editingId,
    formDate: state.formDate,
    formType: state.formType,
    formValue: state.formValue,
    formWithheld: state.formWithheld,
    formIntermediationFee: state.formIntermediationFee,
    formSharesForDividend: state.formSharesForDividend,
    isSaving: state.isSaving,
    saveError: state.saveError,
    saveErrorFields: state.saveErrorFields,
    deletingId: state.deletingId,
    deleteError: state.deleteError,
    nodeType: selectedNode?.nodeType,
    showNewForm,
    showEditForm,
    cancelForm,
    setFormField,
    saveForm,
    deleteCredit,
  }
}
