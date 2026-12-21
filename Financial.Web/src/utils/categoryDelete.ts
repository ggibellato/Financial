import type { CategoryDto } from '../api/types'
import { subcategoryCountLabel } from './categoryTree'

export function movesToParentOnDelete(category: CategoryDto): boolean {
  return category.parentId !== null && category.expenseCount + category.subcategoryCount > 0
}

export function categoryContentsLabel({ expenseCount, subcategoryCount }: CategoryDto): string {
  const parts: string[] = []
  if (expenseCount > 0) parts.push(expenseCount === 1 ? '1 expense' : `${expenseCount} expenses`)
  if (subcategoryCount > 0) parts.push(subcategoryCountLabel(subcategoryCount))
  return parts.join(' and ')
}

export function categoryDeletedMessage(category: CategoryDto, parent: CategoryDto | undefined): string {
  const deleted = `Deleted ${category.name}.`
  return parent && movesToParentOnDelete(category) ? `${deleted} ${categoryContentsLabel(category)} moved to ${parent.path}.` : deleted
}
