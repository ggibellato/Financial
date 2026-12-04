using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Application.Validation;
using Financial.Investment.Domain.Entities;
using Financial.Shared.Abstractions.Observability;
using Microsoft.Extensions.Logging;
using static Financial.Investment.Application.Validation.RequiredValueValidator;

namespace Financial.Investment.Application.Services;

public sealed class TaxWorkbookService : ITaxWorkbookService
{
    private const string EntityType = "TaxWorkbook";

    private static readonly IReadOnlyDictionary<CalculationStatus, int> StatusRank = new Dictionary<CalculationStatus, int>
    {
        [CalculationStatus.RequiresReview] = 0,
        [CalculationStatus.Incomplete] = 1,
        [CalculationStatus.Final] = 2
    };

    private readonly IInvestmentRepository _repository;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<TaxWorkbookService> _logger;

    public TaxWorkbookService(IInvestmentRepository repository, ITelemetryTracer tracer, ILogger<TaxWorkbookService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public IReadOnlyList<TaxWorkbookOptionDTO> GetWorkbookOptions()
    {
        using var span = StartSpan("GetWorkbookOptions");
        try
        {
            var investments = _repository.GetInvestments();
            var result = AllAssetLocations(investments)
                .SelectMany(location => location.Asset.TaxClassifications)
                .Where(c => c.Status == TaxClassificationStatus.Active)
                .Select(c => (c.Jurisdiction, c.TaxYear))
                .Distinct()
                .OrderBy(pair => pair.Jurisdiction)
                .ThenBy(pair => pair.TaxYear, StringComparer.Ordinal)
                .Select(pair => new TaxWorkbookOptionDTO { Jurisdiction = pair.Jurisdiction, TaxYear = pair.TaxYear })
                .ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetWorkbookOptions");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public TaxWorkbookDTO GetWorkbook(string jurisdiction, string taxYear)
    {
        using var span = StartSpan("GetWorkbook");
        try
        {
            var requiredTaxYear = Required(taxYear, nameof(taxYear));
            if (!EnumParser.TryParseEnum<Jurisdiction>(jurisdiction, out var parsedJurisdiction))
            {
                throw new ArgumentException($"\"{jurisdiction}\" is not a recognized jurisdiction.", nameof(jurisdiction));
            }

            var investments = _repository.GetInvestments();
            var entries = new List<TaxWorkbookEntryDTO>();
            var assets = new List<TaxWorkbookAssetDTO>();

            foreach (var location in AllAssetLocations(investments))
            {
                var assetEntries = location.Asset.TaxClassifications
                    .Where(c => c.Status == TaxClassificationStatus.Active &&
                                c.Jurisdiction == parsedJurisdiction &&
                                c.TaxYear == requiredTaxYear)
                    .Select(c => ToEntryDto(location.Asset, c, investments))
                    .ToList();

                if (assetEntries.Count == 0)
                {
                    continue;
                }

                entries.AddRange(assetEntries);
                assets.Add(ToAssetDto(location, assetEntries));
            }

            var categoryTotals = entries
                .GroupBy(e => e.EventCategory)
                .Select(group => new TaxCategoryTotalDTO
                {
                    EventCategory = group.Key,
                    TotalProceeds = SumOrNull(group, e => e.Proceeds),
                    TotalCostBasis = SumOrNull(group, e => e.CostBasis),
                    TotalGainLoss = SumOrNull(group, e => e.GainLoss),
                    TotalGrossAmount = SumOrNull(group, e => e.GrossAmount),
                    TotalWithheldAmount = SumOrNull(group, e => e.WithheldAmount),
                    TotalNetAmount = SumOrNull(group, e => e.NetAmount)
                })
                .ToList();

            var result = new TaxWorkbookDTO
            {
                Jurisdiction = parsedJurisdiction,
                TaxYear = requiredTaxYear,
                Entries = entries,
                CategoryTotals = categoryTotals,
                Assets = assets
                    .OrderBy(a => a.AssetName, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(a => a.BrokerName, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(a => a.PortfolioName, StringComparer.CurrentCultureIgnoreCase)
                    .ToList(),
                CalculationStatus = entries.Count == 0
                    ? null
                    : entries.Select(e => e.CalculationStatus).MinBy(status => StatusRank[status])
            };

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetWorkbook");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private static TaxWorkbookEntryDTO ToEntryDto(Asset asset, TaxClassification classification, Investments investments)
    {
        var date = classification.SourceType == SourceType.RealisedGain
            ? asset.RealisedGains.FirstOrDefault(r => r.Id == classification.SourceId)?.Date
            : asset.Credits.FirstOrDefault(c => c.Id == classification.SourceId)?.Date;

        var ruleLabel = classification.TaxRuleId is Guid ruleId
            ? investments.FindTaxRule(ruleId)?.Label
            : null;

        return new TaxWorkbookEntryDTO
        {
            Id = classification.Id,
            Date = date ?? default,
            EventCategory = classification.EventCategory,
            Proceeds = classification.Proceeds,
            CostBasis = classification.CostBasis,
            GainLoss = classification.GainLoss,
            GrossAmount = classification.GrossAmount,
            WithheldAmount = classification.WithheldAmount,
            NetAmount = classification.NetAmount,
            CalculationStatus = classification.CalculationStatus,
            EvidenceReference = classification.SourceId,
            TaxRuleLabel = ruleLabel
        };
    }

    private static TaxWorkbookAssetDTO ToAssetDto(AssetLocation location, IReadOnlyList<TaxWorkbookEntryDTO> entries) => new()
    {
        AssetName = location.Asset.Name,
        Ticker = location.Asset.Ticker,
        BrokerName = location.Broker.Name,
        PortfolioName = location.Portfolio.Name,
        Scope = location.Scope,
        TotalProceeds = SumOrNull(entries, e => e.Proceeds),
        TotalCostBasis = SumOrNull(entries, e => e.CostBasis),
        TotalGainLoss = SumOrNull(entries, e => e.GainLoss),
        TotalGrossAmount = SumOrNull(entries, e => e.GrossAmount),
        TotalWithheldAmount = SumOrNull(entries, e => e.WithheldAmount),
        TotalNetAmount = SumOrNull(entries, e => e.NetAmount),
        Entries = entries.OrderBy(e => e.Date).ThenBy(e => e.EventCategory).ToList()
    };

    private static decimal? SumOrNull(IEnumerable<TaxWorkbookEntryDTO> entries, Func<TaxWorkbookEntryDTO, decimal?> selector)
    {
        var values = entries.Select(selector).Where(v => v.HasValue).Select(v => v!.Value).ToList();
        return values.Count == 0 ? null : values.Sum();
    }

    private static IEnumerable<AssetLocation> AllAssetLocations(Investments investments) =>
        from scopedBroker in investments.ActiveBrokers.Select(broker => (broker, Scope: InvestmentScope.Active))
            .Concat(investments.HistoricBrokers.Select(broker => (broker, Scope: InvestmentScope.Historic)))
        from portfolio in scopedBroker.broker.Portfolios
        from asset in portfolio.Assets
        select new AssetLocation(scopedBroker.broker, portfolio, asset, scopedBroker.Scope);

    private sealed record AssetLocation(Broker Broker, Portfolio Portfolio, Asset Asset, InvestmentScope Scope);

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("Investment", nameof(TaxWorkbookService), operationName, EntityType);
    }
}
