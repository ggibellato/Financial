using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Persistence;
using Financial.Shared.Infrastructure.Persistence;
using Financial.Shared.Abstractions.Sync;
using FluentAssertions;

namespace Financial.Shared.Infrastructure.Tests.Persistence;

[Trait("Category", "Integration")]
public class JsonStorageFactoryTests
{
    private readonly RecordingTelemetryTracer _tracer = new();
    private readonly JsonStorageFactory _factory;

    public JsonStorageFactoryTests()
    {
        _factory = new JsonStorageFactory(null, _tracer);
    }

    [Fact]
    public async Task CreateLocal_ReturnsWorkingStorage_ThatRecordsLoadAndSaveSpans()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"json-storage-factory-{Guid.NewGuid():N}.json");
        try
        {
            var storage = _factory.CreateLocal(tempFile, LocalJsonStorage.DefaultDataFileName);

            await storage.WriteAsync("{\"written\":true}");
            var content = await storage.ReadAsync();

            content.Should().Be("{\"written\":true}");
            _tracer.ShouldHaveSucceededSpan("JsonStorage.Save");
            _tracer.ShouldHaveSucceededSpan("JsonStorage.Load");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task CreateLocal_WhenTheWriteFails_RecordsAFailedSaveSpanAndRethrows()
    {
        var missingDirectoryFile = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}", "data.json");
        var storage = _factory.CreateLocal(missingDirectoryFile, LocalJsonStorage.DefaultDataFileName);

        var act = () => storage.WriteAsync("{}");

        await act.Should().ThrowAsync<DirectoryNotFoundException>();
        _tracer.ShouldHaveFailedSpan<DirectoryNotFoundException>("JsonStorage.Save");
    }

    [Fact]
    public async Task CreateLocal_WhenTheFileIsMissing_RecordsAFailedLoadSpanAndRethrows()
    {
        var missingFile = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.json");
        var storage = _factory.CreateLocal(missingFile, LocalJsonStorage.DefaultDataFileName);

        var act = () => storage.ReadAsync();

        await act.Should().ThrowAsync<FileNotFoundException>();
        _tracer.ShouldHaveFailedSpan<FileNotFoundException>("JsonStorage.Load");
    }

    [Fact]
    public void CreateRemote_WithoutRemoteFileClientFactory_ThrowsInvalidOperationException()
    {
        var credentialsPath = Path.GetTempFileName();
        try
        {
            Action act = () => _factory.CreateRemote(
                credentialsPath, "Pessoais/Gleison/Financeiros", "Test:CredentialsPath", "TestProvider");

            act.Should().Throw<InvalidOperationException>().WithMessage("*IRemoteFileClientFactory*");
        }
        finally
        {
            File.Delete(credentialsPath);
        }
    }

    [Fact]
    public void CreateRemote_WithRemoteFileClientFactory_ReturnsDebounceWrappedStorage()
    {
        var factory = new JsonStorageFactory(new StubRemoteFileClientFactory(new StubRemoteFileClient(() => "{}")), NoOpTelemetryTracer.Instance);
        var credentialsPath = Path.GetTempFileName();
        try
        {
            var storage = factory.CreateRemote(
                credentialsPath, "Pessoais/Gleison/Financeiros", "Test:CredentialsPath", "TestProvider");

            // DebouncedJsonStorage is the only IJsonStorage in this project that also implements
            // ISyncStatusProvider - this is how CreateRemote's debounce-wrapping (vs CreateLocal's
            // immediate storage) is observable through the IJsonStorage-typed return value.
            var syncStatusProvider = storage.Should().BeAssignableTo<ISyncStatusProvider>().Which;
            syncStatusProvider.GetStatus().State.Should().Be(SyncState.Idle);
        }
        finally
        {
            File.Delete(credentialsPath);
        }
    }

    [Fact]
    public async Task CreateRemote_WithATracer_RecordsTheSaveAndUploadSpansOnFlush()
    {
        var tracer = new RecordingTelemetryTracer();
        var factory = new JsonStorageFactory(new StubRemoteFileClientFactory(new RecordingRemoteFileClient(() => "{}")), tracer);
        var credentialsPath = Path.GetTempFileName();
        try
        {
            var storage = factory.CreateRemote(
                credentialsPath, "Pessoais/Gleison/Financeiros", "Test:CredentialsPath", "TestProvider");

            await storage.WriteAsync("{\"written\":true}");
            await ((ISyncStatusProvider)storage).FlushAsync();

            tracer.ShouldHaveSucceededSpan("JsonStorage.Save");
            tracer.ShouldHaveSucceededSpan("RemoteStorage.Upload");
        }
        finally
        {
            File.Delete(credentialsPath);
        }
    }
}
