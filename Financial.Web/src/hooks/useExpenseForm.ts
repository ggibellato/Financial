import { useReducer } from "react";
import { apiClient } from "../api/financialApiClient";
import type { ExpenseFormField } from "../components/ExpenseForm";
import type { BankOption, CategoryDto, ExpenseDto } from "../api/types";
import {
  formatCurrency,
  getSaveErrorMessage,
  parseValidatedNumber,
  positiveAmount,
} from "../utils/formatters";
import {
  CASHFLOW_DATE_KEY,
  getCreateFormDate,
  getStoredDefault,
  notAfterToday,
  setStoredDefault,
} from "../utils/createFormDefaults";
import { computeDefaultInvoiceMonth } from "../utils/expenseDefaults";
import { statementMonthOf } from "../utils/statementMonths";
import {
  parseRoundUpAmount,
  ROUND_UP_RANGE_MESSAGE,
  roundsUp,
  suggestRoundUpAmount,
} from "../utils/roundUp";
import {
  CASHBACK_RANGE_MESSAGE,
  cashbackRateOf,
  parseCashbackAmount,
  suggestCashbackAmount,
} from "../utils/cashback";
import { selectableBanks } from "../utils/selectableBanks";
import type {
  AccountFormSettings,
  ZeroPercentOfferTerms,
} from "./formSettings";
import { hasChangedFields, snapshotFields } from "./inlineFormSlice";
import {
  isCardChargeStatus,
  isLockedByPaidStatement,
} from "../utils/expensePaymentStatus";
import { futureDateError } from "../utils/validators";

export type PaymentMode = "bank" | "card";

const PAYMENT_SOURCE_KEY = "expense.paymentSource";
const MISSING_CARD_MESSAGE = "Add charges from the card's account screen.";
const CATEGORY_KEY = "expense.categoryId";
const CHARGE_SAVE_FAILED_MESSAGE = "The charge couldn't be saved. Try again.";
const OFFER_END_REQUIRED_MESSAGE = "Offer end date is required.";
const OFFER_ENDS_AFTER_PURCHASE_MESSAGE =
  "The offer must end after the purchase date.";

export function offerMinimumMessage(minimumPurchase: number): string {
  return `0% offers on this card need a purchase of at least ${formatCurrency(minimumPurchase, "GBP")}.`;
}

export function offerStartsAtHint(minimumPurchase: number): string {
  return `0% offers start at ${formatCurrency(minimumPurchase, "GBP")} on this card.`;
}

function defaultOfferEndDate(
  date: string,
  offers: ZeroPercentOfferTerms | null | undefined,
): string {
  const [year, month, day] = date.split("-").map(Number);
  if (!offers || !year || !month || !day) return "";
  const target = new Date(Date.UTC(year, month - 1 + offers.months, 1));
  const lastDay = new Date(
    Date.UTC(target.getUTCFullYear(), target.getUTCMonth() + 1, 0),
  ).getUTCDate();
  target.setUTCDate(Math.min(day, lastDay));
  return target.toISOString().slice(0, 10);
}

const EDITABLE_FIELDS = [
  "date",
  "description",
  "value",
  "categoryId",
  "paymentSource",
  "creditCardId",
  "invoiceDate",
  "roundUpAmount",
  "cashbackAmount",
  "countsAsTithe",
  "paymentMode",
  "hasOffer",
  "offerEndDate",
] as const;

type EditableValues = Pick<ExpenseFormState, (typeof EDITABLE_FIELDS)[number]>;

function withOpenedValues(state: ExpenseFormState): ExpenseFormState {
  return { ...state, openedValues: snapshotFields(state, EDITABLE_FIELDS) };
}

function showsCashbackField(
  state: ExpenseFormState,
  banks: readonly BankOption[],
): boolean {
  if (state.isSettled || state.paymentMode !== "bank") return false;
  const keepsSavedCashback =
    state.isEditing &&
    state.paymentSource === state.openedValues?.paymentSource &&
    state.openedValues.cashbackAmount !== "";
  return (
    keepsSavedCashback || cashbackRateOf(banks, state.paymentSource) !== null
  );
}

