import type { CategoryDto, CategoryTotalDto } from '../api/types'

export function category(id: string, name: string, overrides: Partial<CategoryDto> = {}): CategoryDto {
  return {
    id,
    name,
    parentId: null,
    path: name,
    depth: 0,
    active: true,
    isEffectivelyActive: overrides.active ?? true,
    isInvestment: false,
    isTithe: false,
    hasSubcategories: (overrides.subcategoryCount ?? 0) > 0,
    hasReferences: (overrides.expenseCount ?? 0) > 0 || (overrides.potsAccountName ?? null) !== null,
    expenseCount: 0,
    subcategoryCount: 0,
    potsAccountName: null,
    ...overrides,
  }
}

export function categoryTotal(categoryId: string, name: string, overrides: Partial<CategoryTotalDto> = {}): CategoryTotalDto {
  const totalValue = overrides.totalValue ?? 0
  return { categoryId, parentId: null, category: name, path: name, directValue: totalValue, totalValue, ...overrides }
}

export const GLEISON_TOTALS: CategoryTotalDto[] = [
  categoryTotal('gleison', 'Gleison', { directValue: 40, totalValue: 190 }),
  categoryTotal('clothes', 'Clothes', { parentId: 'gleison', path: 'Gleison › Clothes', directValue: 50, totalValue: 150 }),
  categoryTotal('sportswear', 'Sportswear', { parentId: 'clothes', path: 'Gleison › Clothes › Sportswear', totalValue: 100 }),
]

export const ARIANA_TOTALS: CategoryTotalDto[] = [
  categoryTotal('ariana', 'Ariana', { directValue: 0, totalValue: 60 }),
  categoryTotal('ariana-clothes', 'Clothes', { parentId: 'ariana', path: 'Ariana › Clothes', totalValue: 60 }),
]
