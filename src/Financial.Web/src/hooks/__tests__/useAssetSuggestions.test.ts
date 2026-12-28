import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AssetSuggestionsDto } from '../../api/types'
import { chipSuggestion } from '../../test/assetRecord'
import { deferred } from '../../test-utils/deferred'
import { useAssetSuggestions } from '../useAssetSuggestions'

const { getAssetSuggestionsMock } = vi.hoisted(() => ({ getAssetSuggestionsMock: vi.fn<FinancialApiClient['getAssetSuggestions']>() }))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: { getAssetSuggestions: getAssetSuggestionsMock } as Partial<FinancialApiClient>,
}))

const JANUARY: AssetSuggestionsDto = { suggestions: [chipSuggestion(200)], notSuggested: [] }
const JULY: AssetSuggestionsDto = { suggestions: [chipSuggestion(100)], notSuggested: [] }

const renderFor = (date: string) => renderHook((current: string) => useAssetSuggestions(current), { initialProps: date })

describe('useAssetSuggestions', () => {
  beforeEach(() => {
    vi.resetAllMocks()
  })

  it('asks for nothing until the date is complete', async () => {
    getAssetSuggestionsMock.mockResolvedValue(JANUARY)
    const { result, rerender } = renderFor('')

    rerender('0202-01-01')
    expect(getAssetSuggestionsMock).not.toHaveBeenCalled()
    expect(result.current).toMatchObject({ suggestions: [], notSuggested: [], isLoading: false, hasFailed: false })

    rerender('2027-01-01')
    await waitFor(() => expect(result.current.suggestions).toEqual(JANUARY.suggestions))
    expect(getAssetSuggestionsMock).toHaveBeenCalledExactlyOnceWith('2027-01-01')
  })

  it('drops the suggestions of the old date and ignores its late answer', async () => {
    const late = deferred<AssetSuggestionsDto>()
    const latest = deferred<AssetSuggestionsDto>()
    getAssetSuggestionsMock.mockReturnValueOnce(late.promise).mockReturnValueOnce(latest.promise)
    const { result, rerender } = renderFor('2027-01-01')

    rerender('2026-07-01')
    await act(async () => late.resolve(JANUARY))
    expect(result.current).toMatchObject({ suggestions: [], isLoading: true })

    await act(async () => latest.resolve(JULY))
    expect(result.current).toMatchObject({ suggestions: JULY.suggestions, isLoading: false })
  })

  it('[AC P78-F04-suggested-values-from-cashflow-accounts-06] says when the request failed and asks again on retry', async () => {
    getAssetSuggestionsMock.mockRejectedValueOnce(new Error('Down.')).mockResolvedValueOnce(JANUARY)
    const { result } = renderFor('2027-01-01')
    await waitFor(() => expect(result.current.hasFailed).toBe(true))

    act(() => result.current.retry())

    await waitFor(() => expect(result.current.suggestions).toEqual(JANUARY.suggestions))
    expect(result.current.hasFailed).toBe(false)
  })
})
