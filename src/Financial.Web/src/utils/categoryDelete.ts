import type { CategoryDto } from '../api/types'
import { subcategoryCountLabel } from './categoryTree'

export function moveDestination(category: CategoryDto, categories: CategoryDto[]): CategoryDto | undefined {
  if (category.expenseCount + category.subcategoryCount === 0) return undefined
  return categories.find(({ id }) => id === category.parentId)
}

export function categoryContentsLabel({ expenseCount, subcategoryCount }: CategoryDto): string {
  const parts: string[] = []
  if (expenseCount > 0) parts.push(expenseCount === 1 ? '1 expense' : `${expenseCount} expenses`)
  if (subcategoryCount > 0) parts.push(subcategoryCountLabel(subcategoryCount))
  return parts.join(' and ')
}

export function categoryDeletedMessage(category: CategoryDto, destination: CategoryDto | undefined): string {
  const deleted = `Deleted ${category.name}.`
  return destination ? `${deleted} ${categoryContentsLabel(category)} moved to ${destination.path}.` : deleted
}
