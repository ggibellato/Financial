using System.Collections.Concurrent;
using System.Diagnostics;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;

namespace Financial.Api.Tests;

[Trait("Category", "Integration")]
public class LogExportTests
{
    private const string UnusedPortEndpoint = "http://localhost:4319";

    [Fact]
    public async Task ALineLoggedDuringARequest_IsExportedWithTheTraceIdOfThatRequest()
    {
        var exporter = new RecordingLogExporter();
        await using var factory = new ApiTestFactory().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Observability:Enabled", "true");
            builder.UseSetting("Observability:ExportLogs", "true");
            builder.UseSetting("Observability:Endpoint", UnusedPortEndpoint);
            builder.ConfigureTestServices(services => services.ConfigureOpenTelemetryLoggerProvider(logging =>
                logging.AddProcessor(new SimpleLogRecordExportProcessor(exporter))));
        });
        using var client = factory.CreateClient();
        var traceId = ActivityTraceId.CreateRandom();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/financial/accounts/not-a-real-page");
        request.Headers.Add("traceparent", $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01");

        await client.SendAsync(request);

        exporter.Lines.Should().Contain(line =>
            line.TraceId == traceId && line.Level == LogLevel.Information && line.Message.Contains("not-a-real-page"));
    }

    private sealed record ExportedLine(ActivityTraceId TraceId, LogLevel Level, string Message);

    private sealed class RecordingLogExporter : BaseExporter<LogRecord>
    {
        public ConcurrentQueue<ExportedLine> Lines { get; } = [];

        public override ExportResult Export(in Batch<LogRecord> batch)
        {
            foreach (var record in batch)
            {
                Lines.Enqueue(new ExportedLine(record.TraceId, record.LogLevel, record.FormattedMessage ?? string.Empty));
            }

            return ExportResult.Success;
        }
    }
}
