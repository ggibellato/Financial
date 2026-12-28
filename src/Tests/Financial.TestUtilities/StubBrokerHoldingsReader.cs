using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Models;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.TestUtilities;

public sealed class StubBrokerHoldingsReader : IBrokerHoldingsReader
{
    public List<InvestmentBroker> Brokers { get; } = [];
    public BrokerHoldings Holdings { get; set; } = new(null, null, [], 0, 0);
    public Exception? ThrowOnGetBrokers { get; set; }
    public List<(string BrokerName, Currency Currency, IReadOnlyCollection<string> PortfolioNames, DateOnly Date)> HoldingsCalls { get; } = [];

    public IReadOnlyList<InvestmentBroker> GetBrokers() => ThrowOnGetBrokers is null ? Brokers : throw ThrowOnGetBrokers;

    public BrokerHoldings GetHoldingsOn(string brokerName, Currency currency, IReadOnlyCollection<string> portfolioNames, DateOnly date)
    {
        HoldingsCalls.Add((brokerName, currency, portfolioNames, date));
        return Holdings;
    }

    public void AddBroker(string name, Currency currency, params string[] portfolios) =>
        Brokers.Add(new InvestmentBroker(name, currency, portfolios.Select(portfolio => new InvestmentPortfolio(portfolio, IsHistoric: false)).ToList()));
}
