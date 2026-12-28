import { useState } from 'react'
import type { AccountDto, AssetLineBrokerDto, AssetLineDto, AssetLineUpdateDto } from '../api/types'
import type { CheckboxOption } from '../components/CheckboxGroupField'
import { assetLineSources, brokerSources, brokerSourceValue, type BrokerSource } from '../utils/assetLineSources'

export interface AssetLineSource {
  accounts: AccountDto[]
  brokers: BrokerSource[]
  selected: string
  portfolios: CheckboxOption[]
  tickedPortfolios: string[]
  portfoliosMessage: string
  link: Pick<AssetLineUpdateDto, 'sourceAccountId' | 'sourceBroker'>
  choose: (value: string) => void
  togglePortfolio: (name: string, ticked: boolean) => void
}

function savedChoice(line: AssetLineDto | null): string {
  return line?.sourceBroker ? brokerSourceValue(line.sourceBroker.name) : (line?.sourceAccountId ?? '')
}

export function useAssetLineSource(
  line: AssetLineDto | null,
  currency: string,
  allAccounts: AccountDto[],
  allBrokers: AssetLineBrokerDto[],
): AssetLineSource {
  const [chosen, setChosen] = useState(() => savedChoice(line))
  const [ticked, setTicked] = useState(line?.sourceBroker?.portfolios ?? [])

  const accounts = assetLineSources(allAccounts, currency, line?.sourceAccountId ?? undefined)
  const linkedBroker = line?.currency === currency ? (line.sourceBroker ?? null) : null
  const brokers = brokerSources(allBrokers, currency, linkedBroker)
  const account = accounts.find(({ id }) => id === chosen)
  const broker = brokers.find(({ value }) => value === chosen)
  const portfolios = broker?.portfolios ?? []
  const tickedPortfolios = portfolios.map(({ value }) => value).filter((name) => ticked.includes(name))

  const choose = (value: string) => {
    setChosen(value)
    setTicked(brokers.find((option) => option.value === value)?.portfolios.map((portfolio) => portfolio.value) ?? [])
  }

  const togglePortfolio = (name: string, isTicked: boolean) =>
    setTicked((current) => (isTicked ? [...current, name] : current.filter((other) => other !== name)))

  return {
    accounts,
    brokers,
    selected: account || broker ? chosen : '',
    portfolios,
    tickedPortfolios,
    portfoliosMessage: broker && tickedPortfolios.length === 0 ? 'Choose at least one portfolio.' : '',
    link: { sourceAccountId: account?.id ?? null, sourceBroker: broker ? { name: broker.name, portfolios: tickedPortfolios } : null },
    choose,
    togglePortfolio,
  }
}
