using Financial.Shared.Abstractions.Persistence;

namespace Financial.TestUtilities;

public sealed class StubSavePermission(bool canSave = true) : ISavePermission
{
    public bool CanSave { get; set; } = canSave;
}
