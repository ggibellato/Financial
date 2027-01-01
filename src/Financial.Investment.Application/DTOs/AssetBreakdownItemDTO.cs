namespace Financial.Investment.Application.DTOs;

public sealed class AssetBreakdownItemDTO
{
    public string AssetName { get; init; } = string.Empty;
    public decimal TotalInvested { get; init; }
    public decimal? MarketValue { get; init; }
    public string? Segment { get; init; }
}
