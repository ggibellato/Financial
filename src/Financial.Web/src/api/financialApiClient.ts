import { reportAccessDenied } from './accessDenied'
import { ApiError, NETWORK_FAILURE_STATUS, isSignInExpired } from './apiError'
import { API_BASE_URL } from './config'
import { reportSignIn } from './signInState'
import type { components } from './generated/openapi'
import type {
  AccessDto,
  AccountCreateDto,
  AccountDetailDto,
  AccountDto,
  AccountGroupSummaryDto,
  AccountTemplateGroupDto,
  AccountTransactionDto,
  AccountTransactionPageDto,
  AccountTransactionSearchDto,
  AccountStatementDto,
  RefundApplicationDto,
  RefundApplicationUpdateDto,
  StatementDueDateUpdateDto,
  AccountTransferCreateDto,
  AccountTransferDto,
  AccountTransferUpdateDto,
  AccountTemplateDto,
  AccountUpdateDto,
  TransferAccountOptionDto,
  AggregatedSummaryDto,
  AllocationBreakdownDto,
  DataQualityReportDto,
  AssetAdminCreateDto,
  AssetAdminDto,
  AssetAdminUpdateDto,
  AssetDetailsDto,
  ArchiveAssetRequestDto,
  AssetPriceDto,
  AssetPriceOnDateDto,
  AssetPriceSeriesDto,
  FundQuotaRecalculationDto,
  BrokerCreateDto,
  BrokerDto,
  BrokerUpdateDto,
  CalendarConnectionStatusDto,
  Currency,
  CalendarDisconnectResultDto,
  CardBreakdownDto,
  CardCreditDto,
  CardStatementDto,
  CreditCardCalendarSyncStatusDto,
  CategoryAnnualAverageDto,
  CategoryCreateDto,
  CategoryDto,
  CategoryTotalDto,
  CategoryTotalsAnnualDto,
  CategoryUpdateDto,
  ExpenseCreateDto,
  RecurringBillCreateDto,
  CreditCreateDto,
  CreditDeleteDto,
  CreditDto,
  CreditUpdateDto,
  IncomeCreateDto,
  DeleteAssetPriceDto,
  DividendHistoryItemDto,
  DividendSummaryDto,
  ExpenseDto,
  ExternalPaymentCreateDto,
  ExternalPaymentDto,
  ExternalPaymentUpdateDto,
  IncomeDto,
  IncomeSourceCreateDto,
  IncomeSourceDto,
  IncomeSourceUpdateDto,
  AssetLineBrokerDto,
  AssetLineCreateDto,
  AssetLineDto,
  AssetLineMoveDto,
  AssetLineUpdateDto,
  AssetRecordComparisonDto,
  AssetRecordDto,
  AssetRecordSaveDto,
  AssetRecordSummaryDto,
  AssetSuggestionsDto,
  InvestmentAccountCreateDto,
  InvestmentAccountDto,
  InvestmentAccountUpdateDto,
  InvestmentAnnualResultDto,
  InvestmentScope,
  InvestmentSnapshotDto,
  InvestmentSnapshotSuggestionsDto,
  MoveAssetRequestDto,
  OpenLotDto,
  MarkCardStatementPaidDto,
  MoveChargeToStatementDto,
  MonthTransactionDto,
  PayableStatementDto,
  PaymentDueDto,
  PortfolioAssetSummaryItemDto,
  PortfolioBreakdownItemDto,
  BrokerHoldingsDto,
  BrokerArcaDto,
  PortfolioCreateDto,
  PortfolioDashboardDto,
  PortfolioDto,
  PriceCheckAssetDto,
  PriceCheckQuoteDto,
  SaveCheckedPricesDto,
  SaveCheckedPricesResultDto,
  PortfolioUpdateDto,
  RecurringBillDto,
  SettlementEntryCreateDto,
  SettlementEntryDto,
  SettlementEntryUpdateDto,
  SettleRequestDto,
  ReportingCurrencySettingDto,
  SetCostBasisMethodRequestDto,
  SetReportingCurrencyEnabledRequestDto,
  PotDepositRequestDto,
  PotOperationDto,
  PotWithdrawalRequestDto,
  PotsSummaryDto,
  PotsUpdateDto,
  ReserveMovementDto,
  SetAssetPriceDto,
  SyncStatusResponseDto,
  BensEDireitosDto,
  TaxWorkbookAssetDto,
  TaxWorkbookDto,
  TaxWorkbookOptionDto,
  TitheCarryForwardUpdateDto,
  TitheMonthDto,
  TitheSettingsDto,
  TitheSummaryDto,
  TransactionCreateDto,
  TransactionDeleteDto,
  TransactionSummaryItemDto,
  TransactionTypeEffectDto,
  WithdrawalPreviewDto,
  WithdrawalPreviewRequestDto,
  TransactionUpdateDto,
  BalanceAdjustmentDto,
  BalanceAdjustmentCreateDto,
  BalanceAdjustmentUpdateDto,
  TreeNodeDto,
  ExpenseUpdateDto,
  IncomeUpdateDto,
  InvestmentSnapshotValueUpdateDto,
  RecurringBillUpdateDto,
  RecurringBillStatusUpdateDto,
  RecurringBillMarkPaidDto,
  ReserveMovementUpdateDto,
  UpcomingIncomeDto,
  WatchlistItemDto,
} from './types'

export type CardPaymentRequest = components['schemas']['CardPaymentRequestDTO']
export type CardPaymentResult = components['schemas']['CardPaymentResultDTO']

const refundApplicationPath = (expenseId: string) => `/expenses/${encodeURIComponent(expenseId)}/refund-application`

