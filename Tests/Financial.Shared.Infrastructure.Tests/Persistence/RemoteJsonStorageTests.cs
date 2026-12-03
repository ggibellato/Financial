using System.IO.Compression;
using System.Text;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Infrastructure.Persistence;
using Financial.TestUtilities;
using FluentAssertions;

namespace Financial.Shared.Infrastructure.Tests.Persistence;

[Trait("Category", "Integration")]
public class RemoteJsonStorageTests
{
    private const string PlainPath = "Pessoais/Gleison/Financeiros/data.json";
    private const string GzipPath = "Pessoais/Gleison/Financeiros/data.json.gz";

    private readonly RecordingTelemetryTracer _tracer;

    public RemoteJsonStorageTests()
    {
        _tracer = new RecordingTelemetryTracer();
    }

    private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    private static byte[] Gzip(string text)
    {
        using var compressed = new MemoryStream();
        using (var gzip = new GZipStream(compressed, CompressionMode.Compress))
            gzip.Write(Utf8(text));
        return compressed.ToArray();
    }

    private static string Gunzip(byte[] content)
    {
        using var gzip = new GZipStream(new MemoryStream(content), CompressionMode.Decompress);
        using var reader = new StreamReader(gzip);
        return reader.ReadToEnd();
    }

    [Fact]
    public void Constructor_WithBlankDriveFilePath_ThrowsArgumentException()
    {
        Action act = () => new RemoteJsonStorage(_ => Utf8("content"), (_, _, _) => { }, "");

        act.Should().Throw<ArgumentException>().WithParameterName("remoteFilePath");
    }

    [Fact]
    public async Task ReadAsync_PlainPath_ReturnsTheDownloadedUtf8Text()
    {
        string? capturedPath = null;
        var storage = new RemoteJsonStorage(
            path => { capturedPath = path; return Utf8("{\"data\":\"Poupança\"}"); },
            (_, _, _) => throw new InvalidOperationException("upload should not be called"),
            PlainPath);

        var result = await storage.ReadAsync();

        result.Should().Be("{\"data\":\"Poupança\"}");
        capturedPath.Should().Be(PlainPath);
    }

    [Fact]
    public async Task WriteAsync_PlainPath_UploadsUtf8JsonAsApplicationJson()
    {
        string? capturedPath = null;
        byte[]? capturedContent = null;
        string? capturedContentType = null;
        var storage = new RemoteJsonStorage(
            _ => throw new InvalidOperationException("download should not be called"),
            (path, content, contentType) => { capturedPath = path; capturedContent = content; capturedContentType = contentType; },
            PlainPath);

        await storage.WriteAsync("{\"written\":true}");

        capturedPath.Should().Be(PlainPath);
        capturedContent.Should().Equal(Utf8("{\"written\":true}"));
        capturedContentType.Should().Be("application/json");
    }

    [Fact]
    public async Task ReadAsync_GzPath_ReturnsTheDecompressedJson()
    {
        var storage = new RemoteJsonStorage(_ => Gzip("{\"data\":\"Poupança\"}"), (_, _, _) => { }, GzipPath);

        var result = await storage.ReadAsync();

        result.Should().Be("{\"data\":\"Poupança\"}");
    }

    [Theory]
    [InlineData(GzipPath)]
    [InlineData("data.JSON.GZ")]
    public async Task WriteAsync_GzPath_UploadsGzippedJsonAsApplicationGzip(string path)
    {
        byte[]? capturedContent = null;
        string? capturedContentType = null;
        var storage = new RemoteJsonStorage(
            _ => [],
            (_, content, contentType) => { capturedContent = content; capturedContentType = contentType; },
            path);

        await storage.WriteAsync("{\"written\":true}");

        capturedContent!.Take(2).Should().Equal(0x1F, 0x8B);
        Gunzip(capturedContent!).Should().Be("{\"written\":true}");
        capturedContentType.Should().Be("application/gzip");
    }

    [Fact]
    public async Task ReadAsync_GzPathHoldingPlainJson_Throws()
    {
        var storage = new RemoteJsonStorage(_ => Utf8("{\"data\":true}"), (_, _, _) => { }, GzipPath);

        var act = async () => await storage.ReadAsync();

        await act.Should().ThrowAsync<InvalidDataException>();
    }

    [Fact]
    public async Task ReadAsync_RecordsGoogleDriveDownloadSpan()
    {
        var storage = new RemoteJsonStorage(_ => Utf8("{\"data\":true}"), (_, _, _) => { }, PlainPath, _tracer);

        await storage.ReadAsync();

        var span = _tracer.Spans.Should().ContainSingle().Which;
        span.Name.Should().Be("RemoteStorage.Download");
        span.Attributes[TelemetryAttributeKeys.OperationResult].Should().Be(TelemetryOperationResults.Success);
    }

    [Fact]
    public async Task WriteAsync_RecordsGoogleDriveUploadSpan()
    {
        var storage = new RemoteJsonStorage(_ => Utf8("{\"data\":true}"), (_, _, _) => { }, PlainPath, _tracer);

        await storage.WriteAsync("{\"written\":true}");

        var span = _tracer.Spans.Should().ContainSingle().Which;
        span.Name.Should().Be("RemoteStorage.Upload");
        span.Attributes[TelemetryAttributeKeys.OperationResult].Should().Be(TelemetryOperationResults.Success);
    }

    [Fact]
    public async Task ReadAsync_WhenDownloadThrows_RecordsFailedSpanWithException()
    {
        var storage = new RemoteJsonStorage(
            _ => throw new InvalidOperationException("boom"),
            (_, _, _) => { },
            PlainPath,
            _tracer);

        var act = async () => await storage.ReadAsync();

        await act.Should().ThrowAsync<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("RemoteStorage.Download");
    }

    [Fact]
    public async Task WriteAsync_WhenUploadThrows_RecordsFailedSpanWithException()
    {
        var storage = new RemoteJsonStorage(
            _ => Utf8("{}"),
            (_, _, _) => throw new InvalidOperationException("boom"),
            PlainPath,
            _tracer);

        var act = async () => await storage.WriteAsync("{}");

        await act.Should().ThrowAsync<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("RemoteStorage.Upload");
    }
}
