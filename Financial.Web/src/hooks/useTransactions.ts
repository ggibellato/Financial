import { useCallback, useEffect, useMemo, useReducer } from 'react'
import { apiClient } from '../api/financialApiClient'
import type {
  AssetDetailsDto,
  SelectedNode,
  SpecificLotAllocationDto,
  TransactionDto,
  TransactionSummaryItemDto,
  TransactionTypeEffectDto,
} from '../api/types'
import { useSelectedNode } from '../context/SelectedNodeContext'
import { buildSelectionKey } from './useCredits'
import { isAssetSelection } from '../utils/assetSelection'
import type { PeriodFilterOption } from '../utils/periodFilter'
import { DEFAULT_FILTER, getPeriodFilterStartDate } from '../utils/periodFilter'
import { deleteFailedMessage, formatMonthInputValue, formatMonthKey, getDeleteErrorMessage, getErrorMessage, parseValidatedNumber, toInputDate } from '../utils/formatters'
import { isAllocationExact } from '../utils/lotAllocation'
import { getCreateFormDate, getStoredDefault, INVESTMENT_DATE_KEY, setStoredDefault } from '../utils/createFormDefaults'
import { QUOTA_DECIMALS, amountEntryFor, validateBuyByAmount, type AmountEntry, type QuotaLookup } from '../utils/fundQuotas'
import { hasChangedFields, openInlineForm, reduceInlineForm, snapshotFields, type InlineFormAction } from './inlineFormSlice'
import { createSelectionPrefsStore } from './selectionPrefsStore'
import { useAsyncResource, useSelectionGuard } from './useAsyncResource'
import { useQuotaOnDate } from './useQuotaOnDate'
import { INVALID_NUMBER_MESSAGE } from '../utils/numberInput'
import { isCashEffect, optionalAmount, type CashEffect } from '../utils/transactionTotal'

export type TransactionFormField =
  | 'formDate'
  | 'formType'
  | 'formQuantity'
  | 'formUnitPrice'
  | 'formFees'
  | 'formWithheld'
  | 'formLotAllocations'
  | 'formAmount'
  | 'formQuotaDate'
export type EntryMode = 'Amount' | 'QuantityAndPrice'
export type ChartDisplayMode = 'Bar' | 'Line' | 'Table'

const TYPE_KEY = 'investmentTransaction.type'
const TYPES = ['Buy', 'Sell', 'Fee', 'Redemption', 'TransferIn', 'TransferOut', 'CapitalCall', 'ReturnOfCapital']
const LOT_ALLOCATION_TYPES = new Set(['Sell', 'Redemption'])

export interface TransactionMonthBucket {
  month: string
  netInvested: number
}

interface MinimalTransaction {
  date: string
  netCash: number
}

interface PersistedChartPrefs {
  filter: PeriodFilterOption
  mode: ChartDisplayMode
}

const DEFAULT_CHART_MODE: ChartDisplayMode = 'Bar'

const prefsStore = createSelectionPrefsStore<PersistedChartPrefs>({ filter: DEFAULT_FILTER, mode: DEFAULT_CHART_MODE })

function startOfMonth(date: Date): Date {
  return new Date(date.getFullYear(), date.getMonth(), 1)
}

function addMonths(date: Date, count: number): Date {
  return new Date(date.getFullYear(), date.getMonth() + count, 1)
}

function monthKey(date: Date): string {
  return formatMonthInputValue(date.getFullYear(), date.getMonth() + 1)
}

