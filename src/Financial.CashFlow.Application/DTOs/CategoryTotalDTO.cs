namespace Financial.CashFlow.Application.DTOs;

public sealed class CategoryTotalDTO
{
    public required Guid CategoryId { get; init; }
    public required Guid? ParentId { get; init; }
    public required string Category { get; init; }
    public required string Path { get; init; }
    public required decimal DirectValue { get; init; }
    public required decimal TotalValue { get; init; }
}
