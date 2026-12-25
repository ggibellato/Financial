import { useCallback, useEffect, useMemo, useReducer } from 'react'
import { apiClient } from '../api/financialApiClient'
import type { BankOption, CategoryDto, RecurringBillCreateDto, RecurringBillDto } from '../api/types'
import { deleteFailedMessage, getDeleteErrorMessage, getErrorMessage, parseValidatedNumber } from '../utils/formatters'
import { CASHFLOW_DATE_KEY, getStoredDefault, setStoredDefault } from '../utils/createFormDefaults'
import { DUE_DAY_MESSAGE, parseDueDay } from '../utils/recurringBillRules'
import { useLatestRequestGuard } from './useAsyncResource'
import { activeCategories, billPayingAccounts } from './useAccountFormOptions'
import { toBillPaymentExpense, type BillExpense } from '../components/billExpenseValues'
import { hasChangedFields, snapshotFields } from './inlineFormSlice'

export type EditField = 'editDueDay' | 'editValue' | 'editStatus'
export type AddField = 'newDueDay' | 'newDescription' | 'newValue' | 'newArea' | 'newNote'

export type ExpensePromptValues = BillExpense

export const BILL_STATUSES = ['Unset', 'Scheduled', 'Paid']

const AREA_KEY = 'addBill.area'
export const AREAS = ['Brasil', 'UK']

const EMPTY_ADD_FORM_FIELDS = {
  newDueDay: '',
  newDescription: '',
  newValue: '',
  newNote: '',
}

function defaultArea(): string {
  const stored = getStoredDefault(AREA_KEY)
  return stored && AREAS.includes(stored) ? stored : 'Brasil'
}

interface MensaisState {
  bills: RecurringBillDto[]
  banks: BankOption[]
  categories: CategoryDto[]
  isLoading: boolean
  error: string | null
  retryCount: number
  editingId: string | null
  editDueDay: string
  editStatus: string
  editValue: string
  isSaving: boolean
  saveError: string | null
  saveErrorFields: Partial<Record<EditField, string>>
  isAddFormOpen: boolean
  addSnapshot: Pick<MensaisState, AddField> | null
  editSnapshot: Pick<MensaisState, EditField> | null
  newDueDay: string
  newDescription: string
  newValue: string
  newArea: string
  newNote: string
  isAdding: boolean
  addError: string | null
  addErrorFields: Partial<Record<AddField, string>>
  deletingBillId: string | null
  deleteError: string | null
  isResetting: boolean
  resetError: string | null
  updatingStatusBillId: string | null
  statusUpdateError: string | null
  expensePromptBill: RecurringBillDto | null
}

type MensaisAction =
  | { type: 'FETCH_START' }
  | { type: 'FETCH_SUCCESS'; payload: { bills: RecurringBillDto[]; banks: BankOption[]; categories: CategoryDto[] } }
  | { type: 'FETCH_ERROR'; payload: string }
  | { type: 'RETRY' }
  | { type: 'SHOW_EDIT_FORM'; payload: RecurringBillDto }
  | { type: 'CANCEL_EDIT' }
  | { type: 'SET_EDIT_FIELD'; payload: { field: EditField; value: string } }
  | { type: 'SAVE_START' }
  | { type: 'SAVE_SUCCESS' }
  | { type: 'SAVE_ERROR'; payload: { message: string | null; fields: Partial<Record<EditField, string>> } }
  | { type: 'SHOW_ADD_FORM'; payload: { area: string } }
  | { type: 'CANCEL_ADD' }
  | { type: 'SET_ADD_FIELD'; payload: { field: AddField; value: string } }
  | { type: 'ADD_START' }
  | { type: 'ADD_SUCCESS' }
  | { type: 'ADD_ERROR'; payload: { message: string | null; fields: Partial<Record<AddField, string>> } }
  | { type: 'DELETE_START'; payload: string }
  | { type: 'DELETE_SUCCESS' }
  | { type: 'DELETE_ERROR'; payload: string }
  | { type: 'RESET_START' }
  | { type: 'RESET_SUCCESS'; payload: RecurringBillDto[] }
  | { type: 'RESET_ERROR'; payload: string }
  | { type: 'UPDATE_STATUS_START'; payload: string }
  | { type: 'UPDATE_STATUS_SUCCESS'; payload: RecurringBillDto }
  | { type: 'UPDATE_STATUS_ERROR'; payload: string }
  | { type: 'OPEN_EXPENSE_PROMPT'; payload: RecurringBillDto }
  | { type: 'CLOSE_EXPENSE_PROMPT' }

