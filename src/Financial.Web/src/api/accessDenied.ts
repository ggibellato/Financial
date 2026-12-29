import { isAccessDenied, type ApiError } from './apiError'

type AccessDeniedListener = (error: ApiError) => void

const listeners = new Set<AccessDeniedListener>()

export function onAccessDenied(listener: AccessDeniedListener): () => void {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

export function reportAccessDenied(error: ApiError): void {
  if (isAccessDenied(error)) listeners.forEach((listener) => listener(error))
}
