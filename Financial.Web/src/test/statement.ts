import type { AccountStatementDto } from '../api/types'

export const UNTRACKED_STATEMENT_FIGURES: Pick<
  AccountStatementDto,
  | 'closingDate'
  | 'statementBalance'
  | 'standardBalance'
  | 'minimumPayment'
  | 'minimumPaymentSource'
  | 'requiredAmount'
  | 'amountPaid'
  | 'remainingRequired'
> = {
  closingDate: null,
  statementBalance: null,
  standardBalance: null,
  minimumPayment: null,
  minimumPaymentSource: null,
  requiredAmount: null,
  amountPaid: null,
  remainingRequired: null,
}
