import { useCallback, useEffect, useMemo, useReducer } from 'react'
import { apiClient } from '../api/financialApiClient'
import { isBadRequest, isConflict } from '../api/apiError'
import type { AssetDetailsDto, RealisedGainDto, TransactionDto } from '../api/types'
import { useSelectedNode } from '../context/SelectedNodeContext'
import { isAssetSelection } from '../utils/assetSelection'
import { deleteFailedMessage, getDeleteErrorMessage, getErrorMessage, parseValidatedNumber, todayIsoDate, toInputDate } from '../utils/formatters'
import {
  BALANCE_TRANSACTION_COPY,
  BALANCE_TRANSACTION_FIELDS,
  isBalanceTransactionType,
  validateBalanceTransaction,
  type BalanceTransactionField,
  type BalanceTransactionType,
  type WithdrawalPreviewState,
} from '../utils/balanceTransactions'
import { hasChangedFields, openInlineForm, reduceInlineForm, snapshotFields, type InlineFormAction } from './inlineFormSlice'
import { useSelectionGuard } from './useAsyncResource'
import { useSuccessToast } from './useSuccessToast'
import { useWithdrawalPreview } from './useWithdrawalPreview'

const EDITABLE_FIELDS = ['formType', ...BALANCE_TRANSACTION_FIELDS] as const

type FieldErrors = Partial<Record<BalanceTransactionField, string>>

interface BalanceTransactionsData {
  transactions: TransactionDto[]
  netGainByTransactionId: Map<string, number>
  currency: string
}

function dataOf(details: AssetDetailsDto): BalanceTransactionsData {
  return {
    transactions: details.transactions.filter((t) => isBalanceTransactionType(t.type)),
    netGainByTransactionId: activeNetGains(details.realisedGains),
    currency: details.currency,
  }
}

function activeNetGains(records: readonly RealisedGainDto[]): Map<string, number> {
  return new Map(records.filter((r) => r.status === 'Active').map((r) => [r.transactionId, r.gainLoss]))
}

interface State extends BalanceTransactionsData {
  isLoading: boolean
  error: string | null
  retryCount: number
  isFormVisible: boolean
  editingId: string | null
  editingType: BalanceTransactionType | null
  formType: BalanceTransactionType
  formDate: string
  formAmount: string
  formFees: string
  formWithheld: string
  formBalanceBefore: string
  isBalanceBeforeTyped: boolean
  openedValues: Pick<State, (typeof EDITABLE_FIELDS)[number]> | null
  touched: readonly BalanceTransactionField[]
  isSaving: boolean
  saveError: string | null
  saveErrorFields: FieldErrors
  deletingId: string | null
  deleteError: string | null
}

type Action =
  | { type: 'RESET' }
  | { type: 'FETCH_START' }
  | { type: 'FETCH_SUCCESS'; payload: BalanceTransactionsData }
  | { type: 'FETCH_ERROR'; payload: string }
  | { type: 'RETRY' }
  | { type: 'SHOW_NEW_FORM'; payload: { date: string } }
  | { type: 'SHOW_EDIT_FORM'; payload: TransactionDto }
  | { type: 'SET_TYPE'; payload: BalanceTransactionType }
  | { type: 'TOUCH_FIELD'; payload: BalanceTransactionField }
  | { type: 'PREFILL_BALANCE_BEFORE'; payload: string }
  | InlineFormAction<BalanceTransactionField>
  | { type: 'SAVE_SUCCESS'; payload: BalanceTransactionsData }
  | { type: 'DELETE_START'; payload: string }
  | { type: 'DELETE_SUCCESS'; payload: BalanceTransactionsData }
  | { type: 'DELETE_ERROR'; payload: string }

const BLANK_FORM = {
  isFormVisible: false,
  editingId: null,
  editingType: null,
  formType: 'Deposit',
  formDate: '',
  formAmount: '',
  formFees: '',
  formWithheld: '',
  formBalanceBefore: '',
  isBalanceBeforeTyped: false,
  openedValues: null,
  touched: [],
  isSaving: false,
  saveError: null,
  saveErrorFields: {},
} as const

