import { describe, expect, it } from 'vitest'
import { descendantIds, matchesCategoryQuery, selfAndAncestorIds, parentOptions, topLevelName, visibleCategoryRows } from '../categoryTree'
import { category } from '../../test/category'

const TREE = [
  category('ariana', 'Ariana'),
  category('gleison', 'Gleison'),
  category('clothes', 'Clothes', { parentId: 'gleison', path: 'Gleison › Clothes', depth: 1 }),
  category('sport', 'Sportswear', { parentId: 'clothes', path: 'Gleison › Clothes › Sportswear', depth: 2 }),
  category('books', 'Books', { parentId: 'gleison', path: 'Gleison › Books', depth: 1 }),
  category('mercado', 'Mercado'),
]

const ids = (rows: { id: string }[]) => rows.map((row) => row.id)

describe('categoryTree', () => {
  it('finds every level below a category, and nothing below a leaf', () => {
    expect(descendantIds(TREE, 'gleison')).toEqual(['clothes', 'sport', 'books'])
    expect(descendantIds(TREE, 'clothes')).toEqual(['sport'])
    expect(descendantIds(TREE, 'sport')).toEqual([])
  })

  it('lists a category and its ancestors from the parent up, and only itself at the top level', () => {
    expect(selfAndAncestorIds(TREE, 'sport')).toEqual(['sport', 'clothes', 'gleison'])
    expect(selfAndAncestorIds(TREE, 'ariana')).toEqual(['ariana'])
  })

  it('hides every level below a collapsed category', () => {
    expect(ids(visibleCategoryRows(TREE, new Set(['gleison']), true))).toEqual(['ariana', 'gleison', 'mercado'])
    expect(ids(visibleCategoryRows(TREE, new Set(['clothes']), true))).toEqual(['ariana', 'gleison', 'clothes', 'books', 'mercado'])
  })

  it('[AC P75-F02-manage-sub-levels-08] hides an inactive branch unless inactive categories are shown', () => {
    const tree = TREE.map((row) =>
      row.id === 'gleison' ? { ...row, active: false, isEffectivelyActive: false }
        : ['clothes', 'sport', 'books'].includes(row.id) ? { ...row, isEffectivelyActive: false } : row,
    )

    expect(ids(visibleCategoryRows(tree, new Set(), false))).toEqual(['ariana', 'mercado'])
    expect(ids(visibleCategoryRows(tree, new Set(), true))).toEqual(ids(TREE))
  })

  it('[AC P75-F02-manage-sub-levels-04] offers every category as parent except the edited one and everything below it', () => {
    expect(ids(parentOptions(TREE, 'clothes'))).toEqual(['ariana', 'gleison', 'books', 'mercado'])
    expect(ids(parentOptions(TREE, null))).toEqual(ids(TREE))
  })

  it('names the top-level category from the path', () => {
    expect(topLevelName(TREE[3])).toBe('Gleison')
    expect(topLevelName(TREE[0])).toBe('Ariana')
  })

  it('[AC P75-F04-category-pickers-with-paths-02] matches a path when every typed word appears in it, in any case', () => {
    expect(matchesCategoryQuery('Gleison › Clothes › Sportswear', 'sport')).toBe(true)
    expect(matchesCategoryQuery('Gleison › Clothes › Sportswear', 'gle  CLO')).toBe(true)
    expect(matchesCategoryQuery('Gleison › Clothes', 'gle sport')).toBe(false)
    expect(matchesCategoryQuery('Mercado', 'food')).toBe(false)
  })

  it('matches every path when nothing is typed', () => {
    expect(matchesCategoryQuery('Mercado', '')).toBe(true)
    expect(matchesCategoryQuery('Mercado', '   ')).toBe(true)
  })
})
