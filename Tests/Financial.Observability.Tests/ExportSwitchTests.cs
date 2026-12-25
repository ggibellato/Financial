using System.Diagnostics;
using System.Diagnostics.Metrics;
using Financial.Integrations.Observability;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Financial.Observability.Tests;

[Trait("Category", "Unit")]
public class ExportSwitchTests
{
    private const string MainSwitch = "Observability:Enabled";
    private const string TraceSwitch = "Observability:ExportTraces";
    private const string MetricSwitch = "Observability:ExportMetrics";
    private const string LogSwitch = "Observability:ExportLogs";

    private readonly IConfigurationRoot _configuration;
    private readonly IOptionsMonitor<ObservabilityOptions> _options;

    public ExportSwitchTests()
    {
        _configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [MainSwitch] = "true",
            [TraceSwitch] = "true",
            [MetricSwitch] = "true",
            [LogSwitch] = "true",
            ["Observability:Endpoint"] = "http://localhost:4319"
        }).Build();
        _options = new ServiceCollection()
            .AddObservability(_configuration, "Financial.Tests")
            .BuildServiceProvider()
            .GetRequiredService<IOptionsMonitor<ObservabilityOptions>>();
    }

    [Theory]
    [InlineData(TraceSwitch)]
    [InlineData(MainSwitch)]
    public void WithTracesOff_ANewTraceIsNotExported_EvenWhenTheCallerAsksForIt(string setting)
    {
        var (source, exported, provider) = CreateTracing();
        using (source)
        using (provider)
        {
            Change(setting, "false");

            source.StartActivity("new")?.Dispose();
            var caller = new ActivityContext(
                ActivityTraceId.CreateRandom(), ActivitySpanId.CreateRandom(), ActivityTraceFlags.Recorded, isRemote: true);
            source.StartActivity("from caller", ActivityKind.Server, caller)?.Dispose();
        }

        exported.Should().BeEmpty();
    }

    [Fact]
    public void ATraceStartedBeforeTheSwitch_IsStillExportedWhole()
    {
        var (source, exported, provider) = CreateTracing();
        using (source)
        using (provider)
        using (source.StartActivity("request"))
        {
            Change(TraceSwitch, "false");
            source.StartActivity("save")?.Dispose();
        }

        exported.Select(activity => activity.OperationName).Should().BeEquivalentTo("request", "save");
    }

    [Fact]
    public void TracesTurnedBackOn_AreExportedAgain()
    {
        var (source, exported, provider) = CreateTracing();
        using (source)
        using (provider)
        {
            Change(TraceSwitch, "false");
            Change(TraceSwitch, "true");

            source.StartActivity("new")?.Dispose();
        }

        exported.Should().ContainSingle();
    }

    [Theory]
    [InlineData(MetricSwitch)]
    [InlineData(MainSwitch)]
    public void WithMetricsOff_NothingIsCollected_AndTheTotalIsCompleteWhenTurnedBackOn(string setting)
    {
        var totals = new List<long>();
        using var reader = new SwitchableMetricReader(new CounterExporter(totals), Timeout.Infinite, _options);
        using var meter = new Meter($"switch-test-{Guid.NewGuid()}");
        using var provider = Sdk.CreateMeterProviderBuilder().AddMeter(meter.Name).AddReader(reader).Build();
        var counter = meter.CreateCounter<long>("saves");

        Change(setting, "false");
        counter.Add(2);
        reader.Collect().Should().BeTrue();
        totals.Should().BeEmpty();

        Change(setting, "true");
        counter.Add(3);
        reader.Collect();

        totals.Should().Equal(5);
    }

    [Theory]
    [InlineData(LogSwitch)]
    [InlineData(MainSwitch)]
    public void WithLogsOff_OnlyTheLinesWrittenWhileOnAreExported(string setting)
    {
        var lines = new List<LogRecord>();
        using var factory = LoggerFactory.Create(logging => logging.AddOpenTelemetry(options =>
            options.AddProcessor(new SwitchableLogProcessor(new CollectingExporter<LogRecord>(lines), _options))));
        var logger = factory.CreateLogger("test");

        logger.LogInformation("while on");
        Change(setting, "false");
        logger.LogInformation("while off");
        factory.Dispose();

        lines.Should().ContainSingle();
    }

    [Fact]
    public void AddObservability_StartsTracingWithTheSwitchFromTheSettings()
    {
        _configuration[TraceSwitch] = "false";
        using var source = new ActivitySource($"switch-test-{Guid.NewGuid()}");
        var exported = new List<Activity>();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddObservability(_configuration, "Financial.Tests");
        services.ConfigureOpenTelemetryTracerProvider(tracing => tracing
            .AddSource(source.Name)
            .AddProcessor(new SimpleActivityExportProcessor(new CollectingExporter<Activity>(exported))));
        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<TracerProvider>();

        source.StartActivity("load")?.Dispose();

        exported.Should().BeEmpty();
    }

    private void Change(string setting, string value)
    {
        _configuration[setting] = value;
        _configuration.Reload();
    }

    private (ActivitySource Source, List<Activity> Exported, TracerProvider Provider) CreateTracing()
    {
        var source = new ActivitySource($"switch-test-{Guid.NewGuid()}");
        var exported = new List<Activity>();
        var provider = Sdk.CreateTracerProviderBuilder()
            .AddSource(source.Name)
            .SetSampler(SwitchableSampler.KeepingStartedTracesWhole(_options))
            .AddProcessor(new SimpleActivityExportProcessor(new CollectingExporter<Activity>(exported)))
            .Build();
        return (source, exported, provider);
    }

    private sealed class CollectingExporter<T>(List<T> items) : BaseExporter<T> where T : class
    {
        public override ExportResult Export(in Batch<T> batch)
        {
            foreach (var item in batch)
            {
                items.Add(item);
            }

            return ExportResult.Success;
        }
    }

    private sealed class CounterExporter(List<long> totals) : BaseExporter<Metric>
    {
        public override ExportResult Export(in Batch<Metric> batch)
        {
            foreach (var metric in batch)
            {
                foreach (ref readonly var point in metric.GetMetricPoints())
                {
                    totals.Add(point.GetSumLong());
                }
            }

            return ExportResult.Success;
        }
    }
}
