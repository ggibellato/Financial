import { render, screen, waitFor, within } from './renderWithFluent'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { expect, vi } from 'vitest'
import type { FinancialApiClient } from '../api/financialApiClient'
import type { AccountDetailDto, AccountDto, AccountStatementDto, AccountTransactionDto, CategoryDto, IncomeSourceDto, PayableStatementDto, PotOperationDto, PotsSummaryDto, RecurringBillDto, ReserveMovementDto } from '../api/types'
import { WithAppToaster } from './withAppToaster'
import { BrowserBackButton, LocationText } from './routerProbes'
import { pinDate } from '../test-utils/pinDate'
import AccountScreenPage from '../pages/AccountScreenPage'
import { accountTransactionRow } from './accountTransactionRow'
import { transactionPage } from './transactionPage'
import { cardBreakdown } from './cardBreakdown'
import { recurringBill } from './recurringBill'
import { account, accountDetail, cardAccount, potsAccount } from './account'
import { UNTRACKED_STATEMENT_FIGURES } from './statement'
import { category } from './category'

const {
  getAccountsMock,
  getAccountMock,
  getAccountTransactionsMock,
  searchAccountTransactionsMock,
  getCategoriesMock,
  getIncomeSourcesMock,
  createExpenseMock,
  createIncomeMock,
  updateExpenseMock,
  deleteExpenseMock,
  deleteIncomeMock,
  getTransferDestinationsMock,
  getTransferSourcesMock,
  createAccountTransferMock,
  updateAccountTransferMock,
  deleteAccountTransferMock,
  createCardCreditRefundMock,
  createCardPaymentMock,
  deleteCardCreditRefundMock,
  getCardsInCreditMock,
  createBalanceAdjustmentMock,
  deleteBalanceAdjustmentMock,
  getMensaisBillsMock,
  markMensaisBillPaidMock,
  getAccountStatementsMock,
  getCardBreakdownMock,
  setStatementDueDateMock,
  markCardStatementPaidMock,
  unmarkCardStatementPaidMock,
  confirmExpenseMock,
  getRefundApplicationMock,
  applyRefundMock,
  moveChargeToStatementMock,
  getPayableStatementsMock,
  getPotsMock,
  updatePotsMock,
  updateReserveMovementMock,
  deleteReserveMovementMock,
  createPotDepositMock,
  createPotWithdrawalMock,
  updatePotWithdrawalMock,
  getPotOperationMock,
  deletePotOperationMock,
  getIncomesByMonthMock,
  createSettlementEntryMock,
  updateSettlementEntryMock,
  settleAccountMock,
  createExternalPaymentMock,
  updateExternalPaymentMock,
  deleteExternalPaymentMock,
} = vi.hoisted(() => ({
  createSettlementEntryMock: vi.fn<FinancialApiClient['createSettlementEntry']>(),
  updateSettlementEntryMock: vi.fn<FinancialApiClient['updateSettlementEntry']>(),
  settleAccountMock: vi.fn<FinancialApiClient['settleAccount']>(),
  createExternalPaymentMock: vi.fn<FinancialApiClient['createExternalPayment']>(),
  updateExternalPaymentMock: vi.fn<FinancialApiClient['updateExternalPayment']>(),
  deleteExternalPaymentMock: vi.fn<FinancialApiClient['deleteExternalPayment']>(),
  getAccountsMock: vi.fn<FinancialApiClient['getAccounts']>(),
  getAccountMock: vi.fn<FinancialApiClient['getAccount']>(),
  getAccountTransactionsMock: vi.fn<FinancialApiClient['getAccountTransactions']>(),
  searchAccountTransactionsMock: vi.fn<FinancialApiClient['searchAccountTransactions']>(),
  getCategoriesMock: vi.fn<FinancialApiClient['getCategories']>(),
  getIncomeSourcesMock: vi.fn<FinancialApiClient['getIncomeSources']>(),
  createExpenseMock: vi.fn<FinancialApiClient['createExpense']>(),
  createIncomeMock: vi.fn<FinancialApiClient['createIncome']>(),
  updateExpenseMock: vi.fn<FinancialApiClient['updateExpense']>(),
  deleteExpenseMock: vi.fn<FinancialApiClient['deleteExpense']>(),
  deleteIncomeMock: vi.fn<FinancialApiClient['deleteIncome']>(),
  getTransferDestinationsMock: vi.fn<FinancialApiClient['getTransferDestinations']>(),
  getTransferSourcesMock: vi.fn<FinancialApiClient['getTransferSources']>(),
  createAccountTransferMock: vi.fn<FinancialApiClient['createAccountTransfer']>(),
  updateAccountTransferMock: vi.fn<FinancialApiClient['updateAccountTransfer']>(),
  deleteAccountTransferMock: vi.fn<FinancialApiClient['deleteAccountTransfer']>(),
  createCardPaymentMock: vi.fn<FinancialApiClient['createCardPayment']>(),
  createCardCreditRefundMock: vi.fn<FinancialApiClient['createCardCreditRefund']>(),
  deleteCardCreditRefundMock: vi.fn<FinancialApiClient['deleteCardCreditRefund']>(),
  getCardsInCreditMock: vi.fn<FinancialApiClient['getCardsInCredit']>(),
  createBalanceAdjustmentMock: vi.fn<FinancialApiClient['createBalanceAdjustment']>(),
  deleteBalanceAdjustmentMock: vi.fn<FinancialApiClient['deleteBalanceAdjustment']>(),
  getMensaisBillsMock: vi.fn<FinancialApiClient['getMensaisBills']>(),
  markMensaisBillPaidMock: vi.fn<FinancialApiClient['markMensaisBillPaid']>(),
  getCardBreakdownMock: vi.fn<FinancialApiClient['getCardBreakdown']>(),
  getAccountStatementsMock: vi.fn<FinancialApiClient['getAccountStatements']>(),
  setStatementDueDateMock: vi.fn<FinancialApiClient['setStatementDueDate']>(),
  markCardStatementPaidMock: vi.fn<FinancialApiClient['markCardStatementPaid']>(),
  unmarkCardStatementPaidMock: vi.fn<FinancialApiClient['unmarkCardStatementPaid']>(),
  confirmExpenseMock: vi.fn<FinancialApiClient['confirmExpense']>(),
  getRefundApplicationMock: vi.fn<FinancialApiClient['getRefundApplication']>(),
  applyRefundMock: vi.fn<FinancialApiClient['applyRefund']>(),
  moveChargeToStatementMock: vi.fn<FinancialApiClient['moveChargeToStatement']>(),
  getPayableStatementsMock: vi.fn<FinancialApiClient['getPayableStatements']>(),
  getPotsMock: vi.fn<FinancialApiClient['getPots']>(),
  updatePotsMock: vi.fn<FinancialApiClient['updatePots']>(),
  updateReserveMovementMock: vi.fn<FinancialApiClient['updateReserveMovement']>(),
  deleteReserveMovementMock: vi.fn<FinancialApiClient['deleteReserveMovement']>(),
  createPotDepositMock: vi.fn<FinancialApiClient['createPotDeposit']>(),
  createPotWithdrawalMock: vi.fn<FinancialApiClient['createPotWithdrawal']>(),
  updatePotWithdrawalMock: vi.fn<FinancialApiClient['updatePotWithdrawal']>(),
  getPotOperationMock: vi.fn<FinancialApiClient['getPotOperation']>(),
  deletePotOperationMock: vi.fn<FinancialApiClient['deletePotOperation']>(),
  getIncomesByMonthMock: vi.fn<FinancialApiClient['getIncomesByMonth']>(),
}))

