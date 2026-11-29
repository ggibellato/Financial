import { act, renderHook } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AssetPriceOnDateDto } from '../../api/types'
import { deferred } from '../../test-utils/deferred'
import { QUOTA_LOOKUP_DEBOUNCE_MS, useQuotaOnDate, type QuotaOnDateInput } from '../useQuotaOnDate'

const { getPriceOnDateMock } = vi.hoisted(() => ({
  getPriceOnDateMock: vi.fn<FinancialApiClient['getPriceOnDate']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: { getPriceOnDate: getPriceOnDateMock } as Partial<FinancialApiClient>,
}))

function input(quotaDate: string, enabled = true): QuotaOnDateInput {
  return { enabled, brokerName: 'XPI', portfolioName: 'Fundos', assetName: 'Guepardo', quotaDate }
}

function found(date: string, price: number): AssetPriceOnDateDto {
  return { date, price, issue: null }
}

function renderLookup(initial: QuotaOnDateInput) {
  return renderHook(({ value }) => useQuotaOnDate(value), { initialProps: { value: initial } })
}

async function passDebounce(ms = QUOTA_LOOKUP_DEBOUNCE_MS) {
  await act(async () => {
    await vi.advanceTimersByTimeAsync(ms)
  })
}

describe('useQuotaOnDate', () => {
  beforeEach(() => {
    vi.useFakeTimers()
    vi.setSystemTime(new Date('2026-11-27T12:00:00Z'))
  })

  afterEach(() => {
    vi.useRealTimers()
    vi.clearAllMocks()
  })

  it('waits 400 ms after the last quota-date change and looks up only the last date', async () => {
    getPriceOnDateMock.mockResolvedValue(found('2026-11-25', 2.5))
    const { result, rerender } = renderLookup(input('', false))
    rerender({ value: input('2026-11-24') })
    rerender({ value: input('2026-11-25') })
    expect(result.current.status).toBe('loading')

    await passDebounce(QUOTA_LOOKUP_DEBOUNCE_MS - 1)
    expect(getPriceOnDateMock).not.toHaveBeenCalled()
    await passDebounce(1)

    expect(getPriceOnDateMock).toHaveBeenCalledTimes(1)
    expect(getPriceOnDateMock).toHaveBeenCalledWith('XPI', 'Fundos', 'Guepardo', '2026-11-25')
    expect(result.current).toMatchObject({ status: 'found', quote: { date: '2026-11-25', price: 2.5 } })
  })

  it('ignores a response that arrives after a newer request', async () => {
    const older = deferred<AssetPriceOnDateDto>()
    const newer = deferred<AssetPriceOnDateDto>()
    getPriceOnDateMock.mockReturnValueOnce(older.promise).mockReturnValueOnce(newer.promise)
    const { result, rerender } = renderLookup(input('', false))
    rerender({ value: input('2026-11-20') })
    await passDebounce()
    rerender({ value: input('2026-11-25') })
    await passDebounce()

    await act(async () => {
      newer.resolve(found('2026-11-25', 2.5))
      older.resolve(found('2026-11-20', 2.4))
    })

    expect(result.current).toMatchObject({ status: 'found', quote: { date: '2026-11-25', price: 2.5 } })
  })

  it('shows loading again while retrying after CVM was unreachable', async () => {
    const retried = deferred<AssetPriceOnDateDto>()
    getPriceOnDateMock.mockResolvedValueOnce({ date: null, price: null, issue: 'SourceUnreachable' }).mockReturnValueOnce(retried.promise)
    const { result, rerender } = renderLookup(input('', false))
    rerender({ value: input('2026-11-25') })
    await passDebounce()
    expect(result.current.status).toBe('error')

    act(() => result.current.retry())

    expect(result.current.status).toBe('loading')
    await act(async () => retried.resolve(found('2026-11-25', 2.5)))
    expect(result.current.status).toBe('found')
  })

  it.each([
    ['NotFound', { status: 'unavailable', issue: 'NotFound' }],
    ['BeforeAvailableHistory', { status: 'unavailable', issue: 'BeforeAvailableHistory' }],
    ['FundHasSubclasses', { status: 'unavailable', issue: 'FundHasSubclasses' }],
    ['SourceUnreachable', { status: 'error' }],
  ] as const)('maps %s to %o', async (issue, expected) => {
    getPriceOnDateMock.mockResolvedValue({ date: null, price: null, issue })
    const { result, rerender } = renderLookup(input('', false))
    rerender({ value: input('2026-11-25') })

    await passDebounce()

    expect(result.current).toMatchObject(expected)
  })

  it('reports a failed request as an error and looks up again on retry', async () => {
    getPriceOnDateMock.mockRejectedValueOnce(new Error('Network down')).mockResolvedValueOnce(found('2026-11-25', 2.5))
    const { result, rerender } = renderLookup(input('', false))
    rerender({ value: input('2026-11-25') })
    await passDebounce()
    expect(result.current.status).toBe('error')

    await act(async () => {
      result.current.retry()
    })

    expect(getPriceOnDateMock).toHaveBeenCalledTimes(2)
    expect(result.current.status).toBe('found')
  })

  it('looks up nothing for a blank or future quota date', async () => {
    const { result, rerender } = renderLookup(input('', false))
    rerender({ value: input('2026-11-28') })
    await passDebounce()
    rerender({ value: input('') })
    await passDebounce()

    expect(getPriceOnDateMock).not.toHaveBeenCalled()
    expect(result.current.status).toBe('idle')
  })
})
