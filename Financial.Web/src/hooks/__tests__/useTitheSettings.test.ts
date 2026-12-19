import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import { TITHE_SETTINGS_LOAD_ERROR, useTitheSettings } from '../useTitheSettings'

const { getTitheSettingsMock, updateTitheSettingsMock } = vi.hoisted(() => ({
  getTitheSettingsMock: vi.fn<FinancialApiClient['getTitheSettings']>(),
  updateTitheSettingsMock: vi.fn<FinancialApiClient['updateTitheSettings']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getTitheSettings: getTitheSettingsMock,
    updateTitheSettings: updateTitheSettingsMock,
  } as Partial<FinancialApiClient>,
}))

describe('useTitheSettings', () => {
  beforeEach(() => {
    getTitheSettingsMock.mockReset().mockResolvedValue({ investmentIncomeIgnoredThrough: '2026-12-01' })
    updateTitheSettingsMock.mockReset()
  })

  it('loads the stored ignored-through month', async () => {
    const { result } = renderHook(() => useTitheSettings())

    await waitFor(() => expect(result.current.isLoading).toBe(false))

    expect(result.current.ignoredThrough).toBe('2026-12-01')
  })

  it('surfaces a load error with its fallback message', async () => {
    getTitheSettingsMock.mockRejectedValue(null)
    const { result } = renderHook(() => useTitheSettings())

    await waitFor(() => expect(result.current.isLoading).toBe(false))

    expect(result.current.error).toBe(TITHE_SETTINGS_LOAD_ERROR)
  })

  it('saves a month or an empty value and keeps what the server returns', async () => {
    updateTitheSettingsMock.mockResolvedValue({ investmentIncomeIgnoredThrough: null })
    const { result } = renderHook(() => useTitheSettings())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    let saved = false
    await act(async () => {
      saved = await result.current.save(null)
    })

    expect(saved).toBe(true)
    expect(updateTitheSettingsMock).toHaveBeenCalledWith({ investmentIncomeIgnoredThrough: null })
    expect(result.current.ignoredThrough).toBeNull()
    expect(result.current.isSaving).toBe(false)
  })

  it('reports a failed save and keeps the stored month', async () => {
    updateTitheSettingsMock.mockRejectedValue(new Error('Disk full'))
    const { result } = renderHook(() => useTitheSettings())
    await waitFor(() => expect(result.current.isLoading).toBe(false))

    let saved = true
    await act(async () => {
      saved = await result.current.save('2025-06-01')
    })

    expect(saved).toBe(false)
    expect(result.current.saveError).toBe('Disk full')
    expect(result.current.ignoredThrough).toBe('2026-12-01')
  })
})
