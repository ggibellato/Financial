import { useId, useState } from 'react'
import { Checkbox, Field, FieldContextProvider, InfoLabel, Input, makeStyles, Select, Switch, Text, tokens } from '@fluentui/react-components'
import type { LabelProps } from '@fluentui/react-components'
import type { AccountDto, AccountTemplateDto, AccountUpdateDto, CategoryDto } from '../api/types'
import EntityFormDialog from './EntityFormDialog'
import ReadOnlyInput from './ReadOnlyInput'
import SavingsTermsFields from './SavingsTermsFields'
import {
  hasSavingsErrors,
  initialSavingsValues,
  sameSavings,
  toSavingsTermsDto,
  validateSavings,
  type SavingsFormValues,
} from './savingsTermsForm'
import { hasChangedFields } from '../hooks/inlineFormSlice'
import { useDialogSubmit } from '../hooks/useDialogSubmit'
import { useDuplicateNameField } from '../hooks/useDuplicateNameField'
import { accountTemplateLabel } from '../utils/accountTemplateLabel'
import { inactiveMarked } from '../utils/selectableBanks'
import {
  cashbackDestinationAccounts,
  cashbackSwitchOffHint,
  destinationChoice,
  INVESTED_AUTOMATICALLY,
  NO_DESTINATION,
  roundUpDestinationAccounts,
  roundUpSourceNames,
  roundUpSwitchOffHint,
  toMoneyDestination,
} from '../utils/moneyDestination'
import { hasAtMostTwoDecimals, parseIntegerInRange, parseValidatedNumber, todayIsoDate } from '../utils/formatters'
import { PAID_BY_YOU } from '../utils/paidBy'
import NumberField from './NumberField'

const UNSET_START_DATE = '0001-01-01'
const NAME_MAX_LENGTH = 60
const OTHER_PARTICIPANT_MAX_LENGTH = 60
const LOCKED_HINT = "Can't change once the account has transactions."
const CURRENCIES_HINT = 'Tick at least one.'
const CATEGORY_REQUIRED = "Choose the category for this account's bank expenses."
const CATEGORY_INFO = "When money moves between a bank and this account, the bank's entry is recorded in this category."
const MAX_CASHBACK_RATE_PERCENT = 100
const MIN_CLOSING_DAY = 1
const MAX_CLOSING_DAY = 28
const MIN_DUE_DAYS = 1
const MAX_DUE_DAYS = 60
const CLOSING_DAY_MESSAGE = `Enter a day from ${MIN_CLOSING_DAY} to ${MAX_CLOSING_DAY}.`
const DUE_DAYS_MESSAGE = `Enter a number of days from ${MIN_DUE_DAYS} to ${MAX_DUE_DAYS}.`
const MAX_OFFER_MINIMUM_PURCHASE = 100_000
const MIN_OFFER_MONTHS = 1
const MAX_OFFER_MONTHS = 120
const DEFAULT_OFFER_MINIMUM_PURCHASE = '99.00'
const DEFAULT_OFFER_MONTHS = '4'
const OFFER_MINIMUM_PURCHASE_MESSAGE = 'Enter an amount from 0.00 to 100,000.00 with up to 2 decimal places.'
const OFFER_MONTHS_MESSAGE = `Enter a number of months from ${MIN_OFFER_MONTHS} to ${MAX_OFFER_MONTHS}.`
const MIN_MINIMUM_PAYMENT_PERCENTAGE = 0.01
const MAX_MINIMUM_PAYMENT_PERCENTAGE = 100
const MAX_LOWEST_MINIMUM_PAYMENT = 10_000
const DEFAULT_LOWEST_MINIMUM_PAYMENT = '5.00'
const MINIMUM_PAYMENT_PERCENTAGE_MESSAGE = 'Enter a percentage from 0.01 to 100 with up to 2 decimal places, or leave it empty.'
const LOWEST_MINIMUM_PAYMENT_MESSAGE = 'Enter an amount from 0.00 to 10,000.00 with up to 2 decimal places.'
const TRACKING_OFF_WITH_OFFERS_MESSAGE = 'This card has 0% offers or part payments. Remove them before turning tracking off.'
const PENDING_OFF_WITH_PENDING_CHARGES_MESSAGE = "Confirm this card's pending charges before turning pending charges off."

const useStyles = makeStyles({
  statementSection: {
    display: 'flex',
    flexDirection: 'column',
    gap: tokens.spacingVerticalXS,
    marginBlock: `${tokens.spacingVerticalXL} ${tokens.spacingVerticalM}`,
  },
  closingDayInput: { width: '12rem', maxWidth: '100%' },
  dueDaysInput: { width: '6rem' },
  offerRule: {
    display: 'flex',
    flexWrap: 'wrap',
    alignItems: 'baseline',
    columnGap: tokens.spacingHorizontalS,
    rowGap: tokens.spacingVerticalXS,
  },
  offerMinimumInput: { width: '8rem' },
  offerMonthsInput: { width: '5rem' },
  minimumPercentageInput: { width: '7rem' },
  minimumHint: { display: 'block', color: tokens.colorNeutralForeground3 },
})

