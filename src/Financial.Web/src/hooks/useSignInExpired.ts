import { useEffect, useState } from 'react'
import { apiClient } from '../api/financialApiClient'
import { onSignInExpiredChange } from '../api/signInExpired'

export function useSignInExpired(): boolean {
  const [isExpired, setIsExpired] = useState(false)

  useEffect(() => onSignInExpiredChange(setIsExpired), [])

  useEffect(() => {
    if (!isExpired) return

    const checkOnReturn = () => {
      if (document.visibilityState !== 'visible') return
      void apiClient.getAccess().catch(() => {
        // Still signed out: the client reported it, and the bar stays.
      })
    }

    document.addEventListener('visibilitychange', checkOnReturn)
    return () => document.removeEventListener('visibilitychange', checkOnReturn)
  }, [isExpired])

  return isExpired
}
