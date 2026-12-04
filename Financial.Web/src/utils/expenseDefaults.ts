export function computeDefaultInvoiceMonth(date: string, firstOpenStatementMonth?: string | null): string {
  const purchaseMonth = date.slice(0, 7)
  return firstOpenStatementMonth && firstOpenStatementMonth > purchaseMonth ? firstOpenStatementMonth : purchaseMonth
}
