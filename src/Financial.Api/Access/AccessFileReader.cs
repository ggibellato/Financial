using Microsoft.Extensions.Options;

namespace Financial.Api.Access;

internal sealed class AccessFileReader
{
    private readonly string _path;
    private readonly ILogger<AccessFileReader> _logger;
    private readonly Lock _reading = new();

    private (AccessFile File, DateTime WrittenUtc, long Length)? _lastRead;
    private AccessFileProblem? _problem;

    public AccessFileReader(IOptions<AccessOptions> options, ILogger<AccessFileReader> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        _path = options.Value.FilePath;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public AccessFile? Current()
    {
        lock (_reading)
        {
            var problem = ReadWhenChanged();
            if (problem is not null)
            {
                _lastRead = null;
            }

            LogWhenDifferent(problem);
            _problem = problem;
            return _lastRead?.File;
        }
    }

    private AccessFileProblem? ReadWhenChanged()
    {
        try
        {
            var info = new FileInfo(_path);
            var (writtenUtc, length) = (info.LastWriteTimeUtc, info.Length);
            if (_lastRead is { } last && last.WrittenUtc == writtenUtc && last.Length == length)
            {
                return null;
            }

            if (!AccessFile.TryRead(File.ReadAllText(_path), out var file, out var problem))
            {
                return problem;
            }

            _lastRead = (file, writtenUtc, length);
            return null;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return AccessFileProblem.Missing;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return AccessFileProblem.Unreadable;
        }
    }

    private void LogWhenDifferent(AccessFileProblem? problem)
    {
        if (problem == _problem)
        {
            return;
        }

        if (problem is null)
        {
            _logger.LogInformation("The access file was read and can be used again");
            return;
        }

        _logger.LogError("The access file (Access:FilePath) can't be used, so every request is refused: {AccessFileProblem}", problem);
    }
}
