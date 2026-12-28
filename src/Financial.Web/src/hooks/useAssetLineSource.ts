import { useState } from 'react'
import type { AccountDto, AssetLineBrokerDto, AssetLineDto, AssetLineUpdateDto } from '../api/types'
import { assetLineSources, brokerSources, type BrokerSource, type PortfolioChoice } from '../utils/assetLineSources'

const BROKER_PREFIX = 'broker:'

export interface SourceOption {
  value: string
  source: BrokerSource
}

export interface AssetLineSource {
  accounts: AccountDto[]
  brokers: SourceOption[]
  selected: string
  portfolios: PortfolioChoice[]
  tickedPortfolios: string[]
  portfoliosMessage: string
  link: Pick<AssetLineUpdateDto, 'sourceAccountId' | 'sourceBroker'>
  choose: (value: string) => void
  togglePortfolio: (name: string, ticked: boolean) => void
}

function savedChoice(line: AssetLineDto | null): string {
  return line?.sourceBroker ? BROKER_PREFIX + line.sourceBroker.name : (line?.sourceAccountId ?? '')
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
  const brokers = brokerSources(allBrokers, currency, linkedBroker).map((source) => ({ value: BROKER_PREFIX + source.name, source }))
  const account = accounts.find(({ id }) => id === chosen)
  const broker = brokers.find(({ value }) => value === chosen)?.source
  const portfolios = broker?.portfolios ?? []
  const tickedPortfolios = portfolios.map(({ value }) => value).filter((name) => ticked.includes(name))

  const choose = (value: string) => {
    setChosen(value)
    setTicked(brokers.find((option) => option.value === value)?.source.portfolios.map((portfolio) => portfolio.value) ?? [])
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
