using System.Collections.Concurrent;
using System.Globalization;
using Financial.Integrations.WebPageParser;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Exceptions;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.Investment.Domain.ValueObjects;
using Financial.Investment.Infrastructure.Interfaces;
using Financial.Shared.Abstractions.Time;
using Microsoft.Extensions.Logging;

namespace Financial.Investment.Infrastructure.Services;

public sealed class CvmQuotaPriceFetcher : IHistoricalAssetPriceFetcher
{
    private const string Operation = "ReadCvmMonthFile";
    private const int MaxMonthFilesInFlight = 4;
    private const int MaxMonthsPerSeries = 24;

    private readonly CvmFileStore _store;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CvmQuotaPriceFetcher> _logger;
    private readonly ConcurrentDictionary<ParsedKey, CvmMonthQuotes> _parsed = new();
    private readonly ConcurrentDictionary<(string FileName, DateTime Version), bool> _unrecognisedFiles = new();

    public CvmQuotaPriceFetcher(CvmFileStore store, TimeProvider timeProvider, ILogger<CvmQuotaPriceFetcher> logger)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public bool Supports(AssetPriceRequestDTO request) => request.CvmFundCnpj is not null;

    public AssetValueSnapshot GetSnapshot(AssetPriceRequestDTO request)
    {
        var cnpj = CnpjOf(request);
        var today = _timeProvider.GetLocalToday();

        Func<CvmMonthQuotes, CvmQuoteResult> latest = quotes => CvmDailyReport.LatestOnOrBefore(quotes, today);

        var current = AnswerIn(MonthFile(today), cnpj, latest);
        var quote = current.Result?.Quote;
        if (quote is null)
        {
            var previous = AnswerIn(MonthFile(today.AddMonths(-1)), cnpj, latest);
            quote = previous.Result?.Quote ?? throw NoQuote(current, previous);
        }

        return new AssetValueSnapshot(
            request.Ticker,
            request.Name ?? request.Ticker,
            quote.QuotaValue,
            _timeProvider.GetUtcNow(),
            PriceSource.Cvm,
            quote.CompetenceDate,
            SourceReference(cnpj, quote.CompetenceDate));
    }

    public AssetQuoteOnDate GetPriceOnDate(AssetPriceRequestDTO request, DateOnly date)
    {
        var cnpj = CnpjOf(request);
        if (date < CvmDailyReport.FirstAvailableMonth)
        {
            return AssetQuoteOnDate.Missing(PriceLookupIssue.BeforeAvailableHistory);
        }

        var windowStart = date.AddDays(-CvmDailyReport.MaxLookbackDays);
        DateOnly[] months = windowStart.Month != date.Month && windowStart >= CvmDailyReport.FirstAvailableMonth
            ? [date, windowStart]
            : [date];
        var hasSubclassRows = false;
        foreach (var month in months)
        {
            var answer = AnswerIn(MonthFile(month), cnpj, quotes => CvmDailyReport.OnOrNearestBefore(quotes, date));
            if (answer.Failure is not null)
            {
                return AssetQuoteOnDate.Missing(PriceLookupIssue.SourceUnreachable);
            }

            if (answer.Result?.Quote is { } quote)
            {
                return AssetQuoteOnDate.Found(quote.CompetenceDate, quote.QuotaValue, SourceReference(cnpj, quote.CompetenceDate));
            }

            hasSubclassRows |= answer.HasOnlySubclasses;
        }

        return AssetQuoteOnDate.Missing(hasSubclassRows ? PriceLookupIssue.FundHasSubclasses : PriceLookupIssue.NotFound);
    }

    public AssetPriceSeriesDTO GetPriceSeries(AssetPriceRequestDTO request, IReadOnlyCollection<DateOnly> monthStarts)
    {
        var cnpj = CnpjOf(request);
        var months = monthStarts
            .Select(month => new DateOnly(month.Year, month.Month, 1))
            .Where(month => month >= CvmDailyReport.FirstAvailableMonth)
            .Distinct()
            .ToList();
        if (months.Count > MaxMonthsPerSeries)
        {
            throw new ArgumentException($"Ask for at most {MaxMonthsPerSeries} months.", nameof(monthStarts));
        }

        var prices = new List<AssetPricePointDTO>();
        var hasSubclassRows = false;
        foreach (var quotes in ReadMonthsFourAtATime(months, cnpj).OfType<CvmMonthQuotes>())
        {
            prices.AddRange(quotes.Quotes.Values.Select(quote => new AssetPricePointDTO { Date = quote.CompetenceDate, Price = quote.QuotaValue }));
            hasSubclassRows |= quotes.SubclassRowDates.Count > 0;
        }

        return new AssetPriceSeriesDTO
        {
            Prices = prices.OrderBy(point => point.Date).ToList(),
            Issue = prices.Count == 0 && hasSubclassRows ? PriceLookupIssue.FundHasSubclasses : null
        };
    }

