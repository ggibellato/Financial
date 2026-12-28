import { describe, expect, it } from 'vitest'
import { account } from '../../test/account'
import { assetLineSources } from '../assetLineSources'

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
