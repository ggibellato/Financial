import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { CardBreakdownDto } from '../../api/types'
import { cardBreakdown } from '../../test/cardBreakdown'
import { deferred, never } from '../../test-utils/deferred'
import { pinDate } from '../../test-utils/pinDate'
import { BREAKDOWN_LOAD_ERROR, breakdownDate, breakdownStatementName, useCardBreakdown } from '../useCardBreakdown'

const { getCardBreakdownMock } = vi.hoisted(() => ({
  getCardBreakdownMock: vi.fn<FinancialApiClient['getCardBreakdown']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: { getCardBreakdown: getCardBreakdownMock } as Partial<FinancialApiClient>,
}))

const renderBreakdown = (cardId: string | null) =>
  renderHook(({ id }: { id: string | null }) => useCardBreakdown(id), { initialProps: { id: cardId } })

beforeEach(() => {
  getCardBreakdownMock.mockReset()
})

describe('useCardBreakdown', () => {
  it('loads the breakdown of the card', async () => {
    const breakdown = cardBreakdown()
    getCardBreakdownMock.mockResolvedValue(breakdown)
    const { result } = renderBreakdown('paypal')

    expect(result.current.isLoading).toBe(true)
    await waitFor(() => expect(result.current.breakdown).toEqual(breakdown))

    expect(result.current.isLoading).toBe(false)
    expect(getCardBreakdownMock).toHaveBeenCalledExactlyOnceWith('paypal')
  })

  it('asks for nothing without a tracked card', async () => {
    const { result } = renderBreakdown(null)

    await act(() => result.current.refresh())

    expect(result.current).toMatchObject({ breakdown: null, isLoading: false, error: null })
    expect(getCardBreakdownMock).not.toHaveBeenCalled()
  })

  it('reports a failed load and loads again on retry', async () => {
    getCardBreakdownMock.mockRejectedValueOnce('down')
    const { result } = renderBreakdown('paypal')
    await waitFor(() => expect(result.current.error).toBe(BREAKDOWN_LOAD_ERROR))
    expect(result.current).toMatchObject({ breakdown: null, isLoading: false })

    getCardBreakdownMock.mockResolvedValue(cardBreakdown())
    act(() => result.current.retry())

    expect(result.current.isLoading).toBe(true)
    await waitFor(() => expect(result.current.breakdown).not.toBeNull())
    expect(result.current.error).toBeNull()
  })

  it('keeps the last figures while a refresh runs and after it fails', async () => {
    const before = cardBreakdown()
    const refreshed = deferred<CardBreakdownDto>()
    getCardBreakdownMock.mockResolvedValueOnce(before).mockReturnValueOnce(refreshed.promise)
    const { result } = renderBreakdown('paypal')
    await waitFor(() => expect(result.current.breakdown).toEqual(before))

    let refresh!: Promise<void>
    act(() => {
      refresh = result.current.refresh()
    })
    expect(result.current).toMatchObject({ breakdown: before, isLoading: false, error: null })

    refreshed.reject(new Error('down'))
    await act(() => refresh)
    expect(result.current).toMatchObject({ breakdown: before, isLoading: false, isRetrying: false, error: 'down' })

    const after = cardBreakdown({ totalOwed: 1 })
    getCardBreakdownMock.mockResolvedValueOnce(after)
    act(() => result.current.retry())
    expect(result.current).toMatchObject({ breakdown: before, isLoading: false, isRetrying: true })
    await waitFor(() => expect(result.current.breakdown).toEqual(after))
    expect(result.current.isRetrying).toBe(false)
  })

  it("never shows one card's error on another, whose first render is already loading", async () => {
    getCardBreakdownMock.mockRejectedValueOnce(new Error('down')).mockReturnValue(never())
    const renders: Array<ReturnType<typeof useCardBreakdown>> = []
    const { result, rerender } = renderHook(
      ({ id }: { id: string }) => {
        const resource = useCardBreakdown(id)
        renders.push(resource)
        return resource
      },
      { initialProps: { id: 'paypal' } },
    )
    await waitFor(() => expect(result.current.error).toBe('down'))
    renders.length = 0

    rerender({ id: 'amex' })

    expect(renders.map(({ isLoading, error }) => isLoading && error === null)).not.toContain(false)
    expect(result.current.breakdown).toBeNull()
  })

  it.each([
    ['failed', () => Promise.reject(new Error('down'))],
    ['never finished loading', () => never<CardBreakdownDto>()],
  ])('loads a card again, with nothing to say is out of date, after another card %s', async (_, loadOther) => {
    getCardBreakdownMock.mockResolvedValueOnce(cardBreakdown()).mockImplementationOnce(loadOther)
    const { result, rerender } = renderBreakdown('paypal')
    await waitFor(() => expect(result.current.breakdown).not.toBeNull())
    await act(async () => rerender({ id: 'amex' }))
    const again = deferred<CardBreakdownDto>()
    getCardBreakdownMock.mockReturnValueOnce(again.promise)

    rerender({ id: 'paypal' })
    expect(result.current).toMatchObject({ breakdown: null, isLoading: true, isRetrying: false, error: null })

    const fresh = cardBreakdown({ totalOwed: 10 })
    await act(async () => again.resolve(fresh))
    expect(result.current).toMatchObject({ breakdown: fresh, isLoading: false, isRetrying: false, error: null })
  })

  it("never shows one card's figures on another", async () => {
    const other = deferred<CardBreakdownDto>()
    getCardBreakdownMock.mockResolvedValueOnce(cardBreakdown()).mockReturnValueOnce(other.promise)
    const { result, rerender } = renderBreakdown('paypal')
    await waitFor(() => expect(result.current.breakdown).not.toBeNull())

    rerender({ id: 'amex' })
    expect(result.current).toMatchObject({ breakdown: null, isLoading: true })

    const amex = cardBreakdown({ totalOwed: 10 })
    await act(async () => other.resolve(amex))
    expect(result.current.breakdown).toEqual(amex)
    expect(getCardBreakdownMock).toHaveBeenLastCalledWith('amex')
  })
})

describe('breakdown dates', () => {
  beforeEach(() => pinDate('2026-12-11T12:00:00Z'))

  it('leaves the year out only in the current year', () => {
    expect(breakdownDate('2026-12-30')).toBe('30 Dec')
    expect(breakdownDate('2027-01-03')).toBe('3 Jan 2027')
    expect(breakdownStatementName(2026, 12)).toBe('December statement')
    expect(breakdownStatementName(2025, 1)).toBe('January 2025 statement')
  })
})