vi.mock('../api/financialApiClient', () => ({
  apiClient: {
    createSettlementEntry: createSettlementEntryMock,
    updateSettlementEntry: updateSettlementEntryMock,
    settleAccount: settleAccountMock,
    createExternalPayment: createExternalPaymentMock,
    updateExternalPayment: updateExternalPaymentMock,
    deleteExternalPayment: deleteExternalPaymentMock,
    getAccounts: getAccountsMock,
    getAccount: getAccountMock,
    getAccountTransactions: getAccountTransactionsMock,
    searchAccountTransactions: searchAccountTransactionsMock,
    getCategories: getCategoriesMock,
    getIncomeSources: getIncomeSourcesMock,
    createExpense: createExpenseMock,
    createIncome: createIncomeMock,
    updateExpense: updateExpenseMock,
    deleteExpense: deleteExpenseMock,
    deleteIncome: deleteIncomeMock,
    getTransferDestinations: getTransferDestinationsMock,
    getTransferSources: getTransferSourcesMock,
    createAccountTransfer: createAccountTransferMock,
    updateAccountTransfer: updateAccountTransferMock,
    deleteAccountTransfer: deleteAccountTransferMock,
    createCardCreditRefund: createCardCreditRefundMock,
    createCardPayment: createCardPaymentMock,
    deleteCardCreditRefund: deleteCardCreditRefundMock,
    getCardsInCredit: getCardsInCreditMock,
    createBalanceAdjustment: createBalanceAdjustmentMock,
    deleteBalanceAdjustment: deleteBalanceAdjustmentMock,
    getMensaisBills: getMensaisBillsMock,
    markMensaisBillPaid: markMensaisBillPaidMock,
    getAccountStatements: getAccountStatementsMock,
    getCardBreakdown: getCardBreakdownMock,
    setStatementDueDate: setStatementDueDateMock,
    markCardStatementPaid: markCardStatementPaidMock,
    unmarkCardStatementPaid: unmarkCardStatementPaidMock,
    confirmExpense: confirmExpenseMock,
    getRefundApplication: getRefundApplicationMock,
    applyRefund: applyRefundMock,
    moveChargeToStatement: moveChargeToStatementMock,
    getPayableStatements: getPayableStatementsMock,
    getPots: getPotsMock,
    updatePots: updatePotsMock,
    updateReserveMovement: updateReserveMovementMock,
    deleteReserveMovement: deleteReserveMovementMock,
    createPotDeposit: createPotDepositMock,
    createPotWithdrawal: createPotWithdrawalMock,
    updatePotWithdrawal: updatePotWithdrawalMock,
    getPotOperation: getPotOperationMock,
    deletePotOperation: deletePotOperationMock,
    getIncomesByMonth: getIncomesByMonthMock,
  } as Partial<FinancialApiClient>,
}))

