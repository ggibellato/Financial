namespace Financial.Shared.Abstractions.Observability;

public static class LogValue
{
    public static string? SingleLine(string? value) =>
        value?.Replace("\r", string.Empty, StringComparison.Ordinal).Replace("\n", string.Empty, StringComparison.Ordinal);
}
