import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { PriceCheckAssetDto, PriceCheckQuoteDto } from '../../api/types'
import { deferred, never } from '../../test-utils/deferred'
import { usePriceCheck } from '../usePriceCheck'

const { getAssetsMock, getQuoteMock, saveMock } = vi.hoisted(() => ({
  getAssetsMock: vi.fn<FinancialApiClient['getPriceCheckAssets']>(),
  getQuoteMock: vi.fn<FinancialApiClient['getPriceCheckQuote']>(),
  saveMock: vi.fn<FinancialApiClient['saveCheckedPrices']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: { getPriceCheckAssets: getAssetsMock, getPriceCheckQuote: getQuoteMock, saveCheckedPrices: saveMock } as Partial<FinancialApiClient>,
}))

const asset = (assetName: string, canReadAutomatically = true): PriceCheckAssetDto => ({
  brokerName: 'XPI',
  portfolioName: 'FII',
  assetName,
  ticker: assetName,
  currency: 'BRL',
  canReadAutomatically,
  isTrackedByBalance: false,
})
const QUOTE: PriceCheckQuoteDto = {
  price: 10,
  source: 'Google',
  sourceReference: null,
  readAt: '2026-12-24T10:00:00Z',
  publishedOn: null,
  historyDate: '2026-12-24',
  replacesManualPrice: false,
  failureReason: null,
}

async function renderLoaded(assets: PriceCheckAssetDto[]) {
  getAssetsMock.mockResolvedValue(assets)
  const view = renderHook(() => usePriceCheck())
  await waitFor(() => expect(view.result.current.isLoading).toBe(false))
  return view
}

