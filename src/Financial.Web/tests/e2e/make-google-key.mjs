import { generateKeyPairSync } from 'node:crypto'
import { writeFileSync } from 'node:fs'

const [privateKeyFile, publicKeysFile] = process.argv.slice(2)
if (!privateKeyFile || !publicKeysFile) {
  throw new Error('Usage: node make-google-key.mjs <private key file> <public keys file>')
}

const { privateKey, publicKey } = generateKeyPairSync('rsa', { modulusLength: 2048 })
const publicKeys = { keys: [{ ...publicKey.export({ format: 'jwk' }), kid: 'e2e', use: 'sig', alg: 'RS256' }] }

writeFileSync(privateKeyFile, privateKey.export({ type: 'pkcs8', format: 'pem' }), { mode: 0o600 })
writeFileSync(publicKeysFile, JSON.stringify(publicKeys))
