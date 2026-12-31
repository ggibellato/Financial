using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Financial.Api.Tests.Access;
using Financial.TestUtilities;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Financial.Api.Tests;

[Trait("Category", "Integration")]
public sealed class RequestCaptureTraceTests : IDisposable
{
    private const string ExpensesUrl = "/api/v1/financial/expenses";
    private const string BodyTag = "http.request.body";
    private const string CaptureEnabledSetting = "Observability:RequestCapture:Enabled";

    private readonly ConcurrentDictionary<ActivityTraceId, Activity> _stoppedRequests = new();
    private readonly ActivityListener _listener;

    public RequestCaptureTraceTests()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Microsoft.AspNetCore",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            SampleUsingParentId = (ref ActivityCreationOptions<string> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => _stoppedRequests[activity.TraceId] = activity
        };
        ActivitySource.AddActivityListener(_listener);
    }

    public void Dispose() => _listener.Dispose();

    [Fact]
    public async Task PostExpense_RecordsAmountAndDescription_AndMasksSecrets_StillProcessingTheRequest()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();
        const string body = """
            {"date":"2026-07-15","description":"Weekly groceries","value":54.32,
             "categoryId":"8f3b1c1a-2e3a-4b1a-9a7f-600000000008",
             "paymentSourceBankId":"8f3b1c1a-2e3a-4b1a-9a7f-100000000001",
             "apiToken":"super-secret-value","notes":"Bearer abc.def"}
            """;

        var (response, activity) = await SendAsync(client, body, authorization: "Bearer leaked-token");

        response.StatusCode.Should().Be(HttpStatusCode.OK, "the captured body must still reach model binding");
        var recordedBody = activity.GetTagItem(BodyTag).Should().BeOfType<string>().Subject;
        recordedBody.Should().Contain("\"value\":54.32").And.Contain("\"description\":\"Weekly groceries\"");
        recordedBody.Should().Contain("\"apiToken\":\"[REDACTED]\"").And.Contain("\"notes\":\"[REDACTED]\"");
        recordedBody.Should().NotContain("super-secret-value").And.NotContain("abc.def");
        activity.GetTagItem("http.request.header.content-type").Should().Be("application/json");
        activity.TagObjects.Select(tag => tag.Value?.ToString()).Should().NotContain(
            value => value != null && value.Contains("leaked-token"));
    }

    [Fact]
    public async Task PostExpense_RecordsNothingThatWasTyped_WithTheSettingsOfTheInstalledApp()
    {
        var settingsFolder = Path.Combine(RepoRoot.Find(), "src", "Financial.Api");
        var installedApp = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(settingsFolder, "appsettings.json"))
            .AddJsonFile(Path.Combine(settingsFolder, "appsettings.Production.json"))
            .Build();
        await using var factory = CreateFactory().WithWebHostBuilder(builder =>
            builder.UseSetting(CaptureEnabledSetting, installedApp[CaptureEnabledSetting]));
        using var client = factory.CreateClient();

        var (response, activity) = await SendAsync(client, ValidExpense.Json);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        activity.TagObjects.Select(tag => tag.Value?.ToString()).Should().NotContain(
            value => value != null && (value.Contains("54.32") || value.Contains(ValidExpense.Description)));
    }

    [Fact]
    public async Task PostExpense_OmitsBody_WhenLargerThanTheConfiguredLimit()
    {
        await using var factory = CreateFactory(maxBodyBytes: 64);
        using var client = factory.CreateClient();
        var body = $$"""{"description":"{{new string('x', 100)}}","password":"hunter2"}""";

        var (_, activity) = await SendAsync(client, body);

        activity.GetTagItem(BodyTag).Should().Be("[omitted: larger than 64 bytes]");
        activity.GetTagItem("http.request.body.size").Should().Be((long)Encoding.UTF8.GetByteCount(body));
    }

    [Fact]
    public async Task PostExpense_StillSaves_WhenBodyRepeatsAKey()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();
        const string body = """
            {"date":"2026-07-15","description":"First","description":"Second","value":12.5,
             "categoryId":"8f3b1c1a-2e3a-4b1a-9a7f-600000000008",
             "paymentSourceBankId":"8f3b1c1a-2e3a-4b1a-9a7f-100000000001"}
            """;

        var (response, activity) = await SendAsync(client, body);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        activity.GetTagItem(BodyTag).Should().Be("[REDACTED: invalid JSON]");
    }

    [Fact]
    public async Task PostExpense_OmitsBody_WhenChunkedBodyIsLargerThanTheConfiguredLimit()
    {
        await using var factory = CreateFactory(maxBodyBytes: 64);
        using var client = factory.CreateClient();
        var body = $$"""{"description":"{{new string('x', 100)}}","password":"hunter2"}""";

        var (_, activity) = await SendAsync(client, body, chunked: true);

        activity.GetTagItem(BodyTag).Should().Be("[omitted: larger than 64 bytes]");
        activity.GetTagItem("http.request.body.size").Should().BeNull();
    }

    private async Task<(HttpResponseMessage Response, Activity Activity)> SendAsync(
        HttpClient client, string body, string? authorization = null, bool chunked = false)
    {
        var traceId = ActivityTraceId.CreateRandom();
        using var request = new HttpRequestMessage(HttpMethod.Post, ExpensesUrl)
        {
            Content = chunked
                ? new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes(body)))
                : new StringContent(body, Encoding.UTF8)
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Headers.TransferEncodingChunked = chunked;
        request.Headers.Add("traceparent", $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01");
        if (authorization != null)
        {
            request.Headers.TryAddWithoutValidation("Authorization", authorization);
        }

        var response = await client.SendAsync(request);
        await Eventually.HoldsAsync(() => _stoppedRequests.ContainsKey(traceId));
        return (response, _stoppedRequests[traceId]);
    }

    private static WebApplicationFactory<Program> CreateFactory(int? maxBodyBytes = null) =>
        new ApiTestFactory().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Observability:Enabled", "true");
            builder.UseSetting("Observability:Endpoint", "http://localhost:4319");
            if (maxBodyBytes != null)
            {
                builder.UseSetting("Observability:RequestCapture:MaxBodyBytes", maxBodyBytes.ToString());
            }
        });
}
