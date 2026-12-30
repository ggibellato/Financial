import { act, renderHook } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import { reportSignIn } from '../../api/signInState'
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

  it('follows what the last answer said about the sign-in', () => {
    const { result } = renderHook(() => useSignInExpired())
    expect(result.current).toBe(false)

    act(() => reportSignIn(true))
    expect(result.current).toBe(true)

    act(() => reportSignIn(false))
    expect(result.current).toBe(false)
  })

  it('asks the server again when the user comes back to the tab, and stays expired if that fails', async () => {
    const { result } = renderHook(() => useSignInExpired())
    act(() => reportSignIn(true))

    await switchTabTo('hidden')
    expect(getAccessMock).not.toHaveBeenCalled()

    await switchTabTo('visible')
    expect(getAccessMock).toHaveBeenCalledTimes(1)
    expect(result.current).toBe(true)
  })

  it('asks nothing on return while signed in, before or after an expired sign-in', async () => {
    renderHook(() => useSignInExpired())
    await switchTabTo('visible')

    act(() => reportSignIn(true))
    act(() => reportSignIn(false))
    await switchTabTo('visible')

    expect(getAccessMock).not.toHaveBeenCalled()
  })
})
