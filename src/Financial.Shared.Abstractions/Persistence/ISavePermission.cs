namespace Financial.Shared.Abstractions.Persistence;

public interface ISavePermission
{
    bool CanSave { get; }
}
