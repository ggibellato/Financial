import { formatAmount, formatShortDateUtc } from './formatters'

export interface NetFlowsNote {
  lead: string
  amount: string
  trail: string
}

export function netFlowsNote(priceAsOfDate: string | null, netFlows: number | null, currency: string): NetFlowsNote | null {
  if (!priceAsOfDate || !netFlows) return null
  return {
    lead: `Balance of ${formatShortDateUtc(priceAsOfDate)} ${netFlows > 0 ? 'plus' : 'minus'}`,
    amount: formatAmount(Math.abs(netFlows), currency),
    trail: `${netFlows > 0 ? 'net deposits' : 'net withdrawals'} since.`,
  }
}
