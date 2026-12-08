import { useCallback, useEffect, useReducer } from 'react'
import { apiClient, type BensEDireitosRequest } from '../api/financialApiClient'
import type { BensEDireitosDto } from '../api/types'

export const BENS_E_DIREITOS_ERROR = "Couldn't build the text."

interface BensEDireitosState {
  isLoading: boolean
  data: BensEDireitosDto | null
  error: string | null
  retryCount: number
}

type BensEDireitosAction =
  | { type: 'FETCH_START' }
  | { type: 'FETCH_SUCCESS'; payload: BensEDireitosDto }
  | { type: 'FETCH_ERROR' }
  | { type: 'RETRY' }

const INITIAL_STATE: BensEDireitosState = { isLoading: false, data: null, error: null, retryCount: 0 }

function reducer(state: BensEDireitosState, action: BensEDireitosAction): BensEDireitosState {
  switch (action.type) {
    case 'FETCH_START':
      return { ...state, isLoading: true, data: null, error: null }
    case 'FETCH_SUCCESS':
      return { ...state, isLoading: false, data: action.payload }
    case 'FETCH_ERROR':
      return { ...state, isLoading: false, error: BENS_E_DIREITOS_ERROR }
    case 'RETRY':
      return { ...state, retryCount: state.retryCount + 1 }
    default:
      return state
  }
}

export interface BensEDireitosData {
  isLoading: boolean
  data: BensEDireitosDto | null
  error: string | null
  retry: () => void
}

export function useBensEDireitos(target: BensEDireitosRequest | null): BensEDireitosData {
  const [state, dispatch] = useReducer(reducer, INITIAL_STATE)

  useEffect(() => {
    if (!target) return

    let isSuperseded = false
    dispatch({ type: 'FETCH_START' })
    void apiClient
      .getBensEDireitos(target)
      .then((data) => {
        if (!isSuperseded) dispatch({ type: 'FETCH_SUCCESS', payload: data })
      })
      .catch(() => {
        if (!isSuperseded) dispatch({ type: 'FETCH_ERROR' })
      })
    return () => {
      isSuperseded = true
    }
  }, [target, state.retryCount])

  const retry = useCallback(() => dispatch({ type: 'RETRY' }), [])

  return { isLoading: state.isLoading, data: state.data, error: state.error, retry }
}