export const BARCLAYS_ID = '8f3b1c1a-2e3a-4b1a-9a7f-100000000001'
export const AMEX_ID = '8f3b1c1a-2e3a-4b1a-9a7f-500000000001'
export const CHASE_ID = '8f3b1c1a-2e3a-4b1a-9a7f-100000000002'
export const WISE_EUR_ID = '8f3b1c1a-2e3a-4b1a-9a7f-100000000004'

export const ACCOUNTS: AccountDto[] = [
  account({ id: BARCLAYS_ID, name: 'Barclays', roundUpEnabled: true }),
  account({ id: CHASE_ID, name: 'Chase' }),
  cardAccount({ id: AMEX_ID, name: 'BA Amex' }),
]

export function detailFor(id: string, year: number, month: number): AccountDetailDto {
  const account = ACCOUNTS.find((candidate) => candidate.id === id)!
  const isCard = id === AMEX_ID
  return accountDetail({ ...account, savings: null, year, month, balance: id === BARCLAYS_ID ? 2800.25 : 500, balanceIsOwed: isCard, hasStatements: isCard, totalOwed: isCard ? 740.12 : null, allowedActions: isCard ? ['AddCharge'] : [] })
}

export const TRANSACTIONS: AccountTransactionDto[] = [
  accountTransactionRow({ id: 'e1', kind: 'Expense', date: '2026-10-14', description: 'Tesco', categoryName: 'Groceries', amount: -42.1, roundUp: -0.9, canEdit: true }),
  accountTransactionRow({ id: 't1', kind: 'TransferOut', date: '2026-10-05', counterpart: 'Chase', amount: -200, canEdit: true }),
]

export const CARD_STATEMENTS: AccountStatementDto[] = [
  { creditIn: 0, creditCarried: 0, status: 'NothingDue', paidAmount: null, id: 's-nov', year: 2026, month: 11, total: 0, outstandingTotal: 0, isPaid: false, settledOn: null, dueDate: null, dueDateSource: null, dueDateEarliest: null, dueDateLatest: null, paidOn: null, paidFromAccountName: null, potLinkedTotal: null, potWithdrawals: [], ...UNTRACKED_STATEMENT_FIGURES },
  { creditIn: 0, creditCarried: 0, status: 'Unpaid', paidAmount: null, id: 's-oct', year: 2026, month: 10, total: 210.45, outstandingTotal: 210.45, isPaid: false, settledOn: null, dueDate: '2026-11-03', dueDateSource: null, dueDateEarliest: null, dueDateLatest: null, paidOn: null, paidFromAccountName: null, potLinkedTotal: null, potWithdrawals: [], ...UNTRACKED_STATEMENT_FIGURES },
  { creditIn: 0, creditCarried: 0, status: 'Paid', paidAmount: 512.3, id: 's-sep', year: 2026, month: 9, total: 512.3, outstandingTotal: 0, isPaid: true, settledOn: null, dueDate: '2026-10-03', dueDateSource: null, dueDateEarliest: null, dueDateLatest: null, paidOn: '2026-10-12', paidFromAccountName: 'Barclays', potLinkedTotal: null, potWithdrawals: [], ...UNTRACKED_STATEMENT_FIGURES },
]

