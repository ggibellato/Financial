using Financial.Shared.Infrastructure.Hosting;
using FluentAssertions;

namespace Financial.Shared.Infrastructure.Tests.Hosting;

[Trait("Category", "Unit")]
public class ShutdownFlushHostedServiceTests
{
    [Fact]
    public async Task StopAsync_FlushesTheRepository()
    {
        var repository = new FakeSyncStatusStorage();
        var hostedService = new ShutdownFlushHostedService<FakeSyncStatusStorage>(repository);

        await hostedService.StopAsync(CancellationToken.None);

        repository.FlushAsyncCallCount.Should().Be(1);
    }

    [Fact]
    public void Constructor_WithNullRepository_Throws()
    {
        Action act = () => new ShutdownFlushHostedService<FakeSyncStatusStorage>(null!);

        act.Should().Throw<ArgumentNullException>().WithParameterName("repository");
    }
}
