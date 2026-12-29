using Financial.Shared.Abstractions.Persistence;

namespace Financial.Api.Access;

internal sealed class RequestSavePermission : ISavePermission
{
    private readonly AsyncLocal<bool?> _requestCanSave = new();

    public bool CanSave => _requestCanSave.Value ?? true;

    public void SetForThisRequest(bool canSave) => _requestCanSave.Value = canSave;
}
