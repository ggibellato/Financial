import { describe, expect, it } from 'vitest'
import type { PriceCheckAssetDto, PriceCheckQuoteDto } from '../../api/types'
import { acceptsManualPrice, confirmationMessage, EMPTY_ENTRY, groupByBroker, groupSummary, manualPriceError, selectPrices, sourceOf, statusOf, type PriceCheckRow } from '../priceCheck'

const READY: PriceCheckQuoteDto = {
  price: 10.5,
  source: 'Google',
  sourceReference: 'ref',
  readAt: '2026-12-24T10:00:00Z',
  publishedOn: '2026-12-23',
  historyDate: '2026-12-24',
  replacesManualPrice: false,
  failureReason: null,
}
const FAILED: PriceCheckQuoteDto = { ...READY, price: null, source: null, readAt: null, historyDate: null, failureReason: 'Blocked.' }

const row = (entry: Partial<PriceCheckRow> = {}, asset: Partial<PriceCheckAssetDto> = {}): PriceCheckRow => ({
  ...EMPTY_ENTRY,
  key: 'key',
  asset: { brokerName: 'XPI', portfolioName: 'FII', assetName: 'BCIA11', ticker: 'BCIA11', currency: 'BRL', canReadAutomatically: true, isTrackedByBalance: false, ...asset },
  ...entry,
})
const MANUAL = { canReadAutomatically: false }
const BALANCE = { canReadAutomatically: false, isTrackedByBalance: true }

describe('statusOf', () => {
  it.each([
    [row(), 'notChecked'],
    [row({ isChecking: true }), 'checking'],
    [row({ quote: READY }), 'ready'],
    [row({ quote: FAILED }), 'failed'],
    [row({ quote: FAILED, manualPrice: '0' }), 'failed'],
    [row({ quote: FAILED, manualPrice: '9' }), 'ready'],
    [row({}, MANUAL), 'manual'],
    [row({ manualPrice: '9', isSaved: true }, MANUAL), 'saved'],
  ])('reads the state of a row', (value, expected) => {
    expect(statusOf(value)).toBe(expected)
  })
})

describe('acceptsManualPrice', () => {
  it('lets only failed and manual rows be typed into', () => {
    expect([row(), row({ quote: READY }), row({ isChecking: true })].map(acceptsManualPrice)).toEqual([false, false, false])
    expect([row({ quote: FAILED }), row({}, MANUAL)].map(acceptsManualPrice)).toEqual([true, true])
  })
})

describe('manualPriceError', () => {
  it.each(['0', '-1', 'abc'])('refuses %s as a price', (manualPrice) => {
    expect(manualPriceError(row({ manualPrice }, MANUAL))).toBe('Enter a price greater than 0.')
  })

  it.each(['-1', '10.555', 'abc'])('refuses %s as a balance', (manualPrice) => {
    expect(manualPriceError(row({ manualPrice }, BALANCE))).toBe('Enter a balance of 0 or more, with up to 2 decimals.')
  })

  it('accepts an empty field, a long price and a zero balance', () => {
    expect(manualPriceError(row({ manualPrice: ' ' }, MANUAL))).toBeUndefined()
    expect(manualPriceError(row({ manualPrice: '10.5555' }, MANUAL))).toBeUndefined()
    expect(manualPriceError(row({ manualPrice: '0' }, BALANCE))).toBeUndefined()
  })
})

describe('sourceOf', () => {
  it('names the source the price will be recorded with', () => {
    expect(sourceOf(row({ quote: READY }))).toBe('Google')
    expect(sourceOf(row({ quote: FAILED }))).toBeNull()
    expect(sourceOf(row({ quote: FAILED, manualPrice: '9' }))).toBe('Manual')
    expect(sourceOf(row({ manualPrice: '9' }, BALANCE))).toBe('ProviderValuation')
  })
})

