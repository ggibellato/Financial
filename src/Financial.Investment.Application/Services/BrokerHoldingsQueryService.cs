using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Domain.Entities;
using Financial.Shared.Abstractions.Currencies;
using Financial.Shared.Abstractions.Observability;
using Microsoft.Extensions.Logging;

namespace Financial.Investment.Application.Services;

public sealed class BrokerHoldingsQueryService : IBrokerHoldingsQueryService
{
    private const string EntityType = "Broker";

    private readonly IInvestmentRepository _repository;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<BrokerHoldingsQueryService> _logger;

    public BrokerHoldingsQueryService(IInvestmentRepository repository, ITelemetryTracer tracer, ILogger<BrokerHoldingsQueryService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public IReadOnlyList<BrokerPortfolioNamesDTO> GetBrokers()
    {
        using var span = StartSpan("GetBrokers");
        try
        {
            var investments = _repository.GetInvestments();
            var result = investments.ActiveBrokers.Select(broker => (Broker: broker, IsHistoric: false))
                .Concat(investments.HistoricBrokers.Select(broker => (Broker: broker, IsHistoric: true)))
                .GroupBy(record => (record.Broker.Name, Currency: BrokerCurrencyParser.Parse(record.Broker.Currency)))
                .Select(records => new BrokerPortfolioNamesDTO(
                    records.Key.Name,
                    records.Key.Currency,
                    records
                        .SelectMany(record => record.Broker.Portfolios.Select(portfolio => new BrokerPortfolioNameDTO(portfolio.Name, record.IsHistoric)))
                        .DistinctBy(portfolio => portfolio.Name)
                        .ToList()))
                .ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetBrokers");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public BrokerHoldingsOnDateDTO GetHoldingsOn(string brokerName, Currency currency, IReadOnlyCollection<string> portfolioNames, DateOnly date)
    {
        using var span = StartSpan("GetHoldingsOn");
        try
        {
            var investments = _repository.GetInvestments();
            var heldByPortfolio = investments.ActiveBrokers.Concat(investments.HistoricBrokers)
                .Where(broker => broker.Name == brokerName && BrokerCurrencyParser.Parse(broker.Currency) == currency)
                .SelectMany(broker => broker.Portfolios)
                .SelectMany(portfolio => portfolio.Assets
                    .Where(asset => asset.ValuationRules.IsHeldOn(asset, date))
                    .Select(asset => (Portfolio: portfolio.Name, Asset: asset)))
                .ToLookup(held => held.Portfolio, held => held.Asset);
            var chosen = heldByPortfolio.Where(portfolio => portfolioNames.Contains(portfolio.Key)).ToList();
            var result = ValueOf(chosen.SelectMany(assets => assets), currency, date) with
            {
                ChosenPortfoliosHeld = chosen.Count,
                PortfoliosHeld = heldByPortfolio.Count
            };

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetHoldingsOn");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private static BrokerHoldingsOnDateDTO ValueOf(IEnumerable<Asset> assets, Currency currency, DateOnly date)
    {
        var value = 0m;
        DateOnly? oldestPriceDate = null;
        var withoutPrice = new List<string>();

        foreach (var asset in assets)
        {
            if (PriceOn(asset, currency, date) is not { } price)
            {
                withoutPrice.Add(asset.Name);
                continue;
            }

            value += asset.ValuationRules.ValueOn(asset, price, date);
            oldestPriceDate = oldestPriceDate < price.Date ? oldestPriceDate : price.Date;
        }

        var isComplete = withoutPrice.Count == 0 && oldestPriceDate is not null;
        return new BrokerHoldingsOnDateDTO(isComplete ? value : null, oldestPriceDate, withoutPrice, ChosenPortfoliosHeld: 0, PortfoliosHeld: 0);
    }

    private static AssetPriceSnapshot? PriceOn(Asset asset, Currency currency, DateOnly date) =>
        asset.GetPriceAsOf(date) is { } price && IsIn(currency, price) ? price : null;

    private static bool IsIn(Currency currency, AssetPriceSnapshot price) =>
        string.IsNullOrEmpty(price.Currency) || string.Equals(price.Currency, currency.ToString(), StringComparison.OrdinalIgnoreCase);

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("Investment", nameof(BrokerHoldingsQueryService), operationName, EntityType);
    }
}
