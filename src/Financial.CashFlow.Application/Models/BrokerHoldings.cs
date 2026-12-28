namespace Financial.CashFlow.Application.Models;

public sealed record BrokerHoldings(
    decimal? Value,
    DateOnly? OldestPriceDate,
    IReadOnlyList<string> AssetsWithoutPrice,
    int ChosenPortfoliosHeld,
    int PortfoliosHeld);