export function buildMonthlyNetInvested(
  transactions: MinimalTransaction[],
  filter: PeriodFilterOption,
  referenceDate: Date = new Date(),
): TransactionMonthBucket[] {
  const netByMonth = new Map<string, number>()
  for (const t of transactions) {
    const key = monthKey(new Date(t.date))
    // Net invested is the negation of netCash (which is signed the other way: negative for an
    // outflow, positive for an inflow) - no per-type branching needed, it falls out of every
    // type's own declared cash effect.
    netByMonth.set(key, (netByMonth.get(key) ?? 0) - t.netCash)
  }

  const periodStart = getPeriodFilterStartDate(filter, referenceDate)
  let rangeStart: Date
  if (periodStart) {
    rangeStart = startOfMonth(periodStart)
  } else if (transactions.length > 0) {
    const earliest = transactions.reduce(
      (min, t) => (new Date(t.date) < min ? new Date(t.date) : min),
      new Date(transactions[0].date),
    )
    rangeStart = startOfMonth(earliest)
  } else {
    rangeStart = startOfMonth(referenceDate)
  }

  const rangeEnd = startOfMonth(referenceDate)
  const buckets: TransactionMonthBucket[] = []
  for (let cursor = rangeStart; cursor <= rangeEnd; cursor = addMonths(cursor, 1)) {
    buckets.push({ month: formatMonthKey(cursor), netInvested: netByMonth.get(monthKey(cursor)) ?? 0 })
  }
  return buckets
}

const EDITABLE_FIELDS = [
  'formDate',
  'formType',
  'formQuantity',
  'formUnitPrice',
  'formFees',
  'formWithheld',
  'formLotAllocations',
  'formAmount',
  'formQuotaDate',
] as const

interface TransactionsState {
  asset: AssetDetailsDto | null
  brokerPortfolioTransactions: TransactionSummaryItemDto[]
  isLoading: boolean
  error: string | null
  retryCount: number
  selectedFilter: PeriodFilterOption
  selectedChartMode: ChartDisplayMode
  filterPersistence: Map<string, PersistedChartPrefs>
  isFormVisible: boolean
  editingId: string | null
  formDate: string
  formType: string
  formQuantity: string
  formUnitPrice: string
  formFees: string
  formWithheld: string
  formLotAllocations: Record<string, string>
  entryMode: EntryMode
  formAmount: string
  formQuotaDate: string | null
  openedValues: Pick<TransactionsState, (typeof EDITABLE_FIELDS)[number]> | null
  isSaving: boolean
  saveError: string | null
  saveErrorFields: Partial<Record<TransactionFormField, string>>
  deletingId: string | null
  deleteError: string | null
}

type TransactionsAction =
  | { type: 'RESET' }
  | { type: 'FETCH_START'; payload: { key: string } }
  | { type: 'FETCH_SUCCESS'; payload: AssetDetailsDto }
  | { type: 'FETCH_TRANSACTIONS_SUCCESS'; payload: TransactionSummaryItemDto[] }
  | { type: 'FETCH_ERROR'; payload: string }
  | { type: 'RETRY' }
  | { type: 'SET_FILTER'; payload: { filter: PeriodFilterOption; key: string } }
  | { type: 'SET_CHART_MODE'; payload: { mode: ChartDisplayMode; key: string } }
  | { type: 'SHOW_NEW_FORM'; payload: { date: string; type: string } }
  | { type: 'SHOW_EDIT_FORM'; payload: TransactionDto }
  | InlineFormAction<TransactionFormField>
  | { type: 'SET_LOT_ALLOCATION'; payload: { sourceTransactionId: string; value: string } }
  | { type: 'SET_ENTRY_MODE'; payload: { mode: EntryMode; prefill: { formQuantity: string; formUnitPrice: string } | null } }
  | { type: 'SAVE_SUCCESS'; payload: AssetDetailsDto }
  | { type: 'DELETE_START'; payload: string }
  | { type: 'DELETE_SUCCESS'; payload: AssetDetailsDto }
  | { type: 'ASSET_REPLACED'; payload: AssetDetailsDto }
  | { type: 'DELETE_ERROR'; payload: string }

const BLANK_FORM = {
  isFormVisible: false,
  editingId: null,
  formDate: '',
  formType: 'Buy',
  formQuantity: '',
  formUnitPrice: '',
  formFees: '',
  formWithheld: '',
  formLotAllocations: {},
  entryMode: 'Amount',
  formAmount: '',
  formQuotaDate: null,
  openedValues: null,
  isSaving: false,
  saveError: null,
  saveErrorFields: {},
} as const