type FieldName =
  | 'template'
  | 'name'
  | 'currency'
  | 'currencies'
  | 'otherParticipant'
  | 'category'
  | 'openingBalance'
  | 'balanceStartDate'
  | 'cashbackRate'
  | 'statementClosingDay'
  | 'paymentDueDays'
  | 'zeroPercentOfferMinimumPurchase'
  | 'zeroPercentOfferMonths'
  | 'minimumPaymentPercentage'
  | 'lowestMinimumPayment'

type FieldErrors = Partial<Record<FieldName, string>>

type FieldControl = HTMLInputElement & HTMLSelectElement

interface FormValues {
  templateName: string
  name: string
  currency: string
  currencies: readonly string[]
  otherParticipant: string
  categoryId: string
  openingBalance: string
  balanceStartDate: string
  roundUpEnabled: boolean
  cashbackEnabled: boolean
  cashbackRatePercent: string
  roundUpDestination: string
  cashbackDestination: string
  statementClosingDay: string
  paymentDueDays: string
  tracksZeroPercentOffers: boolean
  zeroPercentOfferMinimumPurchase: string
  zeroPercentOfferMonths: string
  minimumPaymentPercentage: string
  lowestMinimumPayment: string
  tracksPendingCharges: boolean
  savings: SavingsFormValues
  isActive: boolean
}

const FORM_FIELDS: readonly (keyof FormValues)[] = [
  'templateName',
  'name',
  'currency',
  'otherParticipant',
  'categoryId',
  'openingBalance',
  'balanceStartDate',
  'roundUpEnabled',
  'cashbackEnabled',
  'cashbackRatePercent',
  'roundUpDestination',
  'cashbackDestination',
  'statementClosingDay',
  'paymentDueDays',
  'tracksPendingCharges',
  'tracksZeroPercentOffers',
  'isActive',
]

interface AccountFormDialogProps {
  account: AccountDto | null
  templates: AccountTemplateDto[]
  categories: CategoryDto[]
  accounts: AccountDto[]
  onCancel: () => void
  onSubmit: (values: AccountUpdateDto) => Promise<unknown>
}

function initialValues(account: AccountDto | null, templates: AccountTemplateDto[]): FormValues {
  if (!account) {
    const template = templates[0]
    return {
      templateName: template?.name ?? '',
      name: '',
      currency: template?.currencies[0] ?? '',
      currencies: [],
      otherParticipant: '',
      categoryId: '',
      openingBalance: '0.00',
      balanceStartDate: todayIsoDate(),
      roundUpEnabled: false,
      cashbackEnabled: false,
      cashbackRatePercent: '',
      roundUpDestination: NO_DESTINATION,
      cashbackDestination: NO_DESTINATION,
      statementClosingDay: '',
      paymentDueDays: '',
      tracksZeroPercentOffers: false,
      zeroPercentOfferMinimumPurchase: '',
      zeroPercentOfferMonths: '',
      minimumPaymentPercentage: '',
      lowestMinimumPayment: '',
      tracksPendingCharges: false,
      savings: initialSavingsValues(null),
      isActive: true,
    }
  }
  return {
    templateName: account.templateName,
    name: account.name,
    currency: account.currency,
    currencies: account.currencies,
    otherParticipant: account.otherParticipant ?? '',
    categoryId: account.categoryId ?? '',
    openingBalance: account.openingBalance?.toFixed(2) ?? '0.00',
    balanceStartDate: !account.balanceStartDate || account.balanceStartDate === UNSET_START_DATE ? '' : account.balanceStartDate,
    roundUpEnabled: account.roundUpEnabled ?? false,
    cashbackEnabled: account.cashbackEnabled ?? false,
    cashbackRatePercent: account.cashbackRatePercent?.toFixed(2) ?? '',
    roundUpDestination: destinationChoice(account.roundUpDestination),
    cashbackDestination: destinationChoice(account.cashbackDestination),
    statementClosingDay: account.statementClosingDay?.toString() ?? '',
    paymentDueDays: account.paymentDueDays?.toString() ?? '',
    tracksZeroPercentOffers: account.tracksZeroPercentOffers,
    zeroPercentOfferMinimumPurchase: account.zeroPercentOfferMinimumPurchase?.toFixed(2) ?? '',
    zeroPercentOfferMonths: account.zeroPercentOfferMonths?.toString() ?? '',
    minimumPaymentPercentage: account.minimumPaymentPercentage?.toFixed(2) ?? '',
    lowestMinimumPayment:
      account.lowestMinimumPayment?.toFixed(2) ?? (account.tracksZeroPercentOffers ? DEFAULT_LOWEST_MINIMUM_PAYMENT : ''),
    tracksPendingCharges: account.tracksPendingCharges,
    savings: initialSavingsValues(account.savings),
    isActive: account.isActive,
  }
}

