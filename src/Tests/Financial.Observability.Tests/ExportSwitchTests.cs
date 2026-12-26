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
public sealed class ExportSwitchTests : IDisposable
{
    private const string MainSwitch = "Observability:Enabled";
    private const string TraceSwitch = "Observability:ExportTraces";
    private const string MetricSwitch = "Observability:ExportMetrics";
    private const string LogSwitch = "Observability:ExportLogs";

    private readonly IConfigurationRoot _configuration;
    private readonly ServiceProvider _services;
    private readonly IOptionsMonitor<ObservabilityOptions> _options;
    private readonly ActivitySource _source = new($"switch-test-{Guid.NewGuid()}");
    private readonly NameExporter<Activity> _exportedTraces = new(activity => activity.OperationName);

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
        _services = new ServiceCollection()
            .AddObservability(_configuration, "Financial.Tests", "Testing")
            .ConfigureOpenTelemetryTracerProvider(tracing => tracing
                .AddSource(_source.Name)
                .AddProcessor(new SimpleActivityExportProcessor(_exportedTraces)))
            .BuildServiceProvider();
        _options = _services.GetRequiredService<IOptionsMonitor<ObservabilityOptions>>();
        _services.GetRequiredService<TracerProvider>();
    }

    public void Dispose()
    {
        _services.Dispose();
        _source.Dispose();
    }

    [Theory]
    [InlineData(TraceSwitch)]
    [InlineData(MainSwitch)]
    public void WithTracesOff_ANewTraceIsNotExported_EvenWhenTheCallerAsksForIt(string setting)
    {
        Change(setting, "false");

        _source.StartActivity("new")?.Dispose();
        var caller = new ActivityContext(
            ActivityTraceId.CreateRandom(), ActivitySpanId.CreateRandom(), ActivityTraceFlags.Recorded, isRemote: true);
        _source.StartActivity("from caller", ActivityKind.Server, caller)?.Dispose();

        _exportedTraces.Names.Should().BeEmpty();
    }

    [Fact]
    public void ATraceStartedBeforeTheSwitch_IsStillExportedWhole()
    {
        using (_source.StartActivity("request"))
        {
            Change(TraceSwitch, "false");
            _source.StartActivity("save")?.Dispose();
        }

        _exportedTraces.Names.Should().Equal("save", "request");
    }

    [Fact]
    public void TracesTurnedBackOn_AreExportedAgain()
    {
        Change(TraceSwitch, "false");
        Change(TraceSwitch, "true");

        _source.StartActivity("new")?.Dispose();

        _exportedTraces.Names.Should().Equal("new");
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
        var exporter = new NameExporter<LogRecord>(record => record.FormattedMessage ?? "(template only)");
        using var factory = LoggerFactory.Create(logging => logging.AddOpenTelemetry(options =>
        {
            options.IncludeFormattedMessage = true;
            options.AddProcessor(new SwitchableLogProcessor(exporter, _options));
        }));
        var logger = factory.CreateLogger("test");

        logger.LogInformation("while on");
        Change(setting, "false");
        logger.LogInformation("while off");
        factory.Dispose();

        exporter.Names.Should().Equal("while on");
    }

    private void Change(string setting, string value)
    {
        _configuration[setting] = value;
        _configuration.Reload();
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
