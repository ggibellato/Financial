using Financial.Shared.Abstractions.Currencies;

namespace Financial.Investment.Application.DTOs;

public sealed record BrokerPortfolioNameDTO(string Name, bool IsHistoric);

public sealed record BrokerPortfolioNamesDTO(string Name, Currency Currency, IReadOnlyList<BrokerPortfolioNameDTO> Portfolios);

public sealed record BrokerHoldingsOnDateDTO(
    decimal? Value,
    DateOnly? OldestPriceDate,
    IReadOnlyList<string> AssetsWithoutPrice,
    int ChosenPortfoliosHeld,
    int PortfoliosHeld);