const ADD_FIELDS: readonly AddField[] = ['newDueDay', 'newDescription', 'newValue', 'newArea', 'newNote']
const EDIT_FIELDS: readonly EditField[] = ['editDueDay', 'editValue', 'editStatus']

const CLOSED_EDIT_FORM = { editingId: null, editDueDay: '', editStatus: '', editValue: '', saveError: null, saveErrorFields: {}, editSnapshot: null }

const CLOSED_ADD_FORM = { isAddFormOpen: false, ...EMPTY_ADD_FORM_FIELDS, addError: null, addErrorFields: {}, addSnapshot: null }

function isFormDirty(state: MensaisState): boolean {
  return hasChangedFields(state, state.addSnapshot, ADD_FIELDS) || hasChangedFields(state, state.editSnapshot, EDIT_FIELDS)
}

const INITIAL_STATE: MensaisState = {
  bills: [],
  banks: [],
  categories: [],
  isLoading: true,
  error: null,
  retryCount: 0,
  editingId: null,
  editDueDay: '',
  editStatus: '',
  editValue: '',
  isSaving: false,
  saveError: null,
  saveErrorFields: {},
  isAddFormOpen: false,
  addSnapshot: null,
  editSnapshot: null,
  ...EMPTY_ADD_FORM_FIELDS,
  newArea: 'Brasil',
  isAdding: false,
  addError: null,
  addErrorFields: {},
  deletingBillId: null,
  deleteError: null,
  isResetting: false,
  resetError: null,
  updatingStatusBillId: null,
  statusUpdateError: null,
  expensePromptBill: null,
}

function reducer(state: MensaisState, action: MensaisAction): MensaisState {
  switch (action.type) {
    case 'FETCH_START':
      return { ...state, isLoading: true, error: null }
    case 'FETCH_SUCCESS':
      return {
        ...state,
        isLoading: false,
        error: null,
        bills: action.payload.bills,
        banks: action.payload.banks,
        categories: action.payload.categories,
      }
    case 'FETCH_ERROR':
      return { ...state, isLoading: false, error: action.payload }
    case 'RETRY':
      return { ...state, retryCount: state.retryCount + 1 }
    case 'SHOW_EDIT_FORM': {
      if (state.isSaving || state.isAdding) return state
      const edit = {
        editingId: action.payload.id,
        editDueDay: String(action.payload.dueDay),
        editStatus: action.payload.status,
        editValue: String(action.payload.value),
      }
      return { ...state, ...CLOSED_ADD_FORM, ...CLOSED_EDIT_FORM, ...edit, editSnapshot: snapshotFields(edit, EDIT_FIELDS) }
    }
    case 'CANCEL_EDIT':
      return { ...state, ...CLOSED_EDIT_FORM }
    case 'SET_EDIT_FIELD':
      return { ...state, [action.payload.field]: action.payload.value }
    case 'SAVE_START':
      return { ...state, isSaving: true, saveError: null, saveErrorFields: {} }
    case 'SAVE_SUCCESS':
      return { ...state, ...CLOSED_EDIT_FORM, isSaving: false, deleteError: null }
    case 'SAVE_ERROR':
      return { ...state, isSaving: false, saveError: action.payload.message, saveErrorFields: action.payload.fields }
    case 'SHOW_ADD_FORM': {
      if (state.isSaving || state.isAdding) return state
      const add = { ...EMPTY_ADD_FORM_FIELDS, newArea: action.payload.area }
      return { ...state, ...CLOSED_EDIT_FORM, ...CLOSED_ADD_FORM, ...add, isAddFormOpen: true, addSnapshot: snapshotFields(add, ADD_FIELDS) }
    }
    case 'CANCEL_ADD':
      return { ...state, ...CLOSED_ADD_FORM }
    case 'SET_ADD_FIELD':
      return { ...state, [action.payload.field]: action.payload.value }
    case 'ADD_START':
      return { ...state, isAdding: true, addError: null, addErrorFields: {} }
    case 'ADD_SUCCESS':
      return { ...state, ...CLOSED_ADD_FORM, isAdding: false, deleteError: null }
    case 'ADD_ERROR':
      return { ...state, isAdding: false, addError: action.payload.message, addErrorFields: action.payload.fields }
    case 'DELETE_START':
      return { ...state, deletingBillId: action.payload, deleteError: null }
    case 'DELETE_SUCCESS': {
      return { ...state, ...(state.editingId === state.deletingBillId ? CLOSED_EDIT_FORM : {}), deletingBillId: null }
    }
    case 'DELETE_ERROR':
      return { ...state, deletingBillId: null, deleteError: action.payload }
    case 'RESET_START':
      return { ...state, isResetting: true, resetError: null }
    case 'RESET_SUCCESS':
      return { ...state, isResetting: false, bills: action.payload }
    case 'RESET_ERROR':
      return { ...state, isResetting: false, resetError: action.payload }
    case 'UPDATE_STATUS_START':
      return { ...state, updatingStatusBillId: action.payload, statusUpdateError: null }
    case 'UPDATE_STATUS_SUCCESS':
      return {
        ...state,
        updatingStatusBillId: null,
        bills: state.bills.map((b) => (b.id === action.payload.id ? action.payload : b)),
        ...(state.expensePromptBill?.id === action.payload.id ? { expensePromptBill: null } : null),
      }
    case 'UPDATE_STATUS_ERROR':
      return { ...state, updatingStatusBillId: null, statusUpdateError: action.payload }
    case 'OPEN_EXPENSE_PROMPT':
      return { ...state, expensePromptBill: action.payload, statusUpdateError: null }
    case 'CLOSE_EXPENSE_PROMPT':
      return { ...state, expensePromptBill: null, statusUpdateError: null }
    default:
      return state
  }
}

