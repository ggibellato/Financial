using System.Diagnostics.Metrics;
using Financial.CashFlow.Application.Interfaces;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Sync;
using Financial.TestUtilities;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Financial.Api.Tests;

[Trait("Category", "Integration")]
public class UnsavedChangesMetricTests
{
    [Fact]
    public async Task UnsavedChangesAge_ReportsSecondsSinceTheOldestUnsavedChange_PerDocument()
    {
        var repository = new SyncStatusCashFlowRepositoryStub
        {
            StatusToReturn = new SyncStatus(
                SyncState.Failed, "TimeoutException", null, TestClock.Default.UtcDateTime.AddSeconds(-90))
        };
        await using var factory = new ApiTestFactory().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ICashFlowRepository>();
                services.AddSingleton<ICashFlowRepository>(repository);
            }));

        var ages = ReadUnsavedChangesAges(factory.Services);

        ages.Should().BeEquivalentTo(new Dictionary<string, double>
        {
            ["cashflow"] = 90,
            ["investment"] = 0,
            ["fx-rates"] = 0
        });
    }

    private static Dictionary<string, double> ReadUnsavedChangesAges(IServiceProvider services)
    {
        var meterFactory = services.GetRequiredService<IMeterFactory>();
        var ages = new Dictionary<string, double>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == TelemetryMeterNames.Financial &&
                ReferenceEquals(instrument.Meter.Scope, meterFactory) &&
                instrument.Name == "financial.storage.unsaved_changes.age")
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<double>((_, age, labels, _) => ages.Add((string)labels[0].Value!, age));
        listener.Start();

        listener.RecordObservableInstruments();

        return ages;
    }
}
