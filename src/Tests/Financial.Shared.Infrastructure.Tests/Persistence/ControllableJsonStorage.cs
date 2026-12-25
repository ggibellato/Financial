using Financial.Shared.Abstractions.Persistence;
using Financial.Shared.Abstractions.Resilience;
using Financial.Shared.Abstractions.Sync;

namespace Financial.Shared.Infrastructure.Tests.Persistence;

internal sealed class ControllableJsonStorage : IJsonStorage
{
    private readonly object _lock = new();
    private readonly List<string> _writtenJson = new();
    private TaskCompletionSource<bool>? _gate;
    private int _failuresRemaining;

    internal IReadOnlyList<string> WrittenJson
    {
        get
        {
            lock (_lock)
            {
                return _writtenJson.ToArray();
            }
        }
    }

    internal string ReadResult { get; set; } = "{}";

    internal Exception? ReadException { get; set; }

    public Task<string> ReadAsync() =>
        ReadException is not null ? Task.FromException<string>(ReadException) : Task.FromResult(ReadResult);

    public SyncStatus GetStatus() => SyncStatus.Idle;

    public Task FlushAsync() => Task.CompletedTask;

    public async Task WriteAsync(string json)
    {
        TaskCompletionSource<bool>? gate;
        lock (_lock)
        {
            gate = _gate;
        }

        if (gate is not null)
        {
            await gate.Task.ConfigureAwait(false);
        }

        bool shouldFail;
        lock (_lock)
        {
            shouldFail = _failuresRemaining > 0;
            if (shouldFail)
            {
                _failuresRemaining--;
            }
            else
            {
                _writtenJson.Add(json);
            }
        }

        if (shouldFail)
        {
            throw new TransientStorageException(
                "Simulated transient storage failure.",
                new InvalidOperationException("Simulated cause."));
        }
    }

    internal void HoldWritesUntilReleased()
    {
        lock (_lock)
        {
            _gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }
    }

    internal void Release()
    {
        lock (_lock)
        {
            _gate?.TrySetResult(true);
        }
    }

    internal void FailNextWrites(int count)
    {
        lock (_lock)
        {
            _failuresRemaining = count;
        }
    }
}
