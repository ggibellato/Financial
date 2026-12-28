using Financial.Investment.Application.DTOs;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.Investment.Application.Interfaces;

public interface IBrokerHoldingsQueryService
{
    IReadOnlyList<BrokerPortfolioNamesDTO> GetBrokers();

    BrokerHoldingsOnDateDTO GetHoldingsOn(string brokerName, Currency currency, IReadOnlyCollection<string> portfolioNames, DateOnly date);
}
