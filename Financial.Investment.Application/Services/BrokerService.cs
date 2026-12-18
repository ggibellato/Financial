using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.Shared.Abstractions.Observability;
using Microsoft.Extensions.Logging;
using static Financial.Investment.Application.Validation.RequiredValueValidator;

namespace Financial.Investment.Application.Services;

public sealed class BrokerService : IBrokerService
{
    private const string EntityType = "Broker";

    private readonly IInvestmentRepository _repository;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<BrokerService> _logger;

    public BrokerService(IInvestmentRepository repository, TimeProvider timeProvider, ITelemetryTracer tracer, ILogger<BrokerService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public IReadOnlyList<BrokerDTO> GetBrokers()
    {
        using var span = StartSpan("GetBrokers");
        try
        {
            var investments = _repository.GetInvestments();
            var result = investments.ActiveBrokers.Select(b => ToDto(b, "Active"))
                .Concat(investments.HistoricBrokers.Select(b => ToDto(b, "Historic")))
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

    public async Task<BrokerDTO> CreateBrokerAsync(BrokerCreateDTO request)
    {
        using var span = StartSpan("CreateBroker");
        try
        {
            ArgumentNullException.ThrowIfNull(request);
            var name = Required(request.Name, nameof(request.Name));
            var currency = Required(request.Currency, nameof(request.Currency));

            Broker? created = null;
            await _repository.ApplyAndSaveAsync(() =>
            {
                created = _repository.GetInvestments().CreateActiveBroker(name, currency, request.LegalName, request.Cnpj, request.IncludeInTithe);
                created.SetCostBasisMethod(request.CostBasisMethod ?? CostBasisMethod.AverageCost);
                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "CreateBroker");
            return ToDto(created!, "Active");
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<BrokerDTO> UpdateBrokerAsync(string currentName, BrokerUpdateDTO request, InvestmentScope scope = InvestmentScope.Active)
    {
        using var span = StartSpan("UpdateBroker");
        try
        {
            ArgumentNullException.ThrowIfNull(request);
            Required(currentName, nameof(currentName));
            var newName = Required(request.Name, nameof(request.Name));
            var newCurrency = Required(request.Currency, nameof(request.Currency));

            Broker? updated = null;
            string? status = null;
            await _repository.ApplyAndSaveAsync(() =>
            {
                var investments = _repository.GetInvestments();
                updated = investments.RenameBroker(
                    currentName,
                    newName,
                    newCurrency,
                    request.LegalName,
                    request.Cnpj,
                    preferHistoric: scope == InvestmentScope.Historic,
                    includeInTithe: request.IncludeInTithe);
                status = AssetMutationHelper.BrokerStatus(investments, updated);
                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "UpdateBroker");
            return ToDto(updated!, status!);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task DeleteBrokerAsync(string name)
    {
        using var span = StartSpan("DeleteBroker");
        try
        {
            var required = Required(name, nameof(name));

            await _repository.ApplyAndSaveAsync(() =>
            {
                _repository.GetInvestments().DeleteBroker(required);
                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "DeleteBroker");
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<BrokerDTO> SetCostBasisMethodAsync(string brokerName, CostBasisMethod method, InvestmentScope scope = InvestmentScope.Active)
    {
        using var span = StartSpan("SetCostBasisMethod");
        try
        {
            var required = Required(brokerName, nameof(brokerName));

            Broker? updated = null;
            string? status = null;
            await _repository.ApplyAndSaveAsync(() =>
            {
                var investments = _repository.GetInvestments();
                updated = investments.GetBroker(required, preferHistoric: scope == InvestmentScope.Historic);
                var previousMethod = updated.CostBasisMethod;
                updated.SetCostBasisMethod(method);
                try
                {
                    RealisedGainRegenerator.RegenerateBroker(updated, _timeProvider.GetUtcNow());
                }
                catch
                {
                    updated.SetCostBasisMethod(previousMethod);
                    throw;
                }
                status = AssetMutationHelper.BrokerStatus(investments, updated);
                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "SetCostBasisMethod");
            return ToDto(updated!, status!);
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
        return _tracer.StartServiceSpan("Investment", nameof(BrokerService), operationName, EntityType);
    }

    private static BrokerDTO ToDto(Broker broker, string status) => new()
    {
        Name = broker.Name,
        Currency = broker.Currency,
        Status = status,
        PortfolioCount = broker.Portfolios.Count,
        CostBasisMethod = broker.CostBasisMethod,
        LegalName = broker.LegalName,
        Cnpj = broker.Cnpj,
        IncludeInTithe = broker.IncludeInTithe
    };
}
