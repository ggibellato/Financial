using System.Text.Json;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Models;
using Financial.Shared.Abstractions.Persistence;

namespace Financial.CashFlow.Infrastructure.Persistence;

/// <summary>
/// Reads/writes the local calendar-connection credentials file - separate from
/// <c>data-cashflow.json</c>, so it is never loaded/saved through <c>ICashFlowRepository</c>.
/// Provider-agnostic: it persists whichever <see cref="ICalendarProvider"/> connection is active.
/// Falls back to a default path under <c>data/</c> when unconfigured, so the rest of the app
/// never fails to start just because this optional integration hasn't been set up yet.
/// </summary>
public sealed class CalendarConnectionStore : ICalendarConnectionStore
{
    private const string DefaultRelativePath = "data/google-calendar-credentials.json";
    private const string TemporaryFileSuffix = ".tmp";

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.General)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly string _filePath;
    private readonly ISavePermission _savePermission;

    // Save replaces the file by renaming over it, which Windows refuses while a reader has it open,
    // and the sync-status poll reads it while background syncs save; one gate per store serialises them.
    private readonly object _fileGate = new();

    public CalendarConnectionStore(string? filePath, ISavePermission savePermission)
    {
        _savePermission = savePermission ?? throw new ArgumentNullException(nameof(savePermission));
        var resolvedPath = string.IsNullOrWhiteSpace(filePath) ? DefaultRelativePath : filePath;
        _filePath = ResolveRelativeToBaseDirectory(resolvedPath);
    }

    public CalendarConnection? Load()
    {
        lock (_fileGate)
        {
            if (!File.Exists(_filePath))
            {
                return null;
            }

            var json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize<CalendarConnection>(json, SerializerOptions);
        }
    }

    public void Save(CalendarConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        if (!_savePermission.CanSave)
        {
            return;
        }

        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(connection, SerializerOptions);
        var stagedPath = _filePath + TemporaryFileSuffix;
        lock (_fileGate)
        {
            File.WriteAllText(stagedPath, json);
            File.Move(stagedPath, _filePath, overwrite: true);
        }
    }

    public void Delete()
    {
        if (!_savePermission.CanSave)
        {
            return;
        }

        lock (_fileGate)
        {
            if (File.Exists(_filePath))
            {
                File.Delete(_filePath);
            }
        }
    }

    private static string ResolveRelativeToBaseDirectory(string path) =>
        Path.IsPathRooted(path) ? path : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, path));
}
