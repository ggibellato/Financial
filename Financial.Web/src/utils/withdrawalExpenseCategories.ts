import type { AccountDto, CategoryDto } from '../api/types'
import { descendantIds } from './categoryTree'

const sameName = (a: string, b: string) => a.toLowerCase() === b.toLowerCase()

export function accountCategoryIds(accounts: AccountDto[]): string[] {
  return accounts.flatMap((account) => (account.categoryId ? [account.categoryId] : []))
}

export function eligibleWithdrawalCategories(categories: CategoryDto[], excludedCategoryIds: string[]): CategoryDto[] {
  const excluded = new Set(excludedCategoryIds.flatMap((id) => [id, ...descendantIds(categories, id)]))
  return categories.filter((c) => !c.isInvestment && !excluded.has(c.id))
}

export function defaultExpenseCategoryId(eligibleCategories: CategoryDto[], bucketName: string): string {
  const matches = eligibleCategories.filter((c) => sameName(c.name, bucketName))
  const nearestTop = matches.reduce<CategoryDto | undefined>((best, c) => (best === undefined || c.depth < best.depth ? c : best), undefined)
  return nearestTop?.id ?? ''
}
