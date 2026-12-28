namespace Financial.CashFlow.Application.DTOs;

public sealed class AssetLineBrokerDTO
{
    public required string Name { get; init; }
    public required string Currency { get; init; }
    public required IReadOnlyList<AssetLineBrokerPortfolioDTO> Portfolios { get; init; }
}
