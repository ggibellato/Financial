namespace Financial.Shared.Abstractions.Sync;

public sealed record SyncStatus(
    SyncState State,
    string? LastError,
    DateTime? LastSuccessfulSaveUtc,
    DateTime? OldestUnsavedChangeUtc = null)
{
    public static SyncStatus Idle { get; } = new(SyncState.Idle, null, null);
}
