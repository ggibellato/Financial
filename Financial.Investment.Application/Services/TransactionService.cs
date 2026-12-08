using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Application.Validation;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.Investment.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Time;
using Microsoft.Extensions.Logging;

namespace Financial.Investment.Application.Services;

public sealed class TransactionService : ITransactionService, ITransactionQueryService
{
    private const string EntityType = "Transaction";

    private readonly IInvestmentRepository _repository;
    private readonly INavigationService _navigationService;
    private readonly IExchangeRateProvider _exchangeRateProvider;
    private readonly IReportingCurrencyProvider _reportingCurrencyProvider;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<TransactionService> _logger;

    public TransactionService(
        IInvestmentRepository repository,
        INavigationService navigationService,
        IExchangeRateProvider exchangeRateProvider,
        IReportingCurrencyProvider reportingCurrencyProvider,
        TimeProvider timeProvider,
        ITelemetryTracer tracer,
        ILogger<TransactionService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _navigationService = navigationService ?? throw new ArgumentNullException(nameof(navigationService));
        _exchangeRateProvider = exchangeRateProvider ?? throw new ArgumentNullException(nameof(exchangeRateProvider));
        _reportingCurrencyProvider = reportingCurrencyProvider ?? throw new ArgumentNullException(nameof(reportingCurrencyProvider));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<AssetDetailsDTO?> AddTransactionAsync(TransactionCreateDTO request)
    {
        using var span = StartSpan("AddTransaction");
        try
        {
            var scope = InvestmentScopeParser.ParseOptional(request.Scope);
            var captured = await FxEntryCaptureHelper.CaptureAsync(
                _repository, _exchangeRateProvider, _reportingCurrencyProvider, _timeProvider, scope, request.BrokerName, request.Date).ConfigureAwait(false);
            if (captured is null)
            {
                span.MarkRejected();
                _logger.LogInformation("{Operation} completed", "AddTransaction");
                return null;
            }

            var (currency, fxRateSnapshot) = captured.Value;

            var result = await AssetMutationHelper.ExecuteParsedMutationAsync<Transaction.TransactionType>(
                _repository,
                _navigationService,
                scope,
                request.BrokerName,
                request.PortfolioName,
                request.AssetName,
                request.Type,
                TransactionTypeParser.TryParse,
                (asset, transactionType) =>
                {
                    var transaction = BuildTransaction(
                        Guid.NewGuid(), request.Date, transactionType, request.Quantity, request.UnitPrice, request.Fees, request.Withheld,
                        request.Amount, request.BalanceBefore, currency, fxRateSnapshot);
                    var method = ResolveCostBasisMethod(scope, request.BrokerName);
                    var allocation = request.SpecificLotAllocations?
                        .Select(entry => new SpecificLotAllocation(entry.SourceTransactionId, entry.Quantity))
                        .ToList();
                    asset.RecordTransaction(transaction, _timeProvider.GetUtcNow(), method, allocation);
                    return true;
                }).ConfigureAwait(false);

            span.MarkSuccessOrRejected(rejected: result is null);
            _logger.LogInformation("{Operation} completed", "AddTransaction");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<AssetDetailsDTO?> UpdateTransactionAsync(TransactionUpdateDTO request)
    {
        using var span = StartSpan("UpdateTransaction");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, request.Id.ToString());
        try
        {
            var scope = InvestmentScopeParser.ParseOptional(request.Scope);
            if (request.Id == Guid.Empty)
            {
                span.MarkRejected();
                _logger.LogInformation("{Operation} completed", "UpdateTransaction");
                return null;
            }

            var result = await AssetMutationHelper.ExecuteParsedMutationAsync<Transaction.TransactionType>(
                _repository,
                _navigationService,
                scope,
                request.BrokerName,
                request.PortfolioName,
                request.AssetName,
                request.Type,
                TransactionTypeParser.TryParse,
                (asset, transactionType) =>
                {
                    var existing = asset.Transactions.FirstOrDefault(t => t.Id == request.Id);
                    var updatedTransaction = BuildTransaction(
                        request.Id, request.Date, transactionType, request.Quantity, request.UnitPrice, request.Fees, request.Withheld,
                        request.Amount, request.BalanceBefore, existing?.Currency ?? default, existing?.FxRateSnapshot);
                    var method = ResolveCostBasisMethod(scope, request.BrokerName);
                    return asset.ReviseTransaction(updatedTransaction, _timeProvider.GetUtcNow(), method);
                }).ConfigureAwait(false);

            span.MarkSuccessOrRejected(rejected: result is null);
            _logger.LogInformation("{Operation} completed", "UpdateTransaction");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<AssetDetailsDTO?> DeleteTransactionAsync(TransactionDeleteDTO request)
    {
        using var span = StartSpan("DeleteTransaction");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, request.Id.ToString());
        try
        {
            var scope = InvestmentScopeParser.ParseOptional(request.Scope);
            if (request.Id == Guid.Empty)
            {
                span.MarkRejected();
                _logger.LogInformation("{Operation} completed", "DeleteTransaction");
                return null;
            }

            var result = await AssetMutationHelper.ExecuteAssetMutationAsync(
                _repository,
                _navigationService,
                scope,
                request.BrokerName,
                request.PortfolioName,
                request.AssetName,
                asset => asset.RetractTransaction(request.Id, _timeProvider.GetUtcNow(), ResolveCostBasisMethod(scope, request.BrokerName))).ConfigureAwait(false);

            span.MarkSuccessOrRejected(rejected: result is null);
            _logger.LogInformation("{Operation} completed", "DeleteTransaction");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public IReadOnlyList<TransactionSummaryItemDTO> GetTransactionsByBroker(string brokerName, InvestmentScope scope = InvestmentScope.Active)
    {
        using var span = StartSpan("GetTransactionsByBroker");
        try
        {
            if (string.IsNullOrWhiteSpace(brokerName))
            {
                span.MarkSuccess();
                _logger.LogInformation("{Operation} completed", "GetTransactionsByBroker");
                return Array.Empty<TransactionSummaryItemDTO>();
            }

            var result = MapAndSort(_repository.GetAssetsByBroker(brokerName, scope));
            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetTransactionsByBroker");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public IReadOnlyList<TransactionSummaryItemDTO> GetTransactionsByPortfolio(string brokerName, string portfolioName, InvestmentScope scope = InvestmentScope.Active)
    {
        using var span = StartSpan("GetTransactionsByPortfolio");
        try
        {
            if (string.IsNullOrWhiteSpace(brokerName) || string.IsNullOrWhiteSpace(portfolioName))
            {
                span.MarkSuccess();
                _logger.LogInformation("{Operation} completed", "GetTransactionsByPortfolio");
                return Array.Empty<TransactionSummaryItemDTO>();
            }

            var result = MapAndSort(_repository.GetAssetsByBrokerPortfolio(brokerName, portfolioName, scope));
            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetTransactionsByPortfolio");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public WithdrawalPreviewDTO? PreviewWithdrawal(WithdrawalPreviewRequestDTO request)
    {
        using var span = StartSpan("PreviewWithdrawal");
        try
        {
            var scope = InvestmentScopeParser.ParseOptional(request.Scope);
            var asset = AssetContextValidator.IsInvalid(request.BrokerName, request.PortfolioName, request.AssetName)
                ? null
                : _repository.GetAsset(request.BrokerName, request.PortfolioName, request.AssetName, scope);
            var result = asset is null ? null : MapPreview(asset.PreviewWithdrawal(
                request.Date, request.Id, request.Amount, request.Withheld, request.BalanceBefore, _timeProvider.GetLocalToday()));

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "PreviewWithdrawal");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private static WithdrawalPreviewDTO MapPreview(WithdrawalPreview preview) => new()
    {
        BalanceOnDate = preview.BalanceOnDate,
        BalanceEntryDate = preview.BalanceEntryDate,
        CostRemoved = preview.CostRemoved,
        RealisedGain = preview.RealisedGain,
        RealisedGainNet = preview.RealisedGainNet
    };

    private Transaction BuildTransaction(
        Guid id, DateTime date, Transaction.TransactionType type, decimal quantity, decimal unitPrice, decimal fees, decimal withheld,
        decimal? amount, decimal? balanceBefore, Currency currency, FxRateSnapshot? fxRateSnapshot) =>
        TransactionTypeEffects.For(type).CarriesAmount && quantity == 0 && unitPrice == 0
            ? Transaction.CreateBalanceFlow(id, date, type, amount ?? 0m, fees, withheld, balanceBefore, currency, fxRateSnapshot, _timeProvider.GetLocalToday())
            : Transaction.CreateWithId(id, date, type, quantity, unitPrice, fees, withheld, currency, fxRateSnapshot, amount, balanceBefore);

    public IReadOnlyList<TransactionTypeEffectDTO> GetTransactionTypeEffects() =>
        Enum.GetValues<Transaction.TransactionType>()
            .Select(type =>
            {
                var effect = TransactionTypeEffects.For(type);
                return new TransactionTypeEffectDTO
                {
                    Type = type.ToString(),
                    QuantityEffect = effect.Quantity.ToString(),
                    CashEffect = effect.Cash.ToString()
                };
            })
            .ToList();

    private CostBasisMethod ResolveCostBasisMethod(InvestmentScope scope, string brokerName) =>
        AssetMutationHelper.ResolveCostBasisMethod(_repository, scope, brokerName);

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("Investment", nameof(TransactionService), operationName, EntityType);
    }

    private static IReadOnlyList<TransactionSummaryItemDTO> MapAndSort(IEnumerable<Asset> assets)
    {
        return assets
            .SelectMany(asset => asset.Transactions.Select(transaction => NavigationMapper.MapTransactionSummaryItem(asset, transaction)))
            .OrderBy(item => item.Date)
            .ThenBy(item => item.AssetName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }
}
