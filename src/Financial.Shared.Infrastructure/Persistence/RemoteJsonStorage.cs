using System.IO.Compression;
using System.Text;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Persistence;
using Financial.Shared.Abstractions.Sync;

namespace Financial.Shared.Infrastructure.Persistence;

public sealed class RemoteJsonStorage : IJsonStorage
{
    private const string GzipExtension = ".gz";
    private const string JsonContentType = "application/json";
    private const string GzipContentType = "application/gzip";

    private readonly Func<string, byte[]> _download;
    private readonly Action<string, byte[], string> _upload;
    private readonly string _remoteFilePath;
    private readonly bool _isGzipped;
    private readonly ITelemetryTracer _tracer;

    public RemoteJsonStorage(IRemoteFileClient client, string? remoteFilePath, ITelemetryTracer? tracer = null)
        : this(
            (client ?? throw new ArgumentNullException(nameof(client))).DownloadFileContent,
            client.UploadFileContent,
            remoteFilePath,
            tracer)
    {
    }

    internal RemoteJsonStorage(
        Func<string, byte[]> download,
        Action<string, byte[], string> upload,
        string? remoteFilePath,
        ITelemetryTracer? tracer = null)
    {
        _download = download ?? throw new ArgumentNullException(nameof(download));
        _upload = upload ?? throw new ArgumentNullException(nameof(upload));
        _remoteFilePath = ResolveRemoteFilePath(remoteFilePath);
        _isGzipped = _remoteFilePath.EndsWith(GzipExtension, StringComparison.OrdinalIgnoreCase);
        _tracer = tracer ?? NoOpTelemetryTracer.Instance;
    }

    public Task<string> ReadAsync() => Task.Run(() =>
    {
        using var span = _tracer.StartSpan("RemoteStorage.Download");
        try
        {
            var content = Decode(_download(_remoteFilePath));
            span.MarkSuccess();
            return content;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    });

    public Task WriteAsync(string json) => Task.Run(() =>
    {
        using var span = _tracer.StartSpan("RemoteStorage.Upload");
        try
        {
            _upload(_remoteFilePath, Encode(json), _isGzipped ? GzipContentType : JsonContentType);
            span.MarkSuccess();
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    });

    public SyncStatus GetStatus() => SyncStatus.Idle;

    public Task FlushAsync() => Task.CompletedTask;

    private string Decode(byte[] content)
    {
        using var raw = new MemoryStream(content);
        using Stream json = _isGzipped ? new GZipStream(raw, CompressionMode.Decompress) : raw;
        using var reader = new StreamReader(json);
        try
        {
            return reader.ReadToEnd();
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException(
                $"Remote file '{_remoteFilePath}' ends in {GzipExtension} but its content is not gzip-compressed.", ex);
        }
    }

    private byte[] Encode(string json)
    {
        var utf8 = Encoding.UTF8.GetBytes(json);
        if (!_isGzipped)
            return utf8;

        using var compressed = new MemoryStream();
        using (var gzip = new GZipStream(compressed, CompressionLevel.Optimal))
            gzip.Write(utf8);
        return compressed.ToArray();
    }

    private static string ResolveRemoteFilePath(string? remoteFilePath)
    {
        if (string.IsNullOrWhiteSpace(remoteFilePath))
            throw new ArgumentException(
                "Remote file path must be configured.",
                nameof(remoteFilePath));
        return remoteFilePath;
    }
}
