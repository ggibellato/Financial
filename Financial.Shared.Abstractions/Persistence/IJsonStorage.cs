using Financial.Shared.Abstractions.Sync;

namespace Financial.Shared.Abstractions.Persistence;

public interface IJsonStorage : ISyncStatusProvider
{
    Task<string> ReadAsync();
    Task WriteAsync(string json);
}
