using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Persistence;
using Financial.Shared.Abstractions.Sync;

namespace Financial.Shared.Infrastructure.Persistence;

public sealed class TracedJsonStorage : IJsonStorage
{
    private readonly IJsonStorage _inner;
    private readonly ITelemetryTracer _tracer;

    public TracedJsonStorage(IJsonStorage inner, ITelemetryTracer tracer)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
    }

    public SyncStatus GetStatus() => _inner.GetStatus();

    public Task FlushAsync() => _inner.FlushAsync();

    public async Task<string> ReadAsync()
    {
        using var span = _tracer.StartSpan("JsonStorage.Load");
        try
        {
            var json = await _inner.ReadAsync().ConfigureAwait(false);
            span.MarkSuccess();
            return json;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task WriteAsync(string json)
    {
        using var span = _tracer.StartSpan("JsonStorage.Save");
        try
        {
            await _inner.WriteAsync(json).ConfigureAwait(false);
            span.MarkSuccess();
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }
}
