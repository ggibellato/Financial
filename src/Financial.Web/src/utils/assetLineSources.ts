import type { AccountDto } from '../api/types'
import { selectableBanks } from './selectableBanks'

const SOURCE_CAPABILITIES = ['HasOpeningBalance', 'HasPots']

export function assetLineSources(accounts: AccountDto[], currency: string, linkedId: string | undefined): AccountDto[] {
  const sources = accounts.filter(
    ({ capabilities, currencies }) =>
      currencies.includes(currency) && SOURCE_CAPABILITIES.some((capability) => capabilities.includes(capability)),
  )
  return selectableBanks(sources, linkedId).sort((a, b) => a.name.localeCompare(b.name))
}
