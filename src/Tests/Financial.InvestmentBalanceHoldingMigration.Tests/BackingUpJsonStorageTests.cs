using Financial.Investment.BalanceHoldingMigration;
using Financial.Shared.Abstractions.Sync;
using Financial.Shared.Infrastructure.Persistence;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.InvestmentBalanceHoldingMigration.Tests;

[Trait("Category", "Integration")]
public sealed class BackingUpJsonStorageTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory();
    private readonly string _dataPath;
    private readonly BackingUpJsonStorage _storage;

    public BackingUpJsonStorageTests()
    {
        _dataPath = Path.Combine(_directory.FullName, "data-investment.json");
        File.WriteAllText(_dataPath, "original");
        _storage = new BackingUpJsonStorage(new LocalJsonStorage(_dataPath), _dataPath, TestClock.At(new DateTimeOffset(2026, 12, 1, 9, 5, 7, TimeSpan.Zero)));
    }

    public void Dispose() => _directory.Delete(recursive: true);

    [Fact]
    public async Task Write_FirstCall_BacksUpThenWrites()
    {
        await _storage.WriteAsync("converted");

        using (new AssertionScope())
        {
            _storage.BackupPath.Should().Be(Path.Combine(_directory.FullName, "data-investment.backup-migration-20261201-090507.json"));
            File.ReadAllText(_storage.BackupPath!).Should().Be("original");
            File.ReadAllText(_dataPath).Should().Be("converted");
        }
    }

    [Fact]
    public async Task Write_SecondCall_DoesNotBackUpAgain()
    {
        await _storage.WriteAsync("first");

        await _storage.WriteAsync("second");

        _directory.GetFiles("*.backup-migration-*").Should().ContainSingle().Which.FullName.Should().Be(_storage.BackupPath);
    }

    [Fact]
    public async Task SyncStatusAndFlush_DelegateToTheWrappedStorage()
    {
        var inner = new FakeSyncStatusStorage { Status = new SyncStatus(SyncState.Pending, null, null) };
        var storage = new BackingUpJsonStorage(inner, _dataPath, TestClock.At());

        await storage.FlushAsync();

        storage.GetStatus().Should().Be(inner.Status);
        inner.FlushAsyncCallCount.Should().Be(1);
    }

    [Fact]
    public async Task Read_NeverBacksUp()
    {
        var json = await _storage.ReadAsync();

        using (new AssertionScope())
        {
            json.Should().Be("original");
            _storage.BackupPath.Should().BeNull();
            _directory.GetFiles("*.backup-migration-*").Should().BeEmpty();
        }
    }
}
