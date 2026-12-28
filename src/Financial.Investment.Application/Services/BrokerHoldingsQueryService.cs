using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Domain.Rules;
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
            var worth = ValueOnDateCalculator.Calculate(chosen.SelectMany(assets => assets), currency, date);
            var result = new BrokerHoldingsOnDateDTO(
                worth.Value, worth.OldestPriceDate, worth.AssetsWithoutPrice, chosen.Count, heldByPortfolio.Count);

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

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("Investment", nameof(BrokerHoldingsQueryService), operationName, EntityType);
    }
}
