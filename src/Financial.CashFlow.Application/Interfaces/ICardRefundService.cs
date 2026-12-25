using Financial.CashFlow.Application.DTOs;

namespace Financial.CashFlow.Application.Interfaces;

public interface ICardRefundService
{
    RefundApplicationDTO GetApplication(Guid expenseId);
    Task<RefundApplicationDTO> ApplyAsync(Guid expenseId, RefundApplicationUpdateDTO request);
    Task<RefundApplicationDTO> RemoveChoiceAsync(Guid expenseId);
}
