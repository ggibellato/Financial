using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Time;
using Microsoft.Extensions.Logging;

namespace Financial.Investment.Application.Services;

public sealed class BalanceHoldingMigrationService : IBalanceHoldingMigrationService
{
    private const string OperationName = "MigrateHoldings";
    private const string EntityType = "Asset";
    private const decimal Tolerance = 0.01m;

    private readonly IInvestmentRepository _repository;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<BalanceHoldingMigrationService> _logger;

    public BalanceHoldingMigrationService(
        IInvestmentRepository repository, TimeProvider timeProvider, ITelemetryTracer tracer, ILogger<BalanceHoldingMigrationService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<BalanceHoldingMigrationReportDTO> MigrateAsync(BalanceHoldingMigrationRequest request)
    {
        _logger.LogInformation("{Operation} started", OperationName);
        using var span = _tracer.StartServiceSpan("Investment", nameof(BalanceHoldingMigrationService), OperationName, EntityType);
        try
        {
            var context = new MigrationContext(request.QuantityBasis, _timeProvider.GetLocalToday(), _timeProvider.LocalTimeZone);
            var results = request.Holdings.DistinctBy(holding => holding.Display).Select(holding => Inspect(holding, context)).ToList();
            var report = ReasonNotToWrite(results, request.QuantityBasis) is { } reason
                ? new BalanceHoldingMigrationReportDTO(results, MigrationOutcome.NotWritten, reason)
                : await ConvertAsync(results, request.Write, context).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", OperationName);
            return report;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private async Task<BalanceHoldingMigrationReportDTO> ConvertAsync(IReadOnlyList<HoldingMigrationResultDTO> inspected, bool write, MigrationContext context)
    {
        var results = inspected;
        var verificationFailed = false;
        try
        {
            await _repository.ApplyAndSaveAsync(() =>
            {
                results = inspected.Select(result => result.Status == HoldingMigrationStatus.ReadyToConvert ? Converted(result, context) : result).ToList();
                verificationFailed = results.Any(result => result.Status == HoldingMigrationStatus.VerificationFailed);
                if (!write || verificationFailed)
                {
                    throw new MigrationAbortedException();
                }

                return true;
            }).ConfigureAwait(false);
        }
        catch (MigrationAbortedException ex)
        {
            if (verificationFailed)
            {
                _logger.LogWarning("{Operation} not written {ErrorType}", OperationName, ex.GetType().Name);
                return new BalanceHoldingMigrationReportDTO(results, MigrationOutcome.NotWritten, MigrationNotWrittenReason.VerificationFailed);
            }

            _logger.LogInformation("{Operation} dry run", OperationName);
            return new BalanceHoldingMigrationReportDTO(results, MigrationOutcome.DryRun, null);
        }

        var written = results
            .Select(result => result.Status == HoldingMigrationStatus.ReadyToConvert ? result with { Status = HoldingMigrationStatus.Converted } : result)
            .ToList();
        return new BalanceHoldingMigrationReportDTO(written, MigrationOutcome.Written, null);
    }

    private HoldingMigrationResultDTO Inspect(HoldingReference holding, MigrationContext context)
    {
        var asset = _repository.GetAsset(holding.Broker, holding.Portfolio, holding.Asset);
        if (asset is null)
        {
            return Result(holding, HoldingMigrationStatus.NotFound);
        }

        if (asset.IsTrackedByBalance)
        {
            return Result(holding, HoldingMigrationStatus.AlreadyMigrated);
        }

        var plan = BalanceHoldingConversion.Plan(asset, context.Basis, context.Today, context.Zone);
        var buys = asset.Transactions.Where(transaction => transaction.Type == Transaction.TransactionType.Buy).ToList();
        return new HoldingMigrationResultDTO(
            holding,
            plan.Blockers.Any ? HoldingMigrationStatus.Blocked : HoldingMigrationStatus.ReadyToConvert,
            plan.Blockers.Any ? $"Can't migrate '{holding.Asset}': it has {plan.Blockers.Describe()}." : null,
            buys.Count,
            buys.Sum(buy => buy.Quantity * buy.UnitPrice),
            plan.Deposits.Count,
            plan.Deposits.Sum(deposit => deposit.Amount ?? 0m),
            plan.Blockers.Any ? null : FiguresOf(asset, context.Today),
            null,
            plan.Entries.Select(ToDto).ToList());
    }

    private HoldingMigrationResultDTO Converted(HoldingMigrationResultDTO result, MigrationContext context)
    {
        var asset = _repository.GetAsset(result.Holding.Broker, result.Holding.Portfolio, result.Holding.Asset)!;
        asset.ConvertToBalanceTracking(context.Basis, context.Today, context.Zone);
        var after = FiguresOf(asset, context.Today);
        return result with
        {
            After = after,
            Status = Agrees(result.Before!, after) ? HoldingMigrationStatus.ReadyToConvert : HoldingMigrationStatus.VerificationFailed
        };
    }

    private static MigrationNotWrittenReason? ReasonNotToWrite(IReadOnlyList<HoldingMigrationResultDTO> results, MigratedQuantityBasis? basis)
    {
        if (results.Any(result => result.Status is HoldingMigrationStatus.NotFound or HoldingMigrationStatus.Blocked))
        {
            return MigrationNotWrittenReason.HoldingsCannotBeMigrated;
        }

        if (basis is null && results.Any(result => result.Entries.Any(entry => entry.IsFlagged)))
        {
            return MigrationNotWrittenReason.QuantityBasisRequired;
        }

        return results.Any(result => result.Status == HoldingMigrationStatus.ReadyToConvert) ? null : MigrationNotWrittenReason.NothingToConvert;
    }

    private static MigrationFigures FiguresOf(Asset asset, DateOnly today)
    {
        var valuation = HoldingValuationCalculator.Calculate(asset, today);
        return new MigrationFigures(valuation.CostOfUnitsHeld, valuation.MarketValue);
    }

    private static bool Agrees(MigrationFigures before, MigrationFigures after) =>
        Math.Abs(before.Invested - after.Invested) <= Tolerance && Agrees(before.CurrentValue, after.CurrentValue);

    private static bool Agrees(decimal? before, decimal? after) =>
        (before, after) switch
        {
            (null, null) => true,
            ({ } first, { } second) => Math.Abs(first - second) <= Tolerance,
            _ => false
        };

    private static HoldingMigrationResultDTO Result(HoldingReference holding, HoldingMigrationStatus status) =>
        new(holding, status, null, 0, 0m, 0, 0m, null, null, []);

    private static MigratedEntryDTO ToDto(ConvertedBalanceEntry entry) =>
        new(entry.Date, entry.UnitPrice, entry.UnitsOnDate, entry.ValueAtSnapshotDate, entry.RetrievedOn, entry.UnitsOnRetrievedDate,
            entry.ValueAtRetrievedAt, entry.DeductedDeposits, entry.Value);

    private sealed record MigrationContext(MigratedQuantityBasis? Basis, DateOnly Today, TimeZoneInfo Zone);

    private sealed class MigrationAbortedException : Exception;
}
