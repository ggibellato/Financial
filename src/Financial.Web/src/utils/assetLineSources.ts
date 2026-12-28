import type { AccountDto, AssetLineBrokerDto, AssetLineSourceBrokerDto } from '../api/types'
import { accountsWith } from './accountCapabilities'

const SOURCE_CAPABILITIES = ['HasOpeningBalance', 'HasPots']
const GONE = '(no longer exists)'

export interface PortfolioChoice {
  value: string
  label: string
}

export interface BrokerSource {
  name: string
  label: string
  portfolios: PortfolioChoice[]
}

export function assetLineSources(accounts: AccountDto[], currency: string, linkedId: string | undefined): AccountDto[] {
  const inCurrency = accounts.filter(({ currencies }) => currencies.includes(currency))
  return accountsWith(inCurrency, SOURCE_CAPABILITIES, linkedId)
}

function portfolioChoices({ portfolios }: AssetLineBrokerDto, linkedNames: string[]): PortfolioChoice[] {
  const gone = linkedNames.filter((linked) => !portfolios.some(({ name }) => name === linked))
  return [
    ...portfolios.map(({ name, isHistoric }) => ({ value: name, label: isHistoric ? `${name} (historic)` : name })),
    ...gone.map((name) => ({ value: name, label: `${name} ${GONE}` })),
  ]
}

function lostBroker(brokers: AssetLineBrokerDto[], currency: string, { name, portfolios }: AssetLineSourceBrokerDto): BrokerSource {
  const isInAnotherCurrency = brokers.some((broker) => broker.name === name)
  return {
    name,
    label: `${name} ${isInAnotherCurrency ? `(not in ${currency})` : GONE}`,
    portfolios: portfolios.map((portfolio) => ({ value: portfolio, label: portfolio })),
  }
}

export function brokerSources(brokers: AssetLineBrokerDto[], currency: string, linked: AssetLineSourceBrokerDto | null): BrokerSource[] {
  const offered = brokers
    .filter((broker) => broker.currency === currency)
    .map((broker) => ({
      name: broker.name,
      label: broker.name,
      portfolios: portfolioChoices(broker, linked?.name === broker.name ? linked.portfolios : []),
    }))
    .filter(({ portfolios }) => portfolios.length > 0)
  const isLinkedOffered = linked === null || offered.some(({ name }) => name === linked.name)
  return [...offered, ...(isLinkedOffered ? [] : [lostBroker(brokers, currency, linked)])].sort((a, b) => a.name.localeCompare(b.name))
}
