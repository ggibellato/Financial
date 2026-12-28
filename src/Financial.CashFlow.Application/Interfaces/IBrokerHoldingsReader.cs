using Financial.CashFlow.Application.Models;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.CashFlow.Application.Interfaces;

public interface IBrokerHoldingsReader
{
    IReadOnlyList<InvestmentBroker> GetBrokers();

    BrokerHoldings GetHoldingsOn(string brokerName, Currency currency, IReadOnlyCollection<string> portfolioNames, DateOnly date);
}
