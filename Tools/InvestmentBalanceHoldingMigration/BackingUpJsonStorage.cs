using Financial.Shared.Abstractions.Persistence;
using Financial.Shared.Abstractions.Sync;
using Financial.Shared.Infrastructure.Persistence;

namespace Financial.Investment.BalanceHoldingMigration;

public sealed class BackingUpJsonStorage : IJsonStorage
{
    private readonly IJsonStorage _inner;
    private readonly string _dataPath;
    private readonly TimeProvider _clock;

    public BackingUpJsonStorage(IJsonStorage inner, string dataPath, TimeProvider clock)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        _dataPath = dataPath ?? throw new ArgumentNullException(nameof(dataPath));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public string? BackupPath { get; private set; }

    public SyncStatus GetStatus() => _inner.GetStatus();

    public Task FlushAsync() => _inner.FlushAsync();

    public Task<string> ReadAsync() => _inner.ReadAsync();

    public Task WriteAsync(string json)
    {
        BackupPath ??= MigrationBackup.Create(_dataPath, _clock);
        return _inner.WriteAsync(json);
    }
}
