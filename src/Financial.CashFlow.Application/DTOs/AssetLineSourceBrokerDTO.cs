namespace Financial.CashFlow.Application.DTOs;

public sealed class AssetLineSourceBrokerDTO
{
    public required string Name { get; init; }
    public required IReadOnlyList<string> Portfolios { get; init; }
}
