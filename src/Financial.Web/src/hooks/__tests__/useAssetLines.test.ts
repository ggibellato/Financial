import { act, renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { FinancialApiClient } from '../../api/financialApiClient'
import type { AssetLineCreateDto } from '../../api/types'
import { account } from '../../test/account'
import { assetLine, assetLineBroker } from '../../test/assetLine'
import { deferred } from '../../test-utils/deferred'
import { useAssetLines } from '../useAssetLines'

const { getAssetLinesMock, getAccountsMock, getAssetLineBrokersMock, createAssetLineMock, updateAssetLineMock, moveAssetLineMock, deleteAssetLineMock } = vi.hoisted(() => ({
  getAssetLinesMock: vi.fn<FinancialApiClient['getAssetLines']>(),
  getAccountsMock: vi.fn<FinancialApiClient['getAccounts']>(),
  getAssetLineBrokersMock: vi.fn<FinancialApiClient['getAssetLineBrokers']>(),
  createAssetLineMock: vi.fn<FinancialApiClient['createAssetLine']>(),
  updateAssetLineMock: vi.fn<FinancialApiClient['updateAssetLine']>(),
  moveAssetLineMock: vi.fn<FinancialApiClient['moveAssetLine']>(),
  deleteAssetLineMock: vi.fn<FinancialApiClient['deleteAssetLine']>(),
}))

vi.mock('../../api/financialApiClient', () => ({
  apiClient: {
    getAssetLines: getAssetLinesMock,
    getAccounts: getAccountsMock,
    getAssetLineBrokers: getAssetLineBrokersMock,
    createAssetLine: createAssetLineMock,
    updateAssetLine: updateAssetLineMock,
    moveAssetLine: moveAssetLineMock,
    deleteAssetLine: deleteAssetLineMock,
  } as Partial<FinancialApiClient>,
}))

const CHIP = assetLine({ id: 'l1', name: 'Chip' })
const CHASE = account({ id: 'a1', name: 'Chase' })
const BARCLAYS = assetLine({ id: 'l2', name: 'Barclays' })
const REQUEST: AssetLineCreateDto = { name: 'XE', section: 'UnitedKingdom', currency: 'GBP', sourceAccountId: null, sourceBroker: null, note: null, isActive: true }

async function renderLoaded() {
  const view = renderHook(() => useAssetLines())
  await waitFor(() => expect(view.result.current.isLoading).toBe(false))
  return view
}

async function failAMove(result: Awaited<ReturnType<typeof renderLoaded>>['result']) {
  moveAssetLineMock.mockRejectedValueOnce(new Error('Move refused.'))
  await act(async () => {
    await result.current.moveAssetLine('l2', 'Up')
  })
  expect(result.current.actionError).toBe('Move refused.')
}

describe('useAssetLines', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    getAssetLinesMock.mockResolvedValue([CHIP, BARCLAYS])
    getAccountsMock.mockResolvedValue([CHASE])
    getAssetLineBrokersMock.mockResolvedValue([assetLineBroker('XPI', 'BRL', ['FII'])])
    createAssetLineMock.mockResolvedValue(assetLine({ id: 'l3', name: 'XE' }))
    updateAssetLineMock.mockResolvedValue(CHIP)
    moveAssetLineMock.mockResolvedValue(undefined)
    deleteAssetLineMock.mockResolvedValue(undefined)
  })

  it('fails as a whole when the accounts could not be loaded, so an edit never drops a link', async () => {
    getAccountsMock.mockRejectedValue(new Error('Accounts are down.'))
    const { result } = await renderLoaded()

    expect(result.current.error).toBe('Accounts are down.')
    expect(result.current.assetLines).toEqual([])
  })

  it('fails as a whole when the brokers could not be loaded', async () => {
    getAssetLineBrokersMock.mockRejectedValue(new Error('Brokers are down.'))
    const { result } = await renderLoaded()

    expect(result.current.error).toBe('Brokers are down.')
    expect(result.current.brokers).toEqual([])
  })

  it('loads the lines with the accounts and brokers they can be linked to', async () => {
    const { result } = await renderLoaded()

    expect(result.current.assetLines).toEqual([CHIP, BARCLAYS])
    expect(result.current.accounts).toEqual([CHASE])
    expect(result.current.brokers).toEqual([assetLineBroker('XPI', 'BRL', ['FII'])])
    expect(result.current.runningMove).toBeNull()
    expect(result.current.actionError).toBeNull()
  })

  it('gives its own message when loading fails without one', async () => {
    getAssetLinesMock.mockRejectedValue('offline')
    const { result } = await renderLoaded()

    expect(result.current.error).toBe('Unable to load asset lines.')
  })

  it.each([
    ['createAssetLine', (hook: ReturnType<typeof useAssetLines>) => hook.createAssetLine(REQUEST), createAssetLineMock, [REQUEST]],
    ['updateAssetLine', (hook: ReturnType<typeof useAssetLines>) => hook.updateAssetLine('l1', REQUEST), updateAssetLineMock, ['l1', REQUEST]],
  ] as const)('%s saves and refreshes the list without the loading state', async (_, save, mock, args) => {
    const { result } = await renderLoaded()
    const refresh = deferred<(typeof CHIP)[]>()
    getAssetLinesMock.mockReturnValue(refresh.promise)

    let saving!: Promise<unknown>
    act(() => {
      saving = save(result.current)
    })
    await waitFor(() => expect(getAssetLinesMock).toHaveBeenCalledTimes(2))
    expect(result.current.isLoading).toBe(false)
    await act(async () => {
      refresh.resolve([BARCLAYS])
      await saving
    })

    expect(mock).toHaveBeenCalledWith(...args)
    expect(result.current.assetLines).toEqual([BARCLAYS])
  })

  it('moves a line and stays moving until the refreshed list arrives', async () => {
    const { result } = await renderLoaded()
    const refresh = deferred<(typeof CHIP)[]>()
    getAssetLinesMock.mockReturnValue(refresh.promise)

    let moving!: Promise<boolean>
    act(() => {
      moving = result.current.moveAssetLine('l2', 'Up')
    })
    await waitFor(() => expect(getAssetLinesMock).toHaveBeenCalledTimes(2))
    expect(result.current.runningMove).toEqual({ id: 'l2', direction: 'Up' })
    expect(result.current.isLoading).toBe(false)
    await act(async () => {
      refresh.resolve([BARCLAYS, CHIP])
      expect(await moving).toBe(true)
    })

    expect(moveAssetLineMock).toHaveBeenCalledWith('l2', { direction: 'Up' })
    expect(result.current.runningMove).toBeNull()
    expect(result.current.assetLines).toEqual([BARCLAYS, CHIP])
  })

  it.each([
    [new Error('Direction is wrong.'), 'Direction is wrong.'],
    ['unknown', 'The asset line could not be moved. Try again.'],
  ])('keeps the list and gives the message when a move fails', async (failure, message) => {
    moveAssetLineMock.mockRejectedValue(failure)
    const { result } = await renderLoaded()

    await act(async () => {
      expect(await result.current.moveAssetLine('l2', 'Down')).toBe(false)
    })

    expect(result.current.actionError).toBe(message)
    expect(result.current.runningMove).toBeNull()
    expect(result.current.assetLines).toEqual([CHIP, BARCLAYS])
    expect(getAssetLinesMock).toHaveBeenCalledTimes(1)
  })

  it('clears a failed move once a line is saved', async () => {
    const { result } = await renderLoaded()
    await failAMove(result)

    await act(async () => {
      await result.current.createAssetLine(REQUEST)
    })

    expect(result.current.actionError).toBeNull()
  })

  it('deletes a line and refreshes the list', async () => {
    const { result } = await renderLoaded()
    getAssetLinesMock.mockResolvedValue([BARCLAYS])

    act(() => result.current.deleteAssetLine('l1'))

    expect(result.current.deletingId).toBe('l1')
    await waitFor(() => expect(result.current.assetLines).toEqual([BARCLAYS]))
    expect(deleteAssetLineMock).toHaveBeenCalledWith('l1')
    expect(result.current.deletingId).toBeNull()
  })

  it('replaces a failed move with the message of a delete that fails after it', async () => {
    const { result } = await renderLoaded()
    await failAMove(result)
    deleteAssetLineMock.mockRejectedValue('unknown')

    act(() => result.current.deleteAssetLine('l1'))

    await waitFor(() => expect(result.current.actionError).toBe('The asset line could not be deleted. Try again.'))
  })
})