function validateAccountForm(
  values: FormValues,
  template: AccountTemplateDto | undefined,
  keepsUnsetStartDate: boolean,
): FieldErrors {
  const errors: FieldErrors = {}
  const name = values.name.trim()
  const openingBalance = Number(values.openingBalance)
  if (!template) errors.template = 'Choose a template.'
  if (name.length === 0) errors.name = 'Account name is required.'
  else if (name.length > NAME_MAX_LENGTH) errors.name = `Account name must be ${NAME_MAX_LENGTH} characters or fewer.`
  if (template?.capabilities.includes('MultiCurrency')) {
    if (values.currencies.length === 0) errors.currencies = 'Choose at least one currency.'
  } else if (!values.currency) errors.currency = 'Choose a currency.'
  if (template?.capabilities.includes('HasParticipants')) {
    const otherParticipant = values.otherParticipant.trim()
    if (otherParticipant.length === 0) errors.otherParticipant = "Enter the other participant's name."
    else if (otherParticipant.length > OTHER_PARTICIPANT_MAX_LENGTH)
      errors.otherParticipant = `The other participant's name must be ${OTHER_PARTICIPANT_MAX_LENGTH} characters or fewer.`
    else if (otherParticipant.toLowerCase() === PAID_BY_YOU.toLowerCase())
      errors.otherParticipant = `The other participant can't be called ${PAID_BY_YOU}.`
  }
  if (template?.capabilities.includes('HasOpeningBalance')) {
    if (values.openingBalance.trim().length === 0) errors.openingBalance = 'Opening balance is required.'
    else if (!Number.isFinite(openingBalance)) errors.openingBalance = 'Enter the opening balance as a number, for example 250.00.'
    else if (openingBalance < 0) errors.openingBalance = 'Opening balance cannot be negative.'
    if (values.balanceStartDate.length === 0 && !keepsUnsetStartDate) errors.balanceStartDate = 'Balance start date is required.'
    else if (values.balanceStartDate > todayIsoDate()) errors.balanceStartDate = "Balance start date can't be in the future."
  }
  if (template?.capabilities.includes('HasPots') && !values.categoryId) errors.category = CATEGORY_REQUIRED
  if (template?.capabilities.includes('SupportsCashback') && values.cashbackEnabled) {
    const cashbackRateError = cashbackRateMessage(values.cashbackRatePercent)
    if (cashbackRateError) errors.cashbackRate = cashbackRateError
  }
  if (template?.capabilities.includes('HasStatements') && values.statementClosingDay.trim()) {
    if (closingDayOf(values) === null) errors.statementClosingDay = CLOSING_DAY_MESSAGE
    if (values.paymentDueDays.trim() && dueDaysOf(values) === null) errors.paymentDueDays = DUE_DAYS_MESSAGE
  }
  if (template?.capabilities.includes('HasStatements') && values.tracksZeroPercentOffers) {
    if (offerMinimumPurchaseOf(values) === null) errors.zeroPercentOfferMinimumPurchase = OFFER_MINIMUM_PURCHASE_MESSAGE
    if (offerMonthsOf(values) === null) errors.zeroPercentOfferMonths = OFFER_MONTHS_MESSAGE
    if (minimumPaymentPercentageOf(values) === undefined) errors.minimumPaymentPercentage = MINIMUM_PAYMENT_PERCENTAGE_MESSAGE
    if (lowestMinimumPaymentOf(values) === undefined) errors.lowestMinimumPayment = LOWEST_MINIMUM_PAYMENT_MESSAGE
  }
  return errors
}

const closingDayOf = (values: FormValues) => parseIntegerInRange(values.statementClosingDay, MIN_CLOSING_DAY, MAX_CLOSING_DAY)

const dueDaysOf = (values: FormValues) => parseIntegerInRange(values.paymentDueDays, MIN_DUE_DAYS, MAX_DUE_DAYS)

const twoDecimalAmountOf = (text: string, min: number, max: number) =>
  hasAtMostTwoDecimals(text) ? parseValidatedNumber(text, { min, max }) : null

const offerMinimumPurchaseOf = (values: FormValues) =>
  twoDecimalAmountOf(values.zeroPercentOfferMinimumPurchase, 0, MAX_OFFER_MINIMUM_PURCHASE)

const offerMonthsOf = (values: FormValues) => parseIntegerInRange(values.zeroPercentOfferMonths, MIN_OFFER_MONTHS, MAX_OFFER_MONTHS)

const hasMinimumPaymentPercentage = (values: FormValues) => values.minimumPaymentPercentage.trim().length > 0

const minimumPaymentPercentageOf = (values: FormValues) =>
  hasMinimumPaymentPercentage(values)
    ? (twoDecimalAmountOf(values.minimumPaymentPercentage, MIN_MINIMUM_PAYMENT_PERCENTAGE, MAX_MINIMUM_PAYMENT_PERCENTAGE) ?? undefined)
    : null