const INITIAL_STATE: TransactionsState = {
  asset: null,
  brokerPortfolioTransactions: [],
  isLoading: false,
  error: null,
  retryCount: 0,
  selectedFilter: DEFAULT_FILTER,
  selectedChartMode: DEFAULT_CHART_MODE,
  filterPersistence: new Map(),
  ...BLANK_FORM,
  deletingId: null,
  deleteError: null,
}

function rememberPrefs(state: TransactionsState, key: string): TransactionsState {
  return {
    ...state,
    filterPersistence: prefsStore.remember(state.filterPersistence, key, {
      filter: state.selectedFilter,
      mode: state.selectedChartMode,
    }),
  }
}

function withOpenedValues(state: TransactionsState): TransactionsState {
  return { ...state, openedValues: snapshotFields(state, EDITABLE_FIELDS) }
}

function reducer(state: TransactionsState, action: TransactionsAction): TransactionsState {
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
        selectedChartMode: prefs.mode,
      }
    }
    case 'FETCH_SUCCESS':
      return { ...state, isLoading: false, asset: action.payload }
    case 'FETCH_TRANSACTIONS_SUCCESS':
      return { ...state, isLoading: false, brokerPortfolioTransactions: action.payload }
    case 'FETCH_ERROR':
      return { ...state, isLoading: false, error: action.payload }
    case 'RETRY':
      return { ...state, retryCount: state.retryCount + 1, error: null }
    case 'SET_FILTER':
      return rememberPrefs({ ...state, selectedFilter: action.payload.filter }, action.payload.key)
    case 'SET_CHART_MODE':
      return rememberPrefs({ ...state, selectedChartMode: action.payload.mode }, action.payload.key)
    case 'SHOW_NEW_FORM':
      return withOpenedValues(openInlineForm(state, {
        editingId: null,
        formDate: action.payload.date,
        formType: action.payload.type,
        formQuantity: '',
        formUnitPrice: '',
        formFees: '',
        formWithheld: '',
        formLotAllocations: {},
        entryMode: 'Amount',
        formAmount: '',
        formQuotaDate: null,
      }))
    case 'SHOW_EDIT_FORM': {
      const t = action.payload
      return withOpenedValues(openInlineForm(state, {
        editingId: t.id,
        formDate: toInputDate(t.date),
        formType: t.type,
        formQuantity: String(t.quantity),
        formUnitPrice: String(t.unitPrice),
        formFees: String(t.fees),
        formWithheld: String(t.withheld),
        formLotAllocations: {},
      }))
    }
    case 'SET_FORM_FIELD': {
      const next = reduceInlineForm(state, action, BLANK_FORM)
      return action.payload.field === 'formType' ? { ...next, entryMode: 'Amount' } : next
    }
    case 'SET_ENTRY_MODE': {
      return { ...state, entryMode: action.payload.mode, ...action.payload.prefill }
    }
    case 'CANCEL_FORM':
    case 'SAVE_START':
    case 'SAVE_ERROR':
      return reduceInlineForm(state, action, BLANK_FORM)
    case 'SET_LOT_ALLOCATION':
      return {
        ...state,
        formLotAllocations: { ...state.formLotAllocations, [action.payload.sourceTransactionId]: action.payload.value },
      }
    case 'SAVE_SUCCESS':
    case 'ASSET_REPLACED':
      return { ...state, ...BLANK_FORM, asset: action.payload, deleteError: null }
    case 'DELETE_START':
      return { ...state, deletingId: action.payload, deleteError: null }
    case 'DELETE_SUCCESS': {
      const deletedRowWasBeingEdited = state.deletingId !== null && state.editingId === state.deletingId
      return {
        ...state,
        ...(deletedRowWasBeingEdited ? BLANK_FORM : {}),
        asset: action.payload,
        deletingId: null,
        deleteError: null,
      }
    }
    case 'DELETE_ERROR':
      return { ...state, deletingId: null, deleteError: action.payload }
    default:
      return state
  }
}

