import { act, renderHook } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import { reportSignInExpired } from '../../api/signInExpired'
import { useSignInExpired } from '../useSignInExpired'

const { getAccessMock } = vi.hoisted(() => ({ getAccessMock: vi.fn<FinancialApiClient['getAccess']>() }))

vi.mock('../../api/financialApiClient', () => ({ apiClient: { getAccess: getAccessMock } }))

const switchTabTo = async (visibility: DocumentVisibilityState) => {
  vi.spyOn(document, 'visibilityState', 'get').mockReturnValue(visibility)
  await act(async () => {
    document.dispatchEvent(new Event('visibilitychange'))
  })
}

describe('useSignInExpired', () => {
  beforeEach(() => {
    getAccessMock.mockReset().mockRejectedValue(new Error('still signed out'))
  })

  afterEach(() => {
    vi.restoreAllMocks()
  })

  it('asks the server again when the user comes back to the tab, and stays expired if that fails', async () => {
    const { result } = renderHook(() => useSignInExpired())
    act(() => reportSignInExpired(true))

    await switchTabTo('hidden')
    expect(getAccessMock).not.toHaveBeenCalled()

    await switchTabTo('visible')
    expect(getAccessMock).toHaveBeenCalledTimes(1)
    expect(result.current).toBe(true)
  })

  it('asks nothing on return while signed in, before or after an expired sign-in', async () => {
    renderHook(() => useSignInExpired())
    await switchTabTo('visible')

    act(() => reportSignInExpired(true))
    act(() => reportSignInExpired(false))
    await switchTabTo('visible')

    expect(getAccessMock).not.toHaveBeenCalled()
  })
})
