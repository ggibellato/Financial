using Financial.Shared.Abstractions.Persistence;
using Financial.Shared.Abstractions.Sync;

namespace Financial.TestUtilities;

public sealed class FakeSyncStatusStorage : IJsonStorage
{
    public SyncStatus Status { get; set; } = SyncStatus.Idle;

    public int FlushAsyncCallCount { get; private set; }

    public Task<string> ReadAsync() => throw new NotSupportedException();

    public Task WriteAsync(string json) => throw new NotSupportedException();

    public SyncStatus GetStatus() => Status;

    public Task FlushAsync()
    {
        FlushAsyncCallCount++;
        return Task.CompletedTask;
    }
}
