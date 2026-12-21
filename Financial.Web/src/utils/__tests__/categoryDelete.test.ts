import { describe, expect, it } from 'vitest'
import { category } from '../../test/category'
import { categoryContentsLabel, categoryDeletedMessage, moveDestination } from '../categoryDelete'

const GLEISON = category('gleison', 'Gleison', { subcategoryCount: 1 })

function clothes(expenseCount: number, subcategoryCount: number) {
  return category('clothes', 'Clothes', { parentId: 'gleison', path: 'Gleison › Clothes', depth: 1, expenseCount, subcategoryCount })
}

describe('categoryDelete', () => {
  it.each([
    [42, 1, '42 expenses and 1 sub-category'],
    [1, 2, '1 expense and 2 sub-categories'],
    [3, 0, '3 expenses'],
    [0, 1, '1 sub-category'],
  ])('labels %i expenses and %i sub-categories as "%s"', (expenses, subcategories, expected) => {
    expect(categoryContentsLabel(clothes(expenses, subcategories))).toBe(expected)
  })

  it.each([
    ['a sub-level with expenses', clothes(1, 0), GLEISON],
    ['a sub-level with sub-categories', clothes(0, 1), GLEISON],
    ['an unused sub-level', clothes(0, 0), undefined],
    ['a top-level category in use', category('casa', 'Casa', { expenseCount: 5, subcategoryCount: 1 }), undefined],
  ])('finds where the contents of %s go', (_, target, expected) => {
    expect(moveDestination(target, [GLEISON, target])).toBe(expected)
  })

  it('says what moved and where, by the path of the parent', () => {
    const parent = category('clothes', 'Clothes', { parentId: 'gleison', path: 'Gleison › Clothes', depth: 1 })
    const sportswear = category('sport', 'Sportswear', { parentId: 'clothes', path: 'Gleison › Clothes › Sportswear', depth: 2, expenseCount: 2 })

    expect(categoryDeletedMessage(clothes(42, 1), GLEISON)).toBe('Deleted Clothes. 42 expenses and 1 sub-category moved to Gleison.')
    expect(categoryDeletedMessage(sportswear, parent)).toBe('Deleted Sportswear. 2 expenses moved to Gleison › Clothes.')
  })

  it('says only that it was deleted when nothing moved', () => {
    expect(categoryDeletedMessage(clothes(0, 0), undefined)).toBe('Deleted Clothes.')
  })
})