export interface TransactionsData {
  asset: AssetDetailsDto | null
  isLoading: boolean
  error: string | null
  retry: () => void
  transactions: TransactionDto[]
  chartData: TransactionMonthBucket[]
  selectedFilter: PeriodFilterOption
  selectedChartMode: ChartDisplayMode
  setFilter: (filter: PeriodFilterOption) => void
  setChartMode: (mode: ChartDisplayMode) => void
  isFormVisible: boolean
  isDirty: boolean
  editingId: string | null
  formDate: string
  formType: string
  formQuantity: string
  formUnitPrice: string
  formFees: string
  formWithheld: string
  formLotAllocations: Record<string, string>
  isEntryByAmountOffered: boolean
  entryMode: EntryMode
  formAmount: string
  formQuotaDate: string
  quotaLookup: QuotaLookup
  amountEntry: AmountEntry | null
  setEntryMode: (mode: EntryMode) => void
  isSaving: boolean
  saveError: string | null
  saveErrorFields: Partial<Record<TransactionFormField, string>>
  deletingId: string | null
  deleteError: string | null
  nodeType: string | undefined
  /** Whether the selected form type has a quantity effect - when false, Quantity/UnitPrice are not required (FR-022). */
  formTypeHasQuantityEffect: boolean
  formTypeCashEffect: CashEffect | undefined
  typeEffectsLoaded: boolean
  typeEffectsError: string | null
  retryTypeEffects: () => void
  /** Whether a SpecificId lot picker must be shown and satisfied before this sale can be saved -
   * only true when entering (not editing) a Sell/Redemption against a SpecificId broker. */
  requiresLotAllocation: boolean
  showNewForm: () => void
  showEditForm: (transaction: TransactionDto) => void
  cancelForm: () => void
  replaceAsset: (details: AssetDetailsDto) => void
  setFormField: (field: TransactionFormField, value: string) => void
  setLotAllocation: (sourceTransactionId: string, value: string) => void
  saveForm: () => void
  deleteTransaction: (id: string) => void
}

function loadsTransactions(node: SelectedNode | null): boolean {
  return isAssetSelection(node) || node?.nodeType === 'Broker' || (node?.nodeType === 'Portfolio' && !!node.portfolioName)
}

