using System.Collections.Concurrent;
using System.Net;
using Microsoft.Extensions.Logging;

namespace Financial.Integrations.WebPageParser;

public sealed record CvmFileStoreSettings(string CacheDirectory, TimeSpan RevalidateAfter, TimeSpan FailureRetryDelay, int KeepMonths);

public sealed record CvmRemoteFile(Uri Source, Func<string, bool> IsReadable)
{
    public string FileName => Path.GetFileName(Source.AbsolutePath);

    public static bool AcceptsAnyFile(string path) => true;
}

public sealed record CvmCachedFile(string FileName, string? LocalPath, DateTime Version, DateTime CheckedAt)
{
    public bool IsPublished => LocalPath is not null;
}

public sealed class CvmFileStore
{
    public const string HttpClientName = "CvmDailyReport";

    private const string Operation = "DownloadCvmFile";
    private const string StagingSuffix = ".download";
    private static readonly TimeSpan KeepOlderMonthsAfterUse = TimeSpan.FromDays(1);

    private readonly HttpClient _client;
    private readonly CvmFileStoreSettings _settings;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CvmFileStore> _logger;
    private readonly ConcurrentDictionary<string, Lazy<Task<CvmCachedFile>>> _downloads = new();
    private readonly ConcurrentDictionary<string, RememberedFailure> _failures = new();
    private readonly ConcurrentDictionary<string, DateTime> _versions = new();
    private readonly ConcurrentDictionary<string, DateTimeOffset> _lastUsed = new();

    public CvmFileStore(
        HttpClient client,
        CvmFileStoreSettings settings,
        TimeProvider timeProvider,
        ILogger<CvmFileStore> logger)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Task<CvmCachedFile> GetAsync(CvmRemoteFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var fileName = file.FileName;
        var path = Path.Combine(_settings.CacheDirectory, fileName);
        var now = _timeProvider.GetUtcNow();
        var isCached = File.Exists(path);
        _lastUsed[fileName] = now;

        if (_failures.TryGetValue(fileName, out var failure) && now < failure.RetryAfter)
        {
            if (isCached)
            {
                return Task.FromResult(CachedFile(fileName, path));
            }

            return failure.Failure is { } reason
                ? Task.FromException<CvmCachedFile>(new CvmReportException(reason, fileName))
                : Task.FromResult(NotPublished(fileName));
        }

        if (!isCached)
        {
            return SharedDownload(file, path);
        }

        var cached = CachedFile(fileName, path);
        if (now - cached.CheckedAt >= _settings.RevalidateAfter)
        {
            _ = SharedDownload(file, path);
        }

        return Task.FromResult(cached);
    }

    private Task<CvmCachedFile> SharedDownload(CvmRemoteFile file, string path) =>
        _downloads.GetOrAdd(file.FileName, _ => new Lazy<Task<CvmCachedFile>>(() => DownloadOnceAsync(file, path))).Value;

    private async Task<CvmCachedFile> DownloadOnceAsync(CvmRemoteFile file, string path)
    {
        await Task.Yield();
        try
        {
            return await DownloadAsync(file, path).ConfigureAwait(false);
        }
        finally
        {
            _downloads.TryRemove(file.FileName, out _);
        }
    }

    private async Task<CvmCachedFile> DownloadAsync(CvmRemoteFile file, string path)
    {
        var fileName = file.FileName;
        var isCached = File.Exists(path);
        var stagedPath = path + StagingSuffix;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, file.Source);
            if (isCached)
            {
                request.Headers.IfModifiedSince = File.GetLastWriteTimeUtc(path);
            }

            using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
            switch (response.StatusCode)
            {
                case HttpStatusCode.NotModified when isCached:
                    TouchRevalidationClock(path);
                    return CachedFile(fileName, path);
                case HttpStatusCode.NotFound:
                    Remember(fileName, failure: null);
                    return isCached ? CachedFile(fileName, path) : NotPublished(fileName);
            }

            response.EnsureSuccessStatusCode();
            Directory.CreateDirectory(_settings.CacheDirectory);
            await using (var staged = File.Create(stagedPath))
            {
                await response.Content.CopyToAsync(staged).ConfigureAwait(false);
            }

            if (!file.IsReadable(stagedPath))
            {
                CleanUpFailure(fileName, stagedPath, CvmReportFailure.FormatNotRecognised);
                _logger.LogWarning("{Operation} discarded {CvmFile}: format not recognised", Operation, fileName);
                return CachedFileOrThrow(fileName, path, isCached, CvmReportFailure.FormatNotRecognised);
            }

            File.Move(stagedPath, path, overwrite: true);
            TouchRevalidationClock(path);
            _versions[fileName] = File.GetLastWriteTimeUtc(path);
            RemoveMonthsBeforeTheKeptWindow(except: fileName);
            return CachedFile(fileName, path);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            CleanUpFailure(fileName, stagedPath, CvmReportFailure.Unavailable);
            _logger.LogWarning("{Operation} could not download {CvmFile} after {ErrorType}", Operation, fileName, ex.GetType().Name);
            return CachedFileOrThrow(fileName, path, isCached, CvmReportFailure.Unavailable);
        }
    }

    private void CleanUpFailure(string fileName, string stagedPath, CvmReportFailure reason)
    {
        DeleteQuietly(stagedPath);
        Remember(fileName, reason);
    }

    private CvmCachedFile CachedFileOrThrow(string fileName, string path, bool isCached, CvmReportFailure reason) =>
        isCached ? CachedFile(fileName, path) : throw new CvmReportException(reason, fileName);

    private void RemoveMonthsBeforeTheKeptWindow(string except)
    {
        var now = _timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var keepFrom = new DateOnly(today.Year, today.Month, 1).AddMonths(1 - _settings.KeepMonths);
        try
        {
            foreach (var path in Directory.GetFiles(_settings.CacheDirectory, CvmDailyReport.MonthFilePattern))
            {
                var fileName = Path.GetFileName(path);
                if (fileName != except
                    && CvmDailyReport.MonthOf(fileName) is { } month && month < keepFrom
                    && !WasUsedRecently(fileName, now))
                {
                    DeleteQuietly(path);
                    _versions.TryRemove(fileName, out _);
                    _lastUsed.TryRemove(fileName, out _);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning("{Operation} could not tidy the cache after {ErrorType}", Operation, ex.GetType().Name);
        }
    }

    private bool WasUsedRecently(string fileName, DateTimeOffset now) =>
        _lastUsed.TryGetValue(fileName, out var usedAt) && now - usedAt < KeepOlderMonthsAfterUse;

    private CvmCachedFile CachedFile(string fileName, string path)
    {
        var checkedAt = File.GetLastWriteTimeUtc(path);
        return new(fileName, path, _versions.GetOrAdd(fileName, checkedAt), checkedAt);
    }

    private static CvmCachedFile NotPublished(string fileName) => new(fileName, null, DateTime.MinValue, DateTime.MinValue);

    private void TouchRevalidationClock(string path) =>
        File.SetLastWriteTimeUtc(path, _timeProvider.GetUtcNow().UtcDateTime);

    private void Remember(string fileName, CvmReportFailure? failure) =>
        _failures[fileName] = new RememberedFailure(_timeProvider.GetUtcNow() + _settings.FailureRetryDelay, failure);

    private static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private sealed record RememberedFailure(DateTimeOffset RetryAfter, CvmReportFailure? Failure);
}
