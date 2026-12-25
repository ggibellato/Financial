using Financial.CashFlow.Application.DTOs;

namespace Financial.CashFlow.Application.Interfaces;

public interface ICardBreakdownService
{
    CardBreakdownDTO GetBreakdown(Guid accountId);
}
