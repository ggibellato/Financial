namespace Financial.CashFlow.Application.DTOs;

public sealed class AssetLineBrokerPortfolioDTO
{
    public required string Name { get; init; }
    public required bool IsHistoric { get; init; }
}
