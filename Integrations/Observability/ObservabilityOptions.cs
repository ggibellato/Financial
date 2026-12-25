namespace Financial.Integrations.Observability;

public sealed class ObservabilityOptions
{
    public const string SectionName = "Observability";

    public static ObservabilityOptions From(Microsoft.Extensions.Configuration.IConfiguration configuration)
    {
        var options = new ObservabilityOptions();
        Microsoft.Extensions.Configuration.ConfigurationBinder.Bind(
            configuration.GetSection(SectionName), options);
        return options;
    }

    public bool Enabled { get; init; }
    public ObservabilityBackend Backend { get; init; } = ObservabilityBackend.Jaeger;
    public string Endpoint { get; init; } = "http://localhost:4317";
    public bool ExportTraces { get; init; } = true;
    public bool ExportMetrics { get; init; }
    public bool ExportLogs { get; init; }
    public LangfuseOptions Langfuse { get; init; } = new();
    public RequestCaptureOptions RequestCapture { get; init; } = new();
}

public sealed class LangfuseOptions
{
    public string PublicKey { get; init; } = string.Empty;
    public string SecretKey { get; init; } = string.Empty;
}
