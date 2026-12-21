import { describe, expect, it } from 'vitest'
import { categoryFilterOptions } from '../categoryFilterOptions'

const labels = (paths: string[]) => categoryFilterOptions(paths).map((option) => option.label)

describe('categoryFilterOptions', () => {
  it('[AC P75-F07-transaction-category-filters-04] gives a category with direct rows and sub-levels a "(direct)" line, and no other category one', () => {
    expect(categoryFilterOptions(['Gleison', 'Gleison › Clothes', 'Ariana › Clothes', 'Mercado'])).toEqual([
      { label: 'Ariana', values: ['Ariana › Clothes'] },
      { label: 'Ariana › Clothes', values: ['Ariana › Clothes'] },
      { label: 'Gleison', values: ['Gleison', 'Gleison › Clothes'] },
      { label: 'Gleison (direct)', values: ['Gleison'] },
      { label: 'Gleison › Clothes', values: ['Gleison › Clothes'] },
      { label: 'Mercado', values: ['Mercado'] },
    ])
  })

  it('lists every category above a row, each covering all the rows below it', () => {
    expect(categoryFilterOptions(['Gleison › Clothes › Sportswear', 'Gleison › Food'])).toEqual([
      { label: 'Gleison', values: ['Gleison › Clothes › Sportswear', 'Gleison › Food'] },
      { label: 'Gleison › Clothes', values: ['Gleison › Clothes › Sportswear'] },
      { label: 'Gleison › Clothes › Sportswear', values: ['Gleison › Clothes › Sportswear'] },
      { label: 'Gleison › Food', values: ['Gleison › Food'] },
    ])
  })

  it('does not take a category whose name starts with another name as its sub-level', () => {
    expect(categoryFilterOptions(['Casa', 'Casa Nova › Garden'])[0]).toEqual({ label: 'Casa', values: ['Casa'] })
  })

  it('orders level by level, ignoring case', () => {
    expect(labels(['casa nova', 'Casa › Water', 'Casa › energy', 'Bills', 'Casa-Mãe'])).toEqual([
      'Bills',
      'Casa',
      'Casa › energy',
      'Casa › Water',
      'casa nova',
      'Casa-Mãe',
    ])
  })

  it('has no options for no paths', () => {
    expect(categoryFilterOptions([])).toEqual([])
  })
})
