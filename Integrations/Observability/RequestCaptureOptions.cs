namespace Financial.Integrations.Observability;

public sealed class RequestCaptureOptions
{
    public const int DefaultMaxBodyBytes = 16 * 1024;

    public bool Enabled { get; init; } = true;
    public int MaxBodyBytes { get; init; } = DefaultMaxBodyBytes;
    public string[] AdditionalRedactedFields { get; init; } = [];
}
