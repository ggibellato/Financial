import type { CardBreakdownDto, CardBreakdownLineDto, CardWarningDto } from '../api/types'

export function cardBreakdownLine(overrides: Partial<CardBreakdownLineDto> & Pick<CardBreakdownLineDto, 'kind' | 'amount'>): CardBreakdownLineDto {
  return {
    year: null,
    month: null,
    dueDate: null,
    expenseId: null,
    description: null,
    purchaseDate: null,
    offerEndDate: null,
    daysLeft: null,
    ...overrides,
  }
}

export const DECEMBER_STATEMENT_LINE = cardBreakdownLine({ kind: 'Statement', amount: 113.24, year: 2026, month: 12, dueDate: '2026-12-30' })

export const ROBERT_DYAS_LINE = cardBreakdownLine({
  kind: 'Offer',
  amount: 97.94,
  year: 2026,
  month: 10,
  expenseId: '550e8400-e29b-41d4-a716-446655440000',
  description: 'Robert Dyas',
  purchaseDate: '2026-10-04',
  offerEndDate: '2027-02-05',
  daysLeft: 56,
})

export function cardBreakdown(overrides: Partial<CardBreakdownDto> = {}): CardBreakdownDto {
  return {
    currency: 'GBP',
    totalOwed: 211.18,
    addsUp: true,
    toPay: { year: 2026, month: 12, dueDate: '2026-12-30', amount: 113.24, minimumPayment: 5 },
    lines: [DECEMBER_STATEMENT_LINE, ROBERT_DYAS_LINE],
    warnings: [],
    ...overrides,
  }
}

export function cardWarning(overrides: Partial<CardWarningDto> & Pick<CardWarningDto, 'kind'>): CardWarningDto {
  return { date: '2026-12-30', amount: 113.24, year: null, month: null, description: null, minimumMissed: false, hasOpenOffer: false, ...overrides }
}
