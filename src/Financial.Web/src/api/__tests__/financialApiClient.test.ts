import { onAccessDenied } from '../accessDenied'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../apiError'
import { API_BASE_URL } from '../config'
import { createFinancialApiClient, type CardPaymentRequest, type FinancialApiClient } from '../financialApiClient'
import { onSignInChange } from '../signInState'
import type {
  AccountCreateDto,
  AccountDto,
  AccountGroupSummaryDto,
  AccountTemplateGroupDto,
  AccountTransactionDto,
  AccountTransferCreateDto,
  AccountTransferDto,
  AccountTransferUpdateDto,
  AccountTemplateDto,
  AccountUpdateDto,
  ArchiveAssetRequestDto,
  AssetAdminCreateDto,
  AssetAdminDto,
  AssetAdminUpdateDto,
  AssetDetailsDto,
  AssetPriceDto,
  BalanceAdjustmentDto,
  BrokerCreateDto,
  BrokerDto,
  BrokerUpdateDto,
  SetCostBasisMethodRequestDto,
  CalendarConnectionStatusDto,
  CalendarDisconnectResultDto,
  CardStatementDto,
  CategoryAnnualAverageDto,
  CategoryCreateDto,
  CategoryDto,
  CategoryTotalDto,
  CategoryTotalsAnnualDto,
  CategoryUpdateDto,
  CreditCardCalendarSyncStatusDto,
  BalanceAdjustmentCreateDto,
  CreditCreateDto,
  CreditDeleteDto,
  CreditDto,
  CreditUpdateDto,
  DeleteAssetPriceDto,
  DividendHistoryItemDto,
  ExpenseCreateDto,
  ExpenseDto,
  ExpenseUpdateDto,
  IncomeCreateDto,
  IncomeDto,
  IncomeSourceCreateDto,
  IncomeSourceDto,
  IncomeSourceUpdateDto,
  IncomeUpdateDto,
  AssetLineCreateDto,
  AssetRecordSaveDto,
  InvestmentAccountCreateDto,
  InvestmentAccountDto,
  InvestmentAccountUpdateDto,
  InvestmentAnnualResultDto,
  InvestmentSnapshotSuggestionsDto,
  MarkCardStatementPaidDto,
  PortfolioCreateDto,
  PortfolioDto,
  PortfolioUpdateDto,
  RecurringBillCreateDto,
  SetAssetPriceDto,
  TitheCarryForwardUpdateDto,
  TitheMonthDto,
  TitheSummaryDto,
  TransactionDeleteDto,
  TransactionSummaryItemDto,
  TransactionUpdateDto,
  InvestmentSnapshotDto,
  RecurringBillDto,
  ReportingCurrencySettingDto,
  ReserveMovementDto,
  SetReportingCurrencyEnabledRequestDto,
  SyncStatusResponseDto,
  TransferAccountOptionDto,
  TreeNodeDto,
  BalanceAdjustmentUpdateDto,
  InvestmentSnapshotValueUpdateDto,
  RecurringBillUpdateDto,
  RecurringBillStatusUpdateDto,
  ReserveMovementUpdateDto,
} from '../types'
import { accountTransactionRow } from '../../test/accountTransactionRow'
import { account, accountDetail, accountGroupMember } from '../../test/account'
import { cardBreakdown } from '../../test/cardBreakdown'
import { assetRecordComparison } from '../../test/assetRecord'
import { bensEDireitosRequest } from '../../test/bensEDireitos'
import { broker } from '../../test/broker'
import { category, categoryTotal } from '../../test/category'
import { historicAverage } from '../../test/category'

const okResponse = <T,>(payload: T) =>
  ({
    ok: true,
    status: 200,
    statusText: 'OK',
    json: async () => payload,
  }) as Response

const errorResponse = () =>
  ({
    ok: false,
    status: 500,
    statusText: 'Server Error',
    json: async () => ({}),
  }) as Response

const problemDetailsResponse = (detail: string) =>
  ({
    ok: false,
    status: 404,
    statusText: 'Not Found',
    text: async () => JSON.stringify({ title: 'Dividend data not found', detail, status: 404 }),
  }) as Response

const ASSET_RECORD_REQUEST: AssetRecordSaveDto = { date: '2026-07-01', values: [{ assetLineId: 'l1', value: 0 }] }
const ASSET_LINE_REQUEST: AssetLineCreateDto = { name: 'Chip', section: 'UnitedKingdom', currency: 'GBP', sourceAccountId: null, sourceBroker: null, note: null, isActive: true }

