using System.Net;
using System.Net.Http;
using System.Text;
using Financial.Integrations.GoogleDrive;
using Financial.Shared.Abstractions.Resilience;
using FluentAssertions;
using Google;
using Google.Apis.Auth.OAuth2.Responses;

namespace Financial.GoogleIntegrations.Tests;

[Trait("Category", "Unit")]
public class GoogleDriveClientContractTests
{
    private const string FileListJson = """{"files":[{"id":"file-1","name":"data.json"}]}""";

    private readonly List<TimeSpan> _requestedDelays = [];

    private (GoogleDriveClient Client, FakeGoogleApiHandler Handler) CreateClient(Func<RecordedRequest, HttpResponseMessage> respond)
    {
        var handler = new FakeGoogleApiHandler(respond);
        var client = new GoogleDriveClient(_ => handler.CreateService(), delay: (delay, _) =>
        {
            _requestedDelays.Add(delay);
            return Task.CompletedTask;
        });
        return (client, handler);
    }

    private static HttpResponseMessage Ok(string content) => new(HttpStatusCode.OK) { Content = new StringContent(content) };

    private static HttpResponseMessage ListThenMedia(
        RecordedRequest request,
        string listJson = FileListJson,
        string mediaContent = "x",
        HttpStatusCode? mediaFailure = null)
    {
        if (request.Query("alt") != "media")
        {
            return FakeGoogleApiHandler.Json(HttpStatusCode.OK, listJson);
        }

        return mediaFailure is { } status ? FakeGoogleApiHandler.Error(status) : Ok(mediaContent);
    }

    [Fact]
    public async Task GetFiles_ReturnsNamesAndIds()
    {
        var (client, handler) = CreateClient(_ => FakeGoogleApiHandler.Json(
            HttpStatusCode.OK, """{"files":[{"id":"a","name":"one.json"},{"id":"b","name":"two.json"}]}"""));

        var files = await client.GetFilesAsync();

        files.Select(f => (f.Id, f.Name)).Should().Equal(("a", "one.json"), ("b", "two.json"));
        handler.FileLists.Single().Query("fields").Should().Be("nextPageToken, files(webViewLink, name, id)");
    }

    [Fact]
    public void Download_ResolvesByNameThenReadsContent()
    {
        var (client, handler) = CreateClient(r => ListThenMedia(r, FileListJson, "{\"balance\":12.5}"));

        var content = client.DownloadFileContent("data.json");

        content.Should().Equal(Encoding.UTF8.GetBytes("{\"balance\":12.5}"));
        handler.FileLists.Single().Query("q").Should().Be("name = 'data.json' and trashed = false");
        handler.MediaDownloads.Single().Uri.AbsolutePath.Should().EndWith("/files/file-1");
    }

    [Fact]
    public void Download_NameWithApostrophe_EscapesTheQuery()
    {
        var (client, handler) = CreateClient(r => ListThenMedia(r));

        client.DownloadFileContent("Bob's data.json");

        handler.FileLists.Single().Query("q").Should().Be("name = 'Bob\\'s data.json' and trashed = false");
    }

    [Theory]
    [InlineData("folder/sub/data.json")]
    [InlineData("folder\\sub\\data.json")]
    public void Download_UsesTheLastPathSegment(string path)
    {
        var (client, handler) = CreateClient(r => ListThenMedia(r));

        client.DownloadFileContent(path);

        handler.FileLists.Single().Query("q").Should().Be("name = 'data.json' and trashed = false");
    }

    [Fact]
    public void Download_ShortcutResolvesToItsTarget()
    {
        const string shortcut = """
            {"files":[{"id":"shortcut-id","name":"data.json","mimeType":"application/vnd.google-apps.shortcut","shortcutDetails":{"targetId":"target-id"}}]}
            """;
        var (client, handler) = CreateClient(r => ListThenMedia(r, shortcut, "x"));

        client.DownloadFileContent("data.json");

        handler.MediaDownloads.Single().Uri.AbsolutePath.Should().EndWith("/files/target-id");
    }

    [Fact]
    public void Download_CachesTheResolvedFileId()
    {
        var (client, handler) = CreateClient(r => ListThenMedia(r));

        client.DownloadFileContent("data.json");
        client.DownloadFileContent("data.json");

        handler.FileLists.Should().ContainSingle();
        handler.MediaDownloads.Should().HaveCount(2);
    }

    [Fact]
    public void Download_NoMatch_ThrowsFileNotFound()
    {
        var (client, _) = CreateClient(_ => FakeGoogleApiHandler.Json(HttpStatusCode.OK, """{"files":[]}"""));

        var act = () => client.DownloadFileContent("missing.json");

        act.Should().Throw<FileNotFoundException>().WithMessage("*missing.json*");
    }

