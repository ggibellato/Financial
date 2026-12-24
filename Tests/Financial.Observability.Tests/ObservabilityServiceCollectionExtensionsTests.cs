using System.Diagnostics;
using System.Diagnostics.Metrics;
using Financial.Integrations.Observability;
using Financial.Shared.Abstractions.Observability;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Financial.Observability.Tests;

[Trait("Category", "Unit")]
public class ObservabilityServiceCollectionExtensionsTests
{
    [Fact]
    public void AddObservability_BindsObservabilityOptionsFromConfiguration_WithDefaults()
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>());

        var options = provider.GetRequiredService<IOptions<ObservabilityOptions>>().Value;

        options.Enabled.Should().BeFalse();
        options.Backend.Should().Be(ObservabilityBackend.Jaeger);
        options.Endpoint.Should().Be("http://localhost:4317");
    }

    [Fact]
    public void AddObservability_BindsObservabilityOptionsFromConfiguration_WithExplicitValues()
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Observability:Enabled"] = "true",
            ["Observability:Backend"] = "Langfuse",
            ["Observability:Endpoint"] = "http://langfuse:4318",
            ["Observability:Langfuse:PublicKey"] = "pub-key",
            ["Observability:Langfuse:SecretKey"] = "secret-key"
        });

        var options = provider.GetRequiredService<IOptions<ObservabilityOptions>>().Value;

        options.Enabled.Should().BeTrue();
        options.Backend.Should().Be(ObservabilityBackend.Langfuse);
        options.Endpoint.Should().Be("http://langfuse:4318");
        options.Langfuse.PublicKey.Should().Be("pub-key");
        options.Langfuse.SecretKey.Should().Be("secret-key");
    }

    [Fact]
    public void AddObservability_StartSpanNeverReturnsNullOrThrows()
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Observability:Enabled"] = "false"
        });
        var tracer = provider.GetRequiredService<ITelemetryTracer>();

        var act = () => tracer.StartSpan("Test.Operation");

        act.Should().NotThrow();
        act().Should().NotBeNull();
    }

    [Fact]
    public void AddObservability_SpanDisposeSetAttributeAndRecordExceptionNeverThrow()
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>());
        var tracer = provider.GetRequiredService<ITelemetryTracer>();

        using var span = tracer.StartSpan("Test.Operation");
        var act = () =>
        {
            span.SetAttribute("key", "value");
            span.RecordException(new InvalidOperationException("boom"));
        };

        act.Should().NotThrow();
    }

    [Fact]
    public void AddObservability_WhenDisabled_RegistersNoOpTelemetryTracer()
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Observability:Enabled"] = "false"
        });

        var tracer = provider.GetRequiredService<ITelemetryTracer>();

        tracer.Should().BeOfType<NoOpTelemetryTracer>();
    }

    [Fact]
    public void AddObservability_WhenEnabled_RegistersOpenTelemetryTracer()
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Observability:Enabled"] = "true",
            ["Observability:Backend"] = "Jaeger",
            ["Observability:Endpoint"] = "http://localhost:4317"
        });

        var tracer = provider.GetRequiredService<ITelemetryTracer>();

        tracer.Should().BeOfType<OpenTelemetryTracer>();
    }

    [Fact]
    public void AddObservability_WhenEnabled_ExportsTracesButNoMetricsByDefault()
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Observability:Enabled"] = "true",
            ["Observability:Backend"] = "Jaeger",
            ["Observability:Endpoint"] = "http://localhost:4317"
        });

        provider.GetService<TracerProvider>().Should().NotBeNull();
        provider.GetService<MeterProvider>().Should().BeNull();
    }

    [Fact]
    public void AddObservability_WhenExportMetricsIsOn_CollectsProcessMemoryCpuAndTheAppsOwnMetrics()
    {
        var exporter = new MetricNameExporter();
        using var reader = new BaseExportingMetricReader(exporter);
        var services = BuildServices(new Dictionary<string, string?>
        {
            ["Observability:Enabled"] = "true",
            ["Observability:ExportMetrics"] = "true",
            ["Observability:Endpoint"] = "http://localhost:4319"
        });
        services.ConfigureOpenTelemetryMeterProvider(metrics => metrics.AddReader(reader));
        var provider = services.BuildServiceProvider();
        provider.GetRequiredService<MeterProvider>();
        using var appMeter = new Meter(TelemetryMeterNames.Financial);
        appMeter.CreateObservableGauge("app.metric", () => 1);

        reader.Collect();

        exporter.Names.Should().Contain(["dotnet.process.memory.working_set", "dotnet.process.cpu.time", "app.metric"]);
    }

    [Fact]
    public void AddObservability_Throws_WhenExportMetricsIsOnWithLangfuse()
    {
        var act = () => BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Observability:Enabled"] = "true",
            ["Observability:ExportMetrics"] = "true",
            ["Observability:Backend"] = "Langfuse",
            ["Observability:Langfuse:PublicKey"] = "pub-key",
            ["Observability:Langfuse:SecretKey"] = "secret-key"
        });

        act.Should().Throw<InvalidOperationException>().WithMessage("*Observability:ExportMetrics*Langfuse*");
    }

    [Fact]
    public void AddObservability_WhenEnabled_StartSpanNeverReturnsNullOrThrows_EvenWithoutAListener()
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Observability:Enabled"] = "true",
            ["Observability:Backend"] = "Jaeger",
            ["Observability:Endpoint"] = "http://localhost:4317"
        });
        var tracer = provider.GetRequiredService<ITelemetryTracer>();

        var act = () => tracer.StartSpan("Test.Operation");

        act.Should().NotThrow();
        act().Should().NotBeNull();
    }

    [Fact]
    public void AddObservability_WhenEnabled_SpanDisposeSetAttributeAndRecordExceptionNeverThrow()
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Observability:Enabled"] = "true",
            ["Observability:Backend"] = "Jaeger",
            ["Observability:Endpoint"] = "http://localhost:4317"
        });
        var tracer = provider.GetRequiredService<ITelemetryTracer>();

        using var span = tracer.StartSpan("Test.Operation");
        var act = () =>
        {
            span.SetAttribute("key", "value");
            span.RecordException(new InvalidOperationException("boom"));
        };

        act.Should().NotThrow();
    }

    [Fact]
    public void AddObservability_WhenEnabled_ExportsASpanStartedBeforeTheHostStarts()
    {
        var exporter = new SpanNameExporter();
        var services = BuildServices(new Dictionary<string, string?>
        {
            ["Observability:Enabled"] = "true",
            ["Observability:Endpoint"] = "http://localhost:4319"
        });
        services.ConfigureOpenTelemetryTracerProvider(tracing =>
            tracing.AddProcessor(new SimpleActivityExportProcessor(exporter)));
        var tracer = services.BuildServiceProvider().GetRequiredService<ITelemetryTracer>();

        tracer.StartSpan("JsonStorage.Load").Dispose();

        exporter.Names.Should().Contain("JsonStorage.Load");
    }

    [Fact]
    public void AddObservability_WhenEnabled_CapturesRequestsByDefault()
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Observability:Enabled"] = "true"
        });

        provider.GetServices<IStartupFilter>().Should().ContainSingle().Which
            .Should().BeOfType<RequestCaptureStartupFilter>();
        var options = provider.GetRequiredService<IOptions<ObservabilityOptions>>().Value.RequestCapture;
        options.MaxBodyBytes.Should().Be(16384);
        options.AdditionalRedactedFields.Should().BeEmpty();
    }

    [Theory]
    [InlineData("true", "false")]
    [InlineData("false", "true")]
    public void AddObservability_RegistersNoRequestCapture_WhenObservabilityOrCaptureIsOff(
        string observabilityEnabled, string captureEnabled)
    {
        var provider = BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Observability:Enabled"] = observabilityEnabled,
            ["Observability:RequestCapture:Enabled"] = captureEnabled
        });

        provider.GetServices<IStartupFilter>().Should().BeEmpty();
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1048577")]
    public void AddObservability_Throws_WhenRequestCaptureMaxBodyBytesIsOutOfRange(string maxBodyBytes)
    {
        var act = () => BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Observability:Enabled"] = "true",
            ["Observability:RequestCapture:MaxBodyBytes"] = maxBodyBytes
        });

        act.Should().Throw<InvalidOperationException>().WithMessage("*RequestCapture:MaxBodyBytes*");
    }

    [Fact]
    public void AddObservability_IgnoresMaxBodyBytes_WhenRequestCaptureIsOff()
    {
        var act = () => BuildServiceProvider(new Dictionary<string, string?>
        {
            ["Observability:Enabled"] = "true",
            ["Observability:RequestCapture:Enabled"] = "false",
            ["Observability:RequestCapture:MaxBodyBytes"] = "0"
        });

        act.Should().NotThrow();
    }

    private static IServiceProvider BuildServiceProvider(Dictionary<string, string?> settings) =>
        BuildServices(settings).BuildServiceProvider();

    private static ServiceCollection BuildServices(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

        var services = new ServiceCollection();
        services.AddObservability(configuration, serviceName: "Financial.Tests");

        return services;
    }

    private sealed class SpanNameExporter : BaseExporter<Activity>
    {
        public List<string> Names { get; } = [];

        public override ExportResult Export(in Batch<Activity> batch)
        {
            foreach (var activity in batch)
            {
                Names.Add(activity.OperationName);
            }

            return ExportResult.Success;
        }
    }

    private sealed class MetricNameExporter : BaseExporter<Metric>
    {
        public List<string> Names { get; } = [];

        public override ExportResult Export(in Batch<Metric> batch)
        {
            foreach (var metric in batch)
            {
                Names.Add(metric.Name);
            }

            return ExportResult.Success;
        }
    }
}
