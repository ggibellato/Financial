import { apiClient } from '../api/financialApiClient'
import type { AccountTransactionDto } from '../api/types'
import { isCreditRefund, isRecordedCardPayment } from '../components/accountActions'
import { useConfirmedDelete } from './useConfirmedDelete'
import { deleteFailedMessage } from '../utils/formatters'

function deleteSourceRecord(row: AccountTransactionDto): Promise<void> {
  if (row.expense) return apiClient.deleteExpense(row.expense.id)
  if (row.income) return apiClient.deleteIncome(row.income.id)
  if (row.transfer && isCreditRefund(row)) return apiClient.deleteCardCreditRefund(row.transfer.id)
  if (row.transfer && isRecordedCardPayment(row)) return apiClient.deleteCardPayment(row.transfer.id)
  if (row.transfer) return apiClient.deleteAccountTransfer(row.transfer.id)
  if (row.adjustment) return apiClient.deleteBalanceAdjustment(row.adjustment.bankId, row.adjustment.id)
  if (row.movement) return apiClient.deleteReserveMovement(row.movement.id)
  if (row.settlement) return apiClient.deleteSettlementEntry(row.settlement.accountId, row.settlement.id)
  if (row.externalPayment) return apiClient.deleteExternalPayment(row.externalPayment.accountId, row.externalPayment.id)
  return Promise.reject(new Error('This row has no record to delete.'))
}

export function useAccountRowDelete(onDeleted: (row: AccountTransactionDto) => void) {
  const { target, request, ...rowDelete } = useConfirmedDelete(deleteSourceRecord, () => deleteFailedMessage('record'), onDeleted)
  return { ...rowDelete, row: target, requestDelete: request }
}
