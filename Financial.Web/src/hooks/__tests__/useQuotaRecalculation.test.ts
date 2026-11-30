import { act, renderHook, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../api/apiError'
import type { FinancialApiClient } from '../../api/financialApiClient'
import { pinDate } from '../../test-utils/pinDate'
import { FIRST_BUY_ID, OPENING_MONTHS, OPENING_SERIES, RECALCULATION_TODAY, SECOND_BUY_ID, recalculableFund } from '../../test-utils/cvmFund'
import { useQuotaRecalculation } from '../useQuotaRecalculation'

const { getPriceSeriesMock, recalculateQuotasMock } = vi.hoisted(() => ({
  getPriceSeriesMock: vi.fn<FinancialApiClient['getPriceSeries']>(),
  recalculateQuotasMock: vi.fn<FinancialApiClient['recalculateQuotas']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: { getPriceSeries: getPriceSeriesMock, recalculateQuotas: recalculateQuotasMock } as Partial<FinancialApiClient>,
}))

async function renderReady(onRecalculated = vi.fn()) {
  const rendered = renderHook(() => useQuotaRecalculation(recalculableFund(), onRecalculated))
  await waitFor(() => expect(rendered.result.current.status).toBe('ready'))
  return rendered
}

describe('useQuotaRecalculation', () => {
  beforeEach(() => {
    pinDate(RECALCULATION_TODAY)
    getPriceSeriesMock.mockReset().mockResolvedValue(OPENING_SERIES)
    recalculateQuotasMock.mockReset()
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('loads the months the purchases, hand-entered prices and today need in one request', async () => {
    const { result } = await renderReady()

    expect(getPriceSeriesMock).toHaveBeenCalledTimes(1)
    expect(getPriceSeriesMock).toHaveBeenCalledWith('XPI', 'Fundos', 'GUEP', OPENING_MONTHS)
    expect(result.current.rows.map((row) => [row.id, row.quote.status === 'found' ? row.quote.newQuantity : null])).toEqual([
      [SECOND_BUY_ID, 50],
      [FIRST_BUY_ID, 80],
    ])
    expect(result.current.currentValue).toEqual({ amount: 455, date: '2026-11-26' })
    expect(result.current.pricesToDelete).toEqual(['2026-09-27'])
    expect(result.current.canApply).toBe(true)
  })

  it('fetches only the missing month when an edited quota date needs one, and blocks apply meanwhile', async () => {
    const { result } = await renderReady()
    getPriceSeriesMock.mockResolvedValueOnce({ prices: [{ date: '2026-10-20', price: 2.8 }], issue: null })

    act(() => result.current.setQuotaDate(SECOND_BUY_ID, '2026-10-20'))

    expect(result.current.rows[0].quote.status).toBe('pending')
    expect(result.current.canApply).toBe(false)
    await waitFor(() => expect(result.current.rows[0].quote).toEqual({ status: 'found', quote: { date: '2026-10-20', price: 2.8 }, newQuantity: 53.57142857 }))
    expect(getPriceSeriesMock).toHaveBeenLastCalledWith('XPI', 'Fundos', 'GUEP', ['2026-10'])
    expect(getPriceSeriesMock).toHaveBeenCalledTimes(2)
  })

  it('keeps the dialog usable when the missing month fails, and fetches it again on retry', async () => {
    const { result } = await renderReady()
    getPriceSeriesMock.mockResolvedValueOnce({ prices: [], issue: 'SourceUnreachable' })

    act(() => result.current.setQuotaDate(SECOND_BUY_ID, '2026-10-20'))
    await waitFor(() => expect(result.current.monthsFailed).toBe(true))

    expect(result.current.status).toBe('ready')
    expect(result.current.canApply).toBe(false)
    act(() => result.current.retryLoad())
    await waitFor(() => expect(result.current.rows[0].quote.status).toBe('missing'))
    expect(result.current.monthsFailed).toBe(false)
    expect(getPriceSeriesMock).toHaveBeenCalledTimes(3)
  })

  it('splits more than 24 months into requests of at most 24', async () => {
    const monthlyBuys = Array.from({ length: 30 }, (_, index) => {
      const month = new Date(Date.UTC(2024, index, 10)).toISOString().slice(0, 10)
      return { ...recalculableFund().transactions[0], id: `buy-${index}`, date: `${month}T00:00:00` }
    })
    const { result } = renderHook(() => useQuotaRecalculation(recalculableFund({ transactions: monthlyBuys, priceSnapshots: [] }), vi.fn()))

    await waitFor(() => expect(result.current.status).toBe('ready'))

    expect(getPriceSeriesMock.mock.calls.map((call) => call[3].length)).toEqual([24, 7])
  })

  it('asks again for months that failed once the quota date is edited back to them', async () => {
    const { result } = await renderReady()
    getPriceSeriesMock.mockResolvedValueOnce({ prices: [], issue: 'SourceUnreachable' })
    act(() => result.current.setQuotaDate(SECOND_BUY_ID, '2026-10-20'))
    await waitFor(() => expect(result.current.monthsFailed).toBe(true))

    act(() => result.current.setQuotaDate(SECOND_BUY_ID, '2026-09-15'))
    act(() => result.current.setQuotaDate(SECOND_BUY_ID, '2026-10-20'))

    await waitFor(() => expect(result.current.rows[0].quote.status).toBe('missing'))
    expect(getPriceSeriesMock).toHaveBeenCalledTimes(3)
  })

  it('is a load error with the reason when the opening request fails', async () => {
    getPriceSeriesMock.mockReset().mockResolvedValueOnce({ prices: [], issue: 'FundHasSubclasses' })

    const { result } = renderHook(() => useQuotaRecalculation(recalculableFund(), vi.fn()))

    await waitFor(() => expect(result.current.status).toBe('loadError'))
    expect(result.current.loadFailure).toBe('FundHasSubclasses')
  })

  it('is dirty after a quota-date edit or a change of the price option', async () => {
    const { result } = await renderReady()
    expect(result.current.isDirty).toBe(false)

    act(() => result.current.setReplaceManualPrices(false))
    expect(result.current.isDirty).toBe(true)
    expect(result.current.pricesToDelete).toEqual([])

    act(() => result.current.setReplaceManualPrices(true))
    expect(result.current.isDirty).toBe(false)

    act(() => result.current.setQuotaDate(FIRST_BUY_ID, '2026-09-02'))
    expect(result.current.isDirty).toBe(true)
  })

  it('posts every quota date and the price option, then hands back the details and the purchase count', async () => {
    const details = recalculableFund({ quantity: 130 })
    recalculateQuotasMock.mockResolvedValue(details)
    const onRecalculated = vi.fn()
    const { result } = await renderReady(onRecalculated)
    act(() => result.current.setQuotaDate(FIRST_BUY_ID, '2026-09-03'))

    act(() => result.current.apply())

    await waitFor(() => expect(onRecalculated).toHaveBeenCalledWith(details, 2))
    expect(recalculateQuotasMock).toHaveBeenCalledWith({
      brokerName: 'XPI',
      portfolioName: 'Fundos',
      assetName: 'GUEP',
      purchases: [
        { transactionId: SECOND_BUY_ID, quotaDate: '2026-09-15' },
        { transactionId: FIRST_BUY_ID, quotaDate: '2026-09-03' },
      ],
      replaceManualPrices: true,
    })
  })

  it('keeps the edits and shows the CVM message after a 503 from the price source', async () => {
    recalculateQuotasMock.mockRejectedValue(new ApiError('CVM down', 503, { code: 'priceSourceUnavailable' }))
    const { result } = await renderReady()
    act(() => result.current.setQuotaDate(FIRST_BUY_ID, '2026-09-03'))

    act(() => result.current.apply())

    await waitFor(() => expect(result.current.applyError).toBe("Couldn't get quota values from CVM. Try again later."))
    expect(result.current.isApplying).toBe(false)
    expect(result.current.rows[1].quotaDate).toBe('2026-09-03')
  })
})
