export function amountsCaption(subject: string, currencies: readonly string[]): string {
  if (currencies.length === 0) return subject
  return currencies.length === 1
    ? `${subject}, amounts in ${currencies[0]}`
    : `${subject}, amounts in each holding's own currency (${currencies.join(', ')}); subtotals and totals add them without conversion`
}

export function heldCurrencies(holdings: readonly { currencies: readonly string[] }[]): string[] {
  return [...new Set(holdings.flatMap((holding) => holding.currencies))].sort()
}

interface ValuationCounts {
  holdingCount: number
  unvaluedHoldingCount: number
}

export function incompleteTotalNotice({ holdingCount, unvaluedHoldingCount }: ValuationCounts): string | null {
  return unvaluedHoldingCount === 0
    ? null
    : `${unvaluedHoldingCount} of ${holdingCount} holdings could not be valued; the total is incomplete.`
}
