import { describe, expect, it } from 'vitest'
import { account } from '../../test/account'
import { assetLineBroker } from '../../test/assetLine'
import { assetLineSources, brokerSources } from '../assetLineSources'

const CHASE = account({ id: 'bank', name: 'Chase' })
const RAINY_DAY = account({ id: 'savings', name: 'Rainy day', capabilities: ['HasOpeningBalance', 'EarnsInterest'] })
const BILLS = account({ id: 'pots', name: 'Bills', capabilities: ['HasPots'] })
const CARD = account({ id: 'card', name: 'Amex', capabilities: ['HasStatements', 'HasCategories'] })
const FAMILY = account({ id: 'settlement', name: 'Family', currencies: ['BRL', 'GBP'], capabilities: ['HasParticipants', 'MultiCurrency'] })
const CLOSED = account({ id: 'closed', name: 'Closed', isActive: false })
const ACCOUNTS = [CHASE, RAINY_DAY, BILLS, CARD, FAMILY, CLOSED]

const ids = (currency: string, linkedId?: string) => assetLineSources(ACCOUNTS, currency, linkedId).map(({ id }) => id)

describe('assetLineSources', () => {
  it('[AC P78-F04-suggested-values-from-cashflow-accounts-01] offers the active bank, Savings and Pots accounts by name, never cards or Settlement accounts', () => {
    expect(ids('GBP')).toEqual(['pots', 'bank', 'savings'])
  })

  it('keeps the inactive account the line is linked to', () => {
    expect(ids('GBP', 'closed')).toEqual(['pots', 'bank', 'closed', 'savings'])
  })

  it('[AC P78-F04-suggested-values-from-cashflow-accounts-01] offers nothing in a currency no account is in', () => {
    expect(ids('BRL')).toEqual([])
  })
})

describe('brokerSources', () => {
  const BROKERS = [
    assetLineBroker('XPI', 'BRL', ['FII', 'Acoes'], ['Fundo']),
    assetLineBroker('Trading 212', 'GBP', ['ETF']),
    assetLineBroker('Coinbase', 'GBP', ['Crypto']),
    assetLineBroker('Empty', 'GBP', []),
  ]
  const labels = (currency: string, linked: { name: string; portfolios: string[] } | null = null) =>
    brokerSources(BROKERS, currency, linked).map(({ label, portfolios }) => [label, portfolios.map((portfolio) => portfolio.label)])

  it('[AC P78-F05-suggested-values-from-investment-brokers-01] offers the brokers of the currency that have portfolios, by name', () => {
    expect(labels('GBP')).toEqual([
      ['Coinbase', ['Crypto']],
      ['Trading 212', ['ETF']],
    ])
    expect(labels('BRL')).toEqual([['XPI', ['FII', 'Acoes', 'Fundo (historic)']]])
  })

  it('[AC P78-F05-suggested-values-from-investment-brokers-06] keeps a linked portfolio that no longer exists, marked', () => {
    expect(labels('BRL', { name: 'XPI', portfolios: ['Renda Fixa', 'FII'] })).toEqual([
      ['XPI', ['FII', 'Acoes', 'Fundo (historic)', 'Renda Fixa (no longer exists)']],
    ])
  })

  it.each([
    ['Old broker', 'Old broker (no longer exists)'],
    ['Coinbase', 'Coinbase (not in BRL)'],
  ])('[AC P78-F05-suggested-values-from-investment-brokers-06] keeps the linked broker %s, saying why it is not offered', (name, label) => {
    expect(labels('BRL', { name, portfolios: ['Crypto'] })[0]).toEqual([label, ['Crypto']])
  })
})
