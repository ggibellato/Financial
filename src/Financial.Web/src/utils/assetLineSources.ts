import type { AccountDto } from '../api/types'
import { accountsWith } from './accountCapabilities'

const SOURCE_CAPABILITIES = ['HasOpeningBalance', 'HasPots']

export function assetLineSources(accounts: AccountDto[], currency: string, linkedId: string | undefined): AccountDto[] {
  const inCurrency = accounts.filter(({ currencies }) => currencies.includes(currency))
  return accountsWith(inCurrency, SOURCE_CAPABILITIES, linkedId)
}
