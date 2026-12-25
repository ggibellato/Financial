using System.Diagnostics.Metrics;
using Financial.CashFlow.Application.Interfaces;
using Financial.Investment.Application.Interfaces;
using Financial.Shared.Abstractions.Currencies.FxRates;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Sync;

namespace Financial.Api.Observability;

public sealed class UnsavedChangesMetricHostedService : IHostedService
{
    private const string MetricName = "financial.storage.unsaved_changes.age";
    private const string DocumentLabel = "document";

    private readonly IMeterFactory _meterFactory;
    private readonly TimeProvider _timeProvider;
    private readonly (string Document, ISyncStatusProvider Storage)[] _storages;

    public UnsavedChangesMetricHostedService(
        IMeterFactory meterFactory,
        TimeProvider timeProvider,
        ICashFlowRepository cashFlowRepository,
        IInvestmentRepository investmentRepository,
        IFxRateStore fxRateStore)
    {
        _meterFactory = meterFactory ?? throw new ArgumentNullException(nameof(meterFactory));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _storages =
        [
            ("cashflow", cashFlowRepository ?? throw new ArgumentNullException(nameof(cashFlowRepository))),
            ("investment", investmentRepository ?? throw new ArgumentNullException(nameof(investmentRepository))),
            ("fx-rates", fxRateStore ?? throw new ArgumentNullException(nameof(fxRateStore)))
        ];
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _meterFactory.Create(TelemetryMeterNames.Financial).CreateObservableGauge(
            MetricName,
            MeasureUnsavedChanges,
            unit: "s",
            description: "Age of the oldest change not yet saved to storage; 0 when everything is saved");

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private IEnumerable<Measurement<double>> MeasureUnsavedChanges() =>
        _storages.Select(entry => new Measurement<double>(
            UnsavedAgeInSeconds(entry.Storage.GetStatus()),
            new KeyValuePair<string, object?>(DocumentLabel, entry.Document)));

    private double UnsavedAgeInSeconds(SyncStatus status) =>
        status.OldestUnsavedChangeUtc is { } oldestChangeUtc
            ? (_timeProvider.GetUtcNow().UtcDateTime - oldestChangeUtc).TotalSeconds
            : 0;
}
