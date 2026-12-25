namespace Financial.CashFlow.Application.DTOs;

public sealed class AccountTransactionSearchDTO
{
    public IReadOnlyList<string>? Types { get; init; }
    public IReadOnlyList<string>? CategoryPaths { get; init; }
    public string? Description { get; init; }
    public string? Cursor { get; init; }
}
