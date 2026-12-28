using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Exceptions;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Models;
using Financial.CashFlow.Application.Validation;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Validation;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

public sealed class AssetLineService : IAssetLineService
{
    private const string EntityType = "AssetLine";

    private readonly ICashFlowRepository _repository;
    private readonly IBrokerHoldingsReader _brokerHoldingsReader;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<AssetLineService> _logger;

    public AssetLineService(
        ICashFlowRepository repository, IBrokerHoldingsReader brokerHoldingsReader, ITelemetryTracer tracer, ILogger<AssetLineService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _brokerHoldingsReader = brokerHoldingsReader ?? throw new ArgumentNullException(nameof(brokerHoldingsReader));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public IReadOnlyList<AssetLineDTO> GetAssetLines()
    {
        using var span = StartSpan("GetAssetLines");
        try
        {
            var result = AssetLineOrder.Of(_repository.GetAssetLines()).Select(ToDto).ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetAssetLines");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public IReadOnlyList<AssetLineBrokerDTO> GetBrokers()
    {
        using var span = StartSpan("GetBrokers");
        try
        {
            var result = _brokerHoldingsReader.GetBrokers().Select(ToDto).ToList();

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

    public async Task<AssetLineDTO> CreateAssetLineAsync(AssetLineCreateDTO request)
    {
        using var span = StartSpan("CreateAssetLine");
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var section = ParseSection(request.Section);
            var currency = ParseCurrency(request.Currency);

            AssetLine? line = null;
            await _repository.ApplyAndSaveAsync(() =>
            {
                line = AssetLine.Create(
                    request.Name,
                    section,
                    currency,
                    request.Note,
                    request.IsActive,
                    SourceAccountOf(request.SourceAccountId),
                    SourceBrokerOf(request.SourceBroker, currency, current: null));
                EnsureNameIsUniqueInSection(line.Name, line.Section, excludingId: null);
                _repository.AddAssetLine(line);
                return true;
            }).ConfigureAwait(false);

            span.SetAttribute(TelemetryAttributeKeys.EntityId, line!.Id.ToString());
            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "CreateAssetLine");
            return ToDto(line);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<AssetLineDTO> UpdateAssetLineAsync(Guid id, AssetLineUpdateDTO request)
    {
        using var span = StartSpan("UpdateAssetLine");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var section = ParseSection(request.Section);
            var currency = ParseCurrency(request.Currency);

            AssetLine? line = null;
            await _repository.ApplyAndSaveAsync(() =>
            {
                line = FindLineOrThrow(id);
                EnsureNameIsUniqueInSection(request.Name, section, excludingId: id);
                _repository.UpdateAssetLine(
                    id,
                    request.Name,
                    section,
                    currency,
                    request.Note,
                    request.IsActive,
                    SourceAccountOf(request.SourceAccountId),
                    SourceBrokerOf(request.SourceBroker, currency, line));
                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "UpdateAssetLine");
            return ToDto(line!);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task MoveAssetLineAsync(Guid id, AssetLineMoveDTO request)
    {
        using var span = StartSpan("MoveAssetLine");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var direction = ParseDefinedName<MoveDirection>(request.Direction, "Direction");

            await _repository.ApplyAndSaveAsync(() =>
            {
                _ = FindLineOrThrow(id);
                return _repository.MoveAssetLine(id, direction);
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "MoveAssetLine");
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task DeleteAssetLineAsync(Guid id)
    {
        using var span = StartSpan("DeleteAssetLine");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            await _repository.ApplyAndSaveAsync(() =>
            {
                _ = FindLineOrThrow(id);
                if (HasValues(id))
                {
                    throw new EntityInUseException("This line has values in saved records. Deactivate it instead.");
                }

                _repository.DeleteAssetLine(id);
                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "DeleteAssetLine");
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private bool HasValues(Guid id) => AssetRecordLines.HasValue(_repository.GetAssetRecords(), id);

    private Account? SourceAccountOf(Guid? id) => CashFlowReferenceResolver.ResolveSourceAccount(_repository.GetAccounts(), id);

    private BrokerPortfolios? SourceBrokerOf(AssetLineSourceBrokerDTO? request, Currency currency, AssetLine? current) =>
        request is null ? null : SourceBrokerResolver.Resolve(_brokerHoldingsReader.GetBrokers(), request, currency, current);

    private AssetLine FindLineOrThrow(Guid id) =>
        _repository.GetAssetLines().FirstOrThrow(line => line.Id == id, "Asset line", id);

    private void EnsureNameIsUniqueInSection(string? name, AssetSection section, Guid? excludingId) =>
        _repository.GetAssetLines()
            .Where(line => line.Section == section)
            .EnsureNameIsUnique(
                name?.Trim() ?? string.Empty, excludingId, line => line.Name, line => line.Id, "An asset line", AssetSections.DisplayName(section));

    private static AssetSection ParseSection(string section) => ParseDefinedName<AssetSection>(section, "Section");

    private static Currency ParseCurrency(string currency) => ParseDefinedName<Currency>(currency, "Currency");

    private static TEnum ParseDefinedName<TEnum>(string value, string fieldName)
        where TEnum : struct, Enum =>
        EnumParser.TryParseDefinedName<TEnum>(value, out var parsed)
            ? parsed
            : throw new ArgumentException($"{fieldName} '{value}' is not recognized.");

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("CashFlow", nameof(AssetLineService), operationName, EntityType);
    }

    private AssetLineDTO ToDto(AssetLine line) => new()
    {
        Id = line.Id,
        Name = line.Name,
        Section = line.Section.ToString(),
        Currency = line.Currency.ToString(),
        Note = line.Note,
        IsActive = line.IsActive,
        SourceAccountId = line.SourceAccount?.Id,
        SourceBroker = line.SourceBroker is { } broker ? new AssetLineSourceBrokerDTO { Name = broker.Name, Portfolios = broker.Portfolios } : null,
        HasValues = HasValues(line.Id)
    };

    private static AssetLineBrokerDTO ToDto(InvestmentBroker broker) => new()
    {
        Name = broker.Name,
        Currency = broker.Currency.ToString(),
        Portfolios = broker.Portfolios
            .Select(portfolio => new AssetLineBrokerPortfolioDTO { Name = portfolio.Name, IsHistoric = portfolio.IsHistoric })
            .ToList()
    };
}
