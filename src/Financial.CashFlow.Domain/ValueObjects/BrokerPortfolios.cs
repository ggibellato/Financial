using System;
using System.Collections.Generic;
using System.Linq;

namespace Financial.CashFlow.Domain.ValueObjects;

public sealed record BrokerPortfolios
{
    public const string NoPortfolioMessage = "Choose at least one portfolio.";

    public string Name { get; private init; } = string.Empty;
    public IReadOnlyList<string> Portfolios { get; private init; } = [];

    private BrokerPortfolios() { }

    public static BrokerPortfolios Create(string brokerName, IEnumerable<string> portfolioNames)
    {
        var portfolios = portfolioNames.Distinct().ToList();
        return portfolios.Count > 0
            ? new BrokerPortfolios { Name = brokerName, Portfolios = portfolios }
            : throw new ArgumentException(NoPortfolioMessage);
    }
}
