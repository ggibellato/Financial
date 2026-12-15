using System.IO.Compression;
using System.Net;
using FluentAssertions;

namespace Financial.Api.Tests;

[Trait("Category", "Integration")]
public class SpaDeliveryHeadersTests(SpaFallbackFixture fixture) : IClassFixture<SpaFallbackFixture>
{
    private const string ScriptPath = "/assets/index-Ab12Cd34.js";
    private const string StylesheetPath = "/assets/index-Ef56Gh78.css";
    private const string AccountsPath = "/api/v1/financial/accounts";

    private readonly HttpClient _client = fixture.Client;

    [Theory]
    [InlineData(ScriptPath)]
    [InlineData(StylesheetPath)]
    public async Task HashedAsset_IsCachedForAYearAsImmutable(string path)
    {
        using var response = await _client.GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        CacheControlOf(response).Should().Be("public, max-age=31536000, immutable");
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/some/client/route")]
    [InlineData("/assets/client-route")]
    [InlineData("/app.js")]
    public async Task FileWithoutAContentHash_IsRevalidatedOnEveryUse(string path)
    {
        using var response = await _client.GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        CacheControlOf(response).Should().Be("no-cache");
    }

    [Fact]
    public async Task MissingAsset_Returns404WithoutCacheHeaders()
    {
        using var response = await _client.GetAsync("/assets/index-Removed1.js");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        CacheControlOf(response).Should().BeNull();
    }

    [Theory]
    [InlineData(ScriptPath)]
    [InlineData(StylesheetPath)]
    public async Task HashedAsset_IsCompressedWhenTheBrowserAcceptsIt(string path)
    {
        var original = await _client.GetStringAsync(path);

        using var response = await GetAcceptingGzipAsync(path);

        response.Content.Headers.ContentEncoding.Should().Equal("gzip");
        response.Headers.Vary.Should().Contain("Accept-Encoding");
        await using var body = new GZipStream(await response.Content.ReadAsStreamAsync(), CompressionMode.Decompress);
        using var reader = new StreamReader(body);
        (await reader.ReadToEndAsync()).Should().Be(original);
    }

    [Fact]
    public async Task ApiJson_IsNeitherCachedNorCompressed()
    {
        using var response = await GetAcceptingGzipAsync(AccountsPath);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        CacheControlOf(response).Should().BeNull();
        response.Content.Headers.ContentEncoding.Should().BeEmpty();
    }

    private async Task<HttpResponseMessage> GetAcceptingGzipAsync(string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("Accept-Encoding", "gzip");
        return await _client.SendAsync(request);
    }

    private static string? CacheControlOf(HttpResponseMessage response) =>
        response.Headers.NonValidated.TryGetValues("Cache-Control", out var values) ? values.ToString() : null;
}