export const CATEGORIES: CategoryDto[] = [
  category('category-groceries', 'Groceries', { hasReferences: true }),
  category('category-home', 'Home', { hasReferences: true }),
]

export const INCOME_SOURCES: IncomeSourceDto[] = [
  { id: 'source-salary', name: 'Gleison', isActive: true, group: 'Salary', potsAccountId: null, hasReferences: true },
]

export const BANK_ACTIONS = ['AddExpense', 'AddIncome', 'TransferTo', 'TransferFrom', 'PayRecurringBill', 'PayCardStatement', 'Reconcile']

export const VISA_ID = '8f3b1c1a-2e3a-4b1a-9a7f-500000000002'

const PAYABLE_STATEMENTS: PayableStatementDto[] = [
  { id: 's-oct', creditCardId: AMEX_ID, creditCardName: 'BA Amex', year: 2026, month: 10, total: 210.45, currency: 'GBP', potWithdrawals: [] },
  { id: 's-nov', creditCardId: AMEX_ID, creditCardName: 'BA Amex', year: 2026, month: 11, total: 12, currency: 'GBP', potWithdrawals: [] },
  { id: 'v-oct', creditCardId: VISA_ID, creditCardName: 'Platinum Visa 6007', year: 2026, month: 10, total: 80, currency: 'GBP', potWithdrawals: [] },
]

export const CARD_PAYMENT_EDIT = /^Edit card payment BA Amex payment – Sep 2026 statement, /
export const CARD_PAYMENT_DELETE = /^Delete card payment BA Amex payment – Sep 2026 statement, /

export const CARD_PAYMENT_ROW = accountTransactionRow({
  id: 'p1',
  kind: 'CardPayment',
  date: '2026-10-12',
  description: 'BA Amex payment – Sep 2026 statement',
  counterpart: 'BA Amex',
  amount: -512.3,
  canEdit: false,
  statement: { accountId: AMEX_ID, year: 2026, month: 9 },
})

export const COUNCIL_TAX = recurringBill({ id: 'council', dueDay: 5, description: 'Council Tax', value: 120 })

export const BILLS: RecurringBillDto[] = [
  recurringBill({ id: 'rent', dueDay: 1, description: 'Rent', value: 900, status: 'Paid' }),
  recurringBill({ id: 'iptu', dueDay: 2, description: 'IPTU', value: 80, area: 'BR' }),
  COUNCIL_TAX,
  recurringBill({ id: 'water', dueDay: 20, description: 'Water', value: 35.5, status: 'Scheduled' }),
]

export const RESERVA_ID = '8f3b1c1a-2e3a-4b1a-9a7f-700000000001'

export const BONUS_SOURCE: IncomeSourceDto = { id: 'source-bonus', name: 'Bonus', isActive: true, group: 'Other', potsAccountId: RESERVA_ID, hasReferences: true }

export const POTS_SUMMARY: PotsSummaryDto = {
  potsAccountId: RESERVA_ID,
  currency: 'GBP',
  total: 1500.5,
  pots: [
    { id: 'pot-home', name: 'Home', splitPercentage: 60, isActive: true, balance: 1000.25 },
    { id: 'pot-trips', name: 'Trips', splitPercentage: 40, isActive: true, balance: 500.25 },
    { id: 'pot-old', name: 'Old car', splitPercentage: 0, isActive: false, balance: 0 },
  ],
}