export interface FinancialApiClient {
  getAccess: () => Promise<AccessDto>
  getNavigationTree: (scope?: InvestmentScope) => Promise<TreeNodeDto>
  getAdminBrokers: () => Promise<BrokerDto[]>
  createBroker: (request: BrokerCreateDto) => Promise<BrokerDto>
  updateBroker: (currentName: string, request: BrokerUpdateDto, scope?: InvestmentScope) => Promise<BrokerDto>
  setCostBasisMethod: (name: string, request: SetCostBasisMethodRequestDto, scope?: InvestmentScope) => Promise<BrokerDto>
  deleteBroker: (name: string) => Promise<void>
  getAssetDetails: (brokerName: string, portfolioName: string, assetName: string, scope?: InvestmentScope) => Promise<AssetDetailsDto>
  getOpenLots: (brokerName: string, portfolioName: string, assetName: string, scope?: InvestmentScope) => Promise<OpenLotDto[]>
  getReportingCurrency: () => Promise<ReportingCurrencySettingDto>
  setReportingCurrency: (request: ReportingCurrencySettingDto) => Promise<ReportingCurrencySettingDto>
  setReportingCurrencyEnabled: (request: SetReportingCurrencyEnabledRequestDto) => Promise<ReportingCurrencySettingDto>
  getCreditsByBroker: (brokerName: string, scope?: InvestmentScope) => Promise<CreditDto[]>
  getCreditsByPortfolio: (brokerName: string, portfolioName: string, scope?: InvestmentScope) => Promise<CreditDto[]>
  getSummaryByBroker: (brokerName: string, scope?: InvestmentScope) => Promise<AggregatedSummaryDto>
  getSummaryByPortfolio: (brokerName: string, portfolioName: string, scope?: InvestmentScope) => Promise<AggregatedSummaryDto>
  getBrokerBreakdown: (brokerName: string, scope?: InvestmentScope) => Promise<PortfolioBreakdownItemDto[]>
  getBrokerHoldings: (brokerName: string) => Promise<BrokerHoldingsDto>
  getBrokerArca: (brokerName: string) => Promise<BrokerArcaDto>
  getTransactionsByBroker: (brokerName: string, scope?: InvestmentScope) => Promise<TransactionSummaryItemDto[]>
  getTransactionsByPortfolio: (brokerName: string, portfolioName: string, scope?: InvestmentScope) => Promise<TransactionSummaryItemDto[]>
  getTransactionTypeEffects: () => Promise<TransactionTypeEffectDto[]>
  previewWithdrawal: (request: WithdrawalPreviewRequestDto) => Promise<WithdrawalPreviewDto>
  moveAsset: (request: MoveAssetRequestDto) => Promise<AssetDetailsDto>
  archiveAsset: (request: ArchiveAssetRequestDto) => Promise<AssetDetailsDto>
  getAdminPortfolios: () => Promise<PortfolioDto[]>
  createPortfolio: (request: PortfolioCreateDto) => Promise<PortfolioDto>
  updatePortfolio: (brokerName: string, currentName: string, request: PortfolioUpdateDto, scope?: InvestmentScope) => Promise<PortfolioDto>
  deleteEmptyPortfolio: (brokerName: string, portfolioName: string, scope?: InvestmentScope) => Promise<void>
  getAdminAssets: () => Promise<AssetAdminDto[]>
  createAsset: (request: AssetAdminCreateDto) => Promise<AssetAdminDto>
  updateAsset: (
    brokerName: string,
    portfolioName: string,
    currentName: string,
    request: AssetAdminUpdateDto,
    scope?: InvestmentScope,
  ) => Promise<AssetAdminDto>
  addTransaction: (request: TransactionCreateDto) => Promise<AssetDetailsDto>
  updateTransaction: (request: TransactionUpdateDto) => Promise<AssetDetailsDto>
  deleteTransaction: (request: TransactionDeleteDto) => Promise<AssetDetailsDto>
  addCredit: (request: CreditCreateDto) => Promise<AssetDetailsDto>
  updateCredit: (request: CreditUpdateDto) => Promise<AssetDetailsDto>
  deleteCredit: (request: CreditDeleteDto) => Promise<AssetDetailsDto>
  setAssetPrice: (request: SetAssetPriceDto) => Promise<AssetDetailsDto>
  deleteAssetPrice: (request: DeleteAssetPriceDto) => Promise<AssetDetailsDto>
  getDividendHistory: (ticker: string, exchange?: string) => Promise<DividendHistoryItemDto[]>
  getDividendSummary: (ticker: string, exchange?: string) => Promise<DividendSummaryDto>
  getCurrentPrice: (
    exchange: string,
    ticker: string,
    assetClass?: string,
    brokerName?: string,
    name?: string,
    portfolioName?: string,
    assetName?: string,
  ) => Promise<AssetPriceDto>
  getPriceOnDate: (brokerName: string, portfolioName: string, assetName: string, date: string) => Promise<AssetPriceOnDateDto>
  getPriceSeries: (brokerName: string, portfolioName: string, assetName: string, months: string[]) => Promise<AssetPriceSeriesDto>
  recalculateQuotas: (request: FundQuotaRecalculationDto) => Promise<AssetDetailsDto>
  getWatchlist: () => Promise<WatchlistItemDto[]>
  getPriceCheckAssets: () => Promise<PriceCheckAssetDto[]>
  getPriceCheckQuote: (brokerName: string, portfolioName: string, assetName: string) => Promise<PriceCheckQuoteDto>
  saveCheckedPrices: (request: SaveCheckedPricesDto) => Promise<SaveCheckedPricesResultDto>
  getPortfolioAssetsSummary: (brokerName: string, portfolioName: string, scope?: InvestmentScope) => Promise<PortfolioAssetSummaryItemDto[]>
  getDashboard: (displayCurrency?: Currency, brokerCurrency?: Currency) => Promise<PortfolioDashboardDto>
  getAllocationBreakdown: (displayCurrency?: Currency, brokerCurrency?: Currency) => Promise<AllocationBreakdownDto>
  getDataQualityReport: () => Promise<DataQualityReportDto>
  getUpcomingIncome: () => Promise<UpcomingIncomeDto[]>
  updateReserveMovement: (id: string, request: ReserveMovementUpdateDto) => Promise<ReserveMovementDto>
  deleteReserveMovement: (id: string) => Promise<void>
  getMensaisBills: () => Promise<RecurringBillDto[]>
  createMensaisBill: (request: RecurringBillCreateDto) => Promise<RecurringBillDto>
  updateMensaisBill: (id: string, request: RecurringBillUpdateDto) => Promise<RecurringBillDto>
  updateMensaisBillStatus: (id: string, request: RecurringBillStatusUpdateDto) => Promise<RecurringBillDto>
  markMensaisBillPaid: (id: string, request: RecurringBillMarkPaidDto) => Promise<RecurringBillDto>
  deleteMensaisBill: (id: string) => Promise<void>
  resetMensaisToUnset: () => Promise<RecurringBillDto[]>
  getInvestmentSnapshots: (year: number, month: number) => Promise<InvestmentSnapshotDto[]>
  saveInvestmentSnapshotValue: (
    year: number,
    month: number,
    accountId: string,
    request: InvestmentSnapshotValueUpdateDto,
  ) => Promise<InvestmentSnapshotDto>
  getInvestmentSnapshotSuggestions: (year: number, month: number) => Promise<InvestmentSnapshotSuggestionsDto>
  getCategoryTotalsByMonth: (year: number, month: number) => Promise<CategoryTotalDto[]>
  getIncomeSources: () => Promise<IncomeSourceDto[]>
  createIncomeSource: (request: IncomeSourceCreateDto) => Promise<IncomeSourceDto>
  updateIncomeSource: (id: string, request: IncomeSourceUpdateDto) => Promise<IncomeSourceDto>
  deleteIncomeSource: (id: string) => Promise<void>
  getCategories: () => Promise<CategoryDto[]>
  createCategory: (request: CategoryCreateDto) => Promise<CategoryDto>
  updateCategory: (id: string, request: CategoryUpdateDto) => Promise<CategoryDto>
  deleteCategory: (id: string, moveToParent: boolean) => Promise<void>
  getInvestmentAccounts: () => Promise<InvestmentAccountDto[]>
  createInvestmentAccount: (request: InvestmentAccountCreateDto) => Promise<InvestmentAccountDto>
  updateInvestmentAccount: (id: string, request: InvestmentAccountUpdateDto) => Promise<InvestmentAccountDto>
  deleteInvestmentAccount: (id: string) => Promise<void>
  getAssetLines: () => Promise<AssetLineDto[]>
  getAssetLineBrokers: () => Promise<AssetLineBrokerDto[]>
  createAssetLine: (request: AssetLineCreateDto) => Promise<AssetLineDto>
  updateAssetLine: (id: string, request: AssetLineUpdateDto) => Promise<AssetLineDto>
  moveAssetLine: (id: string, request: AssetLineMoveDto) => Promise<void>
  deleteAssetLine: (id: string) => Promise<void>
  getAssetRecords: () => Promise<AssetRecordSummaryDto[]>
  getNewAssetRecord: () => Promise<AssetRecordDto>
  getAssetRecord: (id: string) => Promise<AssetRecordDto>
  getAssetSuggestions: (date: string) => Promise<AssetSuggestionsDto>
  createAssetRecord: (request: AssetRecordSaveDto) => Promise<AssetRecordDto>
  updateAssetRecord: (id: string, request: AssetRecordSaveDto) => Promise<AssetRecordDto>
  deleteAssetRecord: (id: string) => Promise<void>
  getDefaultGroupSummary: (year: number, month: number) => Promise<AccountGroupSummaryDto>
  getAccountTemplateGroups: (year: number, month: number) => Promise<AccountTemplateGroupDto[]>
  getAccounts: () => Promise<AccountDto[]>
  getAccountTemplates: () => Promise<AccountTemplateDto[]>
  createAccount: (request: AccountCreateDto) => Promise<AccountDto>
  updateAccount: (id: string, request: AccountUpdateDto) => Promise<AccountDto>
  deleteAccount: (id: string) => Promise<void>
  getAccount: (id: string, year: number, month: number) => Promise<AccountDetailDto>
  getAccountTransactions: (id: string, year: number, month: number) => Promise<AccountTransactionDto[]>
  searchAccountTransactions: (id: string, search: AccountTransactionSearchDto) => Promise<AccountTransactionPageDto>
  getAccountStatements: (id: string) => Promise<AccountStatementDto[]>
  getCardBreakdown: (id: string) => Promise<CardBreakdownDto>
  setStatementDueDate: (accountId: string, year: number, month: number, request: StatementDueDateUpdateDto) => Promise<void>
  setStatementMinimumPayment: (accountId: string, year: number, month: number, minimumPayment: number | null) => Promise<void>
  getMonthTransactions: (year: number, month: number) => Promise<MonthTransactionDto[]>
  getPots: (potsAccountId: string, year: number, month: number) => Promise<PotsSummaryDto>
  updatePots: (potsAccountId: string, request: PotsUpdateDto) => Promise<void>
  createPotDeposit: (potsAccountId: string, request: PotDepositRequestDto) => Promise<PotOperationDto>
  updatePotDeposit: (potsAccountId: string, operationId: string, request: PotDepositRequestDto) => Promise<PotOperationDto>
  createPotWithdrawal: (potsAccountId: string, request: PotWithdrawalRequestDto) => Promise<PotOperationDto>
  updatePotWithdrawal: (potsAccountId: string, operationId: string, request: PotWithdrawalRequestDto) => Promise<PotOperationDto>
  getPotOperation: (operationId: string) => Promise<PotOperationDto>
  deletePotOperation: (operationId: string) => Promise<void>
  getPayableStatements: () => Promise<PayableStatementDto[]>
  getTransferDestinations: (accountId: string) => Promise<TransferAccountOptionDto[]>
  getTransferSources: (accountId: string) => Promise<TransferAccountOptionDto[]>
  createAccountTransfer: (request: AccountTransferCreateDto) => Promise<AccountTransferDto>
  updateAccountTransfer: (id: string, request: AccountTransferUpdateDto) => Promise<AccountTransferDto>
  deleteAccountTransfer: (id: string) => Promise<void>
  createCardPayment: (request: CardPaymentRequest) => Promise<CardPaymentResult>
  updateCardPayment: (id: string, request: CardPaymentRequest) => Promise<CardPaymentResult>
  deleteCardPayment: (id: string) => Promise<void>
  createCardCreditRefund: (request: AccountTransferCreateDto) => Promise<AccountTransferDto>
  deleteCardCreditRefund: (id: string) => Promise<void>
  createSettlementEntry: (accountId: string, requestBody: SettlementEntryCreateDto) => Promise<SettlementEntryDto>
  updateSettlementEntry: (accountId: string, entryId: string, requestBody: SettlementEntryUpdateDto) => Promise<SettlementEntryDto>
  deleteSettlementEntry: (accountId: string, entryId: string) => Promise<void>
  createExternalPayment: (accountId: string, requestBody: ExternalPaymentCreateDto) => Promise<ExternalPaymentDto>
  updateExternalPayment: (accountId: string, paymentId: string, requestBody: ExternalPaymentUpdateDto) => Promise<ExternalPaymentDto>
  deleteExternalPayment: (accountId: string, paymentId: string) => Promise<void>
  settleAccount: (accountId: string, requestBody: SettleRequestDto) => Promise<SettlementEntryDto>
  getCardsInCredit: () => Promise<CardCreditDto[]>
  createExpense: (request: ExpenseCreateDto) => Promise<ExpenseDto>
  updateExpense: (id: string, request: ExpenseUpdateDto) => Promise<ExpenseDto>
  deleteExpense: (id: string) => Promise<void>
  moveChargeToStatement: (id: string, request: MoveChargeToStatementDto) => Promise<ExpenseDto>
  confirmExpense: (id: string) => Promise<ExpenseDto>
  getRefundApplication: (expenseId: string) => Promise<RefundApplicationDto>
  applyRefund: (expenseId: string, request: RefundApplicationUpdateDto) => Promise<RefundApplicationDto>
  removeRefundChoice: (expenseId: string) => Promise<RefundApplicationDto>
  getIncomesByMonth: (year: number, month: number) => Promise<IncomeDto[]>
  getTitheSummaryByMonth: (year: number, month: number) => Promise<TitheSummaryDto>
  getTitheYear: (year: number) => Promise<TitheMonthDto[]>
  updateTitheCarryForward: (year: number, month: number, request: TitheCarryForwardUpdateDto) => Promise<TitheSummaryDto>
  getTitheSettings: () => Promise<TitheSettingsDto>
  updateTitheSettings: (request: TitheSettingsDto) => Promise<TitheSettingsDto>
  createIncome: (request: IncomeCreateDto) => Promise<IncomeDto>
  updateIncome: (id: string, request: IncomeUpdateDto) => Promise<IncomeDto>
  deleteIncome: (id: string) => Promise<void>
  createBalanceAdjustment: (accountId: string, request: BalanceAdjustmentCreateDto) => Promise<BalanceAdjustmentDto>
  updateBalanceAdjustment: (
    accountId: string,
    id: string,
    request: BalanceAdjustmentUpdateDto,
  ) => Promise<BalanceAdjustmentDto>
  deleteBalanceAdjustment: (accountId: string, id: string) => Promise<void>
  markCardStatementPaid: (id: string, request: MarkCardStatementPaidDto) => Promise<CardStatementDto>
  unmarkCardStatementPaid: (id: string) => Promise<CardStatementDto>
  unsettlePotWithdrawals: (id: string) => Promise<CardStatementDto>
  getCategoryTotalsAnnualForYear: (year: number) => Promise<CategoryTotalsAnnualDto>
  getInvestmentAnnualResultForYear: (year: number) => Promise<InvestmentAnnualResultDto>
  getHistoricSummaryAverageFromYear: (year: number) => Promise<CategoryAnnualAverageDto[]>
  getAssetRecordComparison: (year: number) => Promise<AssetRecordComparisonDto>
  getSyncStatus: () => Promise<SyncStatusResponseDto>
  getPaymentsDue: () => Promise<PaymentDueDto[]>
  getCalendarStatus: () => Promise<CalendarConnectionStatusDto>
  disconnectCalendar: () => Promise<CalendarDisconnectResultDto>
  getCalendarSyncStatuses: () => Promise<CreditCardCalendarSyncStatusDto[]>
  resyncCreditCardCalendar: (id: string) => Promise<CreditCardCalendarSyncStatusDto>
  resyncAllCalendars: () => Promise<CreditCardCalendarSyncStatusDto[]>
  /** Not a fetch call - the connect endpoint is a browser redirect target, opened directly (e.g. via window.open). */
  buildCalendarConnectUrl: () => string
  getTaxWorkbookOptions: () => Promise<TaxWorkbookOptionDto[]>
  getTaxWorkbook: (jurisdiction: string, taxYear: string) => Promise<TaxWorkbookDto>
  getBensEDireitos: (request: BensEDireitosRequest) => Promise<BensEDireitosDto>
}

