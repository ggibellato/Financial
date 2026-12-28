using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Rules;
using Financial.Shared.Abstractions.Observability;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

public sealed class AssetRecordComparisonService : IAssetRecordComparisonService
{
    private const string EntityType = "AnnualSummary";

    private readonly ICashFlowRepository _repository;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<AssetRecordComparisonService> _logger;

    public AssetRecordComparisonService(ICashFlowRepository repository, ITelemetryTracer tracer, ILogger<AssetRecordComparisonService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public AssetRecordComparisonDTO GetAssetRecordComparisonUpToYear(int year)
    {
        using var span = StartSpan("GetAssetRecordComparisonUpToYear");
        try
        {
            var allRecords = _repository.GetAssetRecords().ToList();
            var records = allRecords
                .Where(record => record.Date.Year <= year)
                .OrderByDescending(record => record.Date)
                .ToList();

            var result = new AssetRecordComparisonDTO
            {
                Records = records.Select(record => new AssetRecordSummaryDTO { Id = record.Id, Date = record.Date }).ToList(),
                Lines = AssetRecordLines.Of(_repository.GetAssetLines(), records).Select(line => ToLineDto(line, records)).ToList(),
                Totals = ToTotalDtos(records),
                HasLaterRecords = records.Count < allRecords.Count
            };

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetAssetRecordComparisonUpToYear");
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
        return _tracer.StartServiceSpan("CashFlow", nameof(AssetRecordComparisonService), operationName, EntityType);
    }

    private static AssetComparisonLineDTO ToLineDto(AssetLine line, IEnumerable<AssetRecord> records) => new()
    {
        AssetLineId = line.Id,
        Name = line.Name,
        Section = line.Section.ToString(),
        Currency = line.Currency.ToString(),
        Note = line.Note,
        IsActive = line.IsActive,
        Figures = ToFigureDtos(records.Select(record => record.ValueOf(line.Id)))
    };

    private static List<AssetComparisonTotalDTO> ToTotalDtos(IEnumerable<AssetRecord> records) =>
        records
            .SelectMany(record => AssetSectionTotals.Of(record.Values))
            .GroupBy(total => (total.Section, total.Currency), total => total.Total)
            .Select(totals => new AssetComparisonTotalDTO
            {
                Section = totals.Key.Section.ToString(),
                Currency = totals.Key.Currency.ToString(),
                Figures = ToFigureDtos(totals)
            })
            .ToList();

    private static List<AssetFigureDTO> ToFigureDtos(IEnumerable<decimal?> amountsNewestFirst) =>
        AssetFigures.Of(amountsNewestFirst.ToList())
            .Select(figure => new AssetFigureDTO { Amount = figure.Amount, ChangePercent = figure.ChangePercent })
            .ToList();
}
