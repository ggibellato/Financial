using Financial.CashFlow.Application.DTOs;

namespace Financial.CashFlow.Application.Interfaces;

public interface IInvestmentSnapshotService
{
    IReadOnlyList<InvestmentSnapshotDTO> GetSnapshotsForMonth(int year, int month);
    Task<InvestmentSnapshotDTO> SaveSnapshotValueAsync(int year, int month, Guid accountId, InvestmentSnapshotValueUpdateDTO request);
    InvestmentSnapshotSuggestionsDTO GetSuggestionsForMonth(int year, int month);
}
