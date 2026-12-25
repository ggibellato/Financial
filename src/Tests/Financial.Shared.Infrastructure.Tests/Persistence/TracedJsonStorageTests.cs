using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Sync;
using Financial.Shared.Infrastructure.Persistence;
using FluentAssertions;

namespace Financial.Shared.Infrastructure.Tests.Persistence;

[Trait("Category", "Unit")]
public class TracedJsonStorageTests
{
    private readonly FakeSyncStatusStorage _inner = new();
    private readonly TracedJsonStorage _sut;

    public TracedJsonStorageTests()
    {
        _sut = new TracedJsonStorage(_inner, NoOpTelemetryTracer.Instance);
    }

    [Fact]
    public void GetStatus_ReportsTheWrappedStoragesStatus()
    {
        _inner.Status = new SyncStatus(SyncState.Failed, "Drive unreachable", null);

        _sut.GetStatus().Should().Be(_inner.Status);
    }

    [Fact]
    public async Task FlushAsync_FlushesTheWrappedStorage()
    {
        await _sut.FlushAsync();

        _inner.FlushAsyncCallCount.Should().Be(1);
    }
}
