/* eslint-disable react-refresh/only-export-components */
import { createContext, useContext, useEffect, type ReactNode } from 'react'
import { onAccessDenied } from '../api/accessDenied'
import { isAccessDenied, isNetworkFailure, type ApiError } from '../api/apiError'
import { apiClient } from '../api/financialApiClient'
import AccessDenied from '../components/AccessDenied'
import ErrorState from '../components/ErrorState'
import LoadingState from '../components/LoadingState'
import { useAsyncResource } from '../hooks/useAsyncResource'

const ACCESS_LOAD_ERROR = "Couldn't check your access."
const PUBLIC_READ_ONLY_REASON = 'publicReadOnly'

type AccessLoad = { isAllowed: true; canSave: boolean; isPublicReadOnly: boolean } | { isAllowed: false; email?: string }

export const CanSaveContext = createContext(true)

const PublicReadOnlyContext = createContext(false)

export function useCanSave(): boolean {
  return useContext(CanSaveContext)
}

export function useIsPublicReadOnly(): boolean {
  return useContext(PublicReadOnlyContext)
}

const deniedTo = ({ email }: ApiError): AccessLoad => ({ isAllowed: false, email })

async function loadAccess(): Promise<AccessLoad> {
  try {
    const { canSave, readOnlyReason } = await apiClient.getAccess()
    return { isAllowed: true, canSave, isPublicReadOnly: readOnlyReason === PUBLIC_READ_ONLY_REASON }
  } catch (err) {
    if (isAccessDenied(err)) return deniedTo(err)
    throw isNetworkFailure(err) ? new Error(ACCESS_LOAD_ERROR) : err
  }
}

export function AccessProvider({ children }: { children: ReactNode }) {
  const { data: access, error, retry, setData } = useAsyncResource(loadAccess, [], ACCESS_LOAD_ERROR, { initialLoading: true })

  useEffect(() => onAccessDenied((refusal) => setData(() => deniedTo(refusal))), [setData])

  const isOpen = !!access?.isAllowed
  return (
    <div role={isOpen ? undefined : 'main'} className={isOpen ? undefined : 'app-gate'}>
      {access?.isAllowed ? (
        <CanSaveContext.Provider value={access.canSave}>
          <PublicReadOnlyContext.Provider value={access.isPublicReadOnly}>{children}</PublicReadOnlyContext.Provider>
        </CanSaveContext.Provider>
      ) : access ? (
        <AccessDenied email={access.email} />
      ) : error ? (
        <ErrorState message={error} onRetry={retry} />
      ) : (
        <LoadingState />
      )}
    </div>
  )
}
