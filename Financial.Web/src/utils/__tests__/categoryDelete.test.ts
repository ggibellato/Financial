import { describe, expect, it } from 'vitest'
import { category } from '../../test/category'
import { categoryContentsLabel, categoryDeletedMessage, movesToParentOnDelete } from '../categoryDelete'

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
    ['a sub-level with expenses', clothes(1, 0), true],
    ['a sub-level with sub-categories', clothes(0, 1), true],
    ['an unused sub-level', clothes(0, 0), false],
    ['a top-level category in use', category('casa', 'Casa', { expenseCount: 5, subcategoryCount: 1 }), false],
  ])('says whether %s moves to its parent', (_, target, expected) => {
    expect(movesToParentOnDelete(target)).toBe(expected)
  })

  it('says what moved and where, by the path of the parent', () => {
    const parent = category('clothes', 'Clothes', { parentId: 'gleison', path: 'Gleison › Clothes', depth: 1 })
    const sportswear = category('sport', 'Sportswear', { parentId: 'clothes', path: 'Gleison › Clothes › Sportswear', depth: 2, expenseCount: 2 })

    expect(categoryDeletedMessage(clothes(42, 1), GLEISON)).toBe('Deleted Clothes. 42 expenses and 1 sub-category moved to Gleison.')
    expect(categoryDeletedMessage(sportswear, parent)).toBe('Deleted Sportswear. 2 expenses moved to Gleison › Clothes.')
  })

  it('says only that it was deleted when nothing moved', () => {
    expect(categoryDeletedMessage(clothes(0, 0), GLEISON)).toBe('Deleted Clothes.')
    expect(categoryDeletedMessage(category('extras', 'Extras'), undefined)).toBe('Deleted Extras.')
  })
})
