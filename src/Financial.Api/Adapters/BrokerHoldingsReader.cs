using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Models;
using Financial.Investment.Application.Interfaces;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.Api.Adapters;

public sealed class BrokerHoldingsReader : IBrokerHoldingsReader
{
    private readonly IBrokerHoldingsQueryService _brokerHoldingsQueryService;

    public BrokerHoldingsReader(IBrokerHoldingsQueryService brokerHoldingsQueryService)
    {
        _brokerHoldingsQueryService = brokerHoldingsQueryService ?? throw new ArgumentNullException(nameof(brokerHoldingsQueryService));
    }

    public IReadOnlyList<InvestmentBroker> GetBrokers() =>
        _brokerHoldingsQueryService.GetBrokers()
            .Select(broker => new InvestmentBroker(
                broker.Name,
                broker.Currency,
                broker.Portfolios.Select(portfolio => new InvestmentPortfolio(portfolio.Name, portfolio.IsHistoric)).ToList()))
            .ToList();

    public BrokerHoldings GetHoldingsOn(string brokerName, Currency currency, IReadOnlyCollection<string> portfolioNames, DateOnly date)
    {
        var holdings = _brokerHoldingsQueryService.GetHoldingsOn(brokerName, currency, portfolioNames, date);
        return new BrokerHoldings(
            holdings.Value, holdings.OldestPriceDate, holdings.AssetsWithoutPrice, holdings.ChosenPortfoliosHeld, holdings.PortfoliosHeld);
    }
}