export interface MensaisData {
  brasilBills: RecurringBillDto[]
  ukBills: RecurringBillDto[]
  isLoading: boolean
  error: string | null
  retry: () => void
  editingId: string | null
  editDueDay: string
  editStatus: string
  editValue: string
  isSaving: boolean
  saveError: string | null
  saveErrorFields: Partial<Record<EditField, string>>
  setEditField: (field: EditField, value: string) => void
  showEditForm: (bill: RecurringBillDto) => void
  cancelEdit: () => void
  saveEdit: () => void
  isAddFormOpen: boolean
  newDueDay: string
  newDescription: string
  newValue: string
  newArea: string
  newNote: string
  isAdding: boolean
  addError: string | null
  addErrorFields: Partial<Record<AddField, string>>
  isFormDirty: boolean
  setAddField: (field: AddField, value: string) => void
  showAddForm: () => void
  cancelAdd: () => void
  submitAdd: () => void
  deletingBillId: string | null
  deleteError: string | null
  deleteBill: (id: string) => void
  isResetting: boolean
  resetError: string | null
  resetAllToUnset: () => void
  updatingStatusBillId: string | null
  statusUpdateError: string | null
  updateBillStatus: (id: string, status: string) => void
  banks: BankOption[]
  categories: CategoryDto[]
  expensePromptBill: RecurringBillDto | null
  confirmExpensePrompt: (values: ExpensePromptValues) => void
  skipExpensePrompt: () => void
  closeExpensePrompt: () => void
}