function followsChargeDate(
  invoiceMonth: string,
  date: string,
  closingDay?: number | null,
): boolean {
  return (
    invoiceMonth === statementMonthOf(date) ||
    invoiceMonth === statementMonthOf(date, closingDay)
  );
}

function invoiceMonthMovedFrom(state: ExpenseFormState): string | null {
  const openedMonth = state.openedValues?.invoiceDate;
  return state.isEditing &&
    !state.invoiceMonthPinned &&
    openedMonth &&
    state.invoiceDate &&
    openedMonth !== state.invoiceDate
    ? openedMonth
    : null;
}

interface ExpenseFormState {
  openedValues: EditableValues | null;
  isOpen: boolean;
  isEditing: boolean;
  editingId: string | null;
  date: string;
  description: string;
  value: string;
  categoryId: string;
  paymentSource: string;
  creditCardId: string;
  creditCardName: string;
  invoiceDate: string;
  invoiceMonthPinned: boolean;
  roundUpAmount: string;
  // True until the user directly edits the round-up field, or an edit form loads a saved
  // amount - both "freeze" it so later Value/PaymentSource edits stop recomputing it.
  roundUpAmountAuto: boolean;
  cashbackAmount: string;
  cashbackAmountAuto: boolean;
  countsAsTithe: string;
  hasOffer: string;
  offerEndDate: string;
  offerEndDatePinned: boolean;
  paymentMode: PaymentMode;
  isRefund: boolean;
  isSettled: boolean;
  isSaving: boolean;
  saveError: string | null;
  saveErrorFields: Partial<Record<ExpenseFormField, string>>;
}

type ExpenseFormAction =
  | {
      type: "SHOW_CREATE_FORM";
      payload: {
        mode: PaymentMode;
        isRefund: boolean;
        date: string;
        paymentSource: string;
        creditCardId: string;
        categoryId: string;
      };
    }
  | {
      type: "SHOW_EDIT_FORM";
      payload: {
        expense: ExpenseDto;
        isRefund: boolean;
        closingDay?: number | null;
        offers?: ZeroPercentOfferTerms | null;
      };
    }
  | { type: "CANCEL_FORM" }
  | { type: "SET_FIELD"; payload: { field: ExpenseFormField; value: string } }
  | { type: "SET_ROUND_UP_SUGGESTION"; payload: { value: string } }
  | { type: "SET_CASHBACK_SUGGESTION"; payload: { value: string } }
  | { type: "SET_INVOICE_DATE_DEFAULT"; payload: { value: string } }
  | { type: "SET_OFFER_END_DATE_DEFAULT"; payload: { value: string } }
  | { type: "SAVE_START" }
  | { type: "SAVE_SUCCESS" }
  | { type: "SAVE_SUCCESS_KEEP_OPEN" }
  | {
      type: "SAVE_ERROR";
      payload: {
        message: string | null;
        fields: Partial<Record<ExpenseFormField, string>>;
      };
    };

const BLANK_ENTRY = {
  description: "",
  value: "",
  roundUpAmount: "",
  roundUpAmountAuto: true,
  cashbackAmount: "",
  cashbackAmountAuto: true,
  countsAsTithe: "true",
  hasOffer: "false",
  offerEndDate: "",
  offerEndDatePinned: false,
} as const;

const BLANK_FORM = {
  ...BLANK_ENTRY,
  date: "",
  categoryId: "",
  paymentSource: "",
  creditCardId: "",
  creditCardName: "",
  invoiceDate: "",
  invoiceMonthPinned: false,
  paymentMode: "bank" as PaymentMode,
  isRefund: false,
  isSettled: false,
} as const;

const INITIAL_STATE: ExpenseFormState = {
  openedValues: null,
  isOpen: false,
  isEditing: false,
  editingId: null,
  ...BLANK_FORM,
  isSaving: false,
  saveError: null,
  saveErrorFields: {},
};

