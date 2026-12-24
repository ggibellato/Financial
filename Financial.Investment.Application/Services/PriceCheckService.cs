using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Domain.Entities;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Time;
using Microsoft.Extensions.Logging;

namespace Financial.Investment.Application.Services;

public sealed class PriceCheckService : IPriceCheckService
{
    private const string EntityType = "AssetPrice";
    private const string AssetNotFoundMessage = "Asset not found.";
    private const string NoPricesMessage = "There are no prices to save.";
    private const string EnteredByHandMessage = "This asset's value is entered by hand, not read from a source.";
    private const string NotAReadSourceMessage = "The price names no source it could have been read from.";
    private const string NoUsablePriceMessage = "The source returned no usable price.";

    private readonly IInvestmentRepository _repository;
    private readonly IAssetPriceService _assetPriceService;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<PriceCheckService> _logger;

    public PriceCheckService(
        IInvestmentRepository repository,
        IAssetPriceService assetPriceService,
        TimeProvider timeProvider,
        ITelemetryTracer tracer,
        ILogger<PriceCheckService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _assetPriceService = assetPriceService ?? throw new ArgumentNullException(nameof(assetPriceService));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public IReadOnlyList<PriceCheckAssetDTO> GetAssets()
    {
        using var span = StartSpan("GetAssets");
        try
        {
            var assets = _repository.GetBrokerList()
                .SelectMany(broker => broker.Portfolios
                    .SelectMany(portfolio => portfolio.Assets.Select(asset => Describe(broker, portfolio, asset))))
                .OrderByDescending(asset => asset.CanReadAutomatically)
                .ThenBy(asset => asset.AssetName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return CompleteSuccessfully(span, "GetAssets", assets);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public PriceCheckQuoteDTO ReadPrice(string brokerName, string portfolioName, string assetName)
    {
        using var span = StartSpan("ReadPrice");
        try
        {
            var asset = _repository.GetAsset(brokerName, portfolioName, assetName)
                ?? throw new KeyNotFoundException(AssetNotFoundMessage);

            return CompleteSuccessfully(span, "ReadPrice", ReadFromSource(asset, AssetPriceRequests.For(asset, brokerName, portfolioName, assetName)));
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<SaveCheckedPricesResultDTO> SavePricesAsync(SaveCheckedPricesDTO request)
    {
        using var span = StartSpan("SavePrices");
        try
        {
            if (request.Prices.Count == 0)
            {
                throw new ArgumentException(NoPricesMessage);
            }

            var result = new SaveCheckedPricesResultDTO();
            await _repository.ApplyAndSaveAsync(() =>
            {
                foreach (var price in request.Prices)
                {
                    Record(price, result);
                }

                return result.SavedCount > 0;
            }).ConfigureAwait(false);

            return CompleteSuccessfully(span, "SavePrices", result);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private PriceCheckAssetDTO Describe(Broker broker, Portfolio portfolio, Asset asset) =>
        new()
        {
            BrokerName = broker.Name,
            PortfolioName = portfolio.Name,
            AssetName = asset.Name,
            Ticker = asset.Ticker,
            Currency = broker.Currency,
            CanReadAutomatically = asset.ValuationRules.FetchesAutomatically
                && _assetPriceService.SupportsCurrentPrice(AssetPriceRequests.For(asset, broker.Name, portfolio.Name, asset.Name)),
            IsTrackedByBalance = asset.IsTrackedByBalance
        };

    private PriceCheckQuoteDTO ReadFromSource(Asset asset, AssetPriceRequestDTO request)
    {
        if (!asset.ValuationRules.FetchesAutomatically)
        {
            return Failed(EnteredByHandMessage);
        }

        try
        {
            var price = _assetPriceService.GetCurrentPrice(request);
            if (price.Price <= 0)
            {
                return Failed(NoUsablePriceMessage);
            }

            var historyDate = price.AsOfDate ?? _timeProvider.GetLocalToday();
            return new PriceCheckQuoteDTO
            {
                Price = price.Price,
                Source = price.Source,
                SourceReference = price.SourceReference,
                ReadAt = price.ReadAt ?? _timeProvider.GetUtcNow(),
                PublishedOn = price.PublishedOn,
                HistoryDate = historyDate,
                ReplacesManualPrice = asset.GetPriceForDate(historyDate)?.IsManual ?? false
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                "{Operation} could not read a price for ticker {Ticker}: {ErrorType}",
                "ReadPrice",
                LogValue.SingleLine(request.Ticker),
                ex.GetType().Name);
            return Failed(PriceReadFailure.Describe(ex));
        }
    }

    private PriceCheckQuoteDTO Failed(string reason) => new() { ReadAt = _timeProvider.GetUtcNow(), FailureReason = reason };

    private void Record(CheckedPriceDTO price, SaveCheckedPricesResultDTO result)
    {
        var asset = _repository.GetAsset(price.BrokerName, price.PortfolioName, price.AssetName);
        if (asset is null)
        {
            result.Failures.Add(FailureFor(price, AssetNotFoundMessage));
            return;
        }

        try
        {
            SetPrice(asset, price);
            result.SavedCount++;
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning("{Operation} refused one price: {ErrorType}", "SavePrices", ex.GetType().Name);
            result.Failures.Add(FailureFor(price, ex.Message));
        }
    }

    private void SetPrice(Asset asset, CheckedPriceDTO price)
    {
        var today = _timeProvider.GetLocalToday();
        var now = _timeProvider.GetUtcNow();
        if (price.Source is { } source)
        {
            EnsureCanBeReadFrom(source, asset);
            asset.SetPrice(price.HistoryDate ?? today, price.Price, source, currency: string.Empty, price.SourceReference, price.ReadAt ?? now, today);
            return;
        }

        asset.ValuationRules.ValidateManualEntry(price.Price, note: null);
        asset.SetPrice(today, price.Price, asset.ValuationRules.ManualEntrySource, currency: string.Empty, sourceReference: null, now, today);
    }

    private static void EnsureCanBeReadFrom(PriceSource source, Asset asset)
    {
        if (!asset.ValuationRules.FetchesAutomatically)
        {
            throw new ArgumentException(EnteredByHandMessage);
        }

        if (source is PriceSource.Unknown or PriceSource.Manual or PriceSource.ProviderValuation)
        {
            throw new ArgumentException(NotAReadSourceMessage);
        }
    }

    private static CheckedPriceFailureDTO FailureFor(CheckedPriceDTO price, string reason) =>
        new()
        {
            BrokerName = price.BrokerName,
            PortfolioName = price.PortfolioName,
            AssetName = price.AssetName,
            Reason = reason
        };

    private T CompleteSuccessfully<T>(ITelemetrySpan span, string operationName, T result)
    {
        span.MarkSuccess();
        _logger.LogInformation("{Operation} completed", operationName);
        return result;
    }

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("Investment", nameof(PriceCheckService), operationName, EntityType);
    }
}
