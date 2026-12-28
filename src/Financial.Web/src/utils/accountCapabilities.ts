import type { AccountDto } from '../api/types'
import { selectableBanks } from './selectableBanks'

export function accountsWith(accounts: AccountDto[], capability: string | readonly string[], ...keptIds: (string | undefined)[]): AccountDto[] {
  const accepted = [capability].flat()
  return selectableBanks(
    accounts.filter((account) => account.capabilities.some((held) => accepted.includes(held))),
    ...keptIds,
  ).sort((a, b) => a.name.localeCompare(b.name))
}
