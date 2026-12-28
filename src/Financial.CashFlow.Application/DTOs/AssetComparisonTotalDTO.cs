namespace Financial.CashFlow.Application.DTOs;

public sealed class AssetComparisonTotalDTO
{
    public required string Section { get; init; }
    public required string Currency { get; init; }
    public required IReadOnlyList<AssetFigureDTO> Figures { get; init; }
}