describe('usePriceCheck', () => {
  beforeEach(() => {
    getAssetsMock.mockReset()
    getQuoteMock.mockReset()
    saveMock.mockReset()
  })

  it('reads and saves nothing until asked', async () => {
    const { result } = await renderLoaded([asset('A')])

    expect(result.current.rows).toHaveLength(1)
    expect(result.current.progress).toBeNull()
    expect(getQuoteMock).not.toHaveBeenCalled()
    expect(saveMock).not.toHaveBeenCalled()
  })

  it('reads four assets at a time and shows each answer as it arrives', async () => {
    const answers = Array.from({ length: 6 }, () => deferred<PriceCheckQuoteDto>())
    answers.forEach(({ promise }) => getQuoteMock.mockReturnValueOnce(promise))
    const { result } = await renderLoaded(['A', 'B', 'C', 'D', 'E', 'F'].map((name) => asset(name)))

    act(() => result.current.checkPrices())
    expect(getQuoteMock).toHaveBeenCalledTimes(4)
    expect(result.current.canCheck).toBe(false)

    await act(async () => answers[2].resolve(QUOTE))

    expect(getQuoteMock).toHaveBeenCalledTimes(5)
    expect(result.current.rows.map((row) => row.isChecking)).toEqual([true, true, false, true, true, true])
    expect(result.current.isRunning).toBe(true)
    expect(result.current.progress).toEqual({ completed: 1, loaded: 1, total: 6, lastAssetName: 'C' })
  })

  it('turns a request that fails into a failed row and finishes the rest', async () => {
    getQuoteMock.mockRejectedValueOnce(new Error('Server is down.')).mockResolvedValue(QUOTE)
    const { result } = await renderLoaded([asset('A'), asset('B')])

    await act(async () => result.current.checkPrices())

    expect(result.current.rows.map((row) => row.quote?.failureReason)).toEqual(['Server is down.', null])
    expect(result.current.isRunning).toBe(false)
    expect(result.current.progress).toMatchObject({ completed: 2, loaded: 1 })
  })

  it('stops asking for prices once the screen is left', async () => {
    const first = deferred<PriceCheckQuoteDto>()
    getQuoteMock.mockReturnValueOnce(first.promise).mockReturnValue(never())
    const { result, unmount } = await renderLoaded(['A', 'B', 'C', 'D', 'E'].map((name) => asset(name)))
    act(() => result.current.checkPrices())

    unmount()
    await act(async () => first.resolve(QUOTE))

    expect(getQuoteMock).toHaveBeenCalledTimes(4)
  })

  it('never asks a source about a manual asset', async () => {
    const { result } = await renderLoaded([asset('M', false)])

    expect(result.current.canCheck).toBe(false)
  })

  it('marks only the recorded prices as saved, so a refused one can be saved again', async () => {
    getQuoteMock.mockResolvedValue(QUOTE)
    saveMock.mockResolvedValue({ savedCount: 1, failures: [{ brokerName: 'XPI', portfolioName: 'FII', assetName: 'B', reason: 'Asset not found.' }] })
    const { result } = await renderLoaded([asset('A'), asset('B'), asset('M', false)])
    await act(async () => result.current.checkPrices())

    await act(async () => expect(await result.current.savePrices()).toBe(true))

    expect(result.current.rows.map((row) => row.isSaved)).toEqual([true, false, false])
    expect(result.current.selection.prices.map((price) => price.assetName)).toEqual(['B'])
    expect(result.current.saveResult).toMatchObject({ savedCount: 1, skippedCount: 1, failures: [{ assetName: 'B' }] })
  })

  it('keeps every price when the save fails', async () => {
    saveMock.mockRejectedValue(new Error('Disk is full.'))
    const { result } = await renderLoaded([asset('M', false)])
    act(() => result.current.setManualPrice(result.current.rows[0].key, '12.5'))

    await act(async () => expect(await result.current.savePrices()).toBe(false))

    expect(result.current.saveError).toBe('Disk is full.')
    expect(result.current.isSaving).toBe(false)
    expect(result.current.selection.prices[0].price).toBe(12.5)

    act(() => result.current.beginReview())
    expect(result.current.saveError).toBeNull()
  })

  it('forgets a typed price once it is saved, but keeps an unsaved one, when the check runs again', async () => {
    getQuoteMock.mockResolvedValue({ ...QUOTE, price: null, failureReason: 'Blocked.' })
    saveMock.mockResolvedValue({ savedCount: 1, failures: [] })
    const { result } = await renderLoaded([asset('A'), asset('B')])
    await act(async () => result.current.checkPrices())
    act(() => result.current.setManualPrice(result.current.rows[0].key, '1'))
    await act(async () => void (await result.current.savePrices()))
    act(() => result.current.setManualPrice(result.current.rows[1].key, '2'))

    await act(async () => result.current.checkPrices())

    expect(result.current.rows.map((row) => row.manualPrice)).toEqual(['', '2'])
    expect(result.current.selection.prices.map((price) => price.assetName)).toEqual(['B'])
  })

  it('forgets a typed price once a later check reads one', async () => {
    const failed = { ...QUOTE, price: null, failureReason: 'Blocked.' }
    getQuoteMock.mockResolvedValueOnce(failed).mockResolvedValueOnce(QUOTE).mockResolvedValueOnce(failed)
    const { result } = await renderLoaded([asset('A')])
    await act(async () => result.current.checkPrices())
    act(() => result.current.setManualPrice(result.current.rows[0].key, '1'))
    await act(async () => result.current.checkPrices())
    await act(async () => result.current.checkPrices())

    expect(result.current.rows[0].manualPrice).toBe('')
    expect(result.current.selection.prices).toEqual([])
  })

  it('makes a saved price saveable again when it is changed or read again', async () => {
    getQuoteMock.mockResolvedValue(QUOTE)
    saveMock.mockResolvedValue({ savedCount: 2, failures: [] })
    const { result } = await renderLoaded([asset('A'), asset('M', false)])
    const manualKey = result.current.rows[1].key
    act(() => result.current.setManualPrice(manualKey, '1'))
    await act(async () => result.current.checkPrices())
    await act(async () => void (await result.current.savePrices()))
    expect(result.current.selection.prices).toEqual([])

    act(() => result.current.setManualPrice(manualKey, '2'))
    expect(result.current.selection.prices.map((price) => price.assetName)).toEqual(['M'])

    await act(async () => result.current.checkPrices())
    expect(result.current.selection.prices.map((price) => price.assetName)).toEqual(['A', 'M'])
    expect(result.current.saveResult).toBeNull()
  })
})
