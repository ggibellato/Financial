import { apiClient, type BensEDireitosRequest } from '../api/financialApiClient'
import type { BensEDireitosDto } from '../api/types'
import { useAsyncResource } from './useAsyncResource'

export const BENS_E_DIREITOS_ERROR = "Couldn't build the text."

export interface BensEDireitosData {
  isLoading: boolean
  data: BensEDireitosDto | null
  error: string | null
  retry: () => void
}

export function useBensEDireitos(request: BensEDireitosRequest): BensEDireitosData {
  const { isLoading, data, error, retry } = useAsyncResource(
    () => apiClient.getBensEDireitos(request).catch(withoutServerMessage),
    [request],
    BENS_E_DIREITOS_ERROR,
    { initialLoading: true },
  )

  return { isLoading, data, error, retry }
}

function withoutServerMessage(): Promise<never> {
  return Promise.reject(BENS_E_DIREITOS_ERROR)
}
