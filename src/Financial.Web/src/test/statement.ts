import type { AccountStatementDto } from '../api/types'

export const UNTRACKED_STATEMENT_FIGURES = {
  closingDate: null,
  statementBalance: null,
  standardBalance: null,
  minimumPayment: null,
  minimumPaymentSource: null,
  requiredAmount: null,
  amountPaid: null,
  remainingRequired: null,
  closedBeforeTracking: false,
} satisfies Partial<AccountStatementDto>