export interface BensEDireitosRequest {
  brokerName: string
  portfolioName: string
  assetName: string
  scope: TaxWorkbookAssetDto['scope']
  jurisdiction: string
  taxYear: string
}

export interface FinancialApiClientOptions {
  baseUrl?: string
  fetch?: typeof fetch
}

interface ProblemDetailsBody {
  detail?: string
  title?: string
  code?: unknown
  balance?: unknown
  email?: unknown
}

function parseProblem(body: string): ProblemDetailsBody | null {
  if (!body) return null
  try {
    return JSON.parse(body) as ProblemDetailsBody | null
  } catch {
    return null
  }
}

const SIGN_IN_AGAIN = 'Open this app in a new tab to sign in, then try again.'

const signInExpiredMessage = (method: string) =>
  method === 'GET' ? `Your sign-in expired. ${SIGN_IN_AGAIN}` : `Your sign-in expired and nothing was saved. ${SIGN_IN_AGAIN}`

async function buildApiError(response: Response, method: string, url: string): Promise<ApiError> {
  let body = ''
  try {
    body = await response.text()
  } catch {
    // Ignore response body failures; fall back to the generic message below.
  }

  const problem = parseProblem(body)
  const message =
    problem?.detail || problem?.title || `API request failed: ${method} ${url} (${response.status} ${body || response.statusText})`
  const error = new ApiError(message, response.status, {
    code: typeof problem?.code === 'string' ? problem.code : undefined,
    balance: typeof problem?.balance === 'number' ? problem.balance : undefined,
    email: typeof problem?.email === 'string' ? problem.email : undefined,
  })
  return isSignInExpired(error) ? new ApiError(signInExpiredMessage(method), response.status) : error
}

