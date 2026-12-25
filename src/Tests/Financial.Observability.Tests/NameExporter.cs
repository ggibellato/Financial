using OpenTelemetry;

namespace Financial.Observability.Tests;

internal sealed class NameExporter<T>(Func<T, string> nameOf) : BaseExporter<T> where T : class
{
    public List<string> Names { get; } = [];

    public override ExportResult Export(in Batch<T> batch)
    {
        foreach (var item in batch)
        {
            Names.Add(nameOf(item));
        }

        return ExportResult.Success;
    }
}