describe('financialApiClient', () => {
  it('calls navigation tree endpoint', async () => {
    const responseBody: TreeNodeDto = {
      nodeType: 'Investments',
      displayName: 'All Investments',
      children: [],
      metadata: {},
    }

    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({
      baseUrl: API_BASE_URL,
      fetch: fetchMock,
    })

    const result = await client.getNavigationTree()

    expect(result).toEqual(responseBody)
    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/navigation/tree?scope=active`)
    const headers = init?.headers as Headers
    expect(headers.get('Accept')).toBe('application/json')
    expect(headers.get('Content-Type')).toBeNull()
  })

  it('defaults to scope=active on every scope-capable endpoint when no scope is passed', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse({}))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getNavigationTree()
    await client.getAssetDetails('XPI', 'Default', 'BCIA11')
    await client.getSummaryByBroker('XPI')
    await client.getSummaryByPortfolio('XPI', 'Default')
    await client.getBrokerBreakdown('XPI')
    await client.getPortfolioAssetsSummary('XPI', 'Default')

    const urls = fetchMock.mock.calls.map(([url]) => url as string)
    expect(urls).toEqual([
      `${API_BASE_URL}/navigation/tree?scope=active`,
      `${API_BASE_URL}/assets/XPI/Default/BCIA11?scope=active`,
      `${API_BASE_URL}/summary/broker/XPI?scope=active`,
      `${API_BASE_URL}/summary/portfolio/XPI/Default?scope=active`,
      `${API_BASE_URL}/summary/broker/XPI/breakdown?scope=active`,
      `${API_BASE_URL}/summary/portfolio/XPI/Default/assets?scope=active`,
    ])
  })

  it('requests scope=historic on every scope-capable endpoint when historic is passed', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse({}))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getNavigationTree('historic')
    await client.getAssetDetails('XPI', 'Uncategorized', 'CLOSEDASSET', 'historic')
    await client.getSummaryByBroker('XPI', 'historic')
    await client.getSummaryByPortfolio('XPI', 'Uncategorized', 'historic')
    await client.getBrokerBreakdown('XPI', 'historic')
    await client.getPortfolioAssetsSummary('XPI', 'Uncategorized', 'historic')

    const urls = fetchMock.mock.calls.map(([url]) => url as string)
    expect(urls).toEqual([
      `${API_BASE_URL}/navigation/tree?scope=historic`,
      `${API_BASE_URL}/assets/XPI/Uncategorized/CLOSEDASSET?scope=historic`,
      `${API_BASE_URL}/summary/broker/XPI?scope=historic`,
      `${API_BASE_URL}/summary/portfolio/XPI/Uncategorized?scope=historic`,
      `${API_BASE_URL}/summary/broker/XPI/breakdown?scope=historic`,
      `${API_BASE_URL}/summary/portfolio/XPI/Uncategorized/assets?scope=historic`,
    ])
  })

  it('requests the broker holdings with the broker name encoded and no scope', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse({}))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getBrokerHoldings('Trading 212')

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/summary/broker/Trading%20212/holdings`)
  })

  it('requests the broker ARCA allocation with the broker name encoded', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse({}))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getBrokerArca('Trading 212')

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/summary/broker/Trading%20212/arca`)
  })

  it('posts a move to the move endpoint', async () => {
    const responseBody = { name: 'BCIA11', portfolioName: 'ISA' } as AssetDetailsDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({
      baseUrl: API_BASE_URL,
      fetch: fetchMock,
    })

    const result = await client.moveAsset({
      brokerName: 'XPI',
      scope: 'active',
      sourcePortfolioName: 'Default',
      assetName: 'BCIA11',
      destinationPortfolioName: 'ISA',
    })

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/assets/move`)
    expect(init?.method).toBe('POST')
    expect(init?.body).toBe(
      JSON.stringify({
        brokerName: 'XPI',
        scope: 'active',
        sourcePortfolioName: 'Default',
        assetName: 'BCIA11',
        destinationPortfolioName: 'ISA',
      }),
    )
    expect(result.portfolioName).toBe('ISA')
  })

  it('surfaces the reason a move was refused', async () => {
    // 409 carries the rule that blocked it; the UI shows that sentence verbatim.
    const fetchMock = vi.fn().mockResolvedValue(
      new Response(JSON.stringify({ status: 409, detail: 'Portfolio "ISA" already holds an asset named "BCIA11".' }), {
        status: 409,
        headers: { 'Content-Type': 'application/problem+json' },
      }),
    )
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await expect(
      client.moveAsset({
        brokerName: 'XPI',
        scope: 'active',
        sourcePortfolioName: 'Default',
        assetName: 'BCIA11',
        destinationPortfolioName: 'ISA',
      }),
    ).rejects.toThrow('already holds an asset named "BCIA11"')
  })

  it('deletes an empty portfolio, scoped', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse(undefined))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.deleteEmptyPortfolio('Trading 212', 'ETF ISA', 'historic')

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/portfolios/Trading%20212/ETF%20ISA?scope=historic`)
    expect(init?.method).toBe('DELETE')
  })

  it('defaults an empty-portfolio deletion to the active scope', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse(undefined))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.deleteEmptyPortfolio('XPI', 'Stale')

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/portfolios/XPI/Stale?scope=active`)
  })

  it('posts a new transaction', async () => {
    const responseBody = { name: 'BCIA11' } as AssetDetailsDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({
      baseUrl: API_BASE_URL,
      fetch: fetchMock,
    })

    await client.addTransaction({
      brokerName: 'XPI',
      portfolioName: 'Default',
      assetName: 'BCIA11',
      scope: 'active',
      date: '2024-01-01T00:00:00',
      type: 'Buy',
      quantity: 1,
      unitPrice: 10,
      fees: 0,
      withheld: 0,
      amount: null,
      balanceBefore: null,
      specificLotAllocations: null,
    })

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/transactions`)
    expect(init?.method).toBe('POST')
    const headers = init?.headers as Headers
    expect(headers.get('Content-Type')).toBe('application/json')
    expect(init?.body).toBe(
      JSON.stringify({
        brokerName: 'XPI',
        portfolioName: 'Default',
        assetName: 'BCIA11',
        scope: 'active',
        date: '2024-01-01T00:00:00',
        type: 'Buy',
        quantity: 1,
        unitPrice: 10,
        fees: 0,
        withheld: 0,
        amount: null,
        balanceBefore: null,
        specificLotAllocations: null,
      }),
    )
  })

  it('calls current price endpoint', async () => {
    const responseBody = {
      exchange: 'BVMF',
      ticker: 'BCIA11',
      name: 'Sample Asset',
      price: 10.5,
      asOf: '2024-02-01T00:00:00Z',
      asOfDate: null,
      isManual: false,
      marketStatus: 'Current',
      source: 'Unknown',
      sourceReference: null,
      fetchIssue: null,
      fetchIssueSource: null,
    } satisfies AssetPriceDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({
      baseUrl: API_BASE_URL,
      fetch: fetchMock,
    })

    await client.getCurrentPrice('BVMF', 'BCIA11')

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/prices/current?exchange=BVMF&ticker=BCIA11`)
    expect(init?.method).toBeUndefined()
  })

  it('asks for the quota on a date with the holding and the date encoded in the query', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse({ date: '2026-11-25', price: 2.5, issue: null }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    const result = await client.getPriceOnDate('XPI', 'Fundos BR', 'Guepardo & Co', '2026-11-26')

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/prices/on-date?brokerName=XPI&portfolioName=Fundos%20BR&assetName=Guepardo%20%26%20Co&date=2026-11-26`)
    expect(init?.method).toBeUndefined()
    expect(result).toEqual({ date: '2026-11-25', price: 2.5, issue: null })
  })

  it('asks for a quota series with one months value per month', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse({ prices: [{ date: '2026-11-26', price: 2.5 }], issue: null }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    const result = await client.getPriceSeries('XPI', 'Fundos BR', 'Guepardo & Co', ['2026-10', '2026-11'])

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(
      `${API_BASE_URL}/prices/series?brokerName=XPI&portfolioName=Fundos%20BR&assetName=Guepardo%20%26%20Co&months=2026-10&months=2026-11`,
    )
    expect(init?.method).toBeUndefined()
    expect(result).toEqual({ prices: [{ date: '2026-11-26', price: 2.5 }], issue: null })
  })

  it("posts the quota dates to recalculate a fund's quotas", async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse({ name: 'GUEP' }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })
    const request = {
      brokerName: 'XPI',
      portfolioName: 'Fundos BR',
      assetName: 'GUEP',
      purchases: [{ transactionId: 'buy-1', quotaDate: '2026-11-03' }],
      replaceManualPrices: true,
    }

    await client.recalculateQuotas(request)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/transactions/recalculate-quotas`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(request)
  })

  it('calls current price endpoint with assetClass and name for bond', async () => {
    const responseBody = {
      exchange: '',
      ticker: 'TESOURO IPCA+ 2029',
      name: 'TESOURO IPCA+ 2029',
      price: 3775.97,
      asOf: '2024-02-01T00:00:00Z',
      asOfDate: null,
      isManual: false,
      marketStatus: 'Current',
      source: 'Unknown',
      sourceReference: null,
      fetchIssue: null,
      fetchIssueSource: null,
    } satisfies AssetPriceDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({
      baseUrl: API_BASE_URL,
      fetch: fetchMock,
    })

    await client.getCurrentPrice('', 'TESOURO IPCA+ 2029', 'Bond', undefined, 'TESOURO IPCA+ 2029')

    const [url] = fetchMock.mock.calls[0]
    expect(url).toBe(
      `${API_BASE_URL}/prices/current?exchange=&ticker=TESOURO%20IPCA%2B%202029&assetClass=Bond&name=TESOURO%20IPCA%2B%202029`,
    )
  })

  it('calls current price endpoint with assetClass and brokerName for cryptocurrency', async () => {
    const responseBody = {
      exchange: '',
      ticker: 'BTC',
      name: 'Bitcoin',
      price: 48000,
      asOf: '2024-02-01T00:00:00Z',
      asOfDate: null,
      isManual: false,
      marketStatus: 'Current',
      source: 'Unknown',
      sourceReference: null,
      fetchIssue: null,
      fetchIssueSource: null,
    } satisfies AssetPriceDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({
      baseUrl: API_BASE_URL,
      fetch: fetchMock,
    })

    await client.getCurrentPrice('', 'BTC', 'Cryptocurrency', 'Coinbase')

    const [url] = fetchMock.mock.calls[0]
    expect(url).toBe(
      `${API_BASE_URL}/prices/current?exchange=&ticker=BTC&assetClass=Cryptocurrency&brokerName=Coinbase`,
    )
  })

  it('calls current price endpoint with portfolioName and assetName when provided', async () => {
    const responseBody = {
      exchange: 'BVMF',
      ticker: 'GUEP11',
      name: 'Guepardo Institucional FIC FIA',
      price: 187.42,
      asOf: null,
      asOfDate: null,
      isManual: true,
      marketStatus: 'Current',
      source: 'Unknown',
      sourceReference: null,
      fetchIssue: null,
      fetchIssueSource: null,
    } satisfies AssetPriceDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({
      baseUrl: API_BASE_URL,
      fetch: fetchMock,
    })

    await client.getCurrentPrice(
      'BVMF',
      'GUEP11',
      undefined,
      'XPI',
      undefined,
      'Retirement',
      'Guepardo Institucional FIC FIA',
    )

    const [url] = fetchMock.mock.calls[0]
    expect(url).toBe(
      `${API_BASE_URL}/prices/current?exchange=BVMF&ticker=GUEP11&brokerName=XPI&portfolioName=Retirement&assetName=Guepardo%20Institucional%20FIC%20FIA`,
    )
  })

  it('omits portfolioName and assetName from the query when not provided', async () => {
    const responseBody = {
      exchange: 'BVMF',
      ticker: 'BCIA11',
      name: 'Sample Asset',
      price: 10.5,
      asOf: '2024-02-01T00:00:00Z',
      asOfDate: null,
      isManual: false,
      marketStatus: 'Current',
      source: 'Unknown',
      sourceReference: null,
      fetchIssue: null,
      fetchIssueSource: null,
    } satisfies AssetPriceDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({
      baseUrl: API_BASE_URL,
      fetch: fetchMock,
    })

    await client.getCurrentPrice('BVMF', 'BCIA11')

    const [url] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/prices/current?exchange=BVMF&ticker=BCIA11`)
  })

  it('calls watchlist endpoint', async () => {
    const responseBody = [{ group: 'Test', name: 'KLBN4' }]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getWatchlist()

    const [url] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/watchlist`)
  })

  it('lists the assets to check, reads one quote and saves the reviewed prices', async () => {
    const fetchMock = vi.fn().mockImplementation(async () => okResponse([]))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })
    const request = { prices: [{ brokerName: 'XPI', portfolioName: 'FII', assetName: 'BCIA11', price: 10.5, source: null, sourceReference: null, historyDate: null, readAt: null }] }

    await client.getPriceCheckAssets()
    await client.getPriceCheckQuote('Trading 212', 'S&P', 'BCIA11')
    await client.saveCheckedPrices(request)

    expect(fetchMock.mock.calls.map(([url]) => url)).toEqual([
      `${API_BASE_URL}/price-check/assets`,
      `${API_BASE_URL}/price-check/quote?brokerName=Trading%20212&portfolioName=S%26P&assetName=BCIA11`,
      `${API_BASE_URL}/price-check/prices`,
    ])
    expect(fetchMock.mock.calls[2][1]).toMatchObject({ method: 'PUT', body: JSON.stringify(request) })
  })

  it('throws the problem-details "detail" message when the API returns one', async () => {
    const fetchMock = vi
      .fn()
      .mockResolvedValue(problemDetailsResponse("Could not find dividend data for 'ASDF'. Check the ticker and try again."))
    const client = createFinancialApiClient({
      baseUrl: API_BASE_URL,
      fetch: fetchMock,
    })

    await expect(client.getDividendSummary('ASDF', 'BVMF')).rejects.toThrow(
      "Could not find dividend data for 'ASDF'. Check the ticker and try again.",
    )
  })

  it('throws an ApiError carrying the response status', async () => {
    const fetchMock = vi.fn().mockResolvedValue(errorResponse())
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    const error = await client.getNavigationTree().catch((e: unknown) => e)

    expect(error).toBeInstanceOf(ApiError)
    expect((error as ApiError).status).toBe(500)
    expect((error as ApiError).message).toContain('API request failed')
  })

  it('throws an ApiError with status 409 on a conflict response', async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: false,
      status: 409,
      statusText: 'Conflict',
      text: async () => JSON.stringify({ detail: 'This withdrawal exceeds the balance.' }),
    } as Response)
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    const error = await client
      .createPotWithdrawal('p1', {
        potId: 'b3',
        amount: 100,
        date: '2026-07-01',
        description: 'Test',
        confirmed: false,
        bankId: null,
        categoryId: null,
        creditCardId: null,
        statementYear: null,
        statementMonth: null,
        isPending: false,
        roundUpAmount: null,
      })
      .catch((e: unknown) => e)

    expect(error).toBeInstanceOf(ApiError)
    expect((error as ApiError).status).toBe(409)
    expect((error as ApiError).code).toBeUndefined()
    expect((error as ApiError).balance).toBeUndefined()
  })

  it("carries the overdraft 409's code and balance beside the message", async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: false,
      status: 409,
      statusText: 'Conflict',
      text: async () => JSON.stringify({ detail: 'Over the balance.', code: 'overdraftConfirmationRequired', potName: 'Ariana', balance: 25.85 }),
    } as Response)
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    const error = (await client.getPots('p1', 2026, 7).catch((e: unknown) => e)) as ApiError

    expect(error.message).toBe('Over the balance.')
    expect(error.code).toBe('overdraftConfirmationRequired')
    expect(error.balance).toBe(25.85)
  })

  it('ignores a code or balance of the wrong type and a body that is not an object', async () => {
    const respondWith = (body: string) =>
      createFinancialApiClient({
        baseUrl: API_BASE_URL,
        fetch: vi.fn().mockResolvedValue({ ok: false, status: 409, statusText: 'Conflict', text: async () => body } as Response),
      })

    const wrongTypes = (await respondWith(JSON.stringify({ detail: 'x', code: 5, balance: '25.85' })).getPots('p1', 2026, 7).catch((e: unknown) => e)) as ApiError
    expect(wrongTypes.code).toBeUndefined()
    expect(wrongTypes.balance).toBeUndefined()

    const nullBody = (await respondWith('null').getPots('p1', 2026, 7).catch((e: unknown) => e)) as ApiError
    expect(nullBody).toBeInstanceOf(ApiError)
    expect(nullBody.message).toContain('API request failed')
  })

  it('puts a reserve movement update', async () => {
    const requestBody: ReserveMovementUpdateDto = {
      bucketId: 'b3',
      amount: -45,
      date: '2026-07-03',
      description: 'Groceries (corrected)',
    }
    const responseBody: ReserveMovementDto = {
      id: 'm2',
      bucketId: 'b3', bucketName: 'Ariana',
      amount: -45,
      date: '2026-07-03',
      description: 'Groceries (corrected)',
      incomeId: null,
      splitLineCount: 1,
    }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updateReserveMovement('m2', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/reserve/movements/m2`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('deletes a reserve movement', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse(undefined))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.deleteReserveMovement('m2')

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/reserve/movements/m2`)
    expect(init?.method).toBe('DELETE')
  })

  it('calls the mensais bills endpoint', async () => {
    const responseBody: RecurringBillDto[] = [
      {
        id: 'b1',
        dueDay: 10,
        description: 'INSS',
        area: 'Brasil',
        note: '',
        nitNumber: null,
        minimumWageValue: null,
        lastPaidCategoryId: null,
        value: 850,
        status: 'Unset',
      },
    ]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getMensaisBills()

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/mensais`)
  })

  it('gets the admin brokers list', async () => {
    const responseBody: BrokerDto[] = [
      broker({ name: 'XPI', portfolioCount: 2 }),
    ]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getAdminBrokers()

    const [url] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/brokers`)
  })

  it('posts a broker create request', async () => {
    const requestBody: BrokerCreateDto = { name: 'XPI', currency: 'BRL', costBasisMethod: null, legalName: null, cnpj: null, includeInTithe: false }
    const responseBody: BrokerDto = { ...requestBody, status: 'Active', portfolioCount: 0, costBasisMethod: 'AverageCost' }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.createBroker(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/brokers`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('puts a broker update, defaulting to scope=active', async () => {
    const requestBody: BrokerUpdateDto = { name: 'XP Investimentos', currency: 'USD', legalName: null, cnpj: null, includeInTithe: false }
    const responseBody: BrokerDto = { ...requestBody, status: 'Active', portfolioCount: 0, costBasisMethod: 'AverageCost' }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updateBroker('XPI', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/brokers/XPI?scope=active`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('puts a broker update, scoped to historic', async () => {
    const requestBody: BrokerUpdateDto = { name: 'XP Investimentos (old)', currency: 'USD', legalName: null, cnpj: null, includeInTithe: false }
    const responseBody: BrokerDto = { ...requestBody, status: 'Historic', portfolioCount: 0, costBasisMethod: 'AverageCost' }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updateBroker('XPI', requestBody, 'historic')

    const [url] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/brokers/XPI?scope=historic`)
  })

  it('puts a broker cost basis method change, defaulting to scope=active', async () => {
    const requestBody: SetCostBasisMethodRequestDto = { method: 'FIFO' }
    const responseBody: BrokerDto = broker({ name: 'XPI', costBasisMethod: 'FIFO' })
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.setCostBasisMethod('XPI', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/brokers/XPI/cost-basis-method?scope=active`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('puts a broker cost basis method change, scoped to historic', async () => {
    const requestBody: SetCostBasisMethodRequestDto = { method: 'FIFO' }
    const responseBody: BrokerDto = broker({ name: 'XPI', status: 'Historic', costBasisMethod: 'FIFO' })
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.setCostBasisMethod('XPI', requestBody, 'historic')

    const [url] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/brokers/XPI/cost-basis-method?scope=historic`)
  })

  it('deletes a broker', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse(undefined))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.deleteBroker('XPI')

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/brokers/XPI`)
    expect(init?.method).toBe('DELETE')
  })

  it('posts a mensais bill create request', async () => {
    const requestBody: RecurringBillCreateDto = {
      dueDay: 10,
      description: 'INSS',
      value: 850,
      area: 'Brasil',
      note: '',
    }
    const responseBody: RecurringBillDto = {
      id: 'b1',
      status: 'Unset',
      nitNumber: null,
      minimumWageValue: null,
      lastPaidCategoryId: null,
      ...requestBody,
    }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.createMensaisBill(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/mensais`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('puts a mensais bill update', async () => {
    const requestBody: RecurringBillUpdateDto = {
      dueDay: 10,
      description: 'INSS',
      value: 900,
      area: 'Brasil',
      note: '',
      nitNumber: null,
      minimumWageValue: null,
      status: 'Paid',
    }
    const responseBody: RecurringBillDto = {
      id: 'b1',
      dueDay: 10,
      description: 'INSS',
      area: 'Brasil',
      note: '',
      nitNumber: null,
      minimumWageValue: null,
      lastPaidCategoryId: null,
      value: 900,
      status: 'Paid',
    }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updateMensaisBill('b1', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/mensais/b1`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('posts a mensais bill status update', async () => {
    const requestBody: RecurringBillStatusUpdateDto = { status: 'Paid' }
    const responseBody: RecurringBillDto = {
      id: 'b1',
      dueDay: 10,
      description: 'INSS',
      area: 'Brasil',
      note: '',
      nitNumber: null,
      minimumWageValue: null,
      lastPaidCategoryId: null,
      value: 850,
      status: 'Paid',
    }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updateMensaisBillStatus('b1', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/mensais/b1/status`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('posts a mensais bill paid request with its expense', async () => {
    const requestBody = {
      expense: {
        date: '2026-10-10',
        description: 'Council Tax',
        value: 120,
        categoryId: 'cat-1',
        paymentSourceBankId: 'bank-1',
      },
    }
    const responseBody: RecurringBillDto = {
      id: 'b2',
      dueDay: 15,
      description: 'Council Tax',
      area: 'UK',
      note: '',
      nitNumber: null,
      minimumWageValue: null,
      lastPaidCategoryId: null,
      value: 120,
      status: 'Paid',
    }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.markMensaisBillPaid('b2', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/mensais/b2/paid`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('deletes a mensais bill', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse(undefined))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.deleteMensaisBill('b1')

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/mensais/b1`)
    expect(init?.method).toBe('DELETE')
  })

  it('posts a mensais reset-to-unset request', async () => {
    const responseBody: RecurringBillDto[] = [
      {
        id: 'b1',
        dueDay: 10,
        description: 'INSS',
        area: 'Brasil',
        note: '',
        nitNumber: null,
        minimumWageValue: null,
        lastPaidCategoryId: null,
        value: 850,
        status: 'Unset',
      },
    ]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.resetMensaisToUnset()

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/mensais/reset`)
    expect(init?.method).toBe('POST')
  })

  it('calls the investment snapshots endpoint for a given year/month', async () => {
    const responseBody: InvestmentSnapshotDto[] = [
      { accountId: 'a1', accountName: 'ChaseSave', isLiability: false, year: 2026, month: 7, value: 1000 },
    ]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getInvestmentSnapshots(2026, 7)

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/investment-snapshots/2026/7`)
  })

  it('puts an investment snapshot value update', async () => {
    const requestBody: InvestmentSnapshotValueUpdateDto = { value: 1200 }
    const responseBody: InvestmentSnapshotDto = {
      accountId: 'a1',
      accountName: 'ChaseSave',
      isLiability: false,
      year: 2026,
      month: 7,
      value: 1200,
    }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.saveInvestmentSnapshotValue(2026, 7, 'a1', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/investment-snapshots/2026/7/accounts/a1`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('gets the category list', async () => {
    const responseBody: CategoryDto[] = [
      category('category-mercado', 'Mercado'),
      category('category-investimento', 'Investimento', { isInvestment: true }),
    ]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getCategories()

    const [url] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/categories`)
  })

  it('posts a balance adjustment create request', async () => {
    const requestBody: BalanceAdjustmentCreateDto = {
      date: '2026-07-25',
      targetBalance: 2340.17,
      note: 'Matched against July statement',
    }
    const responseBody: BalanceAdjustmentDto = {
      id: 'a1',
      bankId: 'Barclays',
      bankName: 'Barclays',
      delta: -4.2,
      ...requestBody,
    }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.createBalanceAdjustment('Barclays', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts/Barclays/adjustments`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('puts a balance adjustment update', async () => {
    const requestBody: BalanceAdjustmentUpdateDto = {
      date: '2026-07-25',
      targetBalance: 120,
      note: 'Corrected',
    }
    const responseBody: BalanceAdjustmentDto = {
      id: 'a1',
      bankId: 'Barclays',
      bankName: 'Barclays',
      delta: 20,
      ...requestBody,
    }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updateBalanceAdjustment('Barclays', 'a1', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts/Barclays/adjustments/a1`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('deletes a balance adjustment', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse(undefined))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.deleteBalanceAdjustment('Barclays', 'a1')

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts/Barclays/adjustments/a1`)
    expect(init?.method).toBe('DELETE')
  })

  it('calls sync-status endpoint', async () => {
    const responseBody: SyncStatusResponseDto = {
      cashFlow: { state: 'Idle', lastError: null, lastSuccessfulSaveUtc: null },
      investment: {
        state: 'Failed',
        lastError: 'Drive request failed with a transient status (503 ServiceUnavailable).',
        lastSuccessfulSaveUtc: '2026-08-13T09:12:04Z',
      },
    }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getSyncStatus()

    const [url] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/sync-status`)
  })

  it('calls payments-due endpoint', async () => {
    const responseBody = [{ type: 'Mensais', name: 'Internet', dueDate: '2026-09-05', daysRemaining: 3 }]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getPaymentsDue()

    const [url] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/payments-due`)
  })

  it('calls the calendar status endpoint', async () => {
    const responseBody: CalendarConnectionStatusDto = {
      connected: true,
      accountEmail: 'user@gmail.com',
      calendarName: 'Financial Calendar',
      calendarId: 'abc123@group.calendar.google.com',
      connectedAtUtc: '2026-09-01T10:00:00Z',
      disconnectReason: null,
    }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getCalendarStatus()

    const [url] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/integrations/calendar/status`)
  })

  it('posts to the calendar disconnect endpoint', async () => {
    const responseBody: CalendarDisconnectResultDto = { remoteCleanupSucceeded: true }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.disconnectCalendar()

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/integrations/calendar/disconnect`)
    expect(init?.method).toBe('POST')
  })

  it('calls the calendar sync-status list endpoint', async () => {
    const responseBody: CreditCardCalendarSyncStatusDto[] = [
      { creditCardId: 'c1', state: 'Synced', lastSuccessfulSyncUtc: '2026-09-01T10:00:00Z', lastError: null },
    ]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getCalendarSyncStatuses()

    const [url] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/integrations/calendar/credit-cards/sync-status`)
  })

  it('posts to a single card resync endpoint', async () => {
    const responseBody: CreditCardCalendarSyncStatusDto = {
      creditCardId: 'c1',
      state: 'Synced',
      lastSuccessfulSyncUtc: '2026-09-01T10:00:00Z',
      lastError: null,
    }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.resyncCreditCardCalendar('c1')

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/integrations/calendar/credit-cards/c1/resync`)
    expect(init?.method).toBe('POST')
  })

  it('posts to the resync-all endpoint', async () => {
    const responseBody: CreditCardCalendarSyncStatusDto[] = []
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.resyncAllCalendars()

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/integrations/calendar/resync-all`)
    expect(init?.method).toBe('POST')
  })

  it('builds the calendar connect url without making a network call', () => {
    const fetchMock = vi.fn()
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    const url = client.buildCalendarConnectUrl()

    expect(url).toBe(`${API_BASE_URL}/integrations/calendar/connect`)
    expect(fetchMock).not.toHaveBeenCalled()
  })

  it('throws the problem-details "title" message when the API returns one with no "detail"', async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: false,
      status: 404,
      statusText: 'Not Found',
      text: async () => JSON.stringify({ title: 'Resource not found' }),
    } as Response)
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await expect(client.getNavigationTree()).rejects.toThrow('Resource not found')
  })

  it('gets credits by broker', async () => {
    const responseBody: CreditDto[] = [
      {
        id: 'c1', type: 'Dividend', value: 10, withheld: 0, intermediationFee: 0, netAmount: 10, date: '2026-07-01T00:00:00Z', currency: 'GBP', fxRateSnapshot: null,
        sharesForDividend: null, attributedShares: null, averageCostPerShare: null, investedAmount: null, priceOnDate: null, marketValueOnDate: null, yieldOnInvested: null, yieldOnMarket: null,
      },
    ]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getCreditsByBroker('XPI')

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/credits/broker/XPI?scope=active`)
  })

  it('gets credits by portfolio', async () => {
    const responseBody: CreditDto[] = []
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getCreditsByPortfolio('XPI', 'Default')

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/credits/portfolio/XPI/Default?scope=active`)
  })

  it('gets transactions by broker', async () => {
    const responseBody: TransactionSummaryItemDto[] = [{ assetName: 'BCIA11', type: 'Buy', netCash: -100, date: '2026-07-01T00:00:00Z' }]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getTransactionsByBroker('XPI')

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/transactions/broker/XPI?scope=active`)
  })

  it('gets transactions by portfolio', async () => {
    const responseBody: TransactionSummaryItemDto[] = []
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getTransactionsByPortfolio('XPI', 'Default')

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/transactions/portfolio/XPI/Default?scope=active`)
  })

  it('posts an archive-asset request', async () => {
    const requestBody: ArchiveAssetRequestDto = {
      brokerName: 'XPI',
      sourcePortfolioName: 'Default',
      assetName: 'CLOSEDASSET',
      destinationPortfolioName: 'Uncategorized',
    }
    const responseBody = { name: 'CLOSEDASSET', portfolioName: 'Uncategorized' } as AssetDetailsDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.archiveAsset(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/assets/archive`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('gets the admin portfolios list', async () => {
    const responseBody: PortfolioDto[] = [{ name: 'Default', brokerName: 'XPI', brokerStatus: 'Active', assetCount: 3, arcaBucket: null }]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getAdminPortfolios()

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/portfolios`)
  })

  it('posts a portfolio create request', async () => {
    const requestBody: PortfolioCreateDto = { brokerName: 'XPI', name: 'ISA', arcaBucket: null }
    const responseBody: PortfolioDto = { name: 'ISA', brokerName: 'XPI', brokerStatus: 'Active', assetCount: 0, arcaBucket: null }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.createPortfolio(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/portfolios`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('puts a portfolio update, defaulting to scope=active', async () => {
    const requestBody: PortfolioUpdateDto = { name: 'ISA Renamed', arcaBucket: null }
    const responseBody: PortfolioDto = { name: 'ISA Renamed', brokerName: 'XPI', brokerStatus: 'Active', assetCount: 0, arcaBucket: null }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updatePortfolio('XPI', 'ISA', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/portfolios/XPI/ISA?scope=active`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('puts a portfolio update, scoped to historic', async () => {
    const requestBody: PortfolioUpdateDto = { name: 'Archived', arcaBucket: null }
    const responseBody: PortfolioDto = { name: 'Archived', brokerName: 'XPI', brokerStatus: 'Historic', assetCount: 0, arcaBucket: null }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updatePortfolio('XPI', 'Old', requestBody, 'historic')

    const [url] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/portfolios/XPI/Old?scope=historic`)
  })

  it('gets the admin assets list', async () => {
    const responseBody = [{ name: 'BCIA11', brokerName: 'XPI', portfolioName: 'Default', brokerStatus: 'Active' }] as AssetAdminDto[]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getAdminAssets()

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/assets`)
  })

  it('posts an asset create request', async () => {
    const requestBody = { brokerName: 'XPI', portfolioName: 'Default', name: 'BCIA11' } as AssetAdminCreateDto
    const responseBody = { name: 'BCIA11', brokerName: 'XPI', portfolioName: 'Default', brokerStatus: 'Active' } as AssetAdminDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.createAsset(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/assets`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('puts an asset update, defaulting to scope=active', async () => {
    const requestBody = { name: 'BCIA11 Renamed' } as AssetAdminUpdateDto
    const responseBody = { name: 'BCIA11 Renamed', brokerName: 'XPI', portfolioName: 'Default', brokerStatus: 'Active' } as AssetAdminDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updateAsset('XPI', 'Default', 'BCIA11', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/assets/XPI/Default/BCIA11?scope=active`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('puts an asset update, scoped to historic', async () => {
    const requestBody = { name: 'CLOSEDASSET Renamed' } as AssetAdminUpdateDto
    const responseBody = { name: 'CLOSEDASSET Renamed', brokerName: 'XPI', portfolioName: 'Uncategorized', brokerStatus: 'Historic' } as AssetAdminDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updateAsset('XPI', 'Uncategorized', 'CLOSEDASSET', requestBody, 'historic')

    const [url] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/assets/XPI/Uncategorized/CLOSEDASSET?scope=historic`)
  })

  it('puts a transaction update', async () => {
    const requestBody: TransactionUpdateDto = {
      id: 'tx1',
      brokerName: 'XPI',
      portfolioName: 'Default',
      assetName: 'BCIA11',
      scope: 'active',
      type: 'Buy',
      date: '2026-07-01T00:00:00Z',
      fees: 0,
      withheld: 0,
      amount: null,
      balanceBefore: null,
      quantity: 10,
      unitPrice: 10,
    }
    const responseBody = { name: 'BCIA11' } as AssetDetailsDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updateTransaction(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/transactions`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('deletes a transaction', async () => {
    const requestBody: TransactionDeleteDto = { id: 'tx1', brokerName: 'XPI', portfolioName: 'Default', assetName: 'BCIA11', scope: 'active' }
    const responseBody = { name: 'BCIA11' } as AssetDetailsDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.deleteTransaction(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/transactions`)
    expect(init?.method).toBe('DELETE')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('posts a credit create request', async () => {
    const requestBody: CreditCreateDto = { brokerName: 'XPI', portfolioName: 'Default', assetName: 'BCIA11', scope: 'active', type: 'Dividend', value: 10, withheld: 0, intermediationFee: 0, date: '2026-07-01T00:00:00Z', sharesForDividend: null }
    const responseBody = { name: 'BCIA11' } as AssetDetailsDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.addCredit(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/credits`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('puts a credit update', async () => {
    const requestBody: CreditUpdateDto = { id: 'c1', brokerName: 'XPI', portfolioName: 'Default', assetName: 'BCIA11', scope: 'active', type: 'Dividend', value: 12, withheld: 0, intermediationFee: 0, date: '2026-07-01T00:00:00Z', sharesForDividend: null }
    const responseBody = { name: 'BCIA11' } as AssetDetailsDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updateCredit(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/credits`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('deletes a credit', async () => {
    const requestBody: CreditDeleteDto = { id: 'c1', brokerName: 'XPI', portfolioName: 'Default', assetName: 'BCIA11', scope: 'active' }
    const responseBody = { name: 'BCIA11' } as AssetDetailsDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.deleteCredit(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/credits`)
    expect(init?.method).toBe('DELETE')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('puts a manual asset price', async () => {
    const requestBody: SetAssetPriceDto = { brokerName: 'XPI', portfolioName: 'Default', assetName: 'BCIA11', date: '2026-07-01', price: 12.5, currency: null, sourceReference: null }
    const responseBody = { name: 'BCIA11' } as AssetDetailsDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.setAssetPrice(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/prices`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('deletes a manual asset price', async () => {
    const requestBody: DeleteAssetPriceDto = { brokerName: 'XPI', portfolioName: 'Default', assetName: 'BCIA11', date: '2026-07-01' }
    const responseBody = { name: 'BCIA11' } as AssetDetailsDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.deleteAssetPrice(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/prices`)
    expect(init?.method).toBe('DELETE')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('gets dividend history', async () => {
    const responseBody: DividendHistoryItemDto[] = [{ date: '2026-07-01T00:00:00Z', type: 'Dividend', value: 1.5 }]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getDividendHistory('BCIA11', 'BVMF')

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/dividends/BCIA11/history?exchange=BVMF`)
  })

  it('gets investment snapshot suggestions', async () => {
    const responseBody = { suggestions: [], notUpdated: [] } as InvestmentSnapshotSuggestionsDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getInvestmentSnapshotSuggestions(2026, 7)

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/investment-snapshots/2026/7/suggestions`)
  })

  it('gets category totals by month', async () => {
    const responseBody: CategoryTotalDto[] = [categoryTotal('mercado', 'Mercado', { totalValue: 250 })]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getCategoryTotalsByMonth(2026, 7)

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/expenses/month/2026/7/category-totals`)
  })

  it('gets the income source list', async () => {
    const responseBody: IncomeSourceDto[] = [{ id: 'is1', name: 'Salary', group: 'Salary', isActive: true, potsAccountId: null, hasReferences: false }]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getIncomeSources()

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/income-sources`)
  })

  it('posts an income source create request', async () => {
    const requestBody: IncomeSourceCreateDto = { name: 'Salary', group: 'Salary', isActive: true, potsAccountId: null }
    const responseBody: IncomeSourceDto = { id: 'is1', ...requestBody, hasReferences: false }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.createIncomeSource(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/income-sources`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('puts an income source update', async () => {
    const requestBody: IncomeSourceUpdateDto = { name: 'Salary Renamed', group: 'Salary', isActive: true, potsAccountId: null }
    const responseBody: IncomeSourceDto = { id: 'is1', ...requestBody, hasReferences: false }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updateIncomeSource('is1', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/income-sources/is1`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('deletes an income source', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse(undefined))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.deleteIncomeSource('is1')

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/income-sources/is1`)
    expect(init?.method).toBe('DELETE')
  })

  it('posts a category create request', async () => {
    const requestBody: CategoryCreateDto = { name: 'Lazer', active: true, isInvestment: false, isTithe: false, parentId: null }
    const responseBody: CategoryDto = category('category-lazer', requestBody.name)
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.createCategory(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/categories`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('puts a category update', async () => {
    const requestBody: CategoryUpdateDto = { name: 'Lazer Renamed', active: true, isInvestment: false, isTithe: false, parentId: null }
    const responseBody: CategoryDto = category('category-lazer', requestBody.name)
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updateCategory('category-lazer', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/categories/category-lazer`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('deletes a category', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse(undefined))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.deleteCategory('category-lazer', false)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/categories/category-lazer`)
    expect(init?.method).toBe('DELETE')
  })

  it('deletes a category moving what it holds to its parent', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse(undefined))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.deleteCategory('category-lazer', true)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/categories/category-lazer?moveToParent=true`)
    expect(init?.method).toBe('DELETE')
  })

  it('gets the investment account list', async () => {
    const responseBody: InvestmentAccountDto[] = [
      { id: 'ia1', name: 'ChaseSave', isActive: true, isLiability: false, hasNonZeroInvestmentSnapshot: false, creditCardId: null, potsAccountId: null, savingsAccountId: null, source: 'None' },
    ]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getInvestmentAccounts()

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/investment-accounts`)
  })

  it('posts an investment account create request', async () => {
    const requestBody: InvestmentAccountCreateDto = { name: 'ChaseSave', isActive: true, isLiability: false, creditCardId: null, potsAccountId: null, savingsAccountId: null, source: 'None' }
    const responseBody: InvestmentAccountDto = { id: 'ia1', ...requestBody, hasNonZeroInvestmentSnapshot: false }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.createInvestmentAccount(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/investment-accounts`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('puts an investment account update', async () => {
    const requestBody: InvestmentAccountUpdateDto = { name: 'ChaseSave Renamed', isActive: true, isLiability: false, creditCardId: null, potsAccountId: null, savingsAccountId: null, source: 'None' }
    const responseBody: InvestmentAccountDto = { id: 'ia1', ...requestBody, hasNonZeroInvestmentSnapshot: false }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updateInvestmentAccount('ia1', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/investment-accounts/ia1`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('deletes an investment account', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse(undefined))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.deleteInvestmentAccount('ia1')

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/investment-accounts/ia1`)
    expect(init?.method).toBe('DELETE')
  })

  it('gets the asset lines', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse([]))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getAssetLines()

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/asset-lines`)
  })

  it('gets the brokers an asset line can link to', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse([]))

    await createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock }).getAssetLineBrokers()

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/asset-lines/brokers`)
  })

  it.each([
    ['creates', 'POST', '/asset-lines', (client: FinancialApiClient) => client.createAssetLine(ASSET_LINE_REQUEST), ASSET_LINE_REQUEST],
    ['updates', 'PUT', '/asset-lines/l1', (client: FinancialApiClient) => client.updateAssetLine('l1', ASSET_LINE_REQUEST), ASSET_LINE_REQUEST],
    ['moves', 'POST', '/asset-lines/l1/move', (client: FinancialApiClient) => client.moveAssetLine('l1', { direction: 'Up' }), { direction: 'Up' }],
  ])('%s an asset line', async (_, method, path, call, body) => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse({}))

    await call(createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock }))

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}${path}`)
    expect(init?.method).toBe(method)
    expect(JSON.parse(init?.body as string)).toEqual(body)
  })

  it('deletes an asset line', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse(undefined))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.deleteAssetLine('l1')

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/asset-lines/l1`)
    expect(init?.method).toBe('DELETE')
  })

  it.each([
    ['lists the records', undefined, '/asset-records', (client: FinancialApiClient) => client.getAssetRecords(), undefined],
    ['gets a new record', undefined, '/asset-records/new', (client: FinancialApiClient) => client.getNewAssetRecord(), undefined],
    ['gets a record', undefined, '/asset-records/r1', (client: FinancialApiClient) => client.getAssetRecord('r1'), undefined],
    ['suggests values', undefined, '/asset-records/suggestions?date=2027-01-01', (client: FinancialApiClient) => client.getAssetSuggestions('2027-01-01'), undefined],
    ['creates a record', 'POST', '/asset-records', (client: FinancialApiClient) => client.createAssetRecord(ASSET_RECORD_REQUEST), ASSET_RECORD_REQUEST],
    ['updates a record', 'PUT', '/asset-records/r1', (client: FinancialApiClient) => client.updateAssetRecord('r1', ASSET_RECORD_REQUEST), ASSET_RECORD_REQUEST],
    ['deletes a record', 'DELETE', '/asset-records/r1', (client: FinancialApiClient) => client.deleteAssetRecord('r1'), undefined],
  ])('asset records: %s', async (_, method, path, call, body) => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse({}))

    await call(createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock }))

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}${path}`)
    expect(init?.method).toBe(method)
    expect(init?.body && JSON.parse(init.body as string)).toEqual(body)
  })

  it('gets the default group summary by month', async () => {
    const responseBody: AccountGroupSummaryDto = {
      year: 2026,
      month: 7,
      members: [
        accountGroupMember({ accountId: 'b1', name: 'Barclays', templateName: 'Bank', balance: 1500, roundUpTotal: 0.5 }),
      ],
      totals: [{ currency: 'GBP', balance: 1500, roundUpTotal: 0.5, cashbackTotal: 0, cardOutstandingTotal: 0 }],
      categoryTotalsSum: 320,
      incomeTotals: [{ incomeSourceId: 's1', name: 'Salary', netValue: 2000, grossValue: 2500 }],
      totalIncoming: 2000,
    }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getDefaultGroupSummary(2026, 7)

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/accounts/groups/default/summary/2026/7`)
  })

  it('gets the accounts grouped by template for a month', async () => {
    const responseBody: AccountTemplateGroupDto[] = [
      {
        templateName: 'Pots',
        members: [
          accountGroupMember({ accountId: 'reserva', name: 'Reserva', templateName: 'Pots', balance: 704.08 }),
        ],
        totals: [{ currency: 'GBP', total: 704.08, cashbackTotal: null, openStatementTotal: null, nextStatementPotLinkedTotal: null, potLinkedOwedTotal: null }],
      },
    ]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getAccountTemplateGroups(2026, 7)

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/accounts/groups/by-template/2026/7`)
  })

  it('gets every account', async () => {
    const responseBody: AccountDto[] = [
      account({ id: 'a1', name: 'Barclays' }),
    ]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getAccounts()

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/accounts`)
  })

  it('gets the account templates', async () => {
    const responseBody: AccountTemplateDto[] = [{ name: 'Bank', currencies: ['GBP'], capabilities: ['HasOpeningBalance'] }]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getAccountTemplates()

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/accounts/templates`)
  })

  it('posts an account create request', async () => {
    const requestBody: AccountCreateDto = {
      templateName: 'Bank',
      name: 'Monzo',
      currency: 'GBP',
      openingBalance: 250,
      balanceStartDate: '2026-10-24',
      roundUpEnabled: true,
      cashbackEnabled: null,
      cashbackRatePercent: null,
      roundUpDestination: null,
      cashbackDestination: null,
      categoryId: null,
      savings: null,
      currencies: null,
      otherParticipant: null,
      statementClosingDay: null,
      paymentDueDays: null,
      tracksZeroPercentOffers: false,
      zeroPercentOfferMinimumPurchase: null,
      zeroPercentOfferMonths: null,
      minimumPaymentPercentage: null,
      lowestMinimumPayment: null,
      tracksPendingCharges: false,
    }
    const responseBody = account({ id: 'a9', name: 'Monzo' })
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.createAccount(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('puts an account update', async () => {
    const requestBody: AccountUpdateDto = {
      templateName: 'Bank',
      name: 'Monzo',
      currency: 'GBP',
      openingBalance: 250,
      balanceStartDate: '2026-10-24',
      roundUpEnabled: true,
      cashbackEnabled: null,
      cashbackRatePercent: null,
      roundUpDestination: null,
      cashbackDestination: null,
      categoryId: null,
      savings: null,
      currencies: null,
      otherParticipant: null,
      statementClosingDay: null,
      paymentDueDays: null,
      tracksZeroPercentOffers: false,
      zeroPercentOfferMinimumPurchase: null,
      zeroPercentOfferMonths: null,
      minimumPaymentPercentage: null,
      lowestMinimumPayment: null,
      tracksPendingCharges: false,
      isActive: false,
    }
    const responseBody = account({ id: 'a9', name: 'Monzo', isActive: false })
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updateAccount('a9', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts/a9`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('deletes an account', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse(undefined))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.deleteAccount('a9')

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts/a9`)
    expect(init?.method).toBe('DELETE')
  })

  it('gets one account for a month', async () => {
    const responseBody = accountDetail({ id: 'a1', name: 'Barclays' })
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getAccount('a1', 2026, 10)

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/accounts/a1/2026/10`)
  })

  it('gets the statements of one card account', async () => {
    const responseBody = [
      { id: 's1', year: 2026, month: 10, total: 30, isPaid: false, dueDate: null, paidOn: null, paidFromAccountName: null },
    ]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getAccountStatements('a1')

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/accounts/a1/statements`)
  })

  it('gets the breakdown of one card account', async () => {
    const responseBody = cardBreakdown()
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await expect(client.getCardBreakdown('a1')).resolves.toEqual(responseBody)

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/accounts/a1/breakdown`)
  })

  it('puts a statement due date by account, year and month', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(null, { status: 204 }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.setStatementDueDate('a1', 2026, 10, { dueDate: null })

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts/a1/statements/2026/10/due-date`)
    expect(init?.method).toBe('PUT')
    expect(init?.body).toBe(JSON.stringify({ dueDate: null }))
  })

  it('puts a statement minimum payment, and null to clear it', async () => {
    const fetchMock = vi.fn().mockImplementation(() => Promise.resolve(new Response(null, { status: 204 })))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.setStatementMinimumPayment('a1', 2026, 11, 7.5)
    await client.setStatementMinimumPayment('a1', 2026, 11, null)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts/a1/statements/2026/11/minimum-payment`)
    expect(init?.method).toBe('PUT')
    expect(init?.body).toBe(JSON.stringify({ minimumPayment: 7.5 }))
    expect(fetchMock.mock.calls[1][1]?.body).toBe(JSON.stringify({ minimumPayment: null }))
  })

  it('reads every account\'s rows of a month', async () => {
    const responseBody = [{ accountId: 'a1', accountName: 'Barclays', accountCurrency: 'GBP', accountIsActive: true, transaction: { id: 'e1' } }]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getMonthTransactions(2026, 10)

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/accounts/transactions/2026/10`)
  })

  it('reads the pots of a Pots account at the end of a month', async () => {
    const responseBody = { potsAccountId: 'p1', savingsAccountId: null, currency: 'GBP', total: 30, pots: [] }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getPots('p1', 2026, 10)

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/accounts/p1/pots/2026/10`)
  })

  it.each([
    ['createPotDeposit', (client: ReturnType<typeof createFinancialApiClient>, body: never) => client.createPotDeposit('p1', body), 'POST', '/accounts/p1/deposits'],
    ['updatePotDeposit', (client: ReturnType<typeof createFinancialApiClient>, body: never) => client.updatePotDeposit('p1', 'op1', body), 'PUT', '/accounts/p1/deposits/op1'],
    ['createPotWithdrawal', (client: ReturnType<typeof createFinancialApiClient>, body: never) => client.createPotWithdrawal('p1', body), 'POST', '/accounts/p1/withdrawals'],
    ['updatePotWithdrawal', (client: ReturnType<typeof createFinancialApiClient>, body: never) => client.updatePotWithdrawal('p1', 'op1', body), 'PUT', '/accounts/p1/withdrawals/op1'],
  ])('%s sends the request to its route', async (_, call, method, path) => {
    const requestBody = { amount: 90 } as never
    const responseBody = { operationId: 'op1' }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await call(client, requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}${path}`)
    expect(init?.method).toBe(method)
    expect(JSON.parse(init?.body as string)).toEqual({ amount: 90 })
  })

  it('reads and deletes a pot operation', async () => {
    const fetchMock = vi
      .fn()
      .mockResolvedValueOnce(okResponse({ operationId: 'op1' }))
      .mockResolvedValueOnce(new Response(null, { status: 204 }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await expect(client.getPotOperation('op1')).resolves.toEqual({ operationId: 'op1' })
    await client.deletePotOperation('op1')

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/accounts/operations/op1`)
    expect(fetchMock.mock.calls[1][0]).toBe(`${API_BASE_URL}/accounts/operations/op1`)
    expect(fetchMock.mock.calls[1][1]?.method).toBe('DELETE')
  })

  it('puts the full pots list of a Pots account', async () => {
    const requestBody = { pots: [{ id: 'pot-1', name: 'Home', splitPercentage: 60, isActive: true }, { id: null, name: 'Trips', splitPercentage: 40, isActive: true }] }
    const fetchMock = vi.fn().mockResolvedValue(new Response(null, { status: 204 }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updatePots('p1', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts/p1/pots`)
    expect(new Headers(init?.headers).get('Content-Type')).toBe('application/json')
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('moves a charge to a later statement', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse({ id: 'c1' }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.moveChargeToStatement('c1', { year: 2026, month: 12 })

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/expenses/c1/move-to-statement`)
    expect(fetchMock.mock.calls[0][1]).toMatchObject({ method: 'POST', body: JSON.stringify({ year: 2026, month: 12 }) })
  })

  it('confirms a pending charge without a body', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse({ id: 'c1', isPending: false }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.confirmExpense('c1')

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/expenses/c1/confirm`)
    expect(fetchMock.mock.calls[0][1]).toMatchObject({ method: 'POST' })
    expect(fetchMock.mock.calls[0][1].body).toBeUndefined()
  })

  it('gets the transactions of one account for a month', async () => {
    const responseBody: AccountTransactionDto[] = [
      accountTransactionRow({ id: 't1', kind: 'Income', date: '2026-10-01', amount: 100, canEdit: true }),
    ]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getAccountTransactions('a1', 2026, 10)

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/accounts/a1/transactions/2026/10`)
  })

  it('searches all the transactions of one account with the filters in the body', async () => {
    const search = { types: ['Expense'], categoryPaths: null, description: 'tesco', cursor: 'next' }
    const fetchMock = vi.fn().mockResolvedValue(okResponse({ transactions: [] }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.searchAccountTransactions('a1', search)

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/accounts/a1/transactions/search`)
    expect(fetchMock.mock.calls[0][1]).toMatchObject({ method: 'POST', body: JSON.stringify(search) })
  })

  it.each([
    ['getTransferDestinations', 'transfer-destinations'],
    ['getTransferSources', 'transfer-sources'],
  ] as const)('%s lists the accounts a transfer can pair with', async (method, path) => {
    const responseBody: TransferAccountOptionDto[] = [{ id: 'a2', name: 'Chase', currency: 'GBP' }]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client[method]('a1')

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/accounts/a1/${path}`)
  })

  it('posts an account transfer', async () => {
    const requestBody: AccountTransferCreateDto = {
      date: '2026-10-05',
      sourceAccountId: 'a1',
      destinationAccountId: 'a2',
      amount: 200,
      destinationAmount: null,
      note: null,
    }
    const responseBody: AccountTransferDto = {
      id: 't1',
      date: '2026-10-05',
      sourceAccountId: 'a1',
      sourceAccountName: 'Barclays',
      sourceCurrency: 'GBP',
      destinationAccountId: 'a2',
      destinationAccountName: 'Chase',
      destinationCurrency: 'GBP',
      amount: 200,
      destinationAmount: 200,
      note: null,
    }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.createAccountTransfer(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts/transfers`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('puts an account transfer update', async () => {
    const requestBody: AccountTransferUpdateDto = {
      date: '2026-10-05',
      sourceAccountId: 'a1',
      destinationAccountId: 'a2',
      amount: 250,
      destinationAmount: null,
      note: 'Rent',
    }
    const fetchMock = vi.fn().mockResolvedValue(okResponse({}))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updateAccountTransfer('t1', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts/transfers/t1`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('deletes an account transfer', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse(undefined))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.deleteAccountTransfer('t1')

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts/transfers/t1`)
    expect(init?.method).toBe('DELETE')
  })

  it.each([
    ['records', 'POST', '/accounts/card-payments', (client: FinancialApiClient, body: CardPaymentRequest) => client.createCardPayment(body)],
    ['updates', 'PUT', '/accounts/card-payments/p1', (client: FinancialApiClient, body: CardPaymentRequest) => client.updateCardPayment('p1', body)],
  ])('%s a card payment through its own route', async (_, method, path, send) => {
    const requestBody = { cardId: 'paypal', bankId: 'barclays', date: '2026-11-17', amount: 78.01, note: null }
    const fetchMock = vi.fn().mockResolvedValue(okResponse({ transferId: 'p1', amount: 78.01, lines: [] }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    const result = await send(client, requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}${path}`)
    expect(init?.method).toBe(method)
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
    expect(result.transferId).toBe('p1')
  })

  it('deletes a card payment through its own route', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse(undefined))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.deleteCardPayment('p1')

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts/card-payments/p1`)
    expect(init?.method).toBe('DELETE')
  })

  it('posts a card credit refund to its own route', async () => {
    const responseBody = { id: 't7' }
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify(responseBody), { status: 200, headers: { 'Content-Type': 'application/json' } }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })
    const requestBody = { date: '2026-11-05', sourceAccountId: 'amex', destinationAccountId: 'barclays', amount: 35, destinationAmount: null, note: null }

    await client.createCardCreditRefund(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts/credit-refunds`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('adds a settlement entry through its account route', async () => {
    const responseBody = { id: 'e7' }
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify(responseBody), { status: 201, headers: { 'Content-Type': 'application/json' } }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })
    const requestBody = { date: '2026-10-17', description: 'Farmácia', note: null, paidBy: 'You', currency: 'BRL', amount: 150 }

    await client.createSettlementEntry('mae', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts/mae/settlement-entries`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('edits a settlement entry through its account route', async () => {
    const responseBody = { id: 'e7' }
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify(responseBody), { status: 200, headers: { 'Content-Type': 'application/json' } }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })
    const requestBody = { date: '2026-10-16', description: 'Mercado', note: 'metade', paidBy: 'Other', amount: 180, convertedValue: 25.6 }

    await client.updateSettlementEntry('mae', 'e7', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts/mae/settlement-entries/e7`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('settles through the account route', async () => {
    const responseBody = { id: 'e8' }
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify(responseBody), { status: 201, headers: { 'Content-Type': 'application/json' } }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })
    const requestBody = { date: '2026-11-07', description: 'Settlement', note: null, paidBy: 'Other', currency: 'BRL', amount: 167.88, convertedValue: 7.94 }

    await client.settleAccount('mae', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts/mae/settlements`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('deletes a settlement entry through its account route, accepting the empty 204', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(null, { status: 204 }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await expect(client.deleteSettlementEntry('mae', 'e7')).resolves.toBeUndefined()

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts/mae/settlement-entries/e7`)
    expect(init?.method).toBe('DELETE')
  })

  it.each([
    ['creates', 'POST', '/accounts/b1/payments', (client: FinancialApiClient) => client.createExternalPayment('b1', { direction: 'In', date: '2026-11-12', description: 'Gift', amount: 20 })],
    ['updates', 'PUT', '/accounts/b1/payments/x1', (client: FinancialApiClient) => client.updateExternalPayment('b1', 'x1', { date: '2026-11-12', description: 'Gift', amount: 20 })],
  ])('%s a pay-in or pay-out through its account route', async (_, method, path, call) => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify({ id: 'x1' }), { status: 200, headers: { 'Content-Type': 'application/json' } }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await expect(call(client)).resolves.toEqual({ id: 'x1' })

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}${path}`)
    expect(init?.method).toBe(method)
    expect(JSON.parse(init?.body as string)).toMatchObject({ description: 'Gift', amount: 20 })
  })

  it('deletes a pay-in or pay-out through its account route, accepting the empty 204', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(null, { status: 204 }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await expect(client.deleteExternalPayment('b1', 'x1')).resolves.toBeUndefined()

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts/b1/payments/x1`)
    expect(init?.method).toBe('DELETE')
  })

  const CREDIT_TARGET = { kind: 'Credit', year: null, month: null, chargeId: null, amount: 5 }

  it.each([
    ['reads', 'GET', undefined, (client: FinancialApiClient) => client.getRefundApplication('r 1')],
    ['applies', 'PUT', { targets: [CREDIT_TARGET] }, (client: FinancialApiClient) => client.applyRefund('r 1', { targets: [CREDIT_TARGET] })],
    ['removes the choice of', 'DELETE', undefined, (client: FinancialApiClient) => client.removeRefundChoice('r 1')],
  ])('%s a refund through its refund-application route', async (_, method, body, call) => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify({ expenseId: 'r 1' }), { status: 200, headers: { 'Content-Type': 'application/json' } }))

    await expect(call(createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock }))).resolves.toEqual({ expenseId: 'r 1' })

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/expenses/r%201/refund-application`)
    expect(init?.method ?? 'GET').toBe(method)
    expect(init?.body && JSON.parse(init.body as string)).toEqual(body)
  })

  it('deletes a card credit refund through its own route, accepting the empty 204', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(null, { status: 204 }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await expect(client.deleteCardCreditRefund('t7')).resolves.toBeUndefined()

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/accounts/credit-refunds/t7`)
    expect(init?.method).toBe('DELETE')
  })

  it('reads the cards in credit', async () => {
    const responseBody = [{ accountId: 'amex', name: 'BA Amex', currency: 'GBP', isActive: true, credit: 35 }]
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify(responseBody), { status: 200, headers: { 'Content-Type': 'application/json' } }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getCardsInCredit()

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/accounts/cards-in-credit`)
  })

  it('throws an ApiError with the network failure status when the request cannot reach the server', async () => {
    const fetchMock = vi.fn().mockRejectedValue(new TypeError('Failed to fetch'))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await expect(client.getAccounts()).rejects.toMatchObject({ name: 'ApiError', status: 0, message: 'Failed to fetch' })
  })

  it('posts an expense create request', async () => {
    const requestBody: ExpenseCreateDto = {
      categoryId: 'category-mercado',
      date: '2026-07-01',
      description: 'Groceries',
      value: 100,
      countsAsTithe: true,
      offerEndDate: null,
      isPending: false,
      creditCardId: null,
      invoiceDate: null,
      paymentSourceBankId: null,
      roundUpAmount: null,
      cashbackAmount: null,
    }
    const responseBody = { id: 'e1', categoryName: 'Mercado', paymentStatus: 'ImmediatePayment', ...requestBody } as ExpenseDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.createExpense(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/expenses`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('puts an expense update', async () => {
    const requestBody: ExpenseUpdateDto = {
      categoryId: 'category-mercado',
      date: '2026-07-01',
      description: 'Groceries',
      value: 120,
      countsAsTithe: true,
      offerEndDate: null,
      isPending: false,
      creditCardId: null,
      invoiceDate: null,
      paymentSourceBankId: null,
      roundUpAmount: null,
      cashbackAmount: null,
    }
    const responseBody = { id: 'e1', categoryName: 'Mercado', paymentStatus: 'ImmediatePayment', ...requestBody } as ExpenseDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updateExpense('e1', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/expenses/e1`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('deletes an expense', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse(undefined))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.deleteExpense('e1')

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/expenses/e1`)
    expect(init?.method).toBe('DELETE')
  })

  it('gets incomes by month', async () => {
    const responseBody: IncomeDto[] = []
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getIncomesByMonth(2026, 7)

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/incomes/month/2026/7`)
  })

  it('gets tithe summary by month', async () => {
    const responseBody: TitheSummaryDto = { income: 1000, investmentIncome: 0, incomeBase: 1000, calculatedTithe: 100, tithePaid: 100, titheBalance: 0, carryForward: null }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getTitheSummaryByMonth(2026, 7)

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/tithe/month/2026/7`)
  })

  it('[AC P61-F03-tithe-tab-and-history-04] gets the tithe months of a year', async () => {
    const responseBody: TitheMonthDto[] = [
      { year: 2026, month: 1, summary: { income: 1000, investmentIncome: 0, incomeBase: 1000, calculatedTithe: 100, tithePaid: 100, titheBalance: 0, carryForward: null } },
    ]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getTitheYear(2026)

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/tithe/year/2026`)
  })

  it('puts a tithe carry-forward update', async () => {
    const requestBody: TitheCarryForwardUpdateDto = { included: true }
    const responseBody: TitheSummaryDto = { income: 1000, investmentIncome: 0, incomeBase: 1000, calculatedTithe: 100, tithePaid: 150, titheBalance: 0, carryForward: { amount: 50, fromMonth: 6, fromYear: 2026, included: true } }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updateTitheCarryForward(2026, 7, requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/tithe/month/2026/7/carry-forward`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('gets the tithe settings', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse({ investmentIncomeIgnoredThrough: '2026-12-01' }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    const settings = await client.getTitheSettings()

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/tithe/settings`)
    expect(settings.investmentIncomeIgnoredThrough).toBe('2026-12-01')
  })

  it('puts the tithe settings', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse({ investmentIncomeIgnoredThrough: null }))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updateTitheSettings({ investmentIncomeIgnoredThrough: null })

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/tithe/settings`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual({ investmentIncomeIgnoredThrough: null })
  })

  it('posts an income create request', async () => {
    const requestBody: IncomeCreateDto = {
      incomeSourceId: 'is1',
      date: '2026-07-01',
      netValue: 3000,
      bankId: null,
      description: null,
      grossValue: null,
      potsAccountId: null,
      fundingLines: null,
    }
    const responseBody = { id: 'i1', incomeSourceName: 'Salary', ...requestBody } as IncomeDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.createIncome(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/incomes`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('puts an income update', async () => {
    const requestBody: IncomeUpdateDto = {
      incomeSourceId: 'is1',
      date: '2026-07-01',
      netValue: 3200,
      bankId: null,
      description: null,
      grossValue: null,
      potsAccountId: null,
      fundingLines: null,
    }
    const responseBody = { id: 'i1', incomeSourceName: 'Salary', ...requestBody } as IncomeDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.updateIncome('i1', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/incomes/i1`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('deletes an income', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse(undefined))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.deleteIncome('i1')

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/incomes/i1`)
    expect(init?.method).toBe('DELETE')
  })

  it('posts a mark-card-statement-paid request', async () => {
    const requestBody: MarkCardStatementPaidDto = { paymentSourceBankId: 'bank-barclays', date: null }
    const responseBody: CardStatementDto = {
      id: 'cs1',
      creditCardId: 'card-baamex',
      creditCardName: 'BaAmex',
      year: 2026,
      month: 7,
      isPaid: true, settledOn: null,
      outstandingTotal: 0,
      accumulatedOutstandingTotal: 0,
    }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.markCardStatementPaid('cs1', requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/card-statements/cs1/mark-paid`)
    expect(init?.method).toBe('POST')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('posts an unmark-card-statement-paid request', async () => {
    const responseBody: CardStatementDto = {
      id: 'cs1',
      creditCardId: 'card-baamex',
      creditCardName: 'BaAmex',
      year: 2026,
      month: 7,
      isPaid: false, settledOn: null,
      outstandingTotal: 100,
      accumulatedOutstandingTotal: 100,
    }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.unmarkCardStatementPaid('cs1')

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/card-statements/cs1/unmark-paid`)
    expect(init?.method).toBe('POST')
  })

  it('gets category totals for a year', async () => {
    const responseBody = { categoryTotals: [] } as unknown as CategoryTotalsAnnualDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getCategoryTotalsAnnualForYear(2026)

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/annual-summary/2026/category-totals`)
  })

  it('gets the investment annual result for a year', async () => {
    const responseBody = { accounts: [] } as unknown as InvestmentAnnualResultDto
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getInvestmentAnnualResultForYear(2026)

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/annual-summary/2026/investment-annual-result`)
  })

  it('gets the historic summary average from a year', async () => {
    const responseBody: CategoryAnnualAverageDto[] = [{ year: 2026, annualAverages: [historicAverage('Mercado', 250)] }]
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getHistoricSummaryAverageFromYear(2026)

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/annual-summary/2026/historic-summary-averages`)
  })

  it('gets the asset records up to a year', async () => {
    const responseBody = assetRecordComparison()
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    const comparison = await client.getAssetRecordComparison(2026)

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/annual-summary/2026/asset-records`)
    expect(comparison).toEqual(responseBody)
  })

  it('puts the reporting-currency enabled setting', async () => {
    const requestBody: SetReportingCurrencyEnabledRequestDto = { enabled: false }
    const responseBody: ReportingCurrencySettingDto = { currency: 'GBP', enabled: false }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(responseBody))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.setReportingCurrencyEnabled(requestBody)

    const [url, init] = fetchMock.mock.calls[0]
    expect(url).toBe(`${API_BASE_URL}/reporting-currency/enabled`)
    expect(init?.method).toBe('PUT')
    expect(JSON.parse(init?.body as string)).toEqual(requestBody)
  })

  it('getDashboard_with_no_params_requests_the_bare_path', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse({}))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getDashboard()

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/dashboard`)
  })

  it('getDashboard_with_both_params_appends_displayCurrency_and_brokerCurrency_to_the_query_string', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse({}))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getDashboard('GBP', 'BRL')

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/dashboard?displayCurrency=GBP&brokerCurrency=BRL`)
  })

  it('getDashboard_with_only_displayCurrency_omits_brokerCurrency_from_the_query_string', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse({}))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getDashboard('GBP')

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/dashboard?displayCurrency=GBP`)
  })

  it('getAllocationBreakdown_with_both_params_appends_displayCurrency_and_brokerCurrency_to_the_query_string', async () => {
    const fetchMock = vi.fn().mockResolvedValue(okResponse({}))
    const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

    await client.getAllocationBreakdown('GBP', 'BRL')

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/allocation-breakdown?displayCurrency=GBP&brokerCurrency=BRL`)
  })

  describe('getBensEDireitos', () => {
    const request = bensEDireitosRequest({ portfolioName: 'FII / 2024', assetName: 'HGLG11-2' })

    it('encodes the asset path and sends jurisdiction, tax year and scope', async () => {
      const fetchMock = vi.fn().mockResolvedValue(okResponse({}))
      const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock })

      await client.getBensEDireitos(request)

      expect(fetchMock.mock.calls[0][0]).toBe(
        `${API_BASE_URL}/tax-workbook/bens-e-direitos/XPI/FII%20%2F%202024/HGLG11-2?jurisdiction=BR&taxYear=2025&scope=Historic`,
      )
    })

    it('throws an ApiError when the server fails', async () => {
      const client = createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: vi.fn().mockResolvedValue(errorResponse()) })

      await expect(client.getBensEDireitos(request)).rejects.toBeInstanceOf(ApiError)
    })
  })
})

describe('access', () => {
  const clientAnswering = (status: number, body: unknown) =>
    createFinancialApiClient({
      baseUrl: API_BASE_URL,
      fetch: vi.fn().mockResolvedValue({ ok: status < 400, status, statusText: '', json: async () => body, text: async () => JSON.stringify(body) } as Response),
    })
  const DENIED = { detail: "This account can't open this app.", code: 'accessDenied', email: 'stranger@example.com' }

  it('gets who is signed in', async () => {
    const access = { email: 'viewer@example.com', role: 'viewer', canSave: false, readOnlyReason: 'readOnlyAccess' }
    const fetchMock = vi.fn().mockResolvedValue(okResponse(access))

    await expect(createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock }).getAccess()).resolves.toEqual(access)

    expect(fetchMock.mock.calls[0][0]).toBe(`${API_BASE_URL}/access`)
  })

  it('tells about an account that lost its access, with its email, until nobody listens', async () => {
    const listener = vi.fn()
    const stopListening = onAccessDenied(listener)

    await clientAnswering(403, DENIED).getAccounts().catch(() => {})
    expect(listener).toHaveBeenCalledExactlyOnceWith(expect.objectContaining({ code: 'accessDenied', email: 'stranger@example.com' }))

    stopListening()
    await clientAnswering(403, DENIED).getAccounts().catch(() => {})
    expect(listener).toHaveBeenCalledTimes(1)
  })

  it('does not tell about a refused save', async () => {
    const listener = vi.fn()
    const stopListening = onAccessDenied(listener)

    await clientAnswering(403, { detail: 'This account can only read. Nothing was saved.', code: 'readOnlyAccess' }).deleteExpense('e1').catch(() => {})

    expect(listener).not.toHaveBeenCalled()
    stopListening()
  })
})

describe('expired sign-in', () => {
  const answers = (...responses: { status: number; body: string }[]) => {
    const fetchMock = vi.fn()
    responses.forEach(({ status, body }) =>
      fetchMock.mockResolvedValueOnce({ ok: status < 400, status, statusText: '', json: async () => JSON.parse(body), text: async () => body } as Response),
    )
    return { fetchMock, client: createFinancialApiClient({ baseUrl: API_BASE_URL, fetch: fetchMock }) }
  }
  const EXPIRED = { status: 401, body: '{}' }

  it.each([
    ['a read', 'Your sign-in expired. Open this app in a new tab to sign in, then try again.', (client: FinancialApiClient) => client.getAccounts()],
    ['a save', 'Your sign-in expired and nothing was saved. Open this app in a new tab to sign in, then try again.', (client: FinancialApiClient) => client.deleteExpense('e1')],
  ])('says what happened to %s and how to go on', async (_, message, send) => {
    await expect(send(answers(EXPIRED).client)).rejects.toMatchObject({ name: 'ApiError', status: 401, message })
  })

  it('asks for JSON on a delete too, or the sign-in would answer with its page', async () => {
    const { client, fetchMock } = answers({ status: 204, body: '' })

    await client.deleteExpense('e1')

    expect((fetchMock.mock.calls[0][1]?.headers as Headers).get('Accept')).toBe('application/json')
  })

  it('tells when the sign-in expires and when it works again', async () => {
    const listener = vi.fn()
    const stopListening = onSignInChange(listener)
    const { client } = answers(EXPIRED, { status: 200, body: '[]' })

    await client.getAccounts().catch(() => {})
    expect(listener).toHaveBeenLastCalledWith(true)
    await client.getAccounts()
    expect(listener).toHaveBeenLastCalledWith(false)

    stopListening()
  })

  it.each([
    ['the 401 of the app itself', { status: 401, body: '{"detail":"Sign in to open this app.","code":"signInRequired"}' }, 'Sign in to open this app.'],
    ['another refusal', { status: 400, body: '{"detail":"The value is not valid."}' }, 'The value is not valid.'],
  ])('keeps the message of %s and does not call it an expired sign-in', async (_, answer, message) => {
    const listener = vi.fn()
    const stopListening = onSignInChange(listener)

    await expect(answers(answer).client.getAccounts()).rejects.toMatchObject({ message })

    expect(listener).not.toHaveBeenCalled()
    stopListening()
  })
})
