using Microsoft.Extensions.Options;
using OpenTelemetry;
using OpenTelemetry.Metrics;

namespace Financial.Integrations.Observability;

internal sealed class SwitchableMetricReader : PeriodicExportingMetricReader
{
    private readonly IOptionsMonitor<ObservabilityOptions> _options;

    public SwitchableMetricReader(
        BaseExporter<Metric> exporter, int exportIntervalMilliseconds, IOptionsMonitor<ObservabilityOptions> options)
        : base(exporter, exportIntervalMilliseconds)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    protected override bool OnCollect(int timeoutMilliseconds) =>
        _options.CurrentValue is not { Enabled: true, ExportMetrics: true } || base.OnCollect(timeoutMilliseconds);
}
