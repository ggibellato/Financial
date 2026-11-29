import { act, renderHook } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { WithdrawalPreviewDto, WithdrawalPreviewRequestDto } from '../../api/types'
import { deferred } from '../../test-utils/deferred'
import { PREVIEW_DEBOUNCE_MS, useWithdrawalPreview } from '../useWithdrawalPreview'

const { previewWithdrawalMock } = vi.hoisted(() => ({
  previewWithdrawalMock: vi.fn<FinancialApiClient['previewWithdrawal']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: { previewWithdrawal: previewWithdrawalMock } as Partial<FinancialApiClient>,
}))

function request(amount: number | null, overrides: Partial<WithdrawalPreviewRequestDto> = {}): WithdrawalPreviewRequestDto {
  return {
    brokerName: 'XPI',
    portfolioName: 'Previdência',
    assetName: 'Grão ARCA',
    scope: 'active',
    id: null,
    date: '2026-11-05',
    amount,
    withheld: null,
    balanceBefore: null,
    ...overrides,
  }
}

function preview(costRemoved: number): WithdrawalPreviewDto {
  return { balanceOnDate: 12000, balanceEntryDate: '2026-11-01', costRemoved, realisedGain: null, realisedGainNet: null }
}

function renderPreview(initial: WithdrawalPreviewRequestDto | null) {
  return renderHook(({ value }) => useWithdrawalPreview(value), { initialProps: { value: initial } })
}

async function passDebounce() {
  await act(async () => {
    await vi.advanceTimersByTimeAsync(PREVIEW_DEBOUNCE_MS)
  })
}

describe('useWithdrawalPreview', () => {
  beforeEach(() => {
    vi.useFakeTimers()
  })

  afterEach(() => {
    vi.useRealTimers()
    vi.clearAllMocks()
  })

  it('sends one request per burst of changes, after the debounce', async () => {
    previewWithdrawalMock.mockResolvedValue(preview(2500))
    const { result, rerender } = renderPreview(null)
    rerender({ value: request(3) })
    rerender({ value: request(30) })
    rerender({ value: request(300) })
    rerender({ value: request(3000) })

    await act(async () => {
      await vi.advanceTimersByTimeAsync(PREVIEW_DEBOUNCE_MS - 1)
    })
    expect(previewWithdrawalMock).not.toHaveBeenCalled()

    await passDebounce()

    expect(previewWithdrawalMock).toHaveBeenCalledTimes(1)
    expect(previewWithdrawalMock).toHaveBeenCalledWith(request(3000))
    expect(result.current.preview).toEqual(preview(2500))
  })

  it('ignores a response that arrives after a newer request, and keeps the shown preview while loading', async () => {
    const older = deferred<WithdrawalPreviewDto>()
    const newer = deferred<WithdrawalPreviewDto>()
    previewWithdrawalMock.mockReturnValueOnce(older.promise).mockReturnValueOnce(newer.promise)
    const { result, rerender } = renderPreview(null)
    rerender({ value: request(1000) })
    await passDebounce()
    rerender({ value: request(2000) })
    await passDebounce()

    await act(async () => {
      newer.resolve(preview(2000))
      older.resolve(preview(1000))
    })

    expect(result.current.preview).toEqual(preview(2000))
    expect(result.current.isUpdating).toBe(false)
  })

  it('marks the figures as updating while the amount changes, and the balance as loading only when the date changes', async () => {
    previewWithdrawalMock.mockResolvedValue(preview(2500))
    const { result, rerender } = renderPreview(null)
    rerender({ value: request(3000) })
    await passDebounce()

    rerender({ value: request(4000) })
    expect(result.current).toMatchObject({ preview: preview(2500), isUpdating: true, isBalanceLoading: false })

    rerender({ value: request(4000, { date: '2026-11-06' }) })
    expect(result.current).toMatchObject({ preview: null, isUpdating: true, isBalanceLoading: true })

    await passDebounce()
    expect(result.current).toMatchObject({ preview: preview(2500), isUpdating: false, isBalanceLoading: false })
  })

  it("does not show another withdrawal's figures", async () => {
    previewWithdrawalMock.mockResolvedValue(preview(2500))
    const { result, rerender } = renderPreview(null)
    rerender({ value: request(3000, { id: 'withdrawal-a' }) })
    await passDebounce()

    rerender({ value: request(3000, { id: 'withdrawal-b' }) })

    expect(result.current.preview).toBeNull()
  })

  it('reports a failed request', async () => {
    previewWithdrawalMock.mockRejectedValue(new Error('Service unavailable'))
    const { result, rerender } = renderPreview(null)
    rerender({ value: request(3000) })

    await passDebounce()

    expect(result.current.error).toBe('Service unavailable')
  })

  it('clears at once and sends nothing when there is no request', async () => {
    previewWithdrawalMock.mockResolvedValue(preview(2500))
    const { result, rerender } = renderPreview(null)
    rerender({ value: request(3000) })
    await passDebounce()
    expect(result.current.preview).toEqual(preview(2500))

    rerender({ value: null })

    expect(result.current.preview).toBeNull()
    await passDebounce()
    expect(previewWithdrawalMock).toHaveBeenCalledTimes(1)
  })
})