export function createFinancialApiClient(options: FinancialApiClientOptions = {}): FinancialApiClient {
  const baseUrl = options.baseUrl !== undefined
    ? options.baseUrl.replace(/\/$/, '')
    : API_BASE_URL
  const fetcher = options.fetch ?? fetch

  const withJsonHeaders = (init?: RequestInit): RequestInit => {
    const headers = new Headers(init?.headers)
    if (!headers.has('Accept')) headers.set('Accept', 'application/json')
    if (init?.body != null && !headers.has('Content-Type')) headers.set('Content-Type', 'application/json')
    return { ...init, headers }
  }

  const sendRequest = async (path: string, init?: RequestInit): Promise<Response> => {
    const url = `${baseUrl}${path}`
    const response = await fetcher(url, withJsonHeaders(init)).catch((err: unknown) => {
      throw new ApiError(err instanceof Error ? err.message : 'Network request failed', NETWORK_FAILURE_STATUS)
    })

    if (!response.ok) {
      const method = init?.method ?? 'GET'
      const error = await buildApiError(response, method, url)
      reportAccessDenied(error)
      if (isSignInExpired(error)) reportSignIn(true)
      throw error
    }

    reportSignIn(false)
    return response
  }

  const request = async <T>(path: string, init?: RequestInit): Promise<T> => {
    const response = await sendRequest(path, init)
    return (await response.json()) as T
  }

  const requestVoid = async (path: string, init?: RequestInit): Promise<void> => {
    await sendRequest(path, init)
  }

  const buildExchangeQuery = (exchange?: string) => {
    const trimmed = exchange?.trim()
    return trimmed && trimmed.length > 0 ? `?exchange=${encodeURIComponent(trimmed)}` : ''
  }

  const buildScopeQuery = (scope: InvestmentScope) => `?scope=${scope}`

  const buildCurrencyQuery = (displayCurrency?: Currency, brokerCurrency?: Currency) => {
    const params = new URLSearchParams()
    if (displayCurrency) {
      params.set('displayCurrency', displayCurrency)
    }
    if (brokerCurrency) {
      params.set('brokerCurrency', brokerCurrency)
    }
    const query = params.toString()
    return query ? `?${query}` : ''
  }

  return {
    getAccess: () => request<AccessDto>('/access'),
    getNavigationTree: (scope = 'active') => request<TreeNodeDto>(`/navigation/tree${buildScopeQuery(scope)}`),
    getAdminBrokers: () => request<BrokerDto[]>('/brokers'),
    createBroker: (requestBody) =>
      request<BrokerDto>('/brokers', { method: 'POST', body: JSON.stringify(requestBody) }),
    updateBroker: (currentName, requestBody, scope = 'active') =>
      request<BrokerDto>(`/brokers/${encodeURIComponent(currentName)}${buildScopeQuery(scope)}`, {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    setCostBasisMethod: (name, requestBody, scope = 'active') =>
      request<BrokerDto>(`/brokers/${encodeURIComponent(name)}/cost-basis-method${buildScopeQuery(scope)}`, {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    deleteBroker: (name) => requestVoid(`/brokers/${encodeURIComponent(name)}`, { method: 'DELETE' }),
    getAssetDetails: (brokerName, portfolioName, assetName, scope = 'active') =>
      request<AssetDetailsDto>(
        `/assets/${encodeURIComponent(brokerName)}/${encodeURIComponent(portfolioName)}/${encodeURIComponent(assetName)}${buildScopeQuery(scope)}`,
      ),
    getOpenLots: (brokerName, portfolioName, assetName, scope = 'active') =>
      request<OpenLotDto[]>(
        `/assets/${encodeURIComponent(brokerName)}/${encodeURIComponent(portfolioName)}/${encodeURIComponent(assetName)}/open-lots${buildScopeQuery(scope)}`,
      ),
    getReportingCurrency: () => request<ReportingCurrencySettingDto>('/reporting-currency'),
    setReportingCurrency: (requestBody) =>
      request<ReportingCurrencySettingDto>('/reporting-currency', { method: 'PUT', body: JSON.stringify(requestBody) }),
    setReportingCurrencyEnabled: (requestBody) =>
      request<ReportingCurrencySettingDto>('/reporting-currency/enabled', { method: 'PUT', body: JSON.stringify(requestBody) }),
    getCreditsByBroker: (brokerName, scope = 'active') =>
      request<CreditDto[]>(`/credits/broker/${encodeURIComponent(brokerName)}${buildScopeQuery(scope)}`),
    getCreditsByPortfolio: (brokerName, portfolioName, scope = 'active') =>
      request<CreditDto[]>(
        `/credits/portfolio/${encodeURIComponent(brokerName)}/${encodeURIComponent(portfolioName)}${buildScopeQuery(scope)}`,
      ),
    getSummaryByBroker: (brokerName, scope = 'active') =>
      request<AggregatedSummaryDto>(`/summary/broker/${encodeURIComponent(brokerName)}${buildScopeQuery(scope)}`),
    getSummaryByPortfolio: (brokerName, portfolioName, scope = 'active') =>
      request<AggregatedSummaryDto>(
        `/summary/portfolio/${encodeURIComponent(brokerName)}/${encodeURIComponent(portfolioName)}${buildScopeQuery(scope)}`,
      ),
    getBrokerBreakdown: (brokerName, scope = 'active') =>
      request<PortfolioBreakdownItemDto[]>(`/summary/broker/${encodeURIComponent(brokerName)}/breakdown${buildScopeQuery(scope)}`),
    getBrokerHoldings: (brokerName) =>
      request<BrokerHoldingsDto>(`/summary/broker/${encodeURIComponent(brokerName)}/holdings`),
    getBrokerArca: (brokerName) =>
      request<BrokerArcaDto>(`/summary/broker/${encodeURIComponent(brokerName)}/arca`),
    getTransactionsByBroker: (brokerName, scope = 'active') =>
      request<TransactionSummaryItemDto[]>(`/transactions/broker/${encodeURIComponent(brokerName)}${buildScopeQuery(scope)}`),
    getTransactionsByPortfolio: (brokerName, portfolioName, scope = 'active') =>
      request<TransactionSummaryItemDto[]>(
        `/transactions/portfolio/${encodeURIComponent(brokerName)}/${encodeURIComponent(portfolioName)}${buildScopeQuery(scope)}`,
      ),
    getTransactionTypeEffects: () => request<TransactionTypeEffectDto[]>('/transactions/type-effects'),
    previewWithdrawal: (requestBody) =>
      request<WithdrawalPreviewDto>('/transactions/withdrawal-preview', { method: 'POST', body: JSON.stringify(requestBody) }),
    moveAsset: (requestBody) =>
      request<AssetDetailsDto>('/assets/move', {
        method: 'POST',
        body: JSON.stringify(requestBody),
      }),
    archiveAsset: (requestBody) =>
      request<AssetDetailsDto>('/assets/archive', {
        method: 'POST',
        body: JSON.stringify(requestBody),
      }),
    getAdminPortfolios: () => request<PortfolioDto[]>('/portfolios'),
    createPortfolio: (requestBody) =>
      request<PortfolioDto>('/portfolios', { method: 'POST', body: JSON.stringify(requestBody) }),
    updatePortfolio: (brokerName, currentName, requestBody, scope = 'active') =>
      request<PortfolioDto>(
        `/portfolios/${encodeURIComponent(brokerName)}/${encodeURIComponent(currentName)}${buildScopeQuery(scope)}`,
        { method: 'PUT', body: JSON.stringify(requestBody) },
      ),
    deleteEmptyPortfolio: (brokerName, portfolioName, scope = 'active') =>
      requestVoid(
        `/portfolios/${encodeURIComponent(brokerName)}/${encodeURIComponent(portfolioName)}${buildScopeQuery(scope)}`,
        { method: 'DELETE' },
      ),
    getAdminAssets: () => request<AssetAdminDto[]>('/assets'),
    createAsset: (requestBody) =>
      request<AssetAdminDto>('/assets', { method: 'POST', body: JSON.stringify(requestBody) }),
    updateAsset: (brokerName, portfolioName, currentName, requestBody, scope = 'active') =>
      request<AssetAdminDto>(
        `/assets/${encodeURIComponent(brokerName)}/${encodeURIComponent(portfolioName)}/${encodeURIComponent(currentName)}${buildScopeQuery(scope)}`,
        { method: 'PUT', body: JSON.stringify(requestBody) },
      ),
    addTransaction: (requestBody) =>
      request<AssetDetailsDto>('/transactions', {
        method: 'POST',
        body: JSON.stringify(requestBody),
      }),
    updateTransaction: (requestBody) =>
      request<AssetDetailsDto>('/transactions', {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    deleteTransaction: (requestBody) =>
      request<AssetDetailsDto>('/transactions', {
        method: 'DELETE',
        body: JSON.stringify(requestBody),
      }),
    addCredit: (requestBody) =>
      request<AssetDetailsDto>('/credits', {
        method: 'POST',
        body: JSON.stringify(requestBody),
      }),
    updateCredit: (requestBody) =>
      request<AssetDetailsDto>('/credits', {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    deleteCredit: (requestBody) =>
      request<AssetDetailsDto>('/credits', {
        method: 'DELETE',
        body: JSON.stringify(requestBody),
      }),
    setAssetPrice: (requestBody) =>
      request<AssetDetailsDto>('/prices', {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    deleteAssetPrice: (requestBody) =>
      request<AssetDetailsDto>('/prices', {
        method: 'DELETE',
        body: JSON.stringify(requestBody),
      }),
    getDividendHistory: (ticker, exchange) =>
      request<DividendHistoryItemDto[]>(
        `/dividends/${encodeURIComponent(ticker)}/history${buildExchangeQuery(exchange)}`,
      ),
    getDividendSummary: (ticker, exchange) =>
      request<DividendSummaryDto>(
        `/dividends/${encodeURIComponent(ticker)}/summary${buildExchangeQuery(exchange)}`,
      ),
    getCurrentPrice: (exchange, ticker, assetClass, brokerName, name, portfolioName, assetName) => {
      const classQuery = assetClass ? `&assetClass=${encodeURIComponent(assetClass)}` : ''
      const brokerQuery = brokerName ? `&brokerName=${encodeURIComponent(brokerName)}` : ''
      const nameQuery = name ? `&name=${encodeURIComponent(name)}` : ''
      const portfolioQuery = portfolioName ? `&portfolioName=${encodeURIComponent(portfolioName)}` : ''
      const assetNameQuery = assetName ? `&assetName=${encodeURIComponent(assetName)}` : ''
      return request<AssetPriceDto>(
        `/prices/current?exchange=${encodeURIComponent(exchange)}&ticker=${encodeURIComponent(ticker)}${classQuery}${brokerQuery}${nameQuery}${portfolioQuery}${assetNameQuery}`,
      )
    },
    getPriceOnDate: (brokerName, portfolioName, assetName, date) =>
      request<AssetPriceOnDateDto>(
        `/prices/on-date?brokerName=${encodeURIComponent(brokerName)}&portfolioName=${encodeURIComponent(portfolioName)}&assetName=${encodeURIComponent(assetName)}&date=${encodeURIComponent(date)}`,
      ),
    getPriceSeries: (brokerName, portfolioName, assetName, months) =>
      request<AssetPriceSeriesDto>(
        `/prices/series?brokerName=${encodeURIComponent(brokerName)}&portfolioName=${encodeURIComponent(portfolioName)}&assetName=${encodeURIComponent(assetName)}${months.map((month) => `&months=${encodeURIComponent(month)}`).join('')}`,
      ),
    recalculateQuotas: (requestBody) =>
      request<AssetDetailsDto>('/transactions/recalculate-quotas', {
        method: 'POST',
        body: JSON.stringify(requestBody),
      }),
    getWatchlist: () => request<WatchlistItemDto[]>('/watchlist'),
    getPriceCheckAssets: () => request<PriceCheckAssetDto[]>('/price-check/assets'),
    getPriceCheckQuote: (brokerName, portfolioName, assetName) =>
      request<PriceCheckQuoteDto>(
        `/price-check/quote?brokerName=${encodeURIComponent(brokerName)}&portfolioName=${encodeURIComponent(portfolioName)}&assetName=${encodeURIComponent(assetName)}`,
      ),
    saveCheckedPrices: (requestBody) =>
      request<SaveCheckedPricesResultDto>('/price-check/prices', {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    getPortfolioAssetsSummary: (brokerName, portfolioName, scope = 'active') =>
      request<PortfolioAssetSummaryItemDto[]>(
        `/summary/portfolio/${encodeURIComponent(brokerName)}/${encodeURIComponent(portfolioName)}/assets${buildScopeQuery(scope)}`,
      ),
    getDashboard: (displayCurrency, brokerCurrency) =>
      request<PortfolioDashboardDto>(`/dashboard${buildCurrencyQuery(displayCurrency, brokerCurrency)}`),
    getAllocationBreakdown: (displayCurrency, brokerCurrency) =>
      request<AllocationBreakdownDto>(`/allocation-breakdown${buildCurrencyQuery(displayCurrency, brokerCurrency)}`),
    getDataQualityReport: () => request<DataQualityReportDto>('/data-quality-report'),
    getUpcomingIncome: () => request<UpcomingIncomeDto[]>('/upcoming-income'),
    updateReserveMovement: (id, requestBody) =>
      request<ReserveMovementDto>(`/reserve/movements/${encodeURIComponent(id)}`, {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    deleteReserveMovement: (id) => requestVoid(`/reserve/movements/${encodeURIComponent(id)}`, { method: 'DELETE' }),
    getMensaisBills: () => request<RecurringBillDto[]>('/mensais'),
    createMensaisBill: (requestBody) =>
      request<RecurringBillDto>('/mensais', {
        method: 'POST',
        body: JSON.stringify(requestBody),
      }),
    updateMensaisBill: (id, requestBody) =>
      request<RecurringBillDto>(`/mensais/${encodeURIComponent(id)}`, {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    updateMensaisBillStatus: (id, requestBody) =>
      request<RecurringBillDto>(`/mensais/${encodeURIComponent(id)}/status`, {
        method: 'POST',
        body: JSON.stringify(requestBody),
      }),
    markMensaisBillPaid: (id, requestBody) =>
      request<RecurringBillDto>(`/mensais/${encodeURIComponent(id)}/paid`, {
        method: 'POST',
        body: JSON.stringify(requestBody),
      }),
    deleteMensaisBill: (id) => requestVoid(`/mensais/${encodeURIComponent(id)}`, { method: 'DELETE' }),
    resetMensaisToUnset: () => request<RecurringBillDto[]>('/mensais/reset', { method: 'POST' }),
    getInvestmentSnapshots: (year, month) =>
      request<InvestmentSnapshotDto[]>(`/investment-snapshots/${year}/${month}`),
    saveInvestmentSnapshotValue: (year, month, accountId, requestBody) =>
      request<InvestmentSnapshotDto>(`/investment-snapshots/${year}/${month}/accounts/${encodeURIComponent(accountId)}`, {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    getInvestmentSnapshotSuggestions: (year, month) =>
      request<InvestmentSnapshotSuggestionsDto>(`/investment-snapshots/${year}/${month}/suggestions`),
    getCategoryTotalsByMonth: (year, month) =>
      request<CategoryTotalDto[]>(`/expenses/month/${year}/${month}/category-totals`),
    getIncomeSources: () => request<IncomeSourceDto[]>('/income-sources'),
    createIncomeSource: (requestBody) =>
      request<IncomeSourceDto>('/income-sources', { method: 'POST', body: JSON.stringify(requestBody) }),
    updateIncomeSource: (id, requestBody) =>
      request<IncomeSourceDto>(`/income-sources/${encodeURIComponent(id)}`, {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    deleteIncomeSource: (id) => requestVoid(`/income-sources/${encodeURIComponent(id)}`, { method: 'DELETE' }),
    getCategories: () => request<CategoryDto[]>('/categories'),
    createCategory: (requestBody) =>
      request<CategoryDto>('/categories', { method: 'POST', body: JSON.stringify(requestBody) }),
    updateCategory: (id, requestBody) =>
      request<CategoryDto>(`/categories/${encodeURIComponent(id)}`, {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    deleteCategory: (id, moveToParent) =>
      requestVoid(`/categories/${encodeURIComponent(id)}${moveToParent ? '?moveToParent=true' : ''}`, { method: 'DELETE' }),
    getInvestmentAccounts: () => request<InvestmentAccountDto[]>('/investment-accounts'),
    createInvestmentAccount: (requestBody) =>
      request<InvestmentAccountDto>('/investment-accounts', { method: 'POST', body: JSON.stringify(requestBody) }),
    updateInvestmentAccount: (id, requestBody) =>
      request<InvestmentAccountDto>(`/investment-accounts/${encodeURIComponent(id)}`, {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    deleteInvestmentAccount: (id) => requestVoid(`/investment-accounts/${encodeURIComponent(id)}`, { method: 'DELETE' }),
    getAssetLines: () => request<AssetLineDto[]>('/asset-lines'),
    getAssetLineBrokers: () => request<AssetLineBrokerDto[]>('/asset-lines/brokers'),
    createAssetLine: (requestBody) =>
      request<AssetLineDto>('/asset-lines', { method: 'POST', body: JSON.stringify(requestBody) }),
    updateAssetLine: (id, requestBody) =>
      request<AssetLineDto>(`/asset-lines/${encodeURIComponent(id)}`, { method: 'PUT', body: JSON.stringify(requestBody) }),
    moveAssetLine: (id, requestBody) =>
      requestVoid(`/asset-lines/${encodeURIComponent(id)}/move`, { method: 'POST', body: JSON.stringify(requestBody) }),
    deleteAssetLine: (id) => requestVoid(`/asset-lines/${encodeURIComponent(id)}`, { method: 'DELETE' }),
    getAssetRecords: () => request<AssetRecordSummaryDto[]>('/asset-records'),
    getNewAssetRecord: () => request<AssetRecordDto>('/asset-records/new'),
    getAssetRecord: (id) => request<AssetRecordDto>(`/asset-records/${encodeURIComponent(id)}`),
    getAssetSuggestions: (date) => request<AssetSuggestionsDto>(`/asset-records/suggestions?date=${encodeURIComponent(date)}`),
    createAssetRecord: (requestBody) =>
      request<AssetRecordDto>('/asset-records', { method: 'POST', body: JSON.stringify(requestBody) }),
    updateAssetRecord: (id, requestBody) =>
      request<AssetRecordDto>(`/asset-records/${encodeURIComponent(id)}`, { method: 'PUT', body: JSON.stringify(requestBody) }),
    deleteAssetRecord: (id) => requestVoid(`/asset-records/${encodeURIComponent(id)}`, { method: 'DELETE' }),
    getDefaultGroupSummary: (year, month) =>
      request<AccountGroupSummaryDto>(`/accounts/groups/default/summary/${year}/${month}`),
    getAccountTemplateGroups: (year, month) =>
      request<AccountTemplateGroupDto[]>(`/accounts/groups/by-template/${year}/${month}`),
    getAccounts: () => request<AccountDto[]>('/accounts'),
    getAccountTemplates: () => request<AccountTemplateDto[]>('/accounts/templates'),
    createAccount: (requestBody) =>
      request<AccountDto>('/accounts', { method: 'POST', body: JSON.stringify(requestBody) }),
    updateAccount: (id, requestBody) =>
      request<AccountDto>(`/accounts/${encodeURIComponent(id)}`, {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    deleteAccount: (id) => requestVoid(`/accounts/${encodeURIComponent(id)}`, { method: 'DELETE' }),
    getAccount: (id, year, month) =>
      request<AccountDetailDto>(`/accounts/${encodeURIComponent(id)}/${year}/${month}`),
    getAccountTransactions: (id, year, month) =>
      request<AccountTransactionDto[]>(`/accounts/${encodeURIComponent(id)}/transactions/${year}/${month}`),
    searchAccountTransactions: (id, search) =>
      request<AccountTransactionPageDto>(`/accounts/${encodeURIComponent(id)}/transactions/search`, { method: 'POST', body: JSON.stringify(search) }),
    getAccountStatements: (id) => request<AccountStatementDto[]>(`/accounts/${encodeURIComponent(id)}/statements`),
    getCardBreakdown: (id) => request<CardBreakdownDto>(`/accounts/${encodeURIComponent(id)}/breakdown`),
    setStatementDueDate: (accountId, year, month, requestBody) =>
      requestVoid(`/accounts/${encodeURIComponent(accountId)}/statements/${year}/${month}/due-date`, { method: 'PUT', body: JSON.stringify(requestBody) }),
    setStatementMinimumPayment: (accountId, year, month, minimumPayment) =>
      requestVoid(`/accounts/${encodeURIComponent(accountId)}/statements/${year}/${month}/minimum-payment`, {
        method: 'PUT',
        body: JSON.stringify({ minimumPayment } satisfies components['schemas']['StatementMinimumPaymentUpdateDTO']),
      }),
    getMonthTransactions: (year, month) => request<MonthTransactionDto[]>(`/accounts/transactions/${year}/${month}`),
    getPots: (potsAccountId, year, month) =>
      request<PotsSummaryDto>(`/accounts/${encodeURIComponent(potsAccountId)}/pots/${year}/${month}`),
    updatePots: (potsAccountId, requestBody) =>
      requestVoid(`/accounts/${encodeURIComponent(potsAccountId)}/pots`, { method: 'PUT', body: JSON.stringify(requestBody) }),
    createPotDeposit: (potsAccountId, requestBody) =>
      request<PotOperationDto>(`/accounts/${encodeURIComponent(potsAccountId)}/deposits`, { method: 'POST', body: JSON.stringify(requestBody) }),
    updatePotDeposit: (potsAccountId, operationId, requestBody) =>
      request<PotOperationDto>(`/accounts/${encodeURIComponent(potsAccountId)}/deposits/${encodeURIComponent(operationId)}`, {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    createPotWithdrawal: (potsAccountId, requestBody) =>
      request<PotOperationDto>(`/accounts/${encodeURIComponent(potsAccountId)}/withdrawals`, { method: 'POST', body: JSON.stringify(requestBody) }),
    updatePotWithdrawal: (potsAccountId, operationId, requestBody) =>
      request<PotOperationDto>(`/accounts/${encodeURIComponent(potsAccountId)}/withdrawals/${encodeURIComponent(operationId)}`, {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    getPotOperation: (operationId) => request<PotOperationDto>(`/accounts/operations/${encodeURIComponent(operationId)}`),
    deletePotOperation: (operationId) => requestVoid(`/accounts/operations/${encodeURIComponent(operationId)}`, { method: 'DELETE' }),
    getPayableStatements: () => request<PayableStatementDto[]>('/accounts/payable-statements'),
    getTransferDestinations: (accountId) =>
      request<TransferAccountOptionDto[]>(`/accounts/${encodeURIComponent(accountId)}/transfer-destinations`),
    getTransferSources: (accountId) =>
      request<TransferAccountOptionDto[]>(`/accounts/${encodeURIComponent(accountId)}/transfer-sources`),
    createAccountTransfer: (requestBody) =>
      request<AccountTransferDto>('/accounts/transfers', {
        method: 'POST',
        body: JSON.stringify(requestBody),
      }),
    updateAccountTransfer: (id, requestBody) =>
      request<AccountTransferDto>(`/accounts/transfers/${encodeURIComponent(id)}`, {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    deleteAccountTransfer: (id) => requestVoid(`/accounts/transfers/${encodeURIComponent(id)}`, { method: 'DELETE' }),
    createCardPayment: (requestBody) =>
      request<CardPaymentResult>('/accounts/card-payments', { method: 'POST', body: JSON.stringify(requestBody) }),
    updateCardPayment: (id, requestBody) =>
      request<CardPaymentResult>(`/accounts/card-payments/${encodeURIComponent(id)}`, { method: 'PUT', body: JSON.stringify(requestBody) }),
    deleteCardPayment: (id) => requestVoid(`/accounts/card-payments/${encodeURIComponent(id)}`, { method: 'DELETE' }),
    createCardCreditRefund: (requestBody) =>
      request<AccountTransferDto>('/accounts/credit-refunds', {
        method: 'POST',
        body: JSON.stringify(requestBody),
      }),
    deleteCardCreditRefund: (id) => requestVoid(`/accounts/credit-refunds/${encodeURIComponent(id)}`, { method: 'DELETE' }),
    createSettlementEntry: (accountId, requestBody) =>
      request<SettlementEntryDto>(`/accounts/${encodeURIComponent(accountId)}/settlement-entries`, {
        method: 'POST',
        body: JSON.stringify(requestBody),
      }),
    updateSettlementEntry: (accountId, entryId, requestBody) =>
      request<SettlementEntryDto>(`/accounts/${encodeURIComponent(accountId)}/settlement-entries/${encodeURIComponent(entryId)}`, {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    deleteSettlementEntry: (accountId, entryId) =>
      requestVoid(`/accounts/${encodeURIComponent(accountId)}/settlement-entries/${encodeURIComponent(entryId)}`, { method: 'DELETE' }),
    createExternalPayment: (accountId, requestBody) =>
      request<ExternalPaymentDto>(`/accounts/${encodeURIComponent(accountId)}/payments`, {
        method: 'POST',
        body: JSON.stringify(requestBody),
      }),
    updateExternalPayment: (accountId, paymentId, requestBody) =>
      request<ExternalPaymentDto>(`/accounts/${encodeURIComponent(accountId)}/payments/${encodeURIComponent(paymentId)}`, {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    deleteExternalPayment: (accountId, paymentId) =>
      requestVoid(`/accounts/${encodeURIComponent(accountId)}/payments/${encodeURIComponent(paymentId)}`, { method: 'DELETE' }),
    settleAccount: (accountId, requestBody) =>
      request<SettlementEntryDto>(`/accounts/${encodeURIComponent(accountId)}/settlements`, {
        method: 'POST',
        body: JSON.stringify(requestBody),
      }),
    getCardsInCredit: () => request<CardCreditDto[]>('/accounts/cards-in-credit'),
    createExpense: (requestBody) =>
      request<ExpenseDto>('/expenses', {
        method: 'POST',
        body: JSON.stringify(requestBody),
      }),
    updateExpense: (id, requestBody) =>
      request<ExpenseDto>(`/expenses/${encodeURIComponent(id)}`, {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    deleteExpense: (id) => requestVoid(`/expenses/${encodeURIComponent(id)}`, { method: 'DELETE' }),
    moveChargeToStatement: (id, requestBody) =>
      request<ExpenseDto>(`/expenses/${encodeURIComponent(id)}/move-to-statement`, {
        method: 'POST',
        body: JSON.stringify(requestBody),
      }),
    confirmExpense: (id) => request<ExpenseDto>(`/expenses/${encodeURIComponent(id)}/confirm`, { method: 'POST' }),
    getRefundApplication: (expenseId) => request<RefundApplicationDto>(refundApplicationPath(expenseId)),
    applyRefund: (expenseId, requestBody) =>
      request<RefundApplicationDto>(refundApplicationPath(expenseId), { method: 'PUT', body: JSON.stringify(requestBody) }),
    removeRefundChoice: (expenseId) => request<RefundApplicationDto>(refundApplicationPath(expenseId), { method: 'DELETE' }),
    getIncomesByMonth: (year, month) => request<IncomeDto[]>(`/incomes/month/${year}/${month}`),
    getTitheSummaryByMonth: (year, month) => request<TitheSummaryDto>(`/tithe/month/${year}/${month}`),
    getTitheYear: (year) => request<TitheMonthDto[]>(`/tithe/year/${year}`),
    updateTitheCarryForward: (year, month, requestBody) =>
      request<TitheSummaryDto>(`/tithe/month/${year}/${month}/carry-forward`, {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    getTitheSettings: () => request<TitheSettingsDto>('/tithe/settings'),
    updateTitheSettings: (requestBody) =>
      request<TitheSettingsDto>('/tithe/settings', { method: 'PUT', body: JSON.stringify(requestBody) }),
    createIncome: (requestBody) =>
      request<IncomeDto>('/incomes', {
        method: 'POST',
        body: JSON.stringify(requestBody),
      }),
    updateIncome: (id, requestBody) =>
      request<IncomeDto>(`/incomes/${encodeURIComponent(id)}`, {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    deleteIncome: (id) => requestVoid(`/incomes/${encodeURIComponent(id)}`, { method: 'DELETE' }),
    createBalanceAdjustment: (accountId, requestBody) =>
      request<BalanceAdjustmentDto>(`/accounts/${encodeURIComponent(accountId)}/adjustments`, {
        method: 'POST',
        body: JSON.stringify(requestBody),
      }),
    updateBalanceAdjustment: (accountId, id, requestBody) =>
      request<BalanceAdjustmentDto>(`/accounts/${encodeURIComponent(accountId)}/adjustments/${encodeURIComponent(id)}`, {
        method: 'PUT',
        body: JSON.stringify(requestBody),
      }),
    deleteBalanceAdjustment: (accountId, id) =>
      requestVoid(`/accounts/${encodeURIComponent(accountId)}/adjustments/${encodeURIComponent(id)}`, {
        method: 'DELETE',
      }),
    markCardStatementPaid: (id, requestBody) =>
      request<CardStatementDto>(`/card-statements/${encodeURIComponent(id)}/mark-paid`, {
        method: 'POST',
        body: JSON.stringify(requestBody),
      }),
    unmarkCardStatementPaid: (id) =>
      request<CardStatementDto>(`/card-statements/${encodeURIComponent(id)}/unmark-paid`, {
        method: 'POST',
      }),
    unsettlePotWithdrawals: (id) =>
      request<CardStatementDto>(`/card-statements/${encodeURIComponent(id)}/unsettle-pot-withdrawals`, {
        method: 'POST',
      }),
    getCategoryTotalsAnnualForYear: (year) =>
      request<CategoryTotalsAnnualDto>(`/annual-summary/${year}/category-totals`),
    getInvestmentAnnualResultForYear: (year) =>
      request<InvestmentAnnualResultDto>(`/annual-summary/${year}/investment-annual-result`),
    getHistoricSummaryAverageFromYear: (year) =>
      request<CategoryAnnualAverageDto[]>(`/annual-summary/${year}/historic-summary-averages`),
    getAssetRecordComparison: (year) => request<AssetRecordComparisonDto>(`/annual-summary/${year}/asset-records`),
    getSyncStatus: () => request<SyncStatusResponseDto>('/sync-status'),
    getPaymentsDue: () => request<PaymentDueDto[]>('/payments-due'),
    getCalendarStatus: () => request<CalendarConnectionStatusDto>('/integrations/calendar/status'),
    disconnectCalendar: () =>
      request<CalendarDisconnectResultDto>('/integrations/calendar/disconnect', { method: 'POST' }),
    getCalendarSyncStatuses: () =>
      request<CreditCardCalendarSyncStatusDto[]>('/integrations/calendar/credit-cards/sync-status'),
    resyncCreditCardCalendar: (id) =>
      request<CreditCardCalendarSyncStatusDto>(`/integrations/calendar/credit-cards/${encodeURIComponent(id)}/resync`, {
        method: 'POST',
      }),
    resyncAllCalendars: () =>
      request<CreditCardCalendarSyncStatusDto[]>('/integrations/calendar/resync-all', { method: 'POST' }),
    buildCalendarConnectUrl: () => `${baseUrl}/integrations/calendar/connect`,
    getTaxWorkbookOptions: () => request<TaxWorkbookOptionDto[]>('/tax-workbook/options'),
    getTaxWorkbook: (jurisdiction, taxYear) =>
      request<TaxWorkbookDto>(`/tax-workbook?jurisdiction=${encodeURIComponent(jurisdiction)}&taxYear=${encodeURIComponent(taxYear)}`),
    getBensEDireitos: ({ brokerName, portfolioName, assetName, scope, jurisdiction, taxYear }) =>
      request<BensEDireitosDto>(
        `/tax-workbook/bens-e-direitos/${encodeURIComponent(brokerName)}/${encodeURIComponent(portfolioName)}/${encodeURIComponent(assetName)}` +
          `?jurisdiction=${encodeURIComponent(jurisdiction)}&taxYear=${encodeURIComponent(taxYear)}&scope=${encodeURIComponent(scope)}`,
      ),
  }
}

export const apiClient: FinancialApiClient = createFinancialApiClient()
