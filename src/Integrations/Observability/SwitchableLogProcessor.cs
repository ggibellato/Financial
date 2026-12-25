using Microsoft.Extensions.Options;
using OpenTelemetry;
using OpenTelemetry.Logs;

namespace Financial.Integrations.Observability;

internal sealed class SwitchableLogProcessor : BatchLogRecordExportProcessor
{
    private readonly IOptionsMonitor<ObservabilityOptions> _options;

    public SwitchableLogProcessor(BaseExporter<LogRecord> exporter, IOptionsMonitor<ObservabilityOptions> options)
        : base(exporter)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public override void OnEnd(LogRecord data)
    {
        if (_options.CurrentValue is { Enabled: true, ExportLogs: true })
        {
            base.OnEnd(data);
        }
    }
}
