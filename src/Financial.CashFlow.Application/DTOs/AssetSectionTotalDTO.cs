namespace Financial.CashFlow.Application.DTOs;

public sealed class AssetSectionTotalDTO
{
    public required string Section { get; init; }
    public required string Currency { get; init; }
    public decimal? Total { get; init; }
}