const INITIAL_STATE: State = {
  transactions: [],
  netGainByTransactionId: new Map(),
  currency: '',
  isLoading: false,
  error: null,
  retryCount: 0,
  ...BLANK_FORM,
  deletingId: null,
  deleteError: null,
}

function withOpenedValues(state: State): State {
  return { ...state, openedValues: snapshotFields(state, EDITABLE_FIELDS) }
}

function moneyText(value: number | null | undefined): string {
  return value ? String(value) : ''
}

function reducer(state: State, action: Action): State {
  switch (action.type) {
    case 'RESET':
      return INITIAL_STATE
    case 'FETCH_START':
      return { ...INITIAL_STATE, isLoading: true, retryCount: state.retryCount }
    case 'FETCH_SUCCESS':
      return { ...state, ...action.payload, isLoading: false }
    case 'FETCH_ERROR':
      return { ...state, isLoading: false, error: action.payload }
    case 'RETRY':
      return { ...state, retryCount: state.retryCount + 1, error: null }
    case 'SHOW_NEW_FORM':
      return withOpenedValues(openInlineForm(state, { ...BLANK_FORM, formDate: action.payload.date }))
    case 'SHOW_EDIT_FORM': {
      const transaction = action.payload
      return withOpenedValues(
        openInlineForm(state, {
          ...BLANK_FORM,
          editingId: transaction.id,
          editingType: transaction.type as BalanceTransactionType,
          formType: transaction.type as BalanceTransactionType,
          formDate: toInputDate(transaction.date),
          formAmount: moneyText(transaction.amount),
          formFees: moneyText(transaction.fees),
          formWithheld: moneyText(transaction.withheld),
          formBalanceBefore: moneyText(transaction.balanceBefore),
          isBalanceBeforeTyped: transaction.type === 'Withdrawal',
        }),
      )
    }
    case 'SET_TYPE':
      return { ...state, formType: action.payload }
    case 'TOUCH_FIELD':
      return state.touched.includes(action.payload) ? state : { ...state, touched: [...state.touched, action.payload] }
    case 'PREFILL_BALANCE_BEFORE':
      if (state.isBalanceBeforeTyped || state.formType !== 'Withdrawal' || !state.openedValues) return state
      return {
        ...state,
        formBalanceBefore: action.payload,
        openedValues: { ...state.openedValues, formBalanceBefore: action.payload },
      }
    case 'SET_FORM_FIELD': {
      const next = reduceInlineForm(state, action, BLANK_FORM)
      return action.payload.field === 'formBalanceBefore' ? { ...next, isBalanceBeforeTyped: true } : next
    }
    case 'CANCEL_FORM':
    case 'SAVE_START':
    case 'SAVE_ERROR':
      return reduceInlineForm(state, action, BLANK_FORM)
    case 'SAVE_SUCCESS':
      return { ...state, ...BLANK_FORM, ...action.payload, deleteError: null }
    case 'DELETE_START':
      return { ...state, deletingId: action.payload, deleteError: null }
    case 'DELETE_SUCCESS':
      return {
        ...state,
        ...(state.editingId !== null && state.editingId === state.deletingId ? BLANK_FORM : {}),
        ...action.payload,
        deletingId: null,
        deleteError: null,
      }
    case 'DELETE_ERROR':
      return { ...state, deletingId: null, deleteError: action.payload }
    default:
      return state
  }
}

function visibleErrors(errors: FieldErrors, touched: readonly BalanceTransactionField[], showAll: boolean): FieldErrors {
  if (showAll) return errors
  return Object.fromEntries(touched.filter((field) => errors[field]).map((field) => [field, errors[field]]))
}

function optionalNumber(value: string): number {
  return value.trim() ? Number(value) : 0
}