function reducer(
  state: ExpenseFormState,
  action: ExpenseFormAction,
): ExpenseFormState {
  switch (action.type) {
    case "SHOW_CREATE_FORM":
      return withOpenedValues({
        ...state,
        ...BLANK_FORM,
        isOpen: true,
        isEditing: false,
        editingId: null,
        saveError: null,
        saveErrorFields: {},
        date: action.payload.date,
        paymentMode: action.payload.mode,
        isRefund: action.payload.isRefund,
        paymentSource: action.payload.paymentSource,
        creditCardId: action.payload.creditCardId,
        categoryId: action.payload.categoryId,
      });
    case "SHOW_EDIT_FORM": {
      const { expense, isRefund, closingDay, offers } = action.payload;
      const offerEndDate = expense.offerEndDate ?? "";
      const invoiceMonth = expense.invoiceDate
        ? expense.invoiceDate.slice(0, 7)
        : "";
      return withOpenedValues({
        ...state,
        isOpen: true,
        isEditing: true,
        editingId: expense.id,
        date: expense.date,
        description: expense.description,
        value: String(isRefund ? -expense.value : expense.value),
        categoryId: expense.categoryId,
        paymentSource: expense.paymentSourceBankId ?? "",
        creditCardId: expense.creditCardId ?? "",
        creditCardName: expense.creditCardName ?? "",
        invoiceDate: invoiceMonth,
        invoiceMonthPinned:
          invoiceMonth !== "" &&
          !followsChargeDate(invoiceMonth, expense.date, closingDay),
        roundUpAmount:
          expense.roundUpAmount != null ? String(expense.roundUpAmount) : "",
        // A saved amount is frozen (not auto-recomputed), same as a user-typed one, so
        // re-editing Value/PaymentSource here doesn't silently change what was saved.
        roundUpAmountAuto: expense.roundUpAmount == null,
        cashbackAmount:
          expense.cashbackAmount != null
            ? expense.cashbackAmount.toFixed(2)
            : "",
        cashbackAmountAuto: false,
        countsAsTithe: String(expense.countsAsTithe),
        hasOffer: String(offerEndDate !== ""),
        offerEndDate,
        offerEndDatePinned:
          offerEndDate !== "" &&
          offerEndDate !== defaultOfferEndDate(expense.date, offers),
        paymentMode: isCardChargeStatus(expense.paymentStatus)
          ? "card"
          : "bank",
        isRefund,
        isSettled: isLockedByPaidStatement(expense.paymentStatus),
        saveError: null,
        saveErrorFields: {},
      });
    }
    case "CANCEL_FORM":
      return {
        ...state,
        ...BLANK_FORM,
        isOpen: false,
        isEditing: false,
        editingId: null,
        saveError: null,
        saveErrorFields: {},
      };
    case "SET_FIELD":
      if (action.payload.field === "roundUpAmount") {
        return {
          ...state,
          roundUpAmount: action.payload.value,
          roundUpAmountAuto: false,
        };
      }
      if (action.payload.field === "cashbackAmount") {
        return {
          ...state,
          cashbackAmount: action.payload.value,
          cashbackAmountAuto: false,
        };
      }
      if (action.payload.field === "invoiceDate") {
        return {
          ...state,
          invoiceDate: action.payload.value,
          invoiceMonthPinned: true,
        };
      }
      if (action.payload.field === "offerEndDate") {
        return {
          ...state,
          offerEndDate: action.payload.value,
          offerEndDatePinned: true,
        };
      }
      return { ...state, [action.payload.field]: action.payload.value };
    case "SET_ROUND_UP_SUGGESTION":
      return {
        ...state,
        roundUpAmount: action.payload.value,
        roundUpAmountAuto: true,
      };
    case "SET_CASHBACK_SUGGESTION":
      return {
        ...state,
        cashbackAmount: action.payload.value,
        cashbackAmountAuto: true,
      };
    case "SET_INVOICE_DATE_DEFAULT":
      return { ...state, invoiceDate: action.payload.value };
    case "SET_OFFER_END_DATE_DEFAULT":
      return { ...state, offerEndDate: action.payload.value };
    case "SAVE_START":
      return { ...state, isSaving: true, saveError: null, saveErrorFields: {} };
    case "SAVE_SUCCESS":
      return {
        ...state,
        ...BLANK_FORM,
        isOpen: false,
        isEditing: false,
        editingId: null,
        isSaving: false,
      };
    case "SAVE_SUCCESS_KEEP_OPEN":
      return withOpenedValues({ ...state, ...BLANK_ENTRY, isSaving: false });
    case "SAVE_ERROR":
      return {
        ...state,
        isSaving: false,
        saveError: action.payload.message,
        saveErrorFields: action.payload.fields,
      };
    default:
      return state;
  }
}