const lowestMinimumPaymentOf = (values: FormValues) => {
  if (values.lowestMinimumPayment.trim()) return twoDecimalAmountOf(values.lowestMinimumPayment, 0, MAX_LOWEST_MINIMUM_PAYMENT) ?? undefined
  return hasMinimumPaymentPercentage(values) ? undefined : null
}

const OFFER_RULE_FIELDS: readonly (keyof FormValues)[] = [
  'zeroPercentOfferMinimumPurchase',
  'zeroPercentOfferMonths',
  'minimumPaymentPercentage',
  'lowestMinimumPayment',
]

function cashbackRateMessage(ratePercent: string): string | undefined {
  if (!ratePercent.trim()) return 'Enter the cashback rate.'
  const rate = parseValidatedNumber(ratePercent)
  if (rate === null) return 'Enter the rate as a number, for example 1.50.'
  if (rate <= 0 || rate > MAX_CASHBACK_RATE_PERCENT) return `Cashback rate must be more than 0% and at most ${MAX_CASHBACK_RATE_PERCENT}%.`
  if (!hasAtMostTwoDecimals(ratePercent)) return 'Cashback rate can have at most 2 decimal places.'
  return undefined
}

function categoryOptions(categories: CategoryDto[], keptId: string): CategoryDto[] {
  return categories
    .filter((category) => (category.isEffectivelyActive && !category.isInvestment) || category.id === keptId)
    .sort((a, b) => a.name.localeCompare(b.name))
}

