import type { CategoryAnnualAverageDto, CategoryAnnualTotalDto, CategoryDto, CategoryTotalDto } from '../api/types'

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

function annualFigures(monthlyTotals: number[]) {
  const annualTotal = monthlyTotals.reduce((sum, value) => sum + value, 0)
  return { monthlyTotals, annualTotal, average: Math.round((annualTotal / 12) * 100) / 100 }
}

export function categoryAnnualTotal(
  categoryId: string,
  name: string,
  { direct, ...overrides }: Partial<Omit<CategoryAnnualTotalDto, 'direct'>> & { direct?: number[] } = {},
): CategoryAnnualTotalDto {
  const figures = annualFigures(overrides.monthlyTotals ?? new Array(12).fill(0))
  return {
    categoryId,
    parentId: null,
    category: name,
    path: name,
    ...figures,
    direct: direct ? annualFigures(direct) : figures,
    ...overrides,
  }
}

type HistoricAverage = CategoryAnnualAverageDto['annualAverages'][number]

export function historicAverage(category: string, value: number, overrides: Partial<HistoricAverage> = {}): HistoricAverage {
  return { category, value, categoryId: null, parentId: null, path: null, directValue: null, ...overrides }
}