export interface ExpenseOffer {
  isTicked: boolean;
  endDate: string;
  showsCheckbox: boolean;
  hint: string | null;
  minimumError: string | null;
}

export interface UseExpenseFormResult {
  isOpen: boolean;
  isEditing: boolean;
  editingId: string | null;
  date: string;
  description: string;
  value: string;
  categoryId: string;
  paymentSource: string;
  creditCardId: string;
  creditCardName: string;
  invoiceDate: string;
  invoiceMonthMovedFrom: string | null;
  roundUpAmount: string;
  cashbackAmount: string;
  cashbackRate: number | null;
  showsCashbackField: boolean;
  countsAsTithe: string;
  offer: ExpenseOffer;
  paymentMode: PaymentMode;
  isRefund: boolean;
  isSettled: boolean;
  isSaving: boolean;
  isDirty: boolean;
  saveError: string | null;
  saveErrorFields: Partial<Record<ExpenseFormField, string>>;
  showCreateForm: (mode: PaymentMode) => void;
  showCreateRefundForm: () => void;
  showEditForm: (expense: ExpenseDto) => void;
  cancelForm: () => void;
  setField: (field: ExpenseFormField, value: string) => void;
  submit: () => void;
}

export function useExpenseForm(
  banks: BankOption[],
  categories: CategoryDto[],
  onSaved: (isEdit: boolean, isRefund: boolean) => void,
  {
    lockedBank,
    lockedCard,
    keepOpenAfterSave = false,
    viewedMonth,
  }: AccountFormSettings = {},
): UseExpenseFormResult {
  const [state, dispatch] = useReducer(reducer, INITIAL_STATE);
  const firstOpenStatementMonth = lockedCard?.firstOpenStatementMonth?.slice(
    0,
    7,
  );
  const closingDay = lockedCard?.statementClosingDay;
  const offers = lockedCard?.zeroPercentOffers;
  const hasOffer = state.hasOffer === "true";
  const canHaveOffer =
    state.paymentMode === "card" && !state.isRefund && !state.isSettled;
  const enteredValue = parseValidatedNumber(state.value);
  const meetsOfferMinimum =
    offers != null &&
    enteredValue !== null &&
    enteredValue >= offers.minimumPurchase;
  const showsOfferCheckbox = canHaveOffer && (hasOffer || meetsOfferMinimum);
  const sendsOffer = canHaveOffer && hasOffer;
  const offerMinimumError =
    sendsOffer && offers && !meetsOfferMinimum
      ? offerMinimumMessage(offers.minimumPurchase)
      : null;
  const offerHint =
    canHaveOffer && offers && !showsOfferCheckbox
      ? offerStartsAtHint(offers.minimumPurchase)
      : null;

  const defaultInvoiceMonth = (date: string) =>
    computeDefaultInvoiceMonth(
      date,
      state.isEditing ? null : firstOpenStatementMonth,
      closingDay,
    );
  const invoiceMonth =
    state.invoiceDate ||
    (state.paymentMode === "card" ? defaultInvoiceMonth(state.date) : "");

  function defaultPaymentSource(): string {
    if (lockedBank) return lockedBank.id;
    const stored = getStoredDefault(PAYMENT_SOURCE_KEY);
    const activeBanks = selectableBanks(banks);
    if (stored && activeBanks.some((b) => b.id === stored)) return stored;
    return activeBanks[0]?.id ?? "";
  }

  function openCreateForm(requestedMode: PaymentMode, isRefund: boolean) {
    const mode = lockedBank ? "bank" : lockedCard ? "card" : requestedMode;
    const date = getCreateFormDate(CASHFLOW_DATE_KEY, viewedMonth);
    const paymentSource = mode === "bank" ? defaultPaymentSource() : "";
    const creditCardId = mode === "card" ? (lockedCard?.id ?? "") : "";
    const storedCategoryId = getStoredDefault(CATEGORY_KEY);
    const categoryId =
      state.categoryId ||
      (storedCategoryId && categories.some((c) => c.id === storedCategoryId)
        ? storedCategoryId
        : (categories.find((c) => c.active)?.id ?? ""));
    dispatch({
      type: "SHOW_CREATE_FORM",
      payload: {
        mode,
        isRefund,
        date: isRefund ? notAfterToday(date) : date,
        paymentSource,
        creditCardId,
        categoryId,
      },
    });
  }

  const showCreateForm = (requestedMode: PaymentMode) =>
    openCreateForm(requestedMode, false);

  const showCreateRefundForm = () => openCreateForm("card", true);

  const showEditForm = (expense: ExpenseDto) =>
    dispatch({
      type: "SHOW_EDIT_FORM",
      payload: {
        expense,
        isRefund: lockedCard !== undefined && expense.value < 0,
        closingDay,
        offers,
      },
    });

  const cancelForm = () => dispatch({ type: "CANCEL_FORM" });

  function setField(field: ExpenseFormField, value: string) {
    dispatch({ type: "SET_FIELD", payload: { field, value } });
    if (field === "paymentSource" || field === "value") {
      const bankId = field === "paymentSource" ? value : state.paymentSource;
      const expenseValue = field === "value" ? value : state.value;
      if (state.roundUpAmountAuto) {
        dispatch({
          type: "SET_ROUND_UP_SUGGESTION",
          payload: {
            value: suggestRoundUpAmount(banks, bankId, expenseValue) ?? "",
          },
        });
      }
      if (field === "paymentSource" || state.cashbackAmountAuto) {
        dispatch({
          type: "SET_CASHBACK_SUGGESTION",
          payload: {
            value: suggestCashbackAmount(banks, bankId, expenseValue) ?? "",
          },
        });
      }
    }
    if (
      field === "date" &&
      state.paymentMode === "card" &&
      !state.invoiceMonthPinned
    ) {
      dispatch({
        type: "SET_INVOICE_DATE_DEFAULT",
        payload: { value: defaultInvoiceMonth(value) },
      });
    }
    const offerDateFollows =
      !state.offerEndDatePinned &&
      ((field === "hasOffer" && value === "true") ||
        (field === "date" && hasOffer));
    if (offerDateFollows) {
      dispatch({
        type: "SET_OFFER_END_DATE_DEFAULT",
        payload: {
          value: defaultOfferEndDate(
            field === "date" ? value : state.date,
            offers,
          ),
        },
      });
    }
  }

  function submit() {
    const errors: Partial<Record<ExpenseFormField, string>> = {};

    const requiresDescription = !state.isEditing || state.isRefund;
    if (!state.date.trim()) {
      errors.date = "Date is required.";
    } else if (state.isRefund) {
      const futureError = futureDateError(state.date);
      if (futureError) errors.date = futureError;
    }

    if (requiresDescription && !state.description.trim()) {
      errors.description = "Description is required.";
    }

    const value = state.isRefund
      ? positiveAmount(state.value)
      : parseValidatedNumber(state.value);
    if (value === null || value === 0) {
      errors.value = state.isRefund
        ? "Amount must be greater than zero."
        : "Value must be a non-zero number.";
    }

    const roundUpEligible =
      !state.isSettled &&
      state.paymentMode === "bank" &&
      roundsUp(banks, state.paymentSource);

    let roundUpAmount: number | null = null;
    if (roundUpEligible && state.roundUpAmount.trim() !== "") {
      roundUpAmount = parseRoundUpAmount(state.roundUpAmount);
      if (roundUpAmount === null) errors.roundUpAmount = ROUND_UP_RANGE_MESSAGE;
    }

    let cashbackAmount: number | null = null;
    if (
      showsCashbackField(state, banks) &&
      state.cashbackAmount.trim() !== ""
    ) {
      cashbackAmount = parseCashbackAmount(state.cashbackAmount, value ?? 0);
      if (cashbackAmount === null)
        errors.cashbackAmount = CASHBACK_RANGE_MESSAGE;
    }

    if (sendsOffer) {
      if (!state.offerEndDate) errors.offerEndDate = OFFER_END_REQUIRED_MESSAGE;
      else if (state.date && state.offerEndDate <= state.date)
        errors.offerEndDate = OFFER_ENDS_AFTER_PURCHASE_MESSAGE;
      if (offerMinimumError) errors.hasOffer = offerMinimumError;
    }

    const isMissingCard =
      !state.isSettled &&
      state.paymentMode === "card" &&
      state.creditCardId.trim() === "";
    if (Object.keys(errors).length > 0 || isMissingCard) {
      dispatch({
        type: "SAVE_ERROR",
        payload: {
          message: Object.values(errors)[0] ?? MISSING_CARD_MESSAGE,
          fields: errors,
        },
      });
      return;
    }

    // A settled expense's payment fields are frozen: send them back unchanged so only
    // the editable fields move; the server rejects any payment-field change until the
    // statement is unmarked paid. isSettled is always false while creating.
    const paymentFields = state.isSettled
      ? {
          paymentSourceBankId:
            state.paymentSource.trim() === "" ? null : state.paymentSource,
          creditCardId:
            state.creditCardId.trim() === "" ? null : state.creditCardId,
        }
      : {
          paymentSourceBankId:
            state.paymentMode === "bank"
              ? (lockedBank?.id ?? state.paymentSource)
              : null,
          creditCardId:
            state.paymentMode === "card" ? state.creditCardId : null,
        };

    dispatch({ type: "SAVE_START" });

    const payload = {
      date: state.date,
      description: state.description,
      value: state.isRefund ? -(value as number) : (value as number),
      categoryId: state.categoryId,
      ...paymentFields,
      invoiceDate: state.paymentMode === "card" ? `${invoiceMonth}-01` : null,
      roundUpAmount,
      cashbackAmount,
      countsAsTithe: state.countsAsTithe === "true",
      offerEndDate: sendsOffer ? state.offerEndDate : null,
    };

    const request =
      state.isEditing && state.editingId
        ? apiClient.updateExpense(state.editingId, payload)
        : apiClient.createExpense(payload);

    void request
      .then(() => {
        if (!state.isEditing) setStoredDefault(CASHFLOW_DATE_KEY, state.date);
        if (state.paymentMode === "bank" && !lockedBank) {
          setStoredDefault(PAYMENT_SOURCE_KEY, state.paymentSource);
        }
        setStoredDefault(CATEGORY_KEY, state.categoryId);
        dispatch({
          type:
            keepOpenAfterSave && !state.isEditing
              ? "SAVE_SUCCESS_KEEP_OPEN"
              : "SAVE_SUCCESS",
        });
        onSaved(state.isEditing, state.isRefund);
      })
      .catch((err: unknown) => {
        const record = state.isRefund ? "refund" : "expense";
        const fallback =
          lockedCard && !state.isRefund
            ? CHARGE_SAVE_FAILED_MESSAGE
            : state.isEditing
              ? `Failed to update ${record}.`
              : `Failed to create ${record}.`;
        dispatch({
          type: "SAVE_ERROR",
          payload: { message: getSaveErrorMessage(err, fallback), fields: {} },
        });
      });
  }

  return {
    isOpen: state.isOpen,
    isEditing: state.isEditing,
    editingId: state.editingId,
    date: state.date,
    description: state.description,
    value: state.value,
    categoryId: state.categoryId,
    paymentSource: state.paymentSource,
    creditCardId: state.creditCardId,
    creditCardName: state.creditCardName,
    invoiceDate: invoiceMonth,
    invoiceMonthMovedFrom: invoiceMonthMovedFrom(state),
    roundUpAmount: state.roundUpAmount,
    cashbackAmount: state.cashbackAmount,
    cashbackRate:
      state.paymentMode === "bank"
        ? cashbackRateOf(banks, state.paymentSource)
        : null,
    showsCashbackField: showsCashbackField(state, banks),
    countsAsTithe: state.countsAsTithe,
    offer: {
      isTicked: hasOffer,
      endDate: state.offerEndDate,
      showsCheckbox: showsOfferCheckbox,
      hint: offerHint,
      minimumError: offerMinimumError,
    },
    paymentMode: state.paymentMode,
    isRefund: state.isRefund,
    isSettled: state.isSettled,
    isSaving: state.isSaving,
    isDirty:
      state.isOpen &&
      hasChangedFields(state, state.openedValues, EDITABLE_FIELDS),
    saveError: state.saveError,
    saveErrorFields: state.saveErrorFields,
    showCreateForm,
    showCreateRefundForm,
    showEditForm,
    cancelForm,
    setField,
    submit,
  };
}
