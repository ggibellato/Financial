import type { AccountDetailDto, AccountDto, AccountGroupMemberDto } from '../api/types'

type RequiredAccountFields = Pick<AccountDto, 'id' | 'name'>

type RequiredAccountDetailFields = Pick<AccountDetailDto, 'id' | 'name'>

const BANK_CAPABILITIES = [
  'HasOpeningBalance',
  'ReceivesIncome',
  'HasCategories',
  'CanSendTransfers',
  'CanReceiveTransfers',
  'CanReconcile',
  'CanPayBills',
  'SupportsRoundUp',
]

export function account(fields: RequiredAccountFields & Partial<AccountDto>): AccountDto {
  return {
    templateName: 'Bank',
    currency: 'GBP',
    currencies: [fields.currency ?? 'GBP'],
    otherParticipant: null,
    isActive: true,
    hasRecords: false,
    openingBalance: 0,
    balanceStartDate: '2026-01-01',
    roundUpEnabled: false,
    cashbackEnabled: false,
    cashbackRatePercent: null,
    roundUpDestination: null,
    cashbackDestination: null,
    categoryId: null,
    savings: null,
    statementClosingDay: null,
    paymentDueDays: null,
    tracksZeroPercentOffers: false,
    tracksPendingCharges: false,
    hasPendingCharges: false,
    zeroPercentOfferMinimumPurchase: null,
    zeroPercentOfferMonths: null,
    hasZeroPercentOfferCharges: false,
    minimumPaymentPercentage: null,
    lowestMinimumPayment: null,
    hasRecordedCardPayments: false,
    zeroPercentOffersOwed: null,
    dueDate: null,
    replacesPage: null,
    capabilities: BANK_CAPABILITIES,
    ...fields,
  }
}

export function cardAccount(fields: RequiredAccountFields & Partial<AccountDto>): AccountDto {
  return account({
    templateName: 'CreditCard',
    openingBalance: null,
    balanceStartDate: null,
    roundUpEnabled: null,
    cashbackEnabled: null,
    cashbackRatePercent: null,
    roundUpDestination: null,
    cashbackDestination: null,
    capabilities: ['HasCategories', 'HasStatements', 'ReceivesPayments'],
    ...fields,
  })
}

export function potsAccount(fields: RequiredAccountFields & Partial<AccountDto>): AccountDto {
  return account({
    templateName: 'Pots',
    openingBalance: null,
    balanceStartDate: null,
    roundUpEnabled: null,
    cashbackEnabled: null,
    cashbackRatePercent: null,
    roundUpDestination: null,
    cashbackDestination: null,
    capabilities: ['HasPots', 'ReceivesIncomeSplit', 'CanWithdraw'],
    ...fields,
  })
}

export const SAVINGS_CAPABILITIES = [
  'HasOpeningBalance',
  'ReceivesIncome',
  'HasCategories',
  'CanSendTransfers',
  'CanReceiveTransfers',
  'CanReconcile',
  'EarnsInterest',
]

export function savingsAccount(fields: RequiredAccountFields & Partial<AccountDto>): AccountDto {
  return account({
    templateName: 'Savings',
    roundUpEnabled: null,
    cashbackEnabled: null,
    cashbackRatePercent: null,
    roundUpDestination: null,
    cashbackDestination: null,
    savings: {
      interestFrequency: 'Monthly',
      paymentDay: 5,
      isTaxFree: false,
      roundUpOnly: false,
      rates: [{ annualPercent: 4.5, effectiveFrom: '2026-09-01' }],
    },
    capabilities: SAVINGS_CAPABILITIES,
    ...fields,
  })
}

export function settlementAccount(fields: RequiredAccountFields & Partial<AccountDto>): AccountDto {
  return account({
    templateName: 'Settlement',
    currency: 'BRL',
    currencies: ['BRL', 'GBP'],
    otherParticipant: fields.name,
    openingBalance: null,
    balanceStartDate: null,
    roundUpEnabled: null,
    cashbackEnabled: null,
    cashbackRatePercent: null,
    roundUpDestination: null,
    cashbackDestination: null,
    capabilities: ['HasParticipants', 'MultiCurrency', 'CanSettle'],
    ...fields,
  })
}

export function accountDetail(fields: RequiredAccountDetailFields & Partial<AccountDetailDto>): AccountDetailDto {
  return {
    templateName: 'Bank',
    currency: 'GBP',
    isActive: true,
    year: 2026,
    month: 10,
    balance: 0,
    balanceIsOwed: false,
    hasStatements: false,
    tracksPartPayments: false,
    minimumPaymentPercentage: null,
    lowestMinimumPayment: null,
    totalOwed: null,
    statementAmountExcludingPending: null,
    totalOwedExcludingPending: null,
    firstOpenStatementMonth: null,
    viewedStatement: null,
    potLinkedOwed: null,
    allowedActions: [],
    disabledActions: {},
    currentBalances: [],
    hasPlannedEntries: false,
    otherParticipant: null,
    savings: null,
    roundUpDestination: null,
    cashbackDestination: null,
    ...fields,
  }
}

export function accountGroupMember(fields: Pick<AccountGroupMemberDto, 'accountId' | 'name' | 'templateName'> & Partial<AccountGroupMemberDto>): AccountGroupMemberDto {
  return {
    currency: 'GBP',
    isActive: true,
    balance: 0,
    currencyBalances: [{ currency: fields.currency ?? 'GBP', balance: fields.balance ?? 0 }],
    otherParticipant: null,
    roundUpTotal: null,
    cashbackTotal: null,
    statement: null,
    balanceIsOwed: false,
    totalOwed: null,
    nextStatement: null,
    potLinkedOwed: null,
    annualRatePercent: null,
    ...fields,
  }
}
