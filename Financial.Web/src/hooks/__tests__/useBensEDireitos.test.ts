import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { BensEDireitosRequest, FinancialApiClient } from '../../api/financialApiClient'
import { BENS_E_DIREITOS_ERROR, useBensEDireitos } from '../useBensEDireitos'
import { deferred } from '../../test-utils/deferred'
import { bensEDireitos, bensEDireitosRequest } from '../../test/bensEDireitos'
import type { BensEDireitosDto } from '../../api/types'

const { getBensEDireitosMock } = vi.hoisted(() => ({
  getBensEDireitosMock: vi.fn<FinancialApiClient['getBensEDireitos']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: { getBensEDireitos: getBensEDireitosMock } as Partial<FinancialApiClient>,
}))

describe('useBensEDireitos', () => {
  beforeEach(() => {
    getBensEDireitosMock.mockReset().mockResolvedValue(bensEDireitos())
  })

  it('loads the content for the target', async () => {
    const target = bensEDireitosRequest()
    const pending = deferred<BensEDireitosDto>()
    getBensEDireitosMock.mockReturnValue(pending.promise)

    const { result } = renderHook(() => useBensEDireitos(target))

    expect(result.current.isLoading).toBe(true)
    expect(getBensEDireitosMock).toHaveBeenCalledWith(target)
    await act(async () => pending.resolve(bensEDireitos()))
    expect(result.current).toMatchObject({ isLoading: false, data: bensEDireitos(), error: null })
  })

  it('starts loading on the first render, so the dialog never shows an empty result before the request', () => {
    getBensEDireitosMock.mockReturnValue(deferred<BensEDireitosDto>().promise)
    const target = bensEDireitosRequest()
    const loadingByRender: boolean[] = []

    renderHook(() => {
      const state = useBensEDireitos(target)
      loadingByRender.push(state.isLoading)
      return state
    })

    expect(loadingByRender[0]).toBe(true)
  })

  it('shows the fixed error message, not the server message, and retry reloads', async () => {
    getBensEDireitosMock.mockRejectedValueOnce(new Error('Asset "BTCI11" was not found.'))
    const target = bensEDireitosRequest()

    const { result } = renderHook(() => useBensEDireitos(target))

    await waitFor(() => expect(result.current.error).toBe(BENS_E_DIREITOS_ERROR))
    act(() => result.current.retry())
    await waitFor(() => expect(result.current.data).toEqual(bensEDireitos()))
    expect(result.current.error).toBeNull()
    expect(getBensEDireitosMock).toHaveBeenCalledTimes(2)
  })

  it('ignores a response for a target that has since changed', async () => {
    const first = deferred<BensEDireitosDto>()
    getBensEDireitosMock.mockReturnValueOnce(first.promise).mockResolvedValueOnce(bensEDireitos({ ticker: 'HGLG11' }))
    const { result, rerender } = renderHook(({ target }: { target: BensEDireitosRequest }) => useBensEDireitos(target), {
      initialProps: { target: bensEDireitosRequest() },
    })

    rerender({ target: bensEDireitosRequest({ assetName: 'HGLG11' }) })
    await waitFor(() => expect(result.current.data?.ticker).toBe('HGLG11'))
    await act(async () => first.resolve(bensEDireitos()))

    expect(result.current.data?.ticker).toBe('HGLG11')
  })
})
