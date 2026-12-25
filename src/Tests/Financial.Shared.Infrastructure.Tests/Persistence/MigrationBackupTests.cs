using Financial.Shared.Infrastructure.Persistence;
using Financial.TestUtilities;
using FluentAssertions;

namespace Financial.Shared.Infrastructure.Tests.Persistence;

[Trait("Category", "Integration")]
public class MigrationBackupTests
{
    [Fact]
    public void Create_CopiesTheDataFileToATimestampedSibling()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var dataPath = Path.Combine(directory.FullName, "data-cashflow.json");
            File.WriteAllText(dataPath, "{\"Expenses\":[]}");

            var backupPath = MigrationBackup.Create(dataPath, TestClock.At(new DateTimeOffset(2026, 12, 1, 9, 5, 7, TimeSpan.Zero)));

            File.Exists(backupPath).Should().BeTrue();
            Path.GetDirectoryName(backupPath).Should().Be(directory.FullName);
            Path.GetFileName(backupPath).Should().Be("data-cashflow.backup-migration-20261201-090507.json");
            File.ReadAllText(backupPath).Should().Be("{\"Expenses\":[]}");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void Create_CalledTwice_ProducesDistinctBackups()
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var dataPath = Path.Combine(directory.FullName, "data-cashflow.json");
            File.WriteAllText(dataPath, "{}");

            var clock = TestClock.At(new DateTimeOffset(2026, 12, 1, 9, 5, 7, TimeSpan.Zero));
            var first = MigrationBackup.Create(dataPath, clock);
            var second = MigrationBackup.Create(dataPath, clock);

            Path.GetFileName(second).Should().Be("data-cashflow.backup-migration-20261201-090507-1.json");
            File.Exists(first).Should().BeTrue();
            File.Exists(second).Should().BeTrue();
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void Create_WhenSourceMissing_Throws()
    {
        var missingPath = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.json");

        var act = () => MigrationBackup.Create(missingPath, TestClock.At());

        act.Should().Throw<FileNotFoundException>();
    }
}
