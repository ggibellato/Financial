import { useCallback, useState } from 'react'
import { apiClient } from '../api/financialApiClient'
import type { TitheSettingsDto } from '../api/types'
import { getErrorMessage } from '../utils/formatters'
import { useAsyncResource } from './useAsyncResource'

export const TITHE_SETTINGS_LOAD_ERROR = 'Unable to load the tithe settings.'
export const TITHE_SETTINGS_SAVE_ERROR = 'Unable to save the tithe settings.'

export interface TitheSettingsData {
  ignoredThrough: string | null
  isLoading: boolean
  error: string | null
  retry: () => void
  isSaving: boolean
  saveError: string | null
  save: (ignoredThrough: string | null) => Promise<boolean>
}

export function useTitheSettings(): TitheSettingsData {
  const [isSaving, setIsSaving] = useState(false)
  const [saveError, setSaveError] = useState<string | null>(null)
  const { data, isLoading, error, retry, setData } = useAsyncResource<TitheSettingsDto>(
    () => apiClient.getTitheSettings(),
    [],
    TITHE_SETTINGS_LOAD_ERROR,
    { initialLoading: true, keepDataWhileLoading: true },
  )

  const save = useCallback(
    async (ignoredThrough: string | null) => {
      setIsSaving(true)
      setSaveError(null)
      try {
        const saved = await apiClient.updateTitheSettings({ investmentIncomeIgnoredThrough: ignoredThrough })
        setData(() => saved)
        return true
      } catch (err: unknown) {
        setSaveError(getErrorMessage(err, TITHE_SETTINGS_SAVE_ERROR))
        return false
      } finally {
        setIsSaving(false)
      }
    },
    [setData],
  )

  return {
    ignoredThrough: data?.investmentIncomeIgnoredThrough ?? null,
    isLoading,
    error,
    retry,
    isSaving,
    saveError,
    save,
  }
}
