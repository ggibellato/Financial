import type { CategoryDto } from '../api/types'

export const PATH_SEPARATOR = ' › '

export function descendantIds(categories: CategoryDto[], id: string): string[] {
  const found: string[] = []
  const below = new Set([id])
  for (const category of categories) {
    if (category.parentId !== null && below.has(category.parentId)) {
      below.add(category.id)
      found.push(category.id)
    }
  }
  return found
}

export function selfAndAncestorIds(categories: CategoryDto[], id: string): string[] {
  const byId = new Map(categories.map((category) => [category.id, category]))
  const found = [id]
  let parentId = byId.get(id)?.parentId ?? null
  while (parentId !== null) {
    found.push(parentId)
    parentId = byId.get(parentId)?.parentId ?? null
  }
  return found
}

export function visibleCategoryRows(
  categories: CategoryDto[],
  collapsedIds: ReadonlySet<string>,
  showInactive: boolean,
): CategoryDto[] {
  const hidden = new Set<string>()
  return categories.filter((category) => {
    const isHidden =
      (category.parentId !== null && (hidden.has(category.parentId) || collapsedIds.has(category.parentId)))
      || (!showInactive && !category.isEffectivelyActive)
    if (isHidden) hidden.add(category.id)
    return !isHidden
  })
}

export function parentOptions(categories: CategoryDto[], editingId: string | null): CategoryDto[] {
  if (editingId === null) return categories
  const excluded = new Set([editingId, ...descendantIds(categories, editingId)])
  return categories.filter((category) => !excluded.has(category.id))
}

export function subcategoryCountLabel(count: number): string {
  return count === 1 ? '1 sub-category' : `${count} sub-categories`
}

export function topLevelName(category: CategoryDto): string {
  return category.path.split(PATH_SEPARATOR)[0]
}

export function unofferedSavedCategory(
  offered: CategoryDto[],
  allCategories: CategoryDto[],
  savedId: string | undefined,
): CategoryDto | undefined {
  if (offered.some((category) => category.id === savedId)) return undefined
  return allCategories.find((category) => category.id === savedId)
}

export function matchesCategoryQuery(path: string, query: string): boolean {
  const lowerPath = path.toLowerCase()
  return query.trim().toLowerCase().split(/\s+/).every((word) => lowerPath.includes(word))
}
