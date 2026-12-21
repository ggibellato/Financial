import { describe, expect, it } from 'vitest'
import { categoryTotal, GLEISON_TOTALS } from '../../test/category'
import type { CategoryTotalDto } from '../../api/types'
import { breakdownAmount, breakdownKey, breakdownPath, rowsBelow, topLevelRows } from '../categoryBreakdown'

const AC = '[AC P75-F05-month-category-totals-breakdown'

function linesBelow(totals: CategoryTotalDto[], ...expandedIds: string[]) {
  const [first] = topLevelRows(totals)
  return rowsBelow(totals, first, new Set(expandedIds)).map((row) => [breakdownPath(row), breakdownAmount(row), row.depth, row.canExpand])
}

describe('categoryBreakdown', () => {
  it('returns the top-level categories with their totals, and whether each can expand', () => {
    const rows = topLevelRows([...GLEISON_TOTALS, categoryTotal('mercado', 'Mercado', { totalValue: 12 })])

    expect(rows.map((row) => [breakdownPath(row), breakdownAmount(row), row.canExpand])).toEqual([
      ['Gleison', 190, true],
      ['Mercado', 12, false],
    ])
  })

  it('returns nothing below a collapsed category, even when one of its sub-levels is expanded', () => {
    expect(linesBelow(GLEISON_TOTALS, 'clothes')).toEqual([])
  })

  it('returns each expanded level under its parent, direct line first, with a key of its own', () => {
    expect(linesBelow(GLEISON_TOTALS, 'gleison', 'clothes')).toEqual([
      ['Gleison (direct)', 40, 1, false],
      ['Gleison › Clothes', 150, 1, true],
      ['Gleison › Clothes (direct)', 50, 2, false],
      ['Gleison › Clothes › Sportswear', 100, 2, false],
    ])
    const [gleison] = topLevelRows(GLEISON_TOTALS)
    const keys = [gleison, ...rowsBelow(GLEISON_TOTALS, gleison, new Set(['gleison', 'clothes']))].map(breakdownKey)
    expect(new Set(keys).size).toBe(5)
  })

  it(`${AC}-04] gives no direct line to a category without direct expenses`, () => {
    const totals = [
      categoryTotal('ariana', 'Ariana', { directValue: 0, totalValue: 60 }),
      categoryTotal('clothes', 'Clothes', { parentId: 'ariana', path: 'Ariana › Clothes', totalValue: 60 }),
    ]

    expect(linesBelow(totals, 'ariana')).toEqual([['Ariana › Clothes', 60, 1, false]])
  })

  it(`${AC}-08] shows both lines of a category whose amounts cancel out`, () => {
    const totals = [
      categoryTotal('gleison', 'Gleison', { directValue: -50, totalValue: 0 }),
      categoryTotal('clothes', 'Clothes', { parentId: 'gleison', path: 'Gleison › Clothes', totalValue: 50 }),
    ]

    expect(breakdownAmount(topLevelRows(totals)[0])).toBe(0)
    expect(linesBelow(totals, 'gleison')).toEqual([
      ['Gleison (direct)', -50, 1, false],
      ['Gleison › Clothes', 50, 1, false],
    ])
  })
})
