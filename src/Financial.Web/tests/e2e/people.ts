import { sign } from 'node:crypto'
import { readFileSync } from 'node:fs'

const SECRET_VARIABLE = 'E2E_DOOR_IN_SECRET'
const GOOGLE_KEY_VARIABLE = 'E2E_GOOGLE_KEY_FILE'
const GOOGLE_CLIENT = 'e2e.apps.googleusercontent.com'
const PROOF_LIFE_SECONDS = 3 * 60 * 60

export const ADMIN = 'admin@example.com'
export const VIEWER = 'viewer@example.com'

function required(variable: string, meaning: string): string {
  const value = process.env[variable]
  if (!value) throw new Error(`${variable} is required: ${meaning}`)
  return value
}

function encode(part: object): string {
  return Buffer.from(JSON.stringify(part)).toString('base64url')
}

function googleProofFor(email: string): string {
  const key = readFileSync(required(GOOGLE_KEY_VARIABLE, 'the private key file written by make-google-key.mjs'))
  const now = Math.floor(Date.now() / 1000)
  const claims = {
    iss: 'https://accounts.google.com',
    aud: GOOGLE_CLIENT,
    email,
    email_verified: true,
    iat: now,
    exp: now + PROOF_LIFE_SECONDS,
  }
  const content = `${encode({ alg: 'RS256', kid: 'e2e', typ: 'JWT' })}.${encode(claims)}`
  return `${content}.${sign('sha256', Buffer.from(content), key).toString('base64url')}`
}

export function headersOf(email: string): Record<string, string> {
  return {
    'X-Door-In-Secret': required(SECRET_VARIABLE, 'the secret in the access file of the app under test'),
    'X-Google-Id-Token': googleProofFor(email),
  }
}
