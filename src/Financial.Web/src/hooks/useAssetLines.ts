import { useCallback, useState } from 'react'
import { apiClient } from '../api/financialApiClient'
import type { AccountDto, AssetLineBrokerDto, AssetLineCreateDto, AssetLineDto, AssetLineUpdateDto } from '../api/types'
import { deleteFailedMessage, getSaveErrorMessage } from '../utils/formatters'
import { useCrudResource } from './useCrudResource'

export type MoveDirection = 'Up' | 'Down'

export interface AssetLineMove {
  id: string
  direction: MoveDirection
}

export interface AssetLinesData {
  assetLines: AssetLineDto[]
  accounts: AccountDto[]
  brokers: AssetLineBrokerDto[]
  isLoading: boolean
  error: string | null
  retry: () => void
  createAssetLine: (request: AssetLineCreateDto) => Promise<AssetLineDto>
  updateAssetLine: (id: string, request: AssetLineUpdateDto) => Promise<AssetLineDto>
  moveAssetLine: (id: string, direction: MoveDirection) => Promise<boolean>
  runningMove: AssetLineMove | null
  deleteAssetLine: (id: string) => void
  deletingId: string | null
  actionError: string | null
}

interface LoadedAssetLines {
  assetLines: AssetLineDto[]
  accounts: AccountDto[]
  brokers: AssetLineBrokerDto[]
}

const NOTHING_LOADED: LoadedAssetLines = { assetLines: [], accounts: [], brokers: [] }

async function loadAssetLines(): Promise<LoadedAssetLines> {
  const [assetLines, accounts, brokers] = await Promise.all([
    apiClient.getAssetLines(),
    apiClient.getAccounts(),
    apiClient.getAssetLineBrokers(),
  ])
  return { assetLines, accounts, brokers }
}

export function useAssetLines(): AssetLinesData {
  const resource = useCrudResource({
    load: loadAssetLines,
    initialData: NOTHING_LOADED,
    loadErrorMessage: 'Unable to load asset lines.',
    refreshMode: 'silent',
  })
  const { mutateAndRefresh, runPendingMutation } = resource
  const [runningMove, setRunningMove] = useState<AssetLineMove | null>(null)
  const [moveError, setMoveError] = useState<string | null>(null)

  const save = useCallback(
    (mutation: () => Promise<AssetLineDto>) =>
      mutateAndRefresh(async () => {
        const line = await mutation()
        setMoveError(null)
        return line
      }),
    [mutateAndRefresh],
  )

  const createAssetLine = useCallback((request: AssetLineCreateDto) => save(() => apiClient.createAssetLine(request)), [save])

  const updateAssetLine = useCallback(
    (id: string, request: AssetLineUpdateDto) => save(() => apiClient.updateAssetLine(id, request)),
    [save],
  )

  const moveAssetLine = useCallback(
    async (id: string, direction: MoveDirection) => {
      setRunningMove({ id, direction })
      setMoveError(null)
      try {
        await mutateAndRefresh(() => apiClient.moveAssetLine(id, { direction }))
        return true
      } catch (err) {
        setMoveError(getSaveErrorMessage(err, 'The asset line could not be moved. Try again.'))
        return false
      } finally {
        setRunningMove(null)
      }
    },
    [mutateAndRefresh],
  )

  const deleteAssetLine = useCallback(
    (id: string) => {
      setMoveError(null)
      runPendingMutation(id, () => apiClient.deleteAssetLine(id), deleteFailedMessage('asset line'))
    },
    [runPendingMutation],
  )

  return {
    assetLines: resource.data.assetLines,
    accounts: resource.data.accounts,
    brokers: resource.data.brokers,
    isLoading: resource.isLoading,
    error: resource.error,
    retry: resource.retry,
    createAssetLine,
    updateAssetLine,
    moveAssetLine,
    runningMove,
    deleteAssetLine,
    deletingId: resource.pendingId,
    actionError: moveError ?? resource.pendingError,
  }
}
