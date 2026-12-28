namespace Financial.CashFlow.Application.DTOs;

public sealed class AssetComparisonLineDTO
{
    public required Guid AssetLineId { get; init; }
    public required string Name { get; init; }
    public required string Section { get; init; }
    public required string Currency { get; init; }
    public string? Note { get; init; }
    public required bool IsActive { get; init; }
    public required IReadOnlyList<AssetFigureDTO> Figures { get; init; }
}
