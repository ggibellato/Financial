using Financial.Shared.Infrastructure.Persistence;

namespace Financial.Architecture.Tests.Fixtures;

internal sealed class PlantedInfrastructureController(DebouncedJsonStorage storage)
{
    public object Storage => storage;
}
