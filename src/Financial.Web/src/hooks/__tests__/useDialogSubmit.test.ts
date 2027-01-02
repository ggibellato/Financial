import { act, renderHook } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError, NETWORK_FAILURE_STATUS } from '../../api/apiError'
import { useDialogSubmit } from '../useDialogSubmit'
import { deferred, never } from '../../test-utils/deferred'

describe('useDialogSubmit', () => {
  it('starts idle with no error', () => {
    const { result } = renderHook(() => useDialogSubmit('The bank could not be saved.'))

    expect(result.current.isSaving).toBe(false)
    expect(result.current.error).toBeNull()
  })

  it('reports saving while the save is pending and stays saving once it resolves', async () => {
    const pendingSave = deferred<void>()
    const save = vi.fn(() => pendingSave.promise)
    const { result } = renderHook(() => useDialogSubmit('The bank could not be saved.'))

    let pending: Promise<void> = Promise.resolve()
    act(() => { pending = result.current.submit(save) })

    expect(result.current.isSaving).toBe(true)

    await act(async () => {
      pendingSave.resolve()
      await pending
    })

    expect(save).toHaveBeenCalledTimes(1)
    expect(result.current.isSaving).toBe(true)
    expect(result.current.error).toBeNull()
  })

  it('shows the rejection message and re-enables saving when the save throws an Error', async () => {
    const { result } = renderHook(() => useDialogSubmit('The bank could not be saved.'))

    await act(() => result.current.submit(() => Promise.reject(new Error('A bank named "Barclays" already exists.'))))

    expect(result.current.error).toBe('A bank named "Barclays" already exists.')
    expect(result.current.isSaving).toBe(false)
  })

  it('exposes the latest rejection and clears it when a new save starts', async () => {
    const rejection = new ApiError('That name is taken.', 409, { code: 'duplicateName' })
    const { result } = renderHook(() => useDialogSubmit('The account could not be saved.'))

    await act(() => result.current.submit(() => Promise.reject(rejection)))
    expect(result.current.failure).toBe(rejection)
    expect(result.current.error).toBe('That name is taken.')

    act(() => { void result.current.submit(() => never()) })
    expect(result.current.failure).toBeNull()
    expect(result.current.error).toBeNull()
    expect(result.current.isSaving).toBe(true)
  })

  it('asks to check the connection when the save never reached the server', async () => {
    const { result } = renderHook(() => useDialogSubmit('The bank could not be saved.'))

    await act(() => result.current.submit(() => Promise.reject(new ApiError('Failed to fetch', NETWORK_FAILURE_STATUS))))

    expect(result.current.error).toBe('Could not save. Check the connection and try again.')
    expect(result.current.isSaving).toBe(false)
  })

  it('falls back to the given message when the rejection is not an Error', async () => {
    const { result } = renderHook(() => useDialogSubmit('The bank could not be saved.'))

    await act(() => result.current.submit(() => Promise.reject('network down')))

    expect(result.current.error).toBe('The bank could not be saved.')
  })
})