    private CvmMonthQuotes?[] ReadMonthsFourAtATime(IEnumerable<DateOnly> months, string cnpj)
    {
        using var gate = new SemaphoreSlim(MaxMonthFilesInFlight);
        var hasFailed = false;
        var reads = months.Select(async month =>
        {
            await gate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (Volatile.Read(ref hasFailed))
                {
                    return null;
                }

                var file = await MonthFile(month).ConfigureAwait(false);
                return file.IsPublished ? QuotesIn(file, cnpj) : (CvmMonthQuotes?)null;
            }
            catch (CvmReportException)
            {
                Volatile.Write(ref hasFailed, true);
                throw;
            }
            finally
            {
                gate.Release();
            }
        }).ToList();

        try
        {
            return Task.WhenAll(reads).GetAwaiter().GetResult();
        }
        catch (CvmReportException ex)
        {
            throw new PriceSourceUnavailableException(PriceSource.Cvm, PriceLookupIssue.SourceUnreachable, ex);
        }
    }

    private static string CnpjOf(AssetPriceRequestDTO request) =>
        request.CvmFundCnpj ?? throw new ArgumentException("The request has no CVM fund CNPJ.", nameof(request));

    private static string SourceReference(string cnpj, DateOnly competence) =>
        string.Create(CultureInfo.InvariantCulture, $"CNPJ {CnpjRules.Format(cnpj)} · competence {competence:dd/MM/yyyy}");

    private Task<CvmCachedFile> MonthFile(DateOnly month) => _store.GetAsync(CvmDailyReport.MonthFile(month.Year, month.Month));

    private MonthAnswer AnswerIn(Task<CvmCachedFile> pendingFile, string cnpj, Func<CvmMonthQuotes, CvmQuoteResult> select)
    {
        try
        {
            var file = pendingFile.GetAwaiter().GetResult();
            if (!file.IsPublished)
            {
                return new MonthAnswer(new CvmQuoteResult(CvmQuoteOutcome.NotFound), null);
            }

            return new MonthAnswer(select(QuotesIn(file, cnpj)), null);
        }
        catch (CvmReportException ex)
        {
            return new MonthAnswer(null, ex);
        }
    }

    private CvmMonthQuotes QuotesIn(CvmCachedFile file, string cnpj)
    {
        var key = new ParsedKey(file.FileName, file.Version, cnpj);
        if (_parsed.TryGetValue(key, out var cached))
        {
            return cached;
        }

        try
        {
            var quotes = CvmDailyReport.ReadQuotes(file.LocalPath!, cnpj);
            foreach (var older in _parsed.Keys.Where(parsed => parsed.FileName == key.FileName && parsed.Cnpj == cnpj))
            {
                _parsed.TryRemove(older, out _);
            }

            return _parsed.GetOrAdd(key, quotes);
        }
        catch (CvmReportException ex) when (ex.Failure == CvmReportFailure.FormatNotRecognised)
        {
            if (_unrecognisedFiles.TryAdd((file.FileName, file.Version), true))
            {
                _logger.LogError("{Operation} could not read {MonthFile}: CVM daily report format not recognised.", Operation, file.FileName);
            }

            throw;
        }
    }

    private static PriceSourceUnavailableException NoQuote(MonthAnswer current, MonthAnswer previous)
    {
        if (current.HasOnlySubclasses || previous.HasOnlySubclasses)
        {
            return new PriceSourceUnavailableException(PriceSource.Cvm, PriceLookupIssue.FundHasSubclasses);
        }

        var failure = current.Failure ?? previous.Failure;
        return failure is not null
            ? new PriceSourceUnavailableException(PriceSource.Cvm, PriceLookupIssue.SourceUnreachable, failure)
            : new PriceSourceUnavailableException(PriceSource.Cvm, PriceLookupIssue.NotFound);
    }

    private sealed record ParsedKey(string FileName, DateTime Version, string Cnpj);

    private sealed record MonthAnswer(CvmQuoteResult? Result, CvmReportException? Failure)
    {
        public bool HasOnlySubclasses => Result?.Outcome == CvmQuoteOutcome.FundHasSubclasses;
    }
}
