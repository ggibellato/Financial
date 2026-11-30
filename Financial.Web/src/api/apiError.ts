interface ApiErrorDetails {
  code?: string
  balance?: number
}

const OVERDRAFT_CONFIRMATION_CODE = 'overdraftConfirmationRequired'
const DUPLICATE_NAME_CODE = 'duplicateName'
const PRICE_SOURCE_UNAVAILABLE_CODE = 'priceSourceUnavailable'

export class ApiError extends Error {
  status: number
  code?: string
  balance?: number

  constructor(message: string, status: number, { code, balance }: ApiErrorDetails = {}) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.balance = balance
  }
}

export const NETWORK_FAILURE_STATUS = 0

export function isNetworkFailure(err: unknown): boolean {
  return err instanceof ApiError && err.status === NETWORK_FAILURE_STATUS
}

export function isNotFound(err: unknown): boolean {
  return err instanceof ApiError && err.status === 404
}

const BAD_REQUEST_STATUS = 400

export function isBadRequest(err: unknown): err is ApiError {
  return err instanceof ApiError && err.status === BAD_REQUEST_STATUS
}

const CONFLICT_STATUS = 409

export function isConflict(err: unknown): err is ApiError {
  return err instanceof ApiError && err.status === CONFLICT_STATUS
}

export function isDuplicateName(err: unknown): boolean {
  return isConflict(err) && err.code === DUPLICATE_NAME_CODE
}

const SERVICE_UNAVAILABLE_STATUS = 503

export function isPriceSourceUnavailable(err: unknown): boolean {
  return err instanceof ApiError && err.status === SERVICE_UNAVAILABLE_STATUS && err.code === PRICE_SOURCE_UNAVAILABLE_CODE
}

export function overdraftBalance(err: ApiError): number | null {
  return err.code === OVERDRAFT_CONFIRMATION_CODE ? (err.balance ?? null) : null
}
