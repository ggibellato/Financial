using System.Globalization;

namespace Financial.Shared.Infrastructure.Persistence;

public static class MigrationBackup
{
    private const string BackupTimestampFormat = "yyyyMMdd-HHmmss";

    public static string Create(string dataPath, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (!File.Exists(dataPath))
        {
            throw new FileNotFoundException($"Data file not found at '{dataPath}'.", dataPath);
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(dataPath))!;
        var name = Path.GetFileNameWithoutExtension(dataPath);
        var extension = Path.GetExtension(dataPath);
        var timestamp = clock.GetLocalNow().ToString(BackupTimestampFormat, CultureInfo.InvariantCulture);
        var backupPath = Path.Combine(directory, $"{name}.backup-migration-{timestamp}{extension}");

        var suffix = 1;
        while (File.Exists(backupPath))
        {
            backupPath = Path.Combine(directory, $"{name}.backup-migration-{timestamp}-{suffix}{extension}");
            suffix++;
        }

        File.Copy(dataPath, backupPath);
        return backupPath;
    }
}