export interface BalanceTransactionsHook {
  transactions: TransactionDto[]
  netGainByTransactionId: Map<string, number>
  currency: string
  isLoading: boolean
  error: string | null
  retry: () => void
  isFormVisible: boolean
  editingId: string | null
  editingType: BalanceTransactionType | null
  formType: BalanceTransactionType
  formDate: string
  formAmount: string
  formFees: string
  formWithheld: string
  formBalanceBefore: string
  isBalanceBeforeTyped: boolean
  preview: WithdrawalPreviewState
  isDirty: boolean
  isSaving: boolean
  saveError: string | null
  fieldErrors: FieldErrors
  submitErrors: FieldErrors
  deletingId: string | null
  deleteError: string | null
  showNewForm: () => void
  showEditForm: (transaction: TransactionDto) => void
  cancelForm: () => void
  setType: (type: BalanceTransactionType) => void
  setFormField: (field: BalanceTransactionField, value: string) => void
  touchField: (field: BalanceTransactionField) => void
  saveForm: () => void
  deleteTransaction: (id: string) => void
}

export function useBalanceTransactions(): BalanceTransactionsHook {
  const { selectedNode, scope } = useSelectedNode()
  const [state, dispatch] = useReducer(reducer, INITIAL_STATE)
  const { beginSelection, dispatchForCurrentSelection } = useSelectionGuard(dispatch)
  const { showSuccess } = useSuccessToast()

  useEffect(() => {
    const settle = beginSelection()
    if (!isAssetSelection(selectedNode)) {
      dispatch({ type: 'RESET' })
      return
    }

    dispatch({ type: 'FETCH_START' })
    void apiClient
      .getAssetDetails(selectedNode.brokerName, selectedNode.portfolioName, selectedNode.assetName, scope)
      .then((details) => settle({ type: 'FETCH_SUCCESS', payload: dataOf(details) }))
      .catch((err: unknown) => settle({ type: 'FETCH_ERROR', payload: getErrorMessage(err, BALANCE_TRANSACTION_COPY.loadFallback) }))
  }, [selectedNode, scope, state.retryCount, beginSelection])

  const { formType, formDate, formAmount, formFees, formWithheld, formBalanceBefore } = state
  const errors = useMemo(
    () => validateBalanceTransaction({ formType, formDate, formAmount, formFees, formWithheld, formBalanceBefore }),
    [formType, formDate, formAmount, formFees, formWithheld, formBalanceBefore],
  )
  const isBalanceBeforeTyped = state.isBalanceBeforeTyped
  const previewRequest = useMemo(() => {
    if (!state.isFormVisible || formType !== 'Withdrawal' || !formDate || !isAssetSelection(selectedNode)) return null
    return {
      brokerName: selectedNode.brokerName,
      portfolioName: selectedNode.portfolioName,
      assetName: selectedNode.assetName,
      scope,
      id: state.editingId,
      date: formDate,
      amount: parseValidatedNumber(formAmount),
      withheld: parseValidatedNumber(formWithheld),
      balanceBefore: isBalanceBeforeTyped ? parseValidatedNumber(formBalanceBefore) : null,
    }
  }, [state.isFormVisible, state.editingId, selectedNode, scope, formType, formDate, formAmount, formWithheld, formBalanceBefore, isBalanceBeforeTyped])
  const preview = useWithdrawalPreview(previewRequest)
  const prefill = preview.preview

  useEffect(() => {
    if (!prefill) return
    dispatch({ type: 'PREFILL_BALANCE_BEFORE', payload: prefill.balanceOnDate === null ? '' : String(prefill.balanceOnDate) })
  }, [prefill])

  const submitted = Object.keys(state.saveErrorFields).length > 0
  const fieldErrors = useMemo(() => visibleErrors(errors, state.touched, submitted), [errors, state.touched, submitted])

  const retry = useCallback(() => dispatch({ type: 'RETRY' }), [])
  const showNewForm = useCallback(() => dispatch({ type: 'SHOW_NEW_FORM', payload: { date: todayIsoDate() } }), [])
  const showEditForm = useCallback((transaction: TransactionDto) => dispatch({ type: 'SHOW_EDIT_FORM', payload: transaction }), [])
  const cancelForm = useCallback(() => dispatch({ type: 'CANCEL_FORM' }), [])
  const setType = useCallback((type: BalanceTransactionType) => dispatch({ type: 'SET_TYPE', payload: type }), [])
  const setFormField = useCallback(
    (field: BalanceTransactionField, value: string) => dispatch({ type: 'SET_FORM_FIELD', payload: { field, value } }),
    [],
  )
  const touchField = useCallback((field: BalanceTransactionField) => dispatch({ type: 'TOUCH_FIELD', payload: field }), [])

  const saveForm = useCallback(() => {
    if (!isAssetSelection(selectedNode)) return

    if (Object.keys(errors).length > 0) {
      const firstInvalid = BALANCE_TRANSACTION_FIELDS.find((field) => errors[field])
      dispatch({ type: 'SAVE_ERROR', payload: { message: firstInvalid ? (errors[firstInvalid] ?? null) : null, fields: errors } })
      return
    }

    const isWithdrawal = state.formType === 'Withdrawal'
    const request = {
      brokerName: selectedNode.brokerName,
      portfolioName: selectedNode.portfolioName,
      assetName: selectedNode.assetName,
      scope,
      date: state.formDate,
      type: state.formType,
      quantity: 0,
      unitPrice: 0,
      fees: isWithdrawal ? 0 : optionalNumber(state.formFees),
      withheld: isWithdrawal ? optionalNumber(state.formWithheld) : 0,
      amount: Number(state.formAmount),
      balanceBefore: isWithdrawal ? Number(state.formBalanceBefore) : null,
    }
    const savedType = state.formType

    dispatch({ type: 'SAVE_START' })
    const settle = dispatchForCurrentSelection()
    const call = state.editingId
      ? apiClient.updateTransaction({ ...request, id: state.editingId })
      : apiClient.addTransaction({ ...request, specificLotAllocations: null })

    void call
      .then((details) => {
        showSuccess(BALANCE_TRANSACTION_COPY.savedToast[savedType])
        settle({ type: 'SAVE_SUCCESS', payload: dataOf(details) })
      })
      .catch((err: unknown) => {
        const message = isBadRequest(err) || isConflict(err) ? err.message : BALANCE_TRANSACTION_COPY.saveFallback
        settle({ type: 'SAVE_ERROR', payload: { message, fields: {} } })
      })
  }, [selectedNode, scope, state, errors, showSuccess, dispatchForCurrentSelection])

  const deleteTransaction = useCallback(
    (id: string) => {
      if (!isAssetSelection(selectedNode) || state.deletingId !== null) return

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
        .then((details) => settle({ type: 'DELETE_SUCCESS', payload: dataOf(details) }))
        .catch((err: unknown) =>
          settle({
            type: 'DELETE_ERROR',
            payload: getDeleteErrorMessage(err, deleteFailedMessage(BALANCE_TRANSACTION_COPY.deleteFailedNoun)),
          }),
        )
    },
    [selectedNode, scope, state.deletingId, dispatchForCurrentSelection],
  )

  return {
    transactions: state.transactions,
    netGainByTransactionId: state.netGainByTransactionId,
    currency: state.currency,
    isLoading: state.isLoading,
    error: state.error,
    retry,
    isFormVisible: state.isFormVisible,
    editingId: state.editingId,
    editingType: state.editingType,
    formType: state.formType,
    formDate: state.formDate,
    formAmount: state.formAmount,
    formFees: state.formFees,
    formWithheld: state.formWithheld,
    formBalanceBefore: state.formBalanceBefore,
    isBalanceBeforeTyped,
    preview,
    isDirty: state.isFormVisible && hasChangedFields(state, state.openedValues, EDITABLE_FIELDS),
    isSaving: state.isSaving,
    saveError: state.saveError,
    fieldErrors,
    submitErrors: state.saveErrorFields,
    deletingId: state.deletingId,
    deleteError: state.deleteError,
    showNewForm,
    showEditForm,
    cancelForm,
    setType,
    setFormField,
    touchField,
    saveForm,
    deleteTransaction,
  }
}
