import { describe, expect, it } from 'vitest'
import { chipSuggestion } from '../../test/assetRecord'
import { isCompleteDate, suggestedAmounts, suggestionsForEmptyLines, suggestionToShow } from '../assetSuggestions'

const CHIP = chipSuggestion(1234.5)
const COVER = { ...chipSuggestion(0), assetLineId: 'l2' }

describe('isCompleteDate', () => {
  it.each([
    ['2027-01-01', true],
    ['', false],
    ['0202-01-01', false],
  ])('%s: %s', (date, expected) => {
    expect(isCompleteDate(date)).toBe(expected)
  })
})

describe('suggestionToShow', () => {
  it.each([
    ['', CHIP],
    ['1234', CHIP],
    ['not a number', CHIP],
    ['1,234.50', undefined],
  ])('[AC P78-F04-suggested-values-from-cashflow-accounts-04] with %j typed', (amount, expected) => {
    expect(suggestionToShow([COVER, CHIP], 'l1', amount)).toBe(expected)
  })

  it('tells no value from zero', () => {
    expect(suggestionToShow([COVER], 'l2', '')).toBe(COVER)
    expect(suggestionToShow([COVER], 'l2', '0')).toBeUndefined()
  })
})

describe('suggestionsForEmptyLines', () => {
  it('[AC P78-F04-suggested-values-from-cashflow-accounts-03] leaves out lines with a value and lines that are not in the record, in the order of the lines', () => {
    const elsewhere = { ...chipSuggestion(9), assetLineId: 'l9' }

    expect(suggestionsForEmptyLines([CHIP, elsewhere, COVER], ['l2', 'l1'], { l1: ' ', l2: '' })).toEqual([COVER, CHIP])
    expect(suggestionsForEmptyLines([CHIP, COVER], ['l1', 'l2'], { l1: '7', l2: '' })).toEqual([COVER])
  })
})

describe('suggestedAmounts', () => {
  it('gives the amount to type in each line', () => {
    expect(suggestedAmounts([CHIP, COVER])).toEqual({ l1: '1234.5', l2: '0' })
  })
})