export function movementRow(movement: Partial<ReserveMovementDto> & { id: string }, row: Partial<AccountTransactionDto> = {}): AccountTransactionDto {
  const fields: ReserveMovementDto = { bucketId: 'pot-home', bucketName: 'Home', amount: 25, date: '2026-10-05', description: 'Bonus', incomeId: null, splitLineCount: 1, ...movement }
  return accountTransactionRow({
    id: fields.id,
    kind: 'PotTransaction',
    date: fields.date,
    description: fields.description,
    counterpart: fields.bucketName,
    amount: fields.amount,
    movement: fields,
    ...row,
  })
}

const SAVED_OPERATION: PotOperationDto = {
  operationId: 'op-new',
  kind: 'Deposit',
  potsAccountId: RESERVA_ID,
  date: '2026-10-15',
  description: 'Saved',
  amount: 1,
  into: null,
  potId: null,
  bankId: null,
  categoryId: null,
  incomeId: null,
  creditCardId: null,
  statementYear: null,
  statementMonth: null,
  isPending: false,
  investmentWithdrawal: null,
  investmentWithdrawalBankId: null,
  investmentWithdrawalDate: null,
  roundUpAmount: null,
  fundingLines: [],
}

export const LEGACY_WITHDRAWAL = movementRow({ id: 'm-boots', bucketId: 'pot-trips', bucketName: 'Trips', amount: -20, date: '2026-10-09', description: 'Boots' })

export function withPotsAccount(transactions: AccountTransactionDto[] = [LEGACY_WITHDRAWAL]) {
  const reserva = potsAccount({ id: RESERVA_ID, name: 'Reserva' })
  getAccountsMock.mockResolvedValue([...ACCOUNTS, reserva])
  getAccountMock.mockImplementation((id, year, month) =>
    Promise.resolve(
      id === RESERVA_ID
        ? accountDetail({ ...reserva, savings: null, year, month, balance: 1500.5, allowedActions: ['Deposit', 'Withdraw', 'ManagePots'] })
        : detailFor(id, year, month),
    ),
  )
  getAccountTransactionsMock.mockResolvedValue(transactions)
}

export function withActions(allowedActions: string[]) {
  getAccountMock.mockImplementation((id, year, month) => Promise.resolve({ ...detailFor(id, year, month), allowedActions }))
}

export function renderScreen(entry: string, previousEntries: string[] = []) {
  const entries = [...previousEntries, entry]
  return render(
    <MemoryRouter initialEntries={entries} initialIndex={entries.length - 1}>
      <Routes>
        <Route
          path="/cashflow/accounts/:accountId"
          element={
            <>
              <AccountScreenPage />
              <LocationText />
              <BrowserBackButton />
            </>
          }
        />
        <Route path="/cashflow/accounts" element={<p>Accounts page</p>} />
      </Routes>
    </MemoryRouter>,
    { wrapper: WithAppToaster },
  )
}

// Under jsdom, Tabster can leave aria-hidden on a newly opened Fluent dialog, which empties its accessible name.
export function findDialog(title: string): Promise<HTMLElement> {
  return waitFor(() => {
    const dialog = screen
      .getAllByRole('dialog', { hidden: true })
      .find((candidate) => candidate.querySelector('h2')?.textContent === title)
    expect(dialog).toBeDefined()
    return dialog as HTMLElement
  })
}

export async function enabledButton(name: string | RegExp, container: HTMLElement = document.body) {
  const button = await within(container).findByRole('button', { name })
  await waitFor(() => expect(button).toBeEnabled())
  return button
}

export function rowOf(text: string): HTMLElement {
  return screen.getByText(text).closest('tr') as HTMLElement
}

export async function dialogButton(dialogTitle: string, buttonName: string) {
  return within(await findDialog(dialogTitle)).getByText(buttonName, { selector: 'button' })
}

export const scrollIntoView = vi.fn()

