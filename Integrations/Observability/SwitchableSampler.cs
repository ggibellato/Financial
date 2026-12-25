using Microsoft.Extensions.Options;
using OpenTelemetry.Trace;

namespace Financial.Integrations.Observability;

internal sealed class SwitchableSampler : Sampler
{
    private readonly IOptionsMonitor<ObservabilityOptions> _options;

    public SwitchableSampler(IOptionsMonitor<ObservabilityOptions> options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public static Sampler KeepingStartedTracesWhole(IOptionsMonitor<ObservabilityOptions> options)
    {
        var switchable = new SwitchableSampler(options);
        return new ParentBasedSampler(rootSampler: switchable, remoteParentSampled: switchable);
    }

    public override SamplingResult ShouldSample(in SamplingParameters samplingParameters) =>
        new(_options.CurrentValue is { Enabled: true, ExportTraces: true }
            ? SamplingDecision.RecordAndSample
            : SamplingDecision.Drop);
}
