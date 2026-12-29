using Financial.CashFlow.Application.Models;
using Financial.CashFlow.Infrastructure.Persistence;
using FluentAssertions;

namespace Financial.CashFlow.Infrastructure.Tests.Persistence;

[Trait("Category", "Integration")]
public class CalendarConnectionStoreTests
{
    private static string CreateTempPath() =>
        Path.Combine(Path.GetTempPath(), $"calendar-credentials-{Guid.NewGuid():N}.json");

    [Fact]
    public void Load_WhenFileDoesNotExist_ReturnsNull()
    {
        var store = new CalendarConnectionStore(CreateTempPath(), new StubSavePermission());

        store.Load().Should().BeNull();
    }

    [Fact]
    public void Save_ThenLoad_RoundTripsTheConnection()
    {
        var path = CreateTempPath();
        var store = new CalendarConnectionStore(path, new StubSavePermission());
        var connection = new CalendarConnection(
            "user@gmail.com",
            "calendar-id",
            "access-token",
            "refresh-token",
            new DateTimeOffset(2026, 9, 7, 12, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 9, 1, 10, 15, 0, TimeSpan.Zero),
            new Dictionary<Guid, string> { [Guid.Parse("8f3b1c1a-2e3a-4b1a-9a7f-500000000001")] = "event-id" });

        try
        {
            store.Save(connection);
            var loaded = store.Load();

            File.Exists(path).Should().BeTrue();

            // BeEquivalentTo, not Be: record equality on IReadOnlyDictionary falls back to
            // reference equality, and deserialization always produces a new dictionary instance.
            loaded.Should().BeEquivalentTo(connection);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void Delete_RemovesTheFile()
    {
        var path = CreateTempPath();
        var store = new CalendarConnectionStore(path, new StubSavePermission());
        store.Save(new CalendarConnection("user@gmail.com", "cal", "at", "rt", TestClock.Default, TestClock.Default, new Dictionary<Guid, string>()));

        store.Delete();

        File.Exists(path).Should().BeFalse();
        store.Load().Should().BeNull();
    }

    [Fact]
    [Trait("AC", "P79-F02-saves-refused-by-the-server-04")]
    public void SaveAndDelete_WhenSavingIsNotAllowed_LeaveTheFile()
    {
        var path = CreateTempPath();
        var savePermission = new StubSavePermission();
        var store = new CalendarConnectionStore(path, savePermission);
        var connection = new CalendarConnection("user@gmail.com", "cal", "at", "rt", TestClock.Default, TestClock.Default, new Dictionary<Guid, string>());
        try
        {
            store.Save(connection);
            var written = File.ReadAllText(path);
            savePermission.CanSave = false;

            store.Save(connection with { AccessToken = "renewed" });
            store.Delete();

            File.ReadAllText(path).Should().Be(written);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Save_WhileTheFileIsBeingLoadedConcurrently_NeverFails()
    {
        var path = CreateTempPath();
        var store = new CalendarConnectionStore(path, new StubSavePermission());
        var connection = new CalendarConnection("user@gmail.com", "cal", "at", "rt", TestClock.Default, TestClock.Default, new Dictionary<Guid, string>());
        store.Save(connection);

        try
        {
            var loads = Task.Run(() =>
            {
                for (var i = 0; i < 300; i++)
                {
                    store.Load();
                }
            });
            var saves = Task.Run(() =>
            {
                for (var i = 0; i < 300; i++)
                {
                    store.Save(connection);
                }
            });

            Func<Task> loadAndSaveTogether = () => Task.WhenAll(loads, saves);

            await loadAndSaveTogether.Should().NotThrowAsync();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Save_IntoAFolderThatDoesNotExistYet_CreatesIt()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"calendar-credentials-{Guid.NewGuid():N}");
        var path = Path.Combine(folder, "credentials.json");
        var store = new CalendarConnectionStore(path, new StubSavePermission());

        try
        {
            store.Save(new CalendarConnection("user@gmail.com", "cal", "at", "rt", TestClock.Default, TestClock.Default, new Dictionary<Guid, string>()));

            File.Exists(path).Should().BeTrue();
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public void Save_NullConnection_Throws()
    {
        var store = new CalendarConnectionStore(CreateTempPath(), new StubSavePermission());

        Action act = () => store.Save(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Delete_WhenNothingStored_DoesNotThrow()
    {
        var store = new CalendarConnectionStore(CreateTempPath(), new StubSavePermission());

        Action act = () => store.Delete();

        act.Should().NotThrow();
    }
}
