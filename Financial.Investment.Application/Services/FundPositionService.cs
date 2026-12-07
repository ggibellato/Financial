using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.Shared.Abstractions.Observability;
using Microsoft.Extensions.Logging;

namespace Financial.Investment.Application.Services;

public sealed class FundPositionService : IFundPositionService
{
    private const string EntityType = "FundPosition";
    private const string GetPositionOperation = "GetPosition";

    private readonly IInvestmentRepository _repository;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<FundPositionService> _logger;

    public FundPositionService(IInvestmentRepository repository, ITelemetryTracer tracer, ILogger<FundPositionService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public FundPositionDTO GetPosition(string fundCnpj, string brokerName, int taxYear)
    {
        using var span = StartSpan(GetPositionOperation);
        try
        {
            var cnpj = CnpjRules.Normalize(fundCnpj) ?? throw new ArgumentException(CnpjRules.InvalidMessage, nameof(fundCnpj));
            ArgumentException.ThrowIfNullOrWhiteSpace(brokerName);

            var yearEnd = YearEnd(taxYear);
            var assets = AssetsOf(cnpj, brokerName);
            var transactions = assets.SelectMany(asset => asset.Transactions).ToList();
            var combined = assets
                .Where(asset => asset.Transactions.Any(transaction => DateOnly.FromDateTime(transaction.Date) <= yearEnd))
                .Select(asset => asset.Ticker)
                .Order(StringComparer.Ordinal)
                .ToList();
            var position = new FundPositionDTO(At(transactions, yearEnd), At(transactions, YearEnd(taxYear - 1)), combined);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", GetPositionOperation);
            return position;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private List<Asset> AssetsOf(string cnpj, string brokerName)
    {
        return _repository.GetBrokerList(InvestmentScope.Active)
            .Concat(_repository.GetBrokerList(InvestmentScope.Historic))
            .Where(broker => string.Equals(broker.Name, brokerName, StringComparison.OrdinalIgnoreCase))
            .SelectMany(broker => broker.Portfolios)
            .SelectMany(portfolio => portfolio.Assets)
            .Where(asset => asset.Cnpj == cnpj)
            .ToList();
    }

    private static FundPositionOnDateDTO At(IEnumerable<Transaction> transactions, DateOnly date)
    {
        var position = FundPositionCalculator.On(transactions, date);
        return new FundPositionOnDateDTO(date, position.Quantity, position.AverageCost, position.SituationValue);
    }

    private static DateOnly YearEnd(int year) => new(year, 12, 31);

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("Investment", nameof(FundPositionService), operationName, EntityType);
    }
}
