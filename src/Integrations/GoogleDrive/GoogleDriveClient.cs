#nullable enable
using Financial.Integrations.GoogleCore;
using Financial.Integrations.GoogleDrive.DTO;
using Google;
using Google.Apis.Download;
using Google.Apis.Drive.v3;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace Financial.Integrations.GoogleDrive;

internal sealed class GoogleDriveClient
{
    private static readonly string[] ReadOnlyScopes = { DriveService.Scope.DriveReadonly };
    private static readonly string[] ReadWriteScopes = { DriveService.Scope.Drive };
    private const string ShortcutMimeType = "application/vnd.google-apps.shortcut";

    private readonly Func<string[], DriveService> _serviceFactory;
    private readonly Func<TimeSpan, CancellationToken, Task>? _delay;
    private readonly Dictionary<string, string> _fileIdCache = new();
    private readonly Action<string>? _retryLog;

    private DriveService? _readOnlyService;
    private DriveService? _readWriteService;

    internal GoogleDriveClient(GoogleCredentialFactory credentialFactory, ILogger? logger = null)
        : this(scopes => new DriveService(GoogleCredentialFactory.CreateInitializer(credentialFactory.Create(scopes))), logger)
    {
    }

    internal GoogleDriveClient(
        Func<string[], DriveService> serviceFactory,
        ILogger? logger = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _serviceFactory = serviceFactory;
        _delay = delay;
        // GoogleRetryPolicy's messages carry only retry counters and wait times - safe to log verbatim.
        _retryLog = logger is null ? null : message => logger.LogWarning("Google Drive {RetryDetail}", message);
    }

    internal async Task<List<SpreadSheetDTO>> GetFilesAsync()
    {
        return await GoogleRetryPolicy.ExecuteWithRetryAsync(async () =>
        {
            var service = GetReadOnlyService();
            var request = service.Files.List();
            request.PageSize = 100;
            request.Fields = "nextPageToken, files(webViewLink, name, id)";
            var response = await request.ExecuteAsync();
            return response.Files
                .Select(f => new SpreadSheetDTO { Name = f.Name, Id = f.Id })
                .ToList();
        }, logger: _retryLog, delay: _delay);
    }

    internal byte[] DownloadFileContent(string drivePath)
    {
        if (string.IsNullOrWhiteSpace(drivePath))
        {
            throw new ArgumentException("Drive path must be provided.", nameof(drivePath));
        }

        var service = GetReadOnlyService();
        var fileId = ResolveFileId(service, drivePath);

        return GoogleRetryPolicy.ExecuteWithRetry(() =>
        {
            using var stream = new MemoryStream();
            var progress = service.Files.Get(fileId).DownloadWithStatus(stream);
            if (progress.Status != DownloadStatus.Completed)
            {
                throw progress.Exception
                    ?? new InvalidOperationException($"Failed to download '{drivePath}' (status: {progress.Status}).");
            }

            return stream.ToArray();
        }, logger: _retryLog, delay: _delay);
    }

    internal void UploadFileContent(string drivePath, byte[] content, string contentType)
    {
        if (string.IsNullOrWhiteSpace(drivePath))
        {
            throw new ArgumentException("Drive path must be provided.", nameof(drivePath));
        }

        var service = GetReadWriteService();
        var fileId = ResolveFileId(service, drivePath);
        var uploadUri = SimpleUploadUri(service, fileId);

        GoogleRetryPolicy.ExecuteWithRetry(
            () => SendSimpleUpload(service, uploadUri, drivePath, content, contentType),
            logger: _retryLog,
            delay: _delay);
    }

    private static bool SendSimpleUpload(DriveService service, Uri uploadUri, string drivePath, byte[] content, string contentType)
    {
        using var request = new HttpRequestMessage(HttpMethod.Patch, uploadUri) { Content = new ByteArrayContent(content) };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using var response = service.HttpClient.SendAsync(request).GetAwaiter().GetResult();
        if (!response.IsSuccessStatusCode)
        {
            throw new GoogleApiException(service.Name, $"Failed to upload file to '{drivePath}'.")
            {
                HttpStatusCode = response.StatusCode,
                Error = service.DeserializeError(response).GetAwaiter().GetResult()
            };
        }

        return true;
    }

    private static Uri SimpleUploadUri(DriveService service, string fileId) => new(
        new Uri(service.BaseUri),
        $"/upload/{service.BasePath}files/{Uri.EscapeDataString(fileId)}?uploadType=media&supportsAllDrives=true");

    private DriveService GetReadOnlyService() => _readOnlyService ??= _serviceFactory(ReadOnlyScopes);

    private DriveService GetReadWriteService() => _readWriteService ??= _serviceFactory(ReadWriteScopes);

    private string ResolveFileId(DriveService service, string drivePath)
    {
        if (_fileIdCache.TryGetValue(drivePath, out var cachedFileId))
        {
            return cachedFileId;
        }

        var segments = drivePath.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0)
        {
            throw new ArgumentException("Drive path must include at least one segment.", nameof(drivePath));
        }

        var segment = segments.Last();
        var file = GoogleRetryPolicy.ExecuteWithRetry(() => FindFileByName(service, segment), logger: _retryLog, delay: _delay)
            ?? throw new FileNotFoundException($"Drive path segment '{segment}' not found in '{drivePath}'.");

        var fileId = ResolveShortcutTargetId(file);
        _fileIdCache[drivePath] = fileId;
        return fileId;
    }

    private static Google.Apis.Drive.v3.Data.File? FindFileByName(DriveService service, string name)
    {
        var listRequest = service.Files.List();
        listRequest.PageSize = 10;
        listRequest.Fields = "files(id, name, mimeType, shortcutDetails(targetId, targetMimeType))";
        listRequest.Q = $"name = '{EscapeQuery(name)}' and trashed = false";
        listRequest.SupportsAllDrives = true;
        listRequest.IncludeItemsFromAllDrives = true;
        listRequest.Spaces = "drive";

        var result = listRequest.Execute();
        if (result.Files.Count > 1)
        {
            throw new InvalidOperationException($"Multiple files '{name}' found when only one was expected.");
        }

        return result.Files.FirstOrDefault();
    }

    private static string ResolveShortcutTargetId(Google.Apis.Drive.v3.Data.File file)
    {
        if (file.MimeType == ShortcutMimeType && !string.IsNullOrWhiteSpace(file.ShortcutDetails?.TargetId))
        {
            return file.ShortcutDetails.TargetId;
        }

        return file.Id;
    }

    private static string EscapeQuery(string value) => value.Replace("'", "\\'");
}
