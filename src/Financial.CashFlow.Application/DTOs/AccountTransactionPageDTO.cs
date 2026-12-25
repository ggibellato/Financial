namespace Financial.CashFlow.Application.DTOs;

public sealed class AccountTransactionPageDTO
{
    public required IReadOnlyList<AccountTransactionDTO> Transactions { get; init; }
    public required string? NextCursor { get; init; }
    public required int MatchingCount { get; init; }
    public required int TotalCount { get; init; }
    public required IReadOnlyList<string> AvailableTypes { get; init; }
    public required IReadOnlyList<string> AvailableCategoryPaths { get; init; }
}