    [Fact]
    public void Download_MultipleMatches_ThrowsInvalidOperation()
    {
        var (client, _) = CreateClient(_ => FakeGoogleApiHandler.Json(
            HttpStatusCode.OK, """{"files":[{"id":"1","name":"data.json"},{"id":"2","name":"data.json"}]}"""));

        var act = () => client.DownloadFileContent("data.json");

        act.Should().Throw<InvalidOperationException>().WithMessage("*data.json*");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void DownloadAndUpload_BlankPath_ThrowArgumentException(string path)
    {
        var (client, handler) = CreateClient(_ => FakeGoogleApiHandler.Error(HttpStatusCode.InternalServerError));

        var download = () => client.DownloadFileContent(path);
        var upload = () => client.UploadFileContent(path, [1], "application/gzip");

        download.Should().Throw<ArgumentException>();
        upload.Should().Throw<ArgumentException>();
        handler.Requests.Should().BeEmpty();
    }

    [Fact]
    public void Upload_SendsTheBytesInOneSimpleUploadToTheResolvedFile()
    {
        byte[] gzipped = [0x1F, 0x8B, 0x08, 0x00, 0xFF];
        var (client, handler) = CreateClient(UploadResponder(HttpStatusCode.OK));

        client.UploadFileContent("data.json.gz", gzipped, "application/gzip");

        var upload = handler.Requests.Should().ContainSingle(r => r.Uri.AbsolutePath.StartsWith("/upload/")).Which;
        upload.Method.Should().Be(HttpMethod.Patch);
        upload.Uri.AbsolutePath.Should().Be("/upload/drive/v3/files/file-1");
        upload.Query("uploadType").Should().Be("media");
        upload.MediaType.Should().Be("application/gzip");
        upload.BodyBytes.Should().Equal(gzipped);
    }

    [Fact]
    public void Upload_RejectedByDrive_ThrowsGoogleApiExceptionNamingThePath()
    {
        var (client, _) = CreateClient(UploadResponder(HttpStatusCode.BadRequest));

        var act = () => client.UploadFileContent("data.json", [1], "application/json");

        act.Should().Throw<GoogleApiException>().WithMessage("*data.json*")
            .Which.HttpStatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public void Upload_RateLimitedOnce_RetriesAfterTheFirstBackoff()
    {
        var uploads = 0;
        var (client, handler) = CreateClient(request => request.Uri.AbsolutePath.StartsWith("/upload/") && ++uploads == 1
            ? FakeGoogleApiHandler.Error(HttpStatusCode.TooManyRequests)
            : UploadResponder(HttpStatusCode.OK)(request));

        client.UploadFileContent("data.json", [1], "application/json");

        handler.Requests.Count(r => r.Uri.AbsolutePath.StartsWith("/upload/")).Should().Be(2);
        _requestedDelays.Should().Equal(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void FileClient_ServiceUnavailableOnUpload_ThrowsTransientStorageException()
    {
        var (client, _) = CreateClient(UploadResponder(HttpStatusCode.ServiceUnavailable));
        var fileClient = new GoogleDriveFileClient(client);

        var act = () => fileClient.UploadFileContent("data.json", [1], "application/json");

        act.Should().Throw<TransientStorageException>().WithInnerException<GoogleApiException>();
    }

    [Fact]
    public async Task GetFiles_RateLimitedOnce_RetriesAfterTheFirstBackoff()
    {
        var lists = 0;
        var (client, handler) = CreateClient(_ => ++lists == 1
            ? FakeGoogleApiHandler.Error(HttpStatusCode.TooManyRequests)
            : FakeGoogleApiHandler.Json(HttpStatusCode.OK, FileListJson));

        var files = await client.GetFilesAsync();

        files.Should().ContainSingle();
        handler.FileLists.Should().HaveCount(2);
        _requestedDelays.Should().Equal(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void Resolve_RateLimitedEveryTime_ThrowsTheRateLimitMessageWithoutWaiting()
    {
        var (client, handler) = CreateClient(_ => FakeGoogleApiHandler.Error(HttpStatusCode.TooManyRequests));

        var act = () => client.DownloadFileContent("data.json");

        act.Should().Throw<HttpRequestException>().WithMessage("*rate limit*");
        _requestedDelays.Should().HaveCount(handler.Requests.Count - 1).And.OnlyContain(delay => delay > TimeSpan.Zero);
    }

    [Fact]
    public void FileClient_NotFoundOnMedia_PropagatesTheGoogleApiException()
    {
        var (client, _) = CreateClient(r => ListThenMedia(r, mediaFailure: HttpStatusCode.NotFound));
        var fileClient = new GoogleDriveFileClient(client);

        var act = () => fileClient.DownloadFileContent("data.json");

        act.Should().Throw<GoogleApiException>().Which.HttpStatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public void FileClient_ServiceUnavailableOnMedia_ThrowsTransientStorageExceptionWithoutRetrying()
    {
        var (client, handler) = CreateClient(r => ListThenMedia(r, mediaFailure: HttpStatusCode.ServiceUnavailable));
        var fileClient = new GoogleDriveFileClient(client);

        var act = () => fileClient.DownloadFileContent("data.json");

        act.Should().Throw<TransientStorageException>().WithInnerException<GoogleApiException>();
        handler.MediaDownloads.Should().ContainSingle();
        _requestedDelays.Should().BeEmpty();
    }

    [Fact]
    public void FileClient_CredentialRejected_PropagatesInvalidGrantUnchangedAndUnretried()
    {
        var (client, handler) = CreateClient(_ => throw new TokenResponseException(new TokenErrorResponse { Error = "invalid_grant" }));
        var fileClient = new GoogleDriveFileClient(client);

        var act = () => fileClient.DownloadFileContent("data.json");

        act.Should().Throw<TokenResponseException>().Which.Error.Error.Should().Be("invalid_grant");
        handler.Requests.Should().ContainSingle();
        _requestedDelays.Should().BeEmpty();
    }

    private static Func<RecordedRequest, HttpResponseMessage> UploadResponder(HttpStatusCode uploadStatus) => request =>
    {
        if (!request.Uri.AbsolutePath.StartsWith("/upload/"))
        {
            return FakeGoogleApiHandler.Json(HttpStatusCode.OK, FileListJson);
        }

        return uploadStatus == HttpStatusCode.OK
            ? FakeGoogleApiHandler.Json(HttpStatusCode.OK, """{"id":"file-1"}""")
            : FakeGoogleApiHandler.Error(uploadStatus);
    };
}