export function useMensais(notifySaved: (message: string) => void = () => {}): MensaisData {
  const [state, dispatch] = useReducer(reducer, INITIAL_STATE)

  const beginRequest = useLatestRequestGuard()

  const fetchMensaisData = useCallback(() => {
    const isLatest = beginRequest()
    return Promise.all([apiClient.getMensaisBills(), apiClient.getAccounts(), apiClient.getCategories()])
      .then(([bills, accounts, categories]) => {
        if (!isLatest()) return
        dispatch({ type: 'FETCH_SUCCESS', payload: { bills, banks: billPayingAccounts(accounts), categories: activeCategories(categories) } })
      })
      .catch((err: unknown) => {
        if (isLatest()) dispatch({ type: 'FETCH_ERROR', payload: getErrorMessage(err, 'Unable to load Mensais data.') })
      })
  }, [beginRequest])

  useEffect(() => {
    dispatch({ type: 'FETCH_START' })
    void fetchMensaisData()
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [state.retryCount])

  // Re-fetches after a mutation without flipping isLoading, so the bills grid's own sort/filter
  // state survives the refresh.
  const refreshSilently = useCallback(() => fetchMensaisData(), [fetchMensaisData])

  const retry = useCallback(() => dispatch({ type: 'RETRY' }), [])

  const setEditField = useCallback(
    (field: EditField, value: string) => dispatch({ type: 'SET_EDIT_FIELD', payload: { field, value } }),
    [],
  )

  const showEditForm = useCallback(
    (bill: RecurringBillDto) => dispatch({ type: 'SHOW_EDIT_FORM', payload: bill }),
    [],
  )

  const cancelEdit = useCallback(() => dispatch({ type: 'CANCEL_EDIT' }), [])

  function saveEdit() {
    if (!state.editingId) return

    const errors: Partial<Record<EditField, string>> = {}

    const dueDay = parseDueDay(state.editDueDay)
    if (dueDay === null) {
      errors.editDueDay = DUE_DAY_MESSAGE
    }

    const value = parseValidatedNumber(state.editValue)
    if (value === null) {
      errors.editValue = 'Value must be a number.'
    }

    if (!state.editStatus.trim()) {
      errors.editStatus = 'Status is required.'
    }

    if (dueDay === null || value === null || Object.keys(errors).length > 0) {
      dispatch({ type: 'SAVE_ERROR', payload: { message: Object.values(errors)[0] ?? null, fields: errors } })
      return
    }

    const bill = state.bills.find((b) => b.id === state.editingId)
    if (!bill) return

    dispatch({ type: 'SAVE_START' })

    void apiClient
      .updateMensaisBill(state.editingId, {
        dueDay,
        description: bill.description,
        value,
        area: bill.area,
        note: bill.note,
        nitNumber: bill.nitNumber,
        minimumWageValue: bill.minimumWageValue,
        status: state.editStatus,
      })
      .then(() => {
        dispatch({ type: 'SAVE_SUCCESS' })
        notifySaved('Bill saved')
        void refreshSilently()
      })
      .catch((err: unknown) => {
        dispatch({
          type: 'SAVE_ERROR',
          payload: { message: getErrorMessage(err, 'Failed to update bill.'), fields: {} },
        })
      })
  }

  const setAddField = useCallback(
    (field: AddField, value: string) => dispatch({ type: 'SET_ADD_FIELD', payload: { field, value } }),
    [],
  )

  const showAddForm = useCallback(() => dispatch({ type: 'SHOW_ADD_FORM', payload: { area: defaultArea() } }), [])

  const cancelAdd = useCallback(() => dispatch({ type: 'CANCEL_ADD' }), [])

  function submitAdd() {
    const errors: Partial<Record<AddField, string>> = {}

    if (!state.newDescription.trim()) {
      errors.newDescription = 'Description is required.'
    }

    const dueDay = parseDueDay(state.newDueDay)
    if (dueDay === null) {
      errors.newDueDay = DUE_DAY_MESSAGE
    }

    const value = parseValidatedNumber(state.newValue)
    if (value === null) {
      errors.newValue = 'Value must be a number.'
    }

    if (dueDay === null || value === null || Object.keys(errors).length > 0) {
      dispatch({ type: 'ADD_ERROR', payload: { message: Object.values(errors)[0] ?? null, fields: errors } })
      return
    }

    dispatch({ type: 'ADD_START' })

    const request: RecurringBillCreateDto = {
      dueDay,
      description: state.newDescription,
      value,
      area: state.newArea,
      note: state.newNote,
    }

    void apiClient
      .createMensaisBill(request)
      .then(() => {
        setStoredDefault(AREA_KEY, state.newArea)
        dispatch({ type: 'ADD_SUCCESS' })
        notifySaved('Bill added')
        void refreshSilently()
      })
      .catch((err: unknown) => {
        dispatch({
          type: 'ADD_ERROR',
          payload: { message: getErrorMessage(err, 'Failed to add bill.'), fields: {} },
        })
      })
  }

  function deleteBill(id: string) {
    if (state.deletingBillId !== null) return
    dispatch({ type: 'DELETE_START', payload: id })

    void apiClient
      .deleteMensaisBill(id)
      .then(() => {
        dispatch({ type: 'DELETE_SUCCESS' })
        notifySaved('Bill deleted')
        void refreshSilently()
      })
      .catch((err: unknown) => {
        dispatch({
          type: 'DELETE_ERROR',
          payload: getDeleteErrorMessage(err, deleteFailedMessage('bill')),
        })
      })
  }

  function resetAllToUnset() {
    dispatch({ type: 'RESET_START' })

    void apiClient
      .resetMensaisToUnset()
      .then((bills) => {
        dispatch({ type: 'RESET_SUCCESS', payload: bills })
        notifySaved('All bills reset to Unset')
      })
      .catch((err: unknown) => {
        dispatch({
          type: 'RESET_ERROR',
          payload: getErrorMessage(err, 'Failed to reset bills.'),
        })
      })
  }

  function runStatusUpdate(
    billId: string,
    call: () => Promise<RecurringBillDto>,
    failureMessage: string,
  ) {
    dispatch({ type: 'UPDATE_STATUS_START', payload: billId })

    void call()
      .then((bill) => dispatch({ type: 'UPDATE_STATUS_SUCCESS', payload: bill }))
      .catch((err: unknown) => {
        dispatch({ type: 'UPDATE_STATUS_ERROR', payload: getErrorMessage(err, failureMessage) })
      })
  }

  function updateBillStatus(id: string, status: string) {
    const bill = state.bills.find((b) => b.id === id)
    const isUkPaidTransition = bill?.area === 'UK' && status === 'Paid' && bill.status !== 'Paid'

    if (bill && isUkPaidTransition) {
      dispatch({ type: 'OPEN_EXPENSE_PROMPT', payload: bill })
      return
    }

    runStatusUpdate(id, () => apiClient.updateMensaisBillStatus(id, { status }), 'Failed to update status.')
  }

  function markBillPaid(billId: string, values: ExpensePromptValues | null) {
    const expense = values && toBillPaymentExpense(values)
    const markPaid = () =>
      apiClient.markMensaisBillPaid(billId, { expense }).then((bill) => {
        if (expense) setStoredDefault(CASHFLOW_DATE_KEY, expense.date)
        notifySaved(expense ? 'Bill paid' : 'Bill paid without expense')
        return bill
      })
    runStatusUpdate(billId, markPaid, 'Failed to mark the bill as Paid.')
  }

  function confirmExpensePrompt(values: ExpensePromptValues) {
    if (!state.expensePromptBill) return
    markBillPaid(state.expensePromptBill.id, values)
  }

  function skipExpensePrompt() {
    if (!state.expensePromptBill) return
    markBillPaid(state.expensePromptBill.id, null)
  }

  const closeExpensePrompt = useCallback(() => dispatch({ type: 'CLOSE_EXPENSE_PROMPT' }), [])

  const brasilBills = useMemo(() => state.bills.filter((b) => b.area === 'Brasil'), [state.bills])
  const ukBills = useMemo(() => state.bills.filter((b) => b.area === 'UK'), [state.bills])

  return {
    brasilBills,
    ukBills,
    isLoading: state.isLoading,
    error: state.error,
    retry,
    editingId: state.editingId,
    editDueDay: state.editDueDay,
    editStatus: state.editStatus,
    editValue: state.editValue,
    isSaving: state.isSaving,
    saveError: state.saveError,
    saveErrorFields: state.saveErrorFields,
    setEditField,
    showEditForm,
    cancelEdit,
    saveEdit,
    isAddFormOpen: state.isAddFormOpen,
    newDueDay: state.newDueDay,
    newDescription: state.newDescription,
    newValue: state.newValue,
    newArea: state.newArea,
    newNote: state.newNote,
    isAdding: state.isAdding,
    addError: state.addError,
    addErrorFields: state.addErrorFields,
    isFormDirty: isFormDirty(state),
    setAddField,
    showAddForm,
    cancelAdd,
    submitAdd,
    deletingBillId: state.deletingBillId,
    deleteError: state.deleteError,
    deleteBill,
    isResetting: state.isResetting,
    resetError: state.resetError,
    resetAllToUnset,
    updatingStatusBillId: state.updatingStatusBillId,
    statusUpdateError: state.statusUpdateError,
    updateBillStatus,
    banks: state.banks,
    categories: state.categories,
    expensePromptBill: state.expensePromptBill,
    confirmExpensePrompt,
    skipExpensePrompt,
    closeExpensePrompt,
  }
}