describe('selectPrices', () => {
  it('sends the read and typed prices and counts the rest as skipped', () => {
    const selection = selectPrices([
      row({ quote: READY }),
      row({ quote: FAILED, manualPrice: '9' }),
      row({ quote: FAILED }),
      row({ manualPrice: '-1' }, MANUAL),
      row(),
    ])

    const identity = { brokerName: 'XPI', portfolioName: 'FII', assetName: 'BCIA11' }
    expect(selection).toEqual({
      prices: [
        { ...identity, price: 10.5, source: 'Google', sourceReference: 'ref', historyDate: '2026-12-24', readAt: '2026-12-24T10:00:00Z' },
        { ...identity, price: 9, source: null, sourceReference: null, historyDate: null, readAt: null },
      ],
      manualCount: 1,
      skippedCount: 3,
      invalidCount: 1,
      replacedManualCount: 0,
    })
    expect(confirmationMessage(selection)).toBe('Save 2 prices (1 manual, 3 skipped)? The skipped ones include 1 typed price that is not valid.')
    expect(confirmationMessage({ ...selection, invalidCount: 2 })).toContain('include 2 typed prices that are not valid.')
  })

  it('neither sends nor counts a price that is already saved', () => {
    expect(selectPrices([row({ quote: READY, isSaved: true })])).toEqual({ prices: [], manualCount: 0, skippedCount: 0, invalidCount: 0, replacedManualCount: 0 })
  })

  it('warns when a read price replaces one entered by hand', () => {
    const replacing = row({ quote: { ...READY, replacesManualPrice: true } })

    expect(confirmationMessage(selectPrices([replacing]))).toBe('Save 1 price (0 manual, 0 skipped)? This replaces 1 price you entered by hand for the same date.')
    expect(confirmationMessage(selectPrices([replacing, replacing]))).toContain('This replaces 2 prices you entered by hand')
    expect(selectPrices([{ ...replacing, isSaved: true }]).replacedManualCount).toBe(0)
  })

  it('ignores a typed price once the source answers', () => {
    const selection = selectPrices([row({ quote: READY, manualPrice: '9' })])

    expect(selection.prices[0].price).toBe(10.5)
    expect(confirmationMessage(selection)).toBe('Save 1 price (0 manual, 0 skipped)?')
  })
})

describe('groupByBroker', () => {
  it('orders brokers and portfolios by name, keeps the row order and puts manual assets last in their portfolio', () => {
    const at = (brokerName: string, portfolioName: string, assetName: string, canReadAutomatically = true) =>
      row({}, { brokerName, portfolioName, assetName, canReadAutomatically })

    const brokers = groupByBroker([
      at('XPI', 'FII', 'Z', false),
      at('XPI', 'FII', 'B'),
      at('XPI', 'Acoes', 'C'),
      at('Coinbase', 'FII', 'D'),
      at('XPI', 'FII', 'A'),
    ])

    expect(brokers.map(({ name, portfolios }) => [name, portfolios.map((portfolio) => [portfolio.name, portfolio.rows.map(({ asset }) => asset.assetName)])])).toEqual([
      ['Coinbase', [['FII', ['D']]]],
      ['XPI', [['Acoes', ['C']], ['FII', ['B', 'A', 'Z']]]],
    ])
    expect(new Set(brokers.flatMap((broker) => [broker.key, ...broker.portfolios.map(({ key }) => key)])).size).toBe(5)
  })
})

describe('groupSummary', () => {
  it('counts the assets that still need a typed price', () => {
    const typed = row({ quote: FAILED, manualPrice: '9' })
    const failed = row({ quote: FAILED })
    const invalid = row({ manualPrice: '-1' }, MANUAL)

    expect(groupSummary([row()])).toBe('1 asset')
    expect(groupSummary([row({ quote: READY }), typed])).toBe('2 assets')
    expect(groupSummary([typed, failed])).toBe('2 assets, 1 needs a price')
    expect(groupSummary([failed, invalid])).toBe('2 assets, 2 need a price')
  })
})
