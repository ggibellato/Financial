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

    [Fact]
    public async Task HashedAsset_IsCachedForAYearAsImmutable()
    {
        using var response = await _client.GetAsync(ScriptPath);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl?.ToString().Should().Be("public, max-age=31536000, immutable");
    }

    [Theory]
    [InlineData("/index.html")]
    [InlineData("/some/client/route")]
    [InlineData("/assets/client-route")]
    public async Task SpaShell_IsRevalidatedOnEveryLoad(string path)
    {
        using var response = await _client.GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl?.ToString().Should().Be("no-cache");
    }

    [Fact]
    public async Task MissingAsset_Returns404WithoutCacheHeaders()
    {
        using var response = await _client.GetAsync("/assets/index-Removed1.js");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        response.Headers.CacheControl.Should().BeNull();
    }

    [Theory]
    [InlineData(ScriptPath, "gzip")]
    [InlineData(ScriptPath, "br")]
    [InlineData(StylesheetPath, "gzip")]
    public async Task ScriptsAndStylesheets_AreCompressedWhenTheBrowserAcceptsIt(string path, string encoding)
    {
        using var response = await GetAcceptingAsync(path, encoding);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentEncoding.Should().Equal(encoding);
    }

    [Fact]
    public async Task ApiJson_IsNeitherCachedNorCompressed()
    {
        using var response = await GetAcceptingAsync(AccountsPath, "gzip");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl.Should().BeNull();
        response.Content.Headers.ContentEncoding.Should().BeEmpty();
    }

    [Theory]
    [InlineData(ScriptPath)]
    [InlineData(AccountsPath)]
    [InlineData("/index.html")]
    public async Task EveryResponse_TellsTheBrowserNotToGuessItsType(string path)
    {
        using var response = await _client.GetAsync(path);

        response.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
    }

    private async Task<HttpResponseMessage> GetAcceptingAsync(string path, string encoding)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("Accept-Encoding", encoding);
        return await _client.SendAsync(request);
    }
}