export function useTransactions(): TransactionsData {
  const { selectedNode, scope } = useSelectedNode()
  const [state, dispatch] = useReducer(reducer, INITIAL_STATE, (initial) => ({ ...initial, isLoading: loadsTransactions(selectedNode) }))
  const { beginSelection, dispatchForCurrentSelection } = useSelectionGuard(dispatch)
  const {
    data: typeEffects,
    error: typeEffectsError,
    retry: retryTypeEffects,
  } = useAsyncResource<TransactionTypeEffectDto[]>(
    () => apiClient.getTransactionTypeEffects(),
    [],
    'Unable to load the transaction types.',
  )

  useEffect(() => {
    const settle = beginSelection()
    if (!selectedNode) {
      dispatch({ type: 'RESET' })
      return
    }

    const { nodeType, brokerName, portfolioName, assetName } = selectedNode
    const key = buildSelectionKey(selectedNode)

    if (nodeType === 'Asset' && portfolioName && assetName) {
      dispatch({ type: 'FETCH_START', payload: { key } })
      void apiClient
        .getAssetDetails(brokerName, portfolioName, assetName, scope)
        .then((result) => settle({ type: 'FETCH_SUCCESS', payload: result }))
        .catch((err: unknown) => {
          settle({
            type: 'FETCH_ERROR',
            payload: getErrorMessage(err, 'Unable to load asset details.'),
          })
        })
    } else if (nodeType === 'Broker') {
      dispatch({ type: 'FETCH_START', payload: { key } })
      void apiClient
        .getTransactionsByBroker(brokerName, scope)
        .then((result) => settle({ type: 'FETCH_TRANSACTIONS_SUCCESS', payload: result }))
        .catch((err: unknown) => {
          settle({
            type: 'FETCH_ERROR',
            payload: getErrorMessage(err, 'Unable to load transactions.'),
          })
        })
    } else if (nodeType === 'Portfolio' && portfolioName) {
      dispatch({ type: 'FETCH_START', payload: { key } })
      void apiClient
        .getTransactionsByPortfolio(brokerName, portfolioName, scope)
        .then((result) => settle({ type: 'FETCH_TRANSACTIONS_SUCCESS', payload: result }))
        .catch((err: unknown) => {
          settle({
            type: 'FETCH_ERROR',
            payload: getErrorMessage(err, 'Unable to load transactions.'),
          })
        })
    } else {
      dispatch({ type: 'RESET' })
    }
  }, [selectedNode, scope, state.retryCount, beginSelection])

  const transactions = useMemo(() => state.asset?.transactions ?? [], [state.asset])

  const transactionsForChart = useMemo(() => {
    if (selectedNode?.nodeType === 'Asset') return state.asset?.transactions ?? []
    return state.brokerPortfolioTransactions
  }, [selectedNode, state.asset, state.brokerPortfolioTransactions])

  const chartData = useMemo(
    () => buildMonthlyNetInvested(transactionsForChart, state.selectedFilter, new Date()),
    [transactionsForChart, state.selectedFilter],
  )

  const retry = useCallback(() => dispatch({ type: 'RETRY' }), [])

  const setFilter = useCallback(
    (filter: PeriodFilterOption) => {
      if (!selectedNode) return
      dispatch({ type: 'SET_FILTER', payload: { filter, key: buildSelectionKey(selectedNode) } })
    },
    [selectedNode],
  )

  const setChartMode = useCallback(
    (mode: ChartDisplayMode) => {
      if (!selectedNode) return
      dispatch({ type: 'SET_CHART_MODE', payload: { mode, key: buildSelectionKey(selectedNode) } })
    },
    [selectedNode],
  )

  const showNewForm = useCallback(() => {
    const storedType = getStoredDefault(TYPE_KEY)
    dispatch({
      type: 'SHOW_NEW_FORM',
      payload: {
        date: getCreateFormDate(INVESTMENT_DATE_KEY),
        type: storedType && TYPES.includes(storedType) ? storedType : 'Buy',
      },
    })
  }, [])

  const showEditForm = useCallback((transaction: TransactionDto) => {
    dispatch({ type: 'SHOW_EDIT_FORM', payload: transaction })
  }, [])

  const cancelForm = useCallback(() => dispatch({ type: 'CANCEL_FORM' }), [])

  const replaceAsset = useCallback((details: AssetDetailsDto) => dispatch({ type: 'ASSET_REPLACED', payload: details }), [])

  const setFormField = useCallback((field: TransactionFormField, value: string) => {
    dispatch({ type: 'SET_FORM_FIELD', payload: { field, value } })
  }, [])

  const formTypeEffect = useMemo(() => typeEffects?.find((e) => e.type === state.formType), [typeEffects, state.formType])
  const formTypeHasQuantityEffect = formTypeEffect?.quantityEffect !== 'None'
  const formTypeCashEffect = isCashEffect(formTypeEffect?.cashEffect) ? formTypeEffect.cashEffect : undefined

  const requiresLotAllocation = useMemo(
    () =>
      state.editingId === null &&
      LOT_ALLOCATION_TYPES.has(state.formType) &&
      state.asset?.costBasisMethod === 'SpecificId',
    [state.editingId, state.formType, state.asset],
  )

  const setLotAllocation = useCallback((sourceTransactionId: string, value: string) => {
    dispatch({ type: 'SET_LOT_ALLOCATION', payload: { sourceTransactionId, value } })
  }, [])

  const isEntryByAmountOffered =
    state.isFormVisible && state.editingId === null && state.formType === 'Buy' && state.asset?.isPricedFromCvm === true
  const isAmountMode = isEntryByAmountOffered && state.entryMode === 'Amount'
  const quotaDate = state.formQuotaDate ?? state.formDate
  const quotaLookup = useQuotaOnDate({
    enabled: isAmountMode,
    brokerName: selectedNode?.brokerName ?? '',
    portfolioName: selectedNode?.portfolioName ?? '',
    assetName: selectedNode?.assetName ?? '',
    quotaDate,
  })
  const amountEntry = isAmountMode ? amountEntryFor(state, quotaLookup) : null

  const setEntryMode = useCallback(
    (mode: EntryMode) => {
      const prefill =
        mode === 'QuantityAndPrice' && amountEntry
          ? { formQuantity: amountEntry.quotas.toFixed(QUOTA_DECIMALS), formUnitPrice: String(amountEntry.price) }
          : null
      dispatch({ type: 'SET_ENTRY_MODE', payload: { mode, prefill } })
    },
    [amountEntry],
  )

  const saveForm = useCallback(() => {
    if (!selectedNode?.portfolioName || !selectedNode.assetName || !typeEffects) return

    const { formDate, formType, formQuantity, formUnitPrice, formFees, formWithheld, formLotAllocations, editingId } =
      state
    const hasQuantityEffect = typeEffects.find((e) => e.type === formType)?.quantityEffect !== 'None'
    const errors: Partial<Record<TransactionFormField, string>> = {}

    if (!formDate.trim()) {
      errors.formDate = 'Date is required.'
    }

    let quantity = 0
    let unitPrice = 0
    if (isAmountMode) {
      Object.assign(errors, validateBuyByAmount({ formAmount: state.formAmount, formFees, formQuotaDate: quotaDate }))
      if (Object.keys(errors).length === 0) {
        if (!amountEntry) return
        quantity = amountEntry.quotas
        unitPrice = amountEntry.price
      }
    } else if (hasQuantityEffect) {
      const parsedQuantity = parseValidatedNumber(formQuantity)
      if (parsedQuantity === null || parsedQuantity <= 0) {
        errors.formQuantity = 'Quantity must be a positive number.'
      } else {
        quantity = parsedQuantity
      }

      const parsedUnitPrice = parseValidatedNumber(formUnitPrice)
      if (parsedUnitPrice === null || parsedUnitPrice <= 0) {
        errors.formUnitPrice = 'Unit price must be a positive number.'
      } else {
        unitPrice = parsedUnitPrice
      }
    }

    if (!isAmountMode && optionalAmount(formFees, {}) === null) {
      errors.formFees = INVALID_NUMBER_MESSAGE
    }

    if (!isAmountMode && formWithheld.trim() !== '' && parseValidatedNumber(formWithheld, { min: 0 }) === null) {
      errors.formWithheld = 'Withheld must be a number of 0 or more.'
    }

    let specificLotAllocations: SpecificLotAllocationDto[] | null = null
    if (requiresLotAllocation && quantity > 0) {
      const allocations: SpecificLotAllocationDto[] = []
      let allocatedTotal = 0
      for (const [sourceTransactionId, rawValue] of Object.entries(formLotAllocations)) {
        const parsed = parseValidatedNumber(rawValue)
        if (parsed === null || parsed <= 0) continue
        allocations.push({ sourceTransactionId, quantity: parsed })
        allocatedTotal += parsed
      }

      if (allocations.length === 0 || !isAllocationExact(allocatedTotal, quantity)) {
        errors.formLotAllocations = `Allocate exactly ${quantity} across one or more lots (currently allocated: ${allocatedTotal}).`
      } else {
        specificLotAllocations = allocations
      }
    }

    if (Object.keys(errors).length > 0) {
      dispatch({ type: 'SAVE_ERROR', payload: { message: Object.values(errors)[0] ?? null, fields: errors } })
      return
    }

    const fees = optionalAmount(formFees, {}) ?? 0
    const withheld = isAmountMode ? 0 : optionalAmount(formWithheld) ?? 0

    dispatch({ type: 'SAVE_START' })
    const settle = dispatchForCurrentSelection()

    const base = {
      brokerName: selectedNode.brokerName,
      portfolioName: selectedNode.portfolioName,
      assetName: selectedNode.assetName,
      scope,
      date: formDate,
      type: formType,
      quantity,
      unitPrice,
      fees,
      withheld,
      amount: null,
      balanceBefore: null,
    }

    const call = editingId
      ? apiClient.updateTransaction({ ...base, id: editingId })
      : apiClient.addTransaction({ ...base, specificLotAllocations })

    void call
      .then((result) => {
        if (!editingId) setStoredDefault(INVESTMENT_DATE_KEY, formDate)
        setStoredDefault(TYPE_KEY, formType)
        settle({ type: 'SAVE_SUCCESS', payload: result })
      })
      .catch((err: unknown) => {
        settle({
          type: 'SAVE_ERROR',
          payload: { message: getErrorMessage(err, 'Failed to save transaction.'), fields: {} },
        })
      })
  }, [selectedNode, scope, state, typeEffects, requiresLotAllocation, isAmountMode, quotaDate, amountEntry, dispatchForCurrentSelection])

  const deleteTransaction = useCallback(
    (id: string) => {
      if (!selectedNode?.portfolioName || !selectedNode.assetName || state.deletingId !== null) return

      dispatch({ type: 'DELETE_START', payload: id })
      const settle = dispatchForCurrentSelection()
      void apiClient
        .deleteTransaction({
          brokerName: selectedNode.brokerName,
          portfolioName: selectedNode.portfolioName,
          assetName: selectedNode.assetName,
          scope,
          id,
        })
        .then((result) => settle({ type: 'DELETE_SUCCESS', payload: result }))
        .catch((err: unknown) => {
          settle({
            type: 'DELETE_ERROR',
            payload: getDeleteErrorMessage(err, deleteFailedMessage('transaction')),
          })
        })
    },
    [selectedNode, scope, state.deletingId, dispatchForCurrentSelection],
  )

  return {
    asset: state.asset,
    isLoading: state.isLoading,
    error: state.error,
    retry,
    transactions,
    chartData,
    selectedFilter: state.selectedFilter,
    selectedChartMode: state.selectedChartMode,
    setFilter,
    setChartMode,
    isFormVisible: state.isFormVisible,
    isDirty: state.isFormVisible && hasChangedFields(state, state.openedValues, EDITABLE_FIELDS),
    editingId: state.editingId,
    formDate: state.formDate,
    formType: state.formType,
    formQuantity: state.formQuantity,
    formUnitPrice: state.formUnitPrice,
    formFees: state.formFees,
    formWithheld: state.formWithheld,
    formLotAllocations: state.formLotAllocations,
    isEntryByAmountOffered,
    entryMode: state.entryMode,
    formAmount: state.formAmount,
    formQuotaDate: quotaDate,
    quotaLookup,
    amountEntry,
    setEntryMode,
    isSaving: state.isSaving,
    saveError: state.saveError,
    saveErrorFields: state.saveErrorFields,
    deletingId: state.deletingId,
    deleteError: state.deleteError,
    formTypeHasQuantityEffect,
    formTypeCashEffect,
    typeEffectsLoaded: typeEffects !== null,
    typeEffectsError,
    retryTypeEffects,
    requiresLotAllocation,
    nodeType: selectedNode?.nodeType,
    showNewForm,
    showEditForm,
    cancelForm,
    replaceAsset,
    setFormField,
    setLotAllocation,
    saveForm,
    deleteTransaction,
  }
}
