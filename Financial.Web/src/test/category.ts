import type { CategoryDto } from '../api/types'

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
    hasSubcategories: false,
    hasReferences: false,
    ...overrides,
  }
}
