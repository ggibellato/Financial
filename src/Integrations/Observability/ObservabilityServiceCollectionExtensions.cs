using System.Diagnostics;
using System.Text;
using Financial.Shared.Abstractions.Observability;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Financial.Integrations.Observability;

public static class ObservabilityServiceCollectionExtensions
{
    private const int MaxCapturedBodyBytes = 1024 * 1024;
    private const int MetricExportIntervalMilliseconds = 15_000;
    private const string DotNetRuntimeMeterName = "System.Runtime";
    private const string EnvironmentNameAttribute = "deployment.environment.name";

    private static readonly (string Header, string Tag)[] SafeRequestHeaderTags =
    [
        ("Content-Type", "http.request.header.content-type"),
        ("Accept", "http.request.header.accept"),
        ("User-Agent", "http.request.header.user-agent")
    ];

    public static IServiceCollection AddObservability(
        this IServiceCollection services,
        IConfiguration configuration,
        string serviceName,
        string environmentName)
    {
        var options = ObservabilityOptions.From(configuration);
        services.Configure<ObservabilityOptions>(configuration.GetSection(ObservabilityOptions.SectionName));

        if (!options.Enabled)
        {
            services.AddSingleton<ITelemetryTracer>(NoOpTelemetryTracer.Instance);
            return services;
        }

        ValidateBackendConfiguration(options);
        ValidateRequestCaptureConfiguration(options.RequestCapture);

        services.AddSingleton<ITelemetryTracer>(CreateTracerThatIsAlreadyRecording);

        if (options.RequestCapture.Enabled)
        {
            services.AddSingleton<IStartupFilter>(new RequestCaptureStartupFilter(options.RequestCapture));
        }

        var openTelemetry = services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddAttributes([new(EnvironmentNameAttribute, environmentName.ToLowerInvariant())])
                .AddEnvironmentVariableDetector()
                .AddService(serviceName))
            .WithTracing(tracing => tracing
                .SetSampler(provider => SwitchableSampler.KeepingStartedTracesWhole(CurrentOptions(provider)))
                .AddSource(OpenTelemetryTracer.ActivitySourceName)
                .AddAspNetCoreInstrumentation(instrumentation =>
                {
                    if (options.RequestCapture.Enabled)
                    {
                        instrumentation.EnrichWithHttpRequest = RecordSafeRequestHeaders;
                    }
                })
                .AddHttpClientInstrumentation()
                .AddOtlpExporter(exporter => ConfigureOtlpExporter(options, exporter)));

        if (options.Backend == ObservabilityBackend.Langfuse)
        {
            return services;
        }

        openTelemetry
            .WithMetrics(metrics => metrics
                .AddMeter(DotNetRuntimeMeterName, TelemetryMeterNames.Financial)
                .AddReader(provider => new SwitchableMetricReader(
                    new OtlpMetricExporter(CreateOtlpExporterOptions(options)),
                    MetricExportIntervalMilliseconds,
                    CurrentOptions(provider))))
            .WithLogging(
                logging => logging.AddProcessor(provider => new SwitchableLogProcessor(
                    new OtlpLogExporter(CreateOtlpExporterOptions(options)), CurrentOptions(provider))),
                logger => logger.IncludeFormattedMessage = true);

        return services;
    }

    /// <summary>Fails fast at startup (FR-009) instead of silently exporting nowhere: an
    /// unrecognized backend or a Langfuse selection without both keys is a configuration error
    /// the operator should see immediately, not discover from an empty trace UI.</summary>
    private static void ValidateBackendConfiguration(ObservabilityOptions options)
    {
        switch (options.Backend)
        {
            case ObservabilityBackend.Jaeger:
                break;
            case ObservabilityBackend.Langfuse:
                if (string.IsNullOrWhiteSpace(options.Langfuse.PublicKey) ||
                    string.IsNullOrWhiteSpace(options.Langfuse.SecretKey))
                {
                    throw new InvalidOperationException(
                        "Observability:Backend is 'Langfuse' but Observability:Langfuse:PublicKey and " +
                        "Observability:Langfuse:SecretKey are not both configured. Provide both keys, " +
                        "switch Observability:Backend to 'Jaeger', or set Observability:Enabled to false.");
                }

                if (options.ExportMetrics || options.ExportLogs)
                {
                    throw new InvalidOperationException(
                        "Observability:ExportMetrics or Observability:ExportLogs is true but Observability:Backend is 'Langfuse', " +
                        "which accepts only traces. Set both to false, or send to an OpenTelemetry Collector.");
                }

                break;
            default:
                throw new InvalidOperationException(
                    $"Unrecognized Observability:Backend value '{options.Backend}'. " +
                    "Supported backends: Jaeger, Langfuse.");
        }
    }

    private static void ValidateRequestCaptureConfiguration(RequestCaptureOptions requestCapture)
    {
        if (requestCapture.Enabled && requestCapture.MaxBodyBytes is < 1 or > MaxCapturedBodyBytes)
        {
            throw new InvalidOperationException(
                $"Observability:RequestCapture:MaxBodyBytes must be between 1 and {MaxCapturedBodyBytes}; " +
                $"it is {requestCapture.MaxBodyBytes}. Fix the value or set Observability:RequestCapture:Enabled to false.");
        }
    }

    // The data files load while the host is still being built, before OpenTelemetry's own hosted
    // service creates the TracerProvider. A span started without a provider is silently dropped.
    private static OpenTelemetryTracer CreateTracerThatIsAlreadyRecording(IServiceProvider services)
    {
        services.GetRequiredService<TracerProvider>();
        return new OpenTelemetryTracer();
    }

    private static void RecordSafeRequestHeaders(Activity activity, HttpRequest request)
    {
        foreach (var (header, tag) in SafeRequestHeaderTags)
        {
            if (request.Headers.TryGetValue(header, out var value))
            {
                activity.SetTag(tag, value.ToString());
            }
        }
    }

    private static IOptionsMonitor<ObservabilityOptions> CurrentOptions(IServiceProvider services) =>
        services.GetRequiredService<IOptionsMonitor<ObservabilityOptions>>();

    private static OtlpExporterOptions CreateOtlpExporterOptions(ObservabilityOptions options)
    {
        var exporter = new OtlpExporterOptions();
        ConfigureOtlpExporter(options, exporter);
        return exporter;
    }

    /// <summary>Jaeger takes plain OTLP/gRPC at the configured endpoint. Langfuse ingests
    /// OTLP over HTTP with Basic Auth built from its public/secret key pair - the credentials
    /// go only into the exporter header, never into logs or telemetry attributes (FR-014).</summary>
    internal static void ConfigureOtlpExporter(ObservabilityOptions options, OtlpExporterOptions exporter)
    {
        exporter.Endpoint = new Uri(options.Endpoint);

        if (options.Backend == ObservabilityBackend.Langfuse)
        {
            var credentials = Convert.ToBase64String(
                Encoding.UTF8.GetBytes($"{options.Langfuse.PublicKey}:{options.Langfuse.SecretKey}"));
            exporter.Protocol = OtlpExportProtocol.HttpProtobuf;
            exporter.Headers = $"Authorization=Basic {credentials}";
        }
    }
}
