namespace Financial.CashFlow.Application.DTOs;

public sealed class CategoryAverageDTO
{
    public required string Category { get; init; }
    public required decimal Value { get; init; }
    public Guid? CategoryId { get; init; }
    public Guid? ParentId { get; init; }
    public string? Path { get; init; }
    public decimal? DirectValue { get; init; }
}
