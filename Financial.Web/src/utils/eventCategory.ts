import type { EventCategory } from '../api/types'

export const EVENT_CATEGORY_LABELS: Record<EventCategory, string> = {
  CapitalGain: 'Capital gain',
  Dividend: 'Dividend',
  Interest: 'Interest',
  SecuritiesLendingIncome: 'Securities lending income',
  Unrecognized: 'Unrecognized',
  CorporateAction: 'Corporate action',
}
