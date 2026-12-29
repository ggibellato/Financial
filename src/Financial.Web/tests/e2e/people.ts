const SECRET_VARIABLE = 'E2E_DOOR_IN_SECRET'

export const ADMIN = 'admin@example.com'
export const VIEWER = 'viewer@example.com'

export function headersOf(email: string): Record<string, string> {
  const secret = process.env[SECRET_VARIABLE]
  if (!secret) {
    throw new Error(`${SECRET_VARIABLE} is required: the secret in the access file of the app under test`)
  }
  return { 'X-Door-In-Secret': secret, 'X-Forwarded-Email': email }
}
