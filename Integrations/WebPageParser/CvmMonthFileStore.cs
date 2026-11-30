using System.Collections.Concurrent;
using System.Net;
using Microsoft.Extensions.Logging;

namespace Financial.Integrations.WebPageParser;

public sealed record CvmMonthFileStoreSettings(string CacheDirectory, TimeSpan RevalidateAfter, TimeSpan FailureRetryDelay, int KeepMonths);

public sealed record CvmMonthFile(string FileName, string? LocalPath, DateTime Version)
{
    public bool IsPublished => LocalPath is not null;
}

public sealed class CvmMonthFileStore
{
    public const string HttpClientName = "CvmDailyReport";

    private const string Operation = "DownloadCvmMonthFile";
    private const string StagingSuffix = ".download";
    private static readonly TimeSpan KeepOlderMonthsAfterUse = TimeSpan.FromDays(1);

    private readonly HttpClient _client;
    private readonly CvmMonthFileStoreSettings _settings;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<CvmMonthFileStore> _logger;
    private readonly ConcurrentDictionary<string, Lazy<Task<CvmMonthFile>>> _downloads = new();
    private readonly ConcurrentDictionary<string, RememberedFailure> _failures = new();
    private readonly ConcurrentDictionary<string, DateTime> _versions = new();
    private readonly ConcurrentDictionary<string, DateTimeOffset> _lastUsed = new();

    public CvmMonthFileStore(
        HttpClient client,
        CvmMonthFileStoreSettings settings,
        TimeProvider timeProvider,
        ILogger<CvmMonthFileStore> logger)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Task<CvmMonthFile> GetAsync(int year, int month)
    {
        var fileName = CvmDailyReport.MonthFileName(year, month);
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

            if (failure.IsNotPublished)
            {
                return Task.FromResult(NotPublished(fileName));
            }

            return Task.FromException<CvmMonthFile>(new CvmReportException(CvmReportFailure.Unavailable, fileName));
        }

        if (!isCached)
        {
            return SharedDownload(fileName, path);
        }

        if (now - File.GetLastWriteTimeUtc(path) >= _settings.RevalidateAfter)
        {
            _ = SharedDownload(fileName, path);
        }

        return Task.FromResult(CachedFile(fileName, path));
    }

    private Task<CvmMonthFile> SharedDownload(string fileName, string path) =>
        _downloads.GetOrAdd(fileName, _ => new Lazy<Task<CvmMonthFile>>(() => DownloadOnceAsync(fileName, path))).Value;

    private async Task<CvmMonthFile> DownloadOnceAsync(string fileName, string path)
    {
        await Task.Yield();
        try
        {
            return await DownloadAsync(fileName, path).ConfigureAwait(false);
        }
        finally
        {
            _downloads.TryRemove(fileName, out _);
        }
    }

    private async Task<CvmMonthFile> DownloadAsync(string fileName, string path)
    {
        var isCached = File.Exists(path);
        var stagedPath = path + StagingSuffix;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, CvmDailyReport.BaseAddress + fileName);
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
                    Remember(fileName, isNotPublished: true);
                    return isCached ? CachedFile(fileName, path) : NotPublished(fileName);
            }

            response.EnsureSuccessStatusCode();
            Directory.CreateDirectory(_settings.CacheDirectory);
            await using (var staged = File.Create(stagedPath))
            {
                await response.Content.CopyToAsync(staged).ConfigureAwait(false);
            }

            File.Move(stagedPath, path, overwrite: true);
            TouchRevalidationClock(path);
            _versions[fileName] = File.GetLastWriteTimeUtc(path);
            RemoveMonthsBeforeTheKeptWindow(except: fileName);
            return CachedFile(fileName, path);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException)
        {
            DeleteQuietly(stagedPath);
            Remember(fileName, isNotPublished: false);
            _logger.LogWarning("{Operation} could not download {MonthFile} after {ErrorType}", Operation, fileName, ex.GetType().Name);
            return isCached ? CachedFile(fileName, path) : throw new CvmReportException(CvmReportFailure.Unavailable, fileName);
        }
    }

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

    private CvmMonthFile CachedFile(string fileName, string path) =>
        new(fileName, path, _versions.GetOrAdd(fileName, _ => File.GetLastWriteTimeUtc(path)));

    private static CvmMonthFile NotPublished(string fileName) => new(fileName, null, DateTime.MinValue);

    private void TouchRevalidationClock(string path) =>
        File.SetLastWriteTimeUtc(path, _timeProvider.GetUtcNow().UtcDateTime);

    private void Remember(string fileName, bool isNotPublished) =>
        _failures[fileName] = new RememberedFailure(_timeProvider.GetUtcNow() + _settings.FailureRetryDelay, isNotPublished);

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

    private sealed record RememberedFailure(DateTimeOffset RetryAfter, bool IsNotPublished);
}
