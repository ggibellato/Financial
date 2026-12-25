import type { AccountTransactionDto, AccountTransactionPageDto } from '../api/types'

export function transactionPage(transactions: AccountTransactionDto[], fields: Partial<AccountTransactionPageDto> = {}): AccountTransactionPageDto {
  return {
    transactions,
    nextCursor: null,
    matchingCount: transactions.length,
    totalCount: transactions.length,
    availableTypes: [...new Set(transactions.map(({ kind }) => kind))],
    availableCategoryPaths: [...new Set(transactions.flatMap(({ categoryPath }) => categoryPath ?? []))],
    ...fields,
  }
}
