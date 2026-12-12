import { statementMonthOf } from './statementMonths'

export function computeDefaultInvoiceMonth(date: string, firstOpenStatementMonth?: string | null, closingDay?: number | null): string {
  const purchaseMonth = statementMonthOf(date, closingDay)
  return firstOpenStatementMonth && firstOpenStatementMonth > purchaseMonth ? firstOpenStatementMonth : purchaseMonth
}
