import { isAccessDenied, type ApiError } from './apiError'
import { createSignal } from './signal'

const accessDenied = createSignal<ApiError>()

export const onAccessDenied = accessDenied.listen

export function reportAccessDenied(error: ApiError): void {
  if (isAccessDenied(error)) accessDenied.report(error)
}
