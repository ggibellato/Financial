import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import { assetRecordComparison } from '../../test/assetRecord'
import { useAssetRecordComparison } from '../useAssetRecordComparison'

const { getAssetRecordComparisonMock } = vi.hoisted(() => ({
  getAssetRecordComparisonMock: vi.fn<FinancialApiClient['getAssetRecordComparison']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: { getAssetRecordComparison: getAssetRecordComparisonMock } as Partial<FinancialApiClient>,
}))

const COMPARISON = assetRecordComparison({ records: [{ id: 'r1', date: '2026-07-01' }] })

describe('useAssetRecordComparison', () => {
  beforeEach(() => {
    getAssetRecordComparisonMock.mockReset()
    getAssetRecordComparisonMock.mockResolvedValue(COMPARISON)
  })

  it('loads the records up to the year, loading from its very first render', async () => {
    const { result } = renderHook(() => useAssetRecordComparison(2026))
    expect(result.current.isLoading).toBe(true)

    await waitFor(() => expect(result.current.comparison).toEqual(COMPARISON))

    expect(result.current.isLoading).toBe(false)
    expect(getAssetRecordComparisonMock.mock.calls).toEqual([[2026]])
  })

  it('loads again for another year', async () => {
    const { result, rerender } = renderHook(({ year }) => useAssetRecordComparison(year), { initialProps: { year: 2026 } })
    await waitFor(() => expect(result.current.comparison).toEqual(COMPARISON))
    const older = assetRecordComparison({ hasLaterRecords: true })
    getAssetRecordComparisonMock.mockResolvedValue(older)

    rerender({ year: 2020 })

    await waitFor(() => expect(result.current.comparison).toEqual(older))
    expect(getAssetRecordComparisonMock).toHaveBeenLastCalledWith(2020)
  })

  it('reports a failure and loads after a retry', async () => {
    getAssetRecordComparisonMock.mockRejectedValueOnce('no message')
    const { result } = renderHook(() => useAssetRecordComparison(2026))
    await waitFor(() => expect(result.current.error).toBe('Unable to load the asset records.'))

    act(() => result.current.retry())

    await waitFor(() => expect(result.current.comparison).toEqual(COMPARISON))
    expect(result.current.error).toBeNull()
  })
})
