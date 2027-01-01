using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Exceptions;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Validation;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Observability;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

public sealed class AssetRecordService : IAssetRecordService
{
    private const string EntityType = "AssetRecord";

    private readonly ICashFlowRepository _repository;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<AssetRecordService> _logger;

    public AssetRecordService(ICashFlowRepository repository, ITelemetryTracer tracer, ILogger<AssetRecordService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public IReadOnlyList<AssetRecordSummaryDTO> GetAssetRecords()
    {
        using var span = StartSpan("GetAssetRecords");
        try
        {
            var result = _repository.GetAssetRecords()
                .OrderByDescending(record => record.Date)
                .Select(record => new AssetRecordSummaryDTO { Id = record.Id, Date = record.Date })
                .ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetAssetRecords");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public AssetRecordDTO GetNewAssetRecord()
    {
        using var span = StartSpan("GetNewAssetRecord");
        try
        {
            var result = ToDto(null, AssetRecordLines.StartingValues(_repository.GetAssetRecords()));

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetNewAssetRecord");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public AssetRecordDTO GetAssetRecord(Guid id)
    {
        using var span = StartSpan("GetAssetRecord");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            var result = ToDto(FindRecordOrThrow(id));

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetAssetRecord");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<AssetRecordDTO> CreateAssetRecordAsync(AssetRecordSaveDTO request)
    {
        using var span = StartSpan("CreateAssetRecord");
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            AssetRecord? record = null;
            await _repository.ApplyAndSaveAsync(() =>
            {
                EnsureDateIsFree(request.Date, excludingId: null);
                record = AssetRecord.Create(request.Date, ResolveValues(request.Values));
                _repository.AddAssetRecord(record);
                return true;
            }).ConfigureAwait(false);

            span.SetAttribute(TelemetryAttributeKeys.EntityId, record!.Id.ToString());
            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "CreateAssetRecord");
            return ToDto(record);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<AssetRecordDTO> UpdateAssetRecordAsync(Guid id, AssetRecordSaveDTO request)
    {
        using var span = StartSpan("UpdateAssetRecord");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            AssetRecord? record = null;
            await _repository.ApplyAndSaveAsync(() =>
            {
                record = FindRecordOrThrow(id);
                EnsureDateIsFree(request.Date, excludingId: id);
                record.Update(request.Date, ResolveValues(request.Values));
                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "UpdateAssetRecord");
            return ToDto(record);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task DeleteAssetRecordAsync(Guid id)
    {
        using var span = StartSpan("DeleteAssetRecord");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            await _repository.ApplyAndSaveAsync(() =>
            {
                _ = FindRecordOrThrow(id);
                _repository.DeleteAssetRecord(id);
                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "DeleteAssetRecord");
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private AssetRecord FindRecordOrThrow(Guid id) =>
        _repository.GetAssetRecords().FirstOrThrow(record => record.Id == id, "Asset record", id);

    private void EnsureDateIsFree(DateOnly date, Guid? excludingId)
    {
        if (_repository.GetAssetRecords().Any(record => record.Date == date && record.Id != excludingId))
        {
            throw new DuplicateRecordDateException(date);
        }
    }

    private List<AssetValue> ResolveValues(IReadOnlyList<AssetRecordValueDTO> values)
    {
        var lines = _repository.GetAssetLines().ToList();
        return values
            .Select(value => AssetValue.Create(CashFlowReferenceResolver.ResolveAssetLine(lines, value.AssetLineId), value.Value))
            .ToList();
    }

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("CashFlow", nameof(AssetRecordService), operationName, EntityType);
    }

    private AssetRecordDTO ToDto(AssetRecord record) => ToDto(record, record.Values);

    private AssetRecordDTO ToDto(AssetRecord? record, IReadOnlyList<AssetValue> values) => new()
    {
        Id = record?.Id,
        Date = record?.Date,
        Lines = AssetRecordLines.Of(_repository.GetAssetLines(), record is null ? [] : [record])
            .Select(line => ToLineDto(line, values.FirstOrDefault(value => value.Line.Id == line.Id)?.Value))
            .ToList(),
        Totals = AssetSectionTotals.Of(values).Select(ToTotalDto).ToList()
    };

    private static AssetRecordLineDTO ToLineDto(AssetLine line, decimal? value) => new()
    {
        AssetLineId = line.Id,
        Name = line.Name,
        Section = line.Section.ToString(),
        Currency = line.Currency.ToString(),
        Note = line.Note,
        IsActive = line.IsActive,
        Value = value
    };

    private static AssetSectionTotalDTO ToTotalDto(AssetSectionTotal total) => new()
    {
        Section = total.Section.ToString(),
        Currency = total.Currency.ToString(),
        Total = total.Total
    };
}