export default function AccountFormDialog({ account, templates, categories, accounts, onCancel, onSubmit }: AccountFormDialogProps) {
  const isEditing = account !== null
  const isLocked = account?.hasRecords === true
  const [initial] = useState(() => initialValues(account, templates))
  const [values, setValues] = useState(initial)
  const [showValidation, setShowValidation] = useState(false)
  const [trackingOffRefused, setTrackingOffRefused] = useState(false)
  const [valuesWhenPendingOffRefused, setValuesWhenPendingOffRefused] = useState<FormValues | null>(null)
  const isPendingOffRefused = valuesWhenPendingOffRefused === values
  const { isSaving, error, failure, submit } = useDialogSubmit("The account couldn't be saved. Try again.")
  const currenciesLabelId = useId()
  const currenciesHintId = useId()
  const currenciesMessageId = useId()
  const statementHeadingId = useId()
  const offerMinimumMessageId = useId()
  const offerMonthsMessageId = useId()
  const minimumPercentageMessageId = useId()
  const lowestMinimumMessageId = useId()
  const minimumHintId = useId()
  const styles = useStyles()

  const template = templates.find((candidate) => candidate.name === values.templateName)
  const capabilities = template?.capabilities ?? []
  const hasOpeningBalance = capabilities.includes('HasOpeningBalance')
  const supportsRoundUp = capabilities.includes('SupportsRoundUp')
  const supportsCashback = capabilities.includes('SupportsCashback')
  const hasPots = capabilities.includes('HasPots')
  const isMultiCurrency = capabilities.includes('MultiCurrency')
  const hasParticipants = capabilities.includes('HasParticipants')
  const earnsInterest = capabilities.includes('EarnsInterest')
  const hasStatements = capabilities.includes('HasStatements')
  const hasClosingDay = hasStatements && values.statementClosingDay.trim().length > 0
  const tracksZeroPercentOffers = hasStatements && values.tracksZeroPercentOffers
  const otherAccounts = accounts.filter((candidate) => candidate.id !== account?.id)
  const roundUpTargets = roundUpDestinationAccounts(otherAccounts, values.roundUpDestination)
  const cashbackTargets = cashbackDestinationAccounts(otherAccounts, values.cashbackDestination)
  const isDirty =
    hasChangedFields(values, initial, FORM_FIELDS) ||
    values.currencies.join() !== initial.currencies.join() ||
    (earnsInterest && !sameSavings(values.savings, initial.savings)) ||
    (tracksZeroPercentOffers && hasChangedFields(values, initial, OFFER_RULE_FIELDS))
  const selectableCategories = categoryOptions(categories, initial.categoryId)
  const currencies = template?.currencies ?? [values.currency]
  const isCurrencyFixed = isLocked || currencies.length <= 1
  const keepsUnsetStartDate = isEditing && account.balanceStartDate === UNSET_START_DATE
  const trimmedName = values.name.trim()
  const { nameRef, nameError, summaryError } = useDuplicateNameField<FieldControl>(failure, error, trimmedName)
  const errors = validateAccountForm(values, template, keepsUnsetStartDate)
  const savingsErrors = earnsInterest ? validateSavings(values.savings) : null
  const savingsInvalid = savingsErrors !== null && hasSavingsErrors(savingsErrors)

  const fieldMessage = (field: FieldName) => {
    if (field === 'name' && nameError) return nameError
    return showValidation ? errors[field] : undefined
  }

  const fieldState = (field: FieldName) => (fieldMessage(field) ? 'error' : 'none')
  const offerMinimumMessage = fieldMessage('zeroPercentOfferMinimumPurchase')
  const offerMonthsMessage = fieldMessage('zeroPercentOfferMonths')
  const minimumPercentageMessage = fieldMessage('minimumPaymentPercentage')
  const lowestMinimumMessage = fieldMessage('lowestMinimumPayment')

  const setField = <K extends keyof FormValues>(field: K, value: FormValues[K]) =>
    setValues((current) => ({ ...current, [field]: value }))

  const changeTemplate = (templateName: string) => {
    const next = templates.find((candidate) => candidate.name === templateName)
    setValues((current) => ({
      ...current,
      templateName,
      currency: next?.currencies.includes(current.currency) ? current.currency : (next?.currencies[0] ?? ''),
      currencies: next?.capabilities.includes('MultiCurrency')
        ? current.currencies.filter((currency) => next.currencies.includes(currency))
        : initial.currencies,
      otherParticipant: next?.capabilities.includes('HasParticipants') ? current.otherParticipant : initial.otherParticipant,
    }))
  }

  const changeCashbackEnabled = (cashbackEnabled: boolean) =>
    setValues((current) => ({ ...current, cashbackEnabled, cashbackRatePercent: cashbackEnabled ? current.cashbackRatePercent : '' }))

  const changeTracksZeroPercentOffers = (tracks: boolean) => {
    if (!tracks && (account?.hasZeroPercentOfferCharges || account?.hasRecordedCardPayments)) {
      setTrackingOffRefused(true)
      return
    }
    const orDefault = (value: string, fallback: string) => (tracks && !value.trim() ? fallback : value)
    setValues((current) => ({
      ...current,
      tracksZeroPercentOffers: tracks,
      zeroPercentOfferMinimumPurchase: orDefault(current.zeroPercentOfferMinimumPurchase, DEFAULT_OFFER_MINIMUM_PURCHASE),
      zeroPercentOfferMonths: orDefault(current.zeroPercentOfferMonths, DEFAULT_OFFER_MONTHS),
      lowestMinimumPayment:
        hasMinimumPaymentPercentage(current) ? current.lowestMinimumPayment : orDefault(current.lowestMinimumPayment, DEFAULT_LOWEST_MINIMUM_PAYMENT),
    }))
  }

  const changeTracksPendingCharges = (tracks: boolean) => {
    if (!tracks && account?.hasPendingCharges) setValuesWhenPendingOffRefused(values)
    else setField('tracksPendingCharges', tracks)
  }

  const toggleCurrency = (currency: string, ticked: boolean) =>
    setValues((current) => ({
      ...current,
      currencies: currencies.filter((candidate) => (candidate === currency ? ticked : current.currencies.includes(candidate))),
    }))

  const toRequest = (): AccountUpdateDto => ({
    templateName: values.templateName,
    name: trimmedName,
    currency: isMultiCurrency ? values.currencies[0] : values.currency,
    currencies: isMultiCurrency ? [...values.currencies] : null,
    otherParticipant: hasParticipants ? values.otherParticipant.trim() : null,
    categoryId: hasPots ? values.categoryId : null,
    openingBalance: hasOpeningBalance ? Number(values.openingBalance) : null,
    balanceStartDate: hasOpeningBalance ? values.balanceStartDate || UNSET_START_DATE : null,
    roundUpEnabled: supportsRoundUp ? values.roundUpEnabled : null,
    cashbackEnabled: supportsCashback ? values.cashbackEnabled : null,
    cashbackRatePercent: supportsCashback && values.cashbackEnabled ? Number(values.cashbackRatePercent) : null,
    roundUpDestination: supportsRoundUp ? toMoneyDestination(values.roundUpEnabled ? values.roundUpDestination : NO_DESTINATION) : null,
    cashbackDestination: supportsCashback ? toMoneyDestination(values.cashbackEnabled ? values.cashbackDestination : NO_DESTINATION) : null,
    savings: earnsInterest ? toSavingsTermsDto(values.savings) : null,
    statementClosingDay: hasClosingDay ? closingDayOf(values) : null,
    paymentDueDays: hasClosingDay ? dueDaysOf(values) : null,
    tracksZeroPercentOffers,
    zeroPercentOfferMinimumPurchase: tracksZeroPercentOffers ? offerMinimumPurchaseOf(values) : null,
    zeroPercentOfferMonths: tracksZeroPercentOffers ? offerMonthsOf(values) : null,
    minimumPaymentPercentage: tracksZeroPercentOffers ? (minimumPaymentPercentageOf(values) ?? null) : null,
    lowestMinimumPayment: tracksZeroPercentOffers ? (lowestMinimumPaymentOf(values) ?? null) : null,
    tracksPendingCharges: hasStatements && values.tracksPendingCharges,
    isActive: values.isActive,
  })

  const handleSave = () => {
    setShowValidation(true)
    if (Object.keys(errors).length > 0 || savingsInvalid) return
    void submit(() => onSubmit(toRequest()))
  }

  const hasCategoryChoices = selectableCategories.length > 0
  const categoryHint = !hasCategoryChoices
    ? 'Add a category in Admin → CashFlow → Categories first.'
    : isEditing
      ? 'Changing it applies to later deposits and withdrawals; past ones keep their category.'
      : undefined

  const templateLabel = accountTemplateLabel(values.templateName)
  const currencyHint = isLocked ? LOCKED_HINT : isCurrencyFixed ? `${templateLabel} accounts use ${values.currency}.` : undefined

  return (
    <EntityFormDialog
      title={isEditing ? 'Edit account' : 'New account'}
      saveLabel={isEditing ? 'Save' : 'Add account'}
      error={summaryError}
      isSaving={isSaving}
      isDirty={isDirty}
      onSave={handleSave}
      onCancel={onCancel}
    >
      <Field
        label="Template"
        required={!isLocked}
        hint={isLocked ? LOCKED_HINT : undefined}
        validationState={fieldState('template')}
        validationMessage={fieldMessage('template')}
      >
        {isLocked ? (
          <ReadOnlyInput value={templateLabel} />
        ) : (
          <Select value={values.templateName} onChange={(_, data) => changeTemplate(data.value)}>
            {templates.map((candidate) => (
              <option key={candidate.name} value={candidate.name}>
                {accountTemplateLabel(candidate.name)}
              </option>
            ))}
          </Select>
        )}
      </Field>

      <Field label="Name" required validationState={fieldState('name')} validationMessage={fieldMessage('name')}>
        <Input ref={nameRef} value={values.name} onChange={(_, data) => setField('name', data.value)} />
      </Field>

      {isMultiCurrency ? (
        <Field
          label={{ children: 'Currencies', id: currenciesLabelId, htmlFor: undefined }}
          required={!isLocked}
          hint={isLocked ? LOCKED_HINT : { children: CURRENCIES_HINT, id: currenciesHintId }}
          validationState={fieldState('currencies')}
          validationMessage={fieldMessage('currencies') && { children: fieldMessage('currencies'), id: currenciesMessageId }}
        >
          {isLocked ? (
            <ReadOnlyInput value={values.currencies.join(', ')} aria-labelledby={currenciesLabelId} />
          ) : (
            <FieldContextProvider value={undefined}>
              <div
                role="group"
                aria-labelledby={currenciesLabelId}
                aria-describedby={fieldMessage('currencies') ? `${currenciesMessageId} ${currenciesHintId}` : currenciesHintId}
              >
                {currencies.map((currency, index) => (
                  <Checkbox
                    key={currency}
                    aria-invalid={index === 0 && fieldMessage('currencies') ? true : undefined}
                    aria-describedby={index === 0 && fieldMessage('currencies') ? currenciesMessageId : undefined}
                    label={currency}
                    checked={values.currencies.includes(currency)}
                    onChange={(_, data) => toggleCurrency(currency, data.checked === true)}
                  />
                ))}
              </div>
            </FieldContextProvider>
          )}
        </Field>
      ) : (
        <Field
          label="Currency"
          required={!isCurrencyFixed}
          hint={currencyHint}
          validationState={fieldState('currency')}
          validationMessage={fieldMessage('currency')}
        >
          {isCurrencyFixed ? (
            <ReadOnlyInput value={values.currency} />
          ) : (
            <Select value={values.currency} onChange={(_, data) => setField('currency', data.value)}>
              {currencies.map((currency) => (
                <option key={currency} value={currency}>
                  {currency}
                </option>
              ))}
            </Select>
          )}
        </Field>
      )}

      {hasParticipants && (
        <Field
          label="Other participant"
          required
          hint="The person you settle with, for example Mãe."
          validationState={fieldState('otherParticipant')}
          validationMessage={fieldMessage('otherParticipant')}
        >
          <Input
            value={values.otherParticipant}
            onChange={(_, data) => setField('otherParticipant', data.value)}
          />
        </Field>
      )}

      {hasPots && (
        <Field
          label={{
            children: (_: unknown, props: LabelProps) => (
              <InfoLabel {...props} info={CATEGORY_INFO}>
                Bank expense category
              </InfoLabel>
            ),
          }}
          required
          hint={categoryHint}
          validationState={fieldState('category')}
          validationMessage={fieldMessage('category')}
        >
          <Select
            value={values.categoryId}
            disabled={!hasCategoryChoices}
            onChange={(_, data) => setField('categoryId', data.value)}
          >
            <option value="">{hasCategoryChoices ? 'Select a category' : 'No active categories'}</option>
            {selectableCategories.map((category) => (
              <option key={category.id} value={category.id}>
                {category.isEffectivelyActive ? category.name : `${category.name} (inactive)`}
              </option>
            ))}
          </Select>
        </Field>
      )}

      {hasOpeningBalance && (
        <>
          <NumberField
            label={`Opening balance (${values.currency})`}
            required
            hint={isLocked ? "Changing it changes this account's past balances." : undefined}
            validationState={fieldState('openingBalance')}
            validationMessage={fieldMessage('openingBalance')}
            value={values.openingBalance}
            onValueChange={(value) => setField('openingBalance', value)}
          />

          <Field
            label="Balance start date"
            required={!keepsUnsetStartDate}
            hint={keepsUnsetStartDate ? 'Not set. Leave it empty to keep it that way.' : undefined}
            validationState={fieldState('balanceStartDate')}
            validationMessage={fieldMessage('balanceStartDate')}
          >
            <Input
              type="date"
              max={todayIsoDate()}
              value={values.balanceStartDate}
              onChange={(_, data) => setField('balanceStartDate', data.value)}
            />
          </Field>
        </>
      )}

      {earnsInterest && (
        <SavingsTermsFields
          values={values.savings}
          errors={showValidation ? savingsErrors : null}
          roundUpSources={roundUpSourceNames(accounts, account?.id)}
          onChange={(savings) => setField('savings', savings)}
        />
      )}

      {supportsRoundUp && (
        <Field label="Round-up" hint={values.roundUpEnabled ? undefined : roundUpSwitchOffHint(values.roundUpDestination, accounts)}>
          <Switch checked={values.roundUpEnabled} onChange={(_, data) => setField('roundUpEnabled', data.checked)} />
        </Field>
      )}

      {supportsRoundUp && values.roundUpEnabled && (
        <DestinationField
          label="Round-ups go to"
          emptyHint="Add a savings account set to Round-up only to send round-ups there."
          value={values.roundUpDestination}
          targets={roundUpTargets}
          onChange={(value) => setField('roundUpDestination', value)}
        />
      )}

      {supportsCashback && (
        <Field label="Cashback" hint={values.cashbackEnabled ? undefined : cashbackSwitchOffHint(values.cashbackDestination, accounts)}>
          <Switch checked={values.cashbackEnabled} onChange={(_, data) => changeCashbackEnabled(data.checked)} />
        </Field>
      )}

      {supportsCashback && values.cashbackEnabled && (
        <Field
          label="Cashback rate (%)"
          required
          hint="Suggests the cashback on each expense paid from this bank."
          validationState={fieldState('cashbackRate')}
          validationMessage={fieldMessage('cashbackRate')}
        >
          <Input
            type="number"
            min={0}
            max={MAX_CASHBACK_RATE_PERCENT}
            step="0.01"
            inputMode="decimal"
            value={values.cashbackRatePercent}
            onChange={(_, data) => setField('cashbackRatePercent', data.value)}
          />
        </Field>
      )}

      {supportsCashback && values.cashbackEnabled && (
        <DestinationField
          label="Cashback goes to"
          emptyHint="Add a savings account that isn't Round-up only to send cashback there."
          value={values.cashbackDestination}
          targets={cashbackTargets}
          onChange={(value) => setField('cashbackDestination', value)}
        />
      )}

      {hasStatements && (
        <div role="group" aria-labelledby={statementHeadingId} className={styles.statementSection}>
          <Text as="h3" id={statementHeadingId} weight="semibold" size={400}>
            Statement
          </Text>
          <Field
            label="Statement closes on day"
            hint="Leave empty for the last day of the month. Charges after this day go on the next statement."
            validationState={fieldState('statementClosingDay')}
            validationMessage={fieldMessage('statementClosingDay')}
          >
            <Input
              className={styles.closingDayInput}
              inputMode="numeric"
              placeholder="Last day of the month"
              value={values.statementClosingDay}
              onChange={(_, data) => setField('statementClosingDay', data.value)}
            />
          </Field>
          {hasClosingDay && (
            <Field
              label="Payment due days after closing"
              hint="Leave empty to type each statement's due date."
              validationState={fieldState('paymentDueDays')}
              validationMessage={fieldMessage('paymentDueDays')}
            >
              <Input
                className={styles.dueDaysInput}
                inputMode="numeric"
                value={values.paymentDueDays}
                onChange={(_, data) => setField('paymentDueDays', data.value)}
              />
            </Field>
          )}
          <Field
            label="Track pending charges"
            hint="Lets you mark a charge as pending until you have checked it with the card provider."
            validationState={isPendingOffRefused ? 'error' : 'none'}
            validationMessage={isPendingOffRefused ? PENDING_OFF_WITH_PENDING_CHARGES_MESSAGE : undefined}
          >
            <Switch
              aria-invalid={false}
              checked={values.tracksPendingCharges}
              onChange={(_, data) => changeTracksPendingCharges(data.checked)}
            />
          </Field>
          <Field
            label="Track 0% offers and part payments"
            validationState={trackingOffRefused ? 'error' : 'none'}
            validationMessage={trackingOffRefused ? TRACKING_OFF_WITH_OFFERS_MESSAGE : undefined}
          >
            <Switch
              aria-invalid={false}
              checked={values.tracksZeroPercentOffers}
              onChange={(_, data) => changeTracksZeroPercentOffers(data.checked)}
            />
          </Field>
          {values.tracksZeroPercentOffers && (
            <div role="group" aria-label="0% offer rule">
              <div className={styles.offerRule}>
                <Text>0% offers: purchases of at least</Text>
                <NumberField
                  required
                  showsInvalidNumberMessage={false}
                  className={styles.offerMinimumInput}
                  aria-label={`Purchases of at least (${values.currency}), minimum purchase for a 0% offer`}
                  contentBefore={values.currency}
                  aria-describedby={offerMinimumMessage ? offerMinimumMessageId : undefined}
                  validationState={fieldState('zeroPercentOfferMinimumPurchase')}
                  value={values.zeroPercentOfferMinimumPurchase}
                  onValueChange={(value) => setField('zeroPercentOfferMinimumPurchase', value)}
                />
                <Text>for</Text>
                <Field required validationState={fieldState('zeroPercentOfferMonths')}>
                  <Input
                    className={styles.offerMonthsInput}
                    aria-label="0% offer length in months"
                    aria-describedby={offerMonthsMessage ? offerMonthsMessageId : undefined}
                    inputMode="numeric"
                    value={values.zeroPercentOfferMonths}
                    onChange={(_, data) => setField('zeroPercentOfferMonths', data.value)}
                  />
                </Field>
                <Text>months</Text>
              </div>
              {offerMinimumMessage && (
                <Field validationState="error" validationMessage={{ children: offerMinimumMessage, id: offerMinimumMessageId }} />
              )}
              {offerMonthsMessage && (
                <Field validationState="error" validationMessage={{ children: offerMonthsMessage, id: offerMonthsMessageId }} />
              )}
            </div>
          )}
          {values.tracksZeroPercentOffers && (
            <div role="group" aria-label="Minimum payment rule">
              <div className={styles.offerRule}>
                <Text>Minimum payment:</Text>
                <Field validationState={fieldState('minimumPaymentPercentage')}>
                  <Input
                    className={styles.minimumPercentageInput}
                    aria-label="Minimum payment percentage of the statement balance"
                    aria-describedby={[minimumPercentageMessage && minimumPercentageMessageId, minimumHintId].filter(Boolean).join(' ')}
                    placeholder="Unknown"
                    contentAfter="%"
                    inputMode="decimal"
                    value={values.minimumPaymentPercentage}
                    onChange={(_, data) => setField('minimumPaymentPercentage', data.value)}
                  />
                </Field>
                <Text>of the statement balance, at least</Text>
                <NumberField
                  required={hasMinimumPaymentPercentage(values)}
                  showsInvalidNumberMessage={false}
                  className={styles.offerMinimumInput}
                  aria-label={`At least (${values.currency}), lowest minimum payment`}
                  contentBefore={values.currency}
                  aria-describedby={lowestMinimumMessage ? lowestMinimumMessageId : undefined}
                  validationState={fieldState('lowestMinimumPayment')}
                  value={values.lowestMinimumPayment}
                  onValueChange={(value) => setField('lowestMinimumPayment', value)}
                />
              </div>
              <Text id={minimumHintId} size={200} className={styles.minimumHint}>
                Leave the percentage empty if the provider doesn't state one; the amount is needed when a percentage is set.
              </Text>
              {minimumPercentageMessage && (
                <Field validationState="error" validationMessage={{ children: minimumPercentageMessage, id: minimumPercentageMessageId }} />
              )}
              {lowestMinimumMessage && (
                <Field validationState="error" validationMessage={{ children: lowestMinimumMessage, id: lowestMinimumMessageId }} />
              )}
            </div>
          )}
        </div>
      )}

      {isEditing && (
        <Field label="Active">
          <Switch checked={values.isActive} onChange={(_, data) => setField('isActive', data.checked)} />
        </Field>
      )}
    </EntityFormDialog>
  )
}

interface DestinationFieldProps {
  label: string
  emptyHint: string
  value: string
  targets: readonly AccountDto[]
  onChange: (value: string) => void
}

function DestinationField({ label, emptyHint, value, targets, onChange }: DestinationFieldProps) {
  return (
    <Field label={label} hint={targets.length === 0 ? emptyHint : undefined}>
      <Select value={value} onChange={(_, data) => onChange(data.value)}>
        <option value={NO_DESTINATION}>Not tracked</option>
        <option value={INVESTED_AUTOMATICALLY}>Invested automatically</option>
        {targets.map((target) => (
          <option key={target.id} value={target.id}>
            {inactiveMarked(target)}
          </option>
        ))}
      </Select>
    </Field>
  )
}