export function resetAccountScreenMocks() {
  pinDate('2026-10-15T12:00:00+01:00')
  scrollIntoView.mockReset()
  Element.prototype.scrollIntoView = scrollIntoView
  getAccountsMock.mockReset().mockResolvedValue(ACCOUNTS)
  getAccountMock.mockReset().mockImplementation((id, year, month) => Promise.resolve(detailFor(id, year, month)))
  getAccountTransactionsMock.mockReset().mockResolvedValue(TRANSACTIONS)
  searchAccountTransactionsMock.mockReset().mockResolvedValue(transactionPage(TRANSACTIONS))
  createCardCreditRefundMock.mockReset()
  getCardsInCreditMock.mockReset().mockResolvedValue([])
  deleteCardCreditRefundMock.mockReset()
  getCategoriesMock.mockReset().mockResolvedValue(CATEGORIES)
  getIncomeSourcesMock.mockReset().mockResolvedValue(INCOME_SOURCES)
  createExpenseMock.mockReset()
  createIncomeMock.mockReset()
  updateExpenseMock.mockReset()
  deleteExpenseMock.mockReset().mockResolvedValue(undefined)
  deleteIncomeMock.mockReset().mockResolvedValue(undefined)
  getTransferDestinationsMock.mockReset().mockResolvedValue([{ id: CHASE_ID, name: 'Chase', currency: 'GBP' }])
  getTransferSourcesMock.mockReset().mockResolvedValue([
    { id: CHASE_ID, name: 'Chase', currency: 'GBP' },
    { id: WISE_EUR_ID, name: 'Wise EUR', currency: 'EUR' },
  ])
  createAccountTransferMock.mockReset()
  updateAccountTransferMock.mockReset()
  deleteAccountTransferMock.mockReset().mockResolvedValue(undefined)
  createBalanceAdjustmentMock.mockReset()
  deleteBalanceAdjustmentMock.mockReset().mockResolvedValue(undefined)
  getMensaisBillsMock.mockReset().mockResolvedValue(BILLS)
  markMensaisBillPaidMock.mockReset()
  getAccountStatementsMock.mockReset().mockResolvedValue(CARD_STATEMENTS)
  getCardBreakdownMock.mockReset().mockResolvedValue(cardBreakdown())
  setStatementDueDateMock.mockReset().mockResolvedValue(undefined)
  markCardStatementPaidMock.mockReset()
  unmarkCardStatementPaidMock.mockReset()
  moveChargeToStatementMock.mockReset()
  getPayableStatementsMock.mockReset().mockResolvedValue(PAYABLE_STATEMENTS)
  getPotsMock.mockReset().mockResolvedValue(POTS_SUMMARY)
  updatePotsMock.mockReset().mockResolvedValue(undefined)
  updateReserveMovementMock.mockReset()
  deleteReserveMovementMock.mockReset().mockResolvedValue(undefined)
  createPotDepositMock.mockReset().mockResolvedValue(SAVED_OPERATION)
  createPotWithdrawalMock.mockReset().mockResolvedValue(SAVED_OPERATION)
  updatePotWithdrawalMock.mockReset()
  getPotOperationMock.mockReset()
  deletePotOperationMock.mockReset()
  getIncomesByMonthMock.mockReset()
  sessionStorage.clear()
}

export const operationForm = (name: string) => screen.findByRole('form', { name })

// These page journeys take 1-2 s alone and slow down several-fold under the full suite's parallel load.
vi.setConfig({ testTimeout: 15_000 })

export {
  getAccountsMock,
  getAccountMock,
  getAccountTransactionsMock,
  searchAccountTransactionsMock,
  getCategoriesMock,
  getIncomeSourcesMock,
  createExpenseMock,
  createIncomeMock,
  updateExpenseMock,
  deleteExpenseMock,
  getTransferDestinationsMock,
  getTransferSourcesMock,
  createAccountTransferMock,
  updateAccountTransferMock,
  deleteAccountTransferMock,
  createCardCreditRefundMock,
  createCardPaymentMock,
  deleteCardCreditRefundMock,
  getCardsInCreditMock,
  createBalanceAdjustmentMock,
  deleteBalanceAdjustmentMock,
  getMensaisBillsMock,
  markMensaisBillPaidMock,
  getAccountStatementsMock,
  getCardBreakdownMock,
  setStatementDueDateMock,
  markCardStatementPaidMock,
  confirmExpenseMock,
  getRefundApplicationMock,
  applyRefundMock,
  moveChargeToStatementMock,
  getPayableStatementsMock,
  getPotsMock,
  updatePotsMock,
  updateReserveMovementMock,
  deleteReserveMovementMock,
  createPotDepositMock,
  createPotWithdrawalMock,
  updatePotWithdrawalMock,
  getPotOperationMock,
  deletePotOperationMock,
  getIncomesByMonthMock,
  createSettlementEntryMock,
  updateSettlementEntryMock,
  settleAccountMock,
  createExternalPaymentMock,
  updateExternalPaymentMock,
  deleteExternalPaymentMock,
}
