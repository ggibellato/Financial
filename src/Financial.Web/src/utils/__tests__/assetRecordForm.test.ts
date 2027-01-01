import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { assetRecord, assetRecordLine } from '../../test/assetRecord'
import { activeAmounts, assetRecordFormErrors, assetRecordFormValues, hasAssetRecordErrors, newRecordDate, toAssetRecordSave, typedTotal } from '../assetRecordForm'

const LINES = [
  assetRecordLine({ assetLineId: 'a', name: 'Chip', value: 0 }),
  assetRecordLine({ assetLineId: 'b', name: 'Barclays', value: -10.5 }),
  assetRecordLine({ assetLineId: 'c', name: 'XE' }),
]

describe('assetRecordFormValues', () => {
  beforeEach(() => {
    vi.useFakeTimers()
    vi.setSystemTime(new Date(2027, 0, 1, 12))
  })
  afterEach(() => vi.useRealTimers())

  it('shows zero as 0 and no value as empty', () => {
    expect(assetRecordFormValues(assetRecord({ lines: LINES }))).toEqual({ date: '2026-07-01', amounts: { a: '0', b: '-10.5', c: '' } })
  })

  it('starts a new record today', () => {
    expect(assetRecordFormValues(assetRecord({ id: null, date: null })).date).toBe('2027-01-01')
  })
})

describe('newRecordDate', () => {
  beforeEach(() => {
    vi.useFakeTimers()
    vi.setSystemTime(new Date(2027, 0, 1, 12))
  })
  afterEach(() => vi.useRealTimers())

  const july = assetRecord({ id: 'r1', date: '2026-07-01' })
  const saved = { id: 'r1', date: '2026-07-01' }

  it.each([
    ['today when the date is unchanged', '2026-07-01', [saved], '2027-01-01'],
    ['the typed date when it changed', '2026-12-31', [saved], '2026-12-31'],
    ['nothing when the date is unchanged and today has a record', '2026-07-01', [saved, { id: 'r2', date: '2027-01-01' }], null],
  ])('is %s', (_, typed, records, expected) => {
    expect(newRecordDate(july, typed, records)).toBe(expected)
  })
})

describe('activeAmounts', () => {
  it('leaves out the inactive lines', () => {
    const lines = [LINES[0], assetRecordLine({ assetLineId: 'z', name: 'Flat', isActive: false, value: 1 })]

    expect(activeAmounts(lines, { a: '5', z: '1' })).toEqual({ a: '5' })
  })
})

describe('toAssetRecordSave', () => {
  it('sends only the lines with a value, zero included', () => {
    expect(toAssetRecordSave({ date: '2026-07-01', amounts: { a: '0', b: ' ', c: '1,234.5' } })).toEqual({
      date: '2026-07-01',
      values: [
        { assetLineId: 'a', value: 0 },
        { assetLineId: 'c', value: 1234.5 },
      ],
    })
  })
})

describe('assetRecordFormErrors', () => {
  const errorsOf = (amounts: Record<string, string>, date = '2026-07-01') => assetRecordFormErrors({ date, amounts }, [{ id: 'r2', date: '2027-01-01' }])

  it('accepts zero, a negative amount, two decimals and an empty line', () => {
    const errors = errorsOf({ a: '0', b: '-10.55', c: '' })

    expect(errors).toEqual({ date: undefined, amounts: {}, record: undefined })
    expect(hasAssetRecordErrors(errors)).toBe(false)
  })

  it('names each line that is not an amount with at most two decimals', () => {
    const errors = errorsOf({ a: 'abc', b: '1.005', c: '2' })

    expect(errors.amounts).toEqual({ a: 'Enter a number, for example 1,234.56.', b: 'Enter an amount with at most 2 decimal places.' })
    expect(hasAssetRecordErrors(errors)).toBe(true)
  })

  it('needs at least one value', () => {
    const errors = errorsOf({ a: '', b: ' ' })

    expect(errors.record).toBe('Enter at least one value.')
    expect(hasAssetRecordErrors(errors)).toBe(true)
  })

  it.each([
    ['', 'Enter a date.'],
    ['2027-01-01', 'There is already a record for 1 Jan 2027. Open it or choose another date.'],
  ])('refuses the date "%s"', (date, message) => {
    const errors = errorsOf({ a: '1' }, date)

    expect(errors.date).toBe(message)
    expect(hasAssetRecordErrors(errors)).toBe(true)
  })
})

describe('typedTotal', () => {
  it('adds the amounts typed so far without rounding errors, leaving out what is not a number', () => {
    expect(typedTotal(LINES, { a: '0.1', b: '0.2', c: 'abc' })).toBe(0.3)
  })

  it('is zero when zero was typed and none when nothing was', () => {
    expect(typedTotal(LINES, { a: '0', b: '', c: '' })).toBe(0)
    expect(typedTotal(LINES, { a: '', b: '', c: '' })).toBeNull()
  })
})
