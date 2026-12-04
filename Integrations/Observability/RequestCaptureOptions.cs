namespace Financial.Integrations.Observability;

public sealed class RequestCaptureOptions
{
    public bool Enabled { get; init; } = true;
    public int MaxBodyBytes { get; init; } = 16 * 1024;
    public string[] AdditionalRedactedFields { get; init; } = [];
}
