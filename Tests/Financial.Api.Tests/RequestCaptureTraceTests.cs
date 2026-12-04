using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Text;
using Financial.TestUtilities;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Financial.Api.Tests;

[Trait("Category", "Integration")]
public sealed class RequestCaptureTraceTests : IDisposable
{
    private const string ExpensesUrl = "/api/v1/financial/expenses";
    private const string BodyTag = "http.request.body";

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
        activity.GetTagItem("http.request.header.content_type").Should().Be("application/json");
        activity.TagObjects.Select(tag => tag.Value?.ToString()).Should().NotContain(
            value => value != null && value.Contains("leaked-token"));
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

    private async Task<(HttpResponseMessage Response, Activity Activity)> SendAsync(
        HttpClient client, string body, string? authorization = null)
    {
        var traceId = ActivityTraceId.CreateRandom();
        using var request = new HttpRequestMessage(HttpMethod.Post, ExpensesUrl)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        request.Content.Headers.ContentType!.CharSet = null;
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
