namespace Financial.CashFlow.Application.DTOs;

/// <summary>
/// Read model for a single expense category's annual totals. MonthlyTotals index 0 = January.
/// </summary>
public sealed class CategoryAnnualTotalDTO
{
    public required Guid CategoryId { get; init; }
    public required Guid? ParentId { get; init; }
    public required string Category { get; init; }
    public required string Path { get; init; }
    public required decimal[] MonthlyTotals { get; init; }
    public required decimal AnnualTotal { get; init; }
    public required decimal Average { get; init; }
    public required AnnualFiguresDTO Direct { get; init; }
}
