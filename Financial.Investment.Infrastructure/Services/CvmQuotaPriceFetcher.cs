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

public sealed class CvmQuotaPriceFetcher : IAssetPriceFetcher
{
    private const string Operation = "ReadCvmMonthFile";

    private readonly CvmMonthFileStore _store;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CvmQuotaPriceFetcher> _logger;
    private readonly ConcurrentDictionary<ParsedKey, CvmMonthQuotes> _parsed = new();
    private readonly ConcurrentDictionary<(string FileName, DateTime Version), bool> _unrecognisedFiles = new();

    public CvmQuotaPriceFetcher(CvmMonthFileStore store, TimeProvider timeProvider, ILogger<CvmQuotaPriceFetcher> logger)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public bool Supports(AssetPriceRequestDTO request) => request.CvmFundCnpj is not null;

    public AssetValueSnapshot GetSnapshot(AssetPriceRequestDTO request)
    {
        var cnpj = request.CvmFundCnpj ?? throw new ArgumentException("The request has no CVM fund CNPJ.", nameof(request));
        var today = _timeProvider.GetLocalToday();

        var current = LatestInMonth(today, cnpj, today);
        var quote = current.Result?.Quote;
        if (quote is null)
        {
            var previous = LatestInMonth(today.AddMonths(-1), cnpj, today);
            quote = previous.Result?.Quote ?? throw NoQuote(current, previous);
        }

        return new AssetValueSnapshot(
            request.Ticker,
            request.Name ?? request.Ticker,
            quote.QuotaValue,
            _timeProvider.GetUtcNow(),
            PriceSource.Cvm,
            quote.CompetenceDate,
            string.Create(CultureInfo.InvariantCulture, $"CNPJ {CnpjRules.Format(cnpj)} · competence {quote.CompetenceDate:dd/MM/yyyy}"));
    }

    private MonthAnswer LatestInMonth(DateOnly month, string cnpj, DateOnly today)
    {
        try
        {
            var file = _store.GetAsync(month.Year, month.Month).GetAwaiter().GetResult();
            if (!file.IsPublished)
            {
                return new MonthAnswer(new CvmQuoteResult(CvmQuoteOutcome.NotFound), null);
            }

            return new MonthAnswer(CvmDailyReport.LatestOnOrBefore(QuotesIn(file, cnpj), today), null);
        }
        catch (CvmReportException ex)
        {
            return new MonthAnswer(null, ex);
        }
    }

    private CvmMonthQuotes QuotesIn(CvmMonthFile file, string cnpj)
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
