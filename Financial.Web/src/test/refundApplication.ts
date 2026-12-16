import type { ExpenseDto, RefundApplicationDto, RefundApplicationTargetDto } from '../api/types'

export const REFUND: ExpenseDto = {
  id: 'r1',
  date: '2026-12-15',
  description: 'Wayfair',
  value: -80,
  categoryId: 'category-home',
  categoryName: 'Home',
  paymentSourceBankId: null,
  paymentSourceBankName: null,
  creditCardId: 'card-paypal',
  creditCardName: 'PayPal Credit',
  chargeDate: null,
  invoiceDate: '2027-01-01',
  paymentStatus: 'CreditCardCharge',
  roundUpAmount: null,
  suggestedRoundUpAmount: null,
  cashbackAmount: null,
  suggestedCashbackAmount: null,
  countsAsTithe: true,
  offerEndDate: null,
  isPending: false,
}

export function refundTarget(fields: Pick<RefundApplicationTargetDto, 'kind'> & Partial<RefundApplicationTargetDto>): RefundApplicationTargetDto {
  return { year: null, month: null, chargeId: null, description: null, offerEndDate: null, owed: null, suggestedAmount: 0, appliedAmount: null, ...fields }
}

export const DECEMBER_STATEMENT = refundTarget({ kind: 'Statement', year: 2026, month: 12, owed: 60, suggestedAmount: 60 })
export const ROBERT_DYAS = refundTarget({ kind: 'Offer', chargeId: 'c1', description: 'Robert Dyas', offerEndDate: '2027-02-05', owed: 97.94, suggestedAmount: 20 })
export const CARD_CREDIT = refundTarget({ kind: 'Credit' })

export function refundApplication(fields: Partial<RefundApplicationDto> = {}): RefundApplicationDto {
  return {
    expenseId: REFUND.id,
    currency: 'GBP',
    refundAmount: 80,
    status: 'NotDecided',
    notApplied: 0,
    targets: [DECEMBER_STATEMENT, ROBERT_DYAS, CARD_CREDIT],
    ...fields,
  }
}
