using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Exceptions;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Application.Validation;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Time;
using Microsoft.Extensions.Logging;

namespace Financial.Investment.Application.Services;

public sealed class AssetPriceLookupService : IAssetPriceLookupService
{
    private const string EntityType = "AssetPrice";

    private readonly IInvestmentRepository _repository;
    private readonly INavigationService _navigationService;
    private readonly IAssetPriceService _assetPriceService;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<AssetPriceLookupService> _logger;

    public AssetPriceLookupService(
        IInvestmentRepository repository,
        INavigationService navigationService,
        IAssetPriceService assetPriceService,
        TimeProvider timeProvider, ITelemetryTracer tracer, ILogger<AssetPriceLookupService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _navigationService = navigationService ?? throw new ArgumentNullException(nameof(navigationService));
        _assetPriceService = assetPriceService ?? throw new ArgumentNullException(nameof(assetPriceService));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<AssetPriceDTO> GetCurrentPriceAsync(AssetPriceRequestDTO request)
    {
        using var span = StartSpan("GetCurrentPrice");
        try
        {
            var asset = ResolveAsset(request);
            if (asset is null)
            {
                WarnWhenAssetContextWasSuppliedButUnresolved(request);
                return CompleteSuccessfully(span, _assetPriceService.GetCurrentPrice(request));
            }

            var describedRequest = DescribeWith(asset, request);

            // A ProviderValue/Manual holding's worth only ever changes when the investor records
            // one - never from a fetch, at any date, not just "today" (FR-007). Its most recently
            // recorded snapshot is authoritative regardless of age.
            if (!asset.ValuationRules.FetchesAutomatically)
            {
                var recorded = asset.GetMostRecentPrice();
                return CompleteSuccessfully(span, recorded is null ? UnavailablePriceFor(describedRequest) : BuildPriceFrom(asset, recorded, describedRequest));
            }

            // A manual price for today is authoritative: the rest of the app refuses to edit or
            // delete an automatic entry and tells the user to add a manual one to override, so a
            // scrape must not overwrite it. No fetch is made at all, since its result would be
            // discarded. Removing the manual entry restores automatic pricing.
            var manualPriceForToday = FindManualPriceForToday(asset);
            if (manualPriceForToday is not null)
            {
                return CompleteSuccessfully(span, BuildPriceFrom(asset, manualPriceForToday, describedRequest));
            }

            var (price, wasFetchedLive) = FetchWithPriceHistoryFallback(asset, describedRequest);
            if (!wasFetchedLive)
            {
                return CompleteSuccessfully(span, price);
            }

            // Recording sits outside the fetch's exception handling on purpose. When it was
            // inside, a persistence failure fell into the fallback branch, which found the entry
            // that SetPrice had just added in memory, and so returned a successful response for a
            // write that never happened.
            var persistenceError = await TryRecordAutomaticPriceAsync(asset, price);
            if (persistenceError is null)
            {
                return CompleteSuccessfully(span, price);
            }

            // The price is still returned so a storage fault does not block the caller from
            // seeing a live value, but the operation is reported as failed rather than claiming
            // a record was made.
            span.MarkFailed(persistenceError);
            price.FetchIssue = PriceLookupIssue.NotSaved;
            price.FetchIssueSource = price.Source;
            return price;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public AssetPriceOnDateDTO GetPriceOnDate(string brokerName, string portfolioName, string assetName, DateOnly date)
    {
        using var span = StartSpan("GetPriceOnDate");
        try
        {
            if (date > _timeProvider.GetLocalToday())
            {
                throw new ArgumentException("Date can't be in the future.", nameof(date));
            }

            var request = DatedLookupRequest(brokerName, portfolioName, assetName);
            var quote = _assetPriceService.GetPriceOnDate(request, date);
            return CompleteSuccessfully(span, new AssetPriceOnDateDTO { Date = quote.Quote?.Date, Price = quote.Quote?.Price, Issue = quote.Issue }, "GetPriceOnDate");
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public AssetPriceSeriesDTO GetPriceSeries(string brokerName, string portfolioName, string assetName, IReadOnlyCollection<DateOnly> monthStarts)
    {
        using var span = StartSpan("GetPriceSeries");
        try
        {
            var today = _timeProvider.GetLocalToday();
            var currentMonth = new DateOnly(today.Year, today.Month, 1);
            var months = monthStarts.Select(month => new DateOnly(month.Year, month.Month, 1)).Distinct().ToList();
            if (months.Count == 0)
            {
                throw new ArgumentException("Ask for at least one month.", nameof(monthStarts));
            }

            if (months.Any(month => month > currentMonth))
            {
                throw new ArgumentException("Months can't be in the future.", nameof(monthStarts));
            }

            var request = DatedLookupRequest(brokerName, portfolioName, assetName);
            try
            {
                return CompleteSuccessfully(span, _assetPriceService.GetPriceSeries(request, months), "GetPriceSeries");
            }
            catch (PriceSourceUnavailableException ex)
            {
                _logger.LogWarning("{Operation} could not reach the price source: {ExceptionType}", "GetPriceSeries", ex.GetType().Name);
                return CompleteSuccessfully(span, new AssetPriceSeriesDTO { Issue = ex.Issue }, "GetPriceSeries");
            }
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private AssetPriceRequestDTO DatedLookupRequest(string brokerName, string portfolioName, string assetName)
    {
        var asset = _repository.GetAsset(brokerName, portfolioName, assetName)
            ?? throw new KeyNotFoundException("Asset not found.");
        return DescribeWith(asset, new AssetPriceRequestDTO
        {
            Exchange = asset.Exchange,
            Ticker = asset.Ticker,
            BrokerName = brokerName,
            PortfolioName = portfolioName,
            AssetName = assetName
        });
    }

    private T CompleteSuccessfully<T>(ITelemetrySpan span, T result, string operation = "GetCurrentPrice")
    {
        span.MarkSuccess();
        _logger.LogInformation("{Operation} completed", operation);
        return result;
    }

    /// <summary>
    /// Once the asset is resolved, its own class and name are authoritative. The caller's values
    /// are a copy that drifts: the portfolio grid sends the stored class while the asset page
    /// sends a label from a front-end table, so the same asset could be priced two different ways
    /// depending on which screen asked.
    /// </summary>
    private static AssetPriceRequestDTO DescribeWith(Asset asset, AssetPriceRequestDTO request) =>
        new()
        {
            Exchange = request.Exchange,
            Ticker = request.Ticker,
            AssetClass = asset.Class,
            ValuationMethod = asset.ValuationMethod,
            CvmFundCnpj = asset.IsPricedFromCvm ? asset.Cnpj : null,
            BrokerName = request.BrokerName,
            Name = string.IsNullOrWhiteSpace(request.Name) ? asset.Name : request.Name,
            PortfolioName = request.PortfolioName,
            AssetName = request.AssetName
        };

    private (AssetPriceDTO Price, bool WasFetchedLive) FetchWithPriceHistoryFallback(
        Asset asset,
        AssetPriceRequestDTO request)
    {
        try
        {
            var livePrice = _assetPriceService.GetCurrentPrice(request);
            livePrice.IsManual = false;
            if (livePrice.AsOfDate is { } effectiveDate)
            {
                livePrice.MarketStatus = asset.ValuationRules.StatusOn(effectiveDate, _timeProvider.GetLocalToday());
            }

            return (livePrice, true);
        }
        catch (Exception ex)
        {
            // The most recent stored price, not only today's: the first live fetch of the day for
            // an asset with no entry yet used to have nothing to fall back to, surfacing a scrape
            // failure as a hard error even though yesterday's price is a better answer than none.
            var fallback = asset.GetMostRecentPrice();
            if (fallback is null)
            {
                // Nothing was ever fetched or recorded for this holding - a graceful Unavailable
                // status, not an error, since the caller asked a perfectly valid question and this
                // is a perfectly valid (if unhelpful) answer.
                _logger.LogWarning(
                    "{Operation} found no price to report after {ErrorType}",
                    "GetCurrentPrice",
                    ex.GetType().Name);
                return (WithFetchIssue(UnavailablePriceFor(request), ex), false);
            }

            // Only this branch swallows the failure, so only this branch logs. Without it a
            // failed scrape leaves no trace at all, and the portfolio grid fetches a whole
            // page of prices at once. The exception type only: a provider's message can carry
            // the ticker and the price it was quoting.
            _logger.LogWarning(
                "{Operation} fell back to a stored price after {ErrorType}",
                "GetCurrentPrice",
                ex.GetType().Name);

            return (WithFetchIssue(BuildPriceFrom(asset, fallback, request), ex), false);
        }
    }

    private static AssetPriceDTO WithFetchIssue(AssetPriceDTO price, Exception fetchFailure)
    {
        if (fetchFailure is PriceSourceUnavailableException unavailable)
        {
            price.FetchIssue = unavailable.Issue;
            price.FetchIssueSource = unavailable.PriceSource;
        }

        return price;
    }

    /// <summary>
    /// Returns the exception that prevented the price being recorded, or null when it was
    /// recorded. A persistence failure is reported rather than thrown, so the caller still
    /// receives the price it asked for.
    /// </summary>
    private async Task<Exception?> TryRecordAutomaticPriceAsync(
        Asset asset,
        AssetPriceDTO price)
    {
        try
        {
            await RecordAutomaticPriceIfNeededAsync(asset, price);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                "{Operation} could not record the automatic price after {ErrorType}",
                "GetCurrentPrice",
                ex.GetType().Name);
            return ex;
        }
    }

    /// <summary>
    /// A blank broker, portfolio, or asset name is a deliberate lookup-only request. All three
    /// supplied but matching nothing is a misrouted request that would otherwise return a price
    /// and record nothing, with no trace of why.
    /// </summary>
    private void WarnWhenAssetContextWasSuppliedButUnresolved(AssetPriceRequestDTO request)
    {
        if (AssetContextValidator.IsInvalid(request.BrokerName, request.PortfolioName, request.AssetName))
        {
            return;
        }

        _logger.LogWarning(
            "{Operation} returned a price without recording it: no asset matches the request",
            "GetCurrentPrice");
    }

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("Investment", nameof(AssetPriceLookupService), operationName, EntityType);
    }

    private Asset? ResolveAsset(AssetPriceRequestDTO request)
    {
        if (AssetContextValidator.IsInvalid(request.BrokerName, request.PortfolioName, request.AssetName))
        {
            return null;
        }

        return _repository.GetAsset(request.BrokerName, request.PortfolioName, request.AssetName);
    }

    private AssetPriceSnapshot? FindManualPriceForToday(Asset asset)
    {
        var entry = asset.GetPriceForDate(_timeProvider.GetLocalToday());
        return entry?.IsManual == true ? entry : null;
    }

    /// <summary>
    /// A stored entry carries a date but no time of day, so it is reported through AsOfDate and
    /// AsOf stays null. Previously neither was set, and the caller had nothing to show under
    /// "As of" for a price it had read from history.
    /// </summary>
    private AssetPriceDTO BuildPriceFrom(Asset asset, AssetPriceSnapshot snapshot, AssetPriceRequestDTO request) =>
        new()
        {
            Exchange = request.Exchange,
            Ticker = request.Ticker,
            Name = request.Name ?? string.Empty,
            Price = snapshot.Price,
            AsOf = null,
            AsOfDate = snapshot.Date,
            IsManual = snapshot.IsManual,
            Source = snapshot.Source,
            MarketStatus = asset.ValuationRules.StatusOn(snapshot.Date, _timeProvider.GetLocalToday())
        };

    /// <summary>
    /// Nothing was ever fetched or recorded for this holding - <see cref="AssetPriceDTO.Price"/>
    /// carries no meaningful value here; callers MUST check <see cref="AssetPriceDTO.MarketStatus"/>
    /// rather than trusting it as a real zero.
    /// </summary>
    private static AssetPriceDTO UnavailablePriceFor(AssetPriceRequestDTO request) =>
        new()
        {
            Exchange = request.Exchange,
            Ticker = request.Ticker,
            Name = request.Name ?? string.Empty,
            Price = 0m,
            AsOf = null,
            AsOfDate = null,
            IsManual = false,
            Source = PriceSource.Unknown,
            MarketStatus = MarketStatus.Unavailable
        };

    /// <summary>
    /// The check and the write are one step. The portfolio grid fetches every row at once, so two
    /// requests for the same asset could both find no entry for today and both record one.
    /// <para>
    /// A failed save is rolled back out of memory before the failure is reported. The graph is
    /// serialized from memory, so an entry left behind by a save that never landed reads back as a
    /// recorded one: the caller is told the price was not recorded while the value sits in history
    /// claiming otherwise.
    /// </para>
    /// </summary>
    private async Task RecordAutomaticPriceIfNeededAsync(Asset asset, AssetPriceDTO livePrice)
    {
        var today = _timeProvider.GetLocalToday();
        var date = livePrice.AsOfDate ?? today;

        await _repository.ApplyAndSaveAsync(() =>
        {
            var existing = asset.GetPriceForDate(date);

            // A manual entry is never overwritten. GetCurrentPriceAsync returns before reaching this
            // point when one exists, so this is the second line of defence rather than the first.
            // Source is compared too: an entry recorded before this provenance fix shipped would
            // otherwise sit at Unknown indefinitely whenever today's price hasn't moved since.
            var needsWrite = existing is null || (!existing.IsManual && (existing.Price != livePrice.Price || existing.Source != livePrice.Source));
            if (!needsWrite)
            {
                return false;
            }

            // The named provider that actually answered (research.md #2) - not the generic
            // "automatic" the simple SetPrice(date, price, isManual) overload would stamp.
            asset.SetPrice(date, livePrice.Price, livePrice.Source, currency: string.Empty, livePrice.SourceReference, _timeProvider.GetUtcNow(), today);
            return true;
        }).ConfigureAwait(false);
    }
}
