namespace Financial.CashFlow.Application.DTOs;

public sealed class AnnualFiguresDTO
{
    public required decimal[] MonthlyTotals { get; init; }
    public required decimal AnnualTotal { get; init; }
    public required decimal Average { get; init; }
}
