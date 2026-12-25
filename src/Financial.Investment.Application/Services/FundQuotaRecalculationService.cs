using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Exceptions;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Application.Validation;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Exceptions;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Time;
using Microsoft.Extensions.Logging;

namespace Financial.Investment.Application.Services;

public sealed class FundQuotaRecalculationService : IFundQuotaRecalculationService
{
    private const string OperationName = "RecalculateQuotas";
    private const string EntityType = "Transaction";
    private const string HoldingNotFoundMessage = "Holding not found.";

    private readonly IInvestmentRepository _repository;
    private readonly IAssetPriceService _assetPriceService;
    private readonly INavigationService _navigationService;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<FundQuotaRecalculationService> _logger;

    public FundQuotaRecalculationService(
        IInvestmentRepository repository,
        IAssetPriceService assetPriceService,
        INavigationService navigationService,
        TimeProvider timeProvider, ITelemetryTracer tracer, ILogger<FundQuotaRecalculationService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _assetPriceService = assetPriceService ?? throw new ArgumentNullException(nameof(assetPriceService));
        _navigationService = navigationService ?? throw new ArgumentNullException(nameof(navigationService));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<AssetDetailsDTO> RecalculateAsync(FundQuotaRecalculationDTO request)
    {
        _logger.LogInformation("{Operation} started", OperationName);
        using var span = _tracer.StartServiceSpan("Investment", nameof(FundQuotaRecalculationService), OperationName, EntityType);
        try
        {
            var today = _timeProvider.GetLocalToday();
            ValidateRows(request, today);
            var asset = _repository.GetAsset(request.BrokerName, request.PortfolioName, request.AssetName)
                ?? throw new KeyNotFoundException(HoldingNotFoundMessage);
            if (!asset.IsPricedFromCvm)
            {
                throw new InvestmentRuleViolationException(Asset.NotPricedFromCvmMessage);
            }

            var manualPriceDates = request.ReplaceManualPrices
                ? asset.PriceSnapshots.Where(snapshot => snapshot.IsManual && snapshot.Date < today).Select(snapshot => snapshot.Date).ToList()
                : [];
            var priceRequest = AssetPriceRequests.For(asset, request.BrokerName, request.PortfolioName, request.AssetName);
            var quotes = QuotesOn(request.Purchases.Select(purchase => purchase.QuotaDate).Concat(manualPriceDates), priceRequest);
            var purchasesWithoutQuota = request.Purchases.Count(purchase => quotes[purchase.QuotaDate] is null);
            if (purchasesWithoutQuota > 0)
            {
                throw new ArgumentException(MissingQuotaMessage(purchasesWithoutQuota));
            }

            var now = _timeProvider.GetUtcNow();
            await _repository.ApplyAndSaveAsync(() =>
            {
                asset.RecalculateBuyQuotas(request.Purchases.ToDictionary(purchase => purchase.TransactionId, purchase => quotes[purchase.QuotaDate]!.Price));
                foreach (var date in manualPriceDates.Where(date => asset.GetPriceForDate(date)?.IsManual == true))
                {
                    if (quotes[date] is { } quote)
                    {
                        asset.SetPrice(date, quote.Price, PriceSource.Cvm, string.Empty, quote.SourceReference, now, today);
                    }
                    else
                    {
                        asset.RemovePrice(date);
                    }
                }

                return true;
            }).ConfigureAwait(false);

            var details = _navigationService.GetAssetDetails(request.BrokerName, request.PortfolioName, request.AssetName)
                ?? throw new KeyNotFoundException(HoldingNotFoundMessage);
            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", OperationName);
            return details;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private static void ValidateRows(FundQuotaRecalculationDTO request, DateOnly today)
    {
        if (AssetContextValidator.IsInvalid(request.BrokerName, request.PortfolioName, request.AssetName)
            || request.Purchases is not { Count: > 0 } purchases
            || purchases.DistinctBy(purchase => purchase.TransactionId).Count() != purchases.Count)
        {
            throw new ArgumentException("Send one row per purchase.");
        }

        if (purchases.Any(purchase => purchase.QuotaDate > today))
        {
            throw new ArgumentException("Quota date can't be in the future.");
        }
    }

    private Dictionary<DateOnly, AssetQuote?> QuotesOn(IEnumerable<DateOnly> dates, AssetPriceRequestDTO priceRequest)
    {
        var quotes = new Dictionary<DateOnly, AssetQuote?>();
        foreach (var date in dates.Distinct())
        {
            var answer = _assetPriceService.GetPriceOnDate(priceRequest, date);
            if (answer.Issue == PriceLookupIssue.SourceUnreachable)
            {
                throw new PriceSourceUnavailableException(PriceSource.Cvm, PriceLookupIssue.SourceUnreachable);
            }

            quotes[date] = answer.Quote;
        }

        return quotes;
    }

    private static string MissingQuotaMessage(int count) =>
        count == 1
            ? "1 purchase has no CVM quota. Fix its date or enter it manually."
            : $"{count} purchases have no CVM quota. Fix their dates or enter them manually.";
}
