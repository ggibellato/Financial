import { useCallback, useState } from 'react'
import { apiClient } from '../api/financialApiClient'
import type { AssetLineCreateDto, AssetLineDto, AssetLineUpdateDto } from '../api/types'
import { deleteFailedMessage, getSaveErrorMessage } from '../utils/formatters'
import { useCrudResource, usePendingOperation } from './useCrudResource'

export type MoveDirection = 'Up' | 'Down'

export interface AssetLineMove {
  id: string
  direction: MoveDirection
}

export interface AssetLinesData {
  assetLines: AssetLineDto[]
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

const NO_ASSET_LINES: AssetLineDto[] = []

export function useAssetLines(): AssetLinesData {
  const resource = useCrudResource({
    load: () => apiClient.getAssetLines(),
    initialData: NO_ASSET_LINES,
    loadErrorMessage: 'Unable to load asset lines.',
    refreshMode: 'silent',
  })
  const { mutateAndRefresh, runPendingMutation } = resource
  const move = usePendingOperation()
  const [moveDirection, setMoveDirection] = useState<MoveDirection>('Up')
  const { start: startMove, succeed: endMove, fail: failMove, clearError: clearMoveError } = move

  const save = useCallback(
    (mutation: () => Promise<AssetLineDto>) =>
      mutateAndRefresh(async () => {
        const line = await mutation()
        clearMoveError()
        return line
      }),
    [mutateAndRefresh, clearMoveError],
  )

  const createAssetLine = useCallback((request: AssetLineCreateDto) => save(() => apiClient.createAssetLine(request)), [save])

  const updateAssetLine = useCallback(
    (id: string, request: AssetLineUpdateDto) => save(() => apiClient.updateAssetLine(id, request)),
    [save],
  )

  const moveAssetLine = useCallback(
    async (id: string, direction: MoveDirection) => {
      setMoveDirection(direction)
      startMove(id)
      try {
        await mutateAndRefresh(() => apiClient.moveAssetLine(id, { direction }))
        endMove()
        return true
      } catch (err) {
        failMove(getSaveErrorMessage(err, 'The asset line could not be moved. Try again.'))
        return false
      }
    },
    [mutateAndRefresh, startMove, endMove, failMove],
  )

  const deleteAssetLine = useCallback(
    (id: string) => {
      clearMoveError()
      runPendingMutation(id, () => apiClient.deleteAssetLine(id), deleteFailedMessage('asset line'))
    },
    [runPendingMutation, clearMoveError],
  )

  return {
    assetLines: resource.data,
    isLoading: resource.isLoading,
    error: resource.error,
    retry: resource.retry,
    createAssetLine,
    updateAssetLine,
    moveAssetLine,
    runningMove: move.pendingId === null ? null : { id: move.pendingId, direction: moveDirection },
    deleteAssetLine,
    deletingId: resource.pendingId,
    actionError: move.pendingError ?? resource.pendingError,
  }
}
