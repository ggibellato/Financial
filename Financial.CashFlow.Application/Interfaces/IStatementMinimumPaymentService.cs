using Financial.CashFlow.Application.DTOs;

namespace Financial.CashFlow.Application.Interfaces;

public interface IStatementMinimumPaymentService
{
    Task SetMinimumPaymentAsync(Guid accountId, int year, int month, StatementMinimumPaymentUpdateDTO request);
}
