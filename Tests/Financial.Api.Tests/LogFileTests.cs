using FluentAssertions;
using Microsoft.AspNetCore.Hosting;

namespace Financial.Api.Tests;

[Trait("Category", "Integration")]
public sealed class LogFileTests : IDisposable
{
    private readonly string _logDirectory =
        Path.Combine(Path.GetTempPath(), $"financial-api-logs-{Guid.NewGuid():N}");

    [Fact]
    public async Task LogFilesAreWritten_InTheConfiguredFolder()
    {
        await using (var factory = new ApiTestFactory().WithWebHostBuilder(builder =>
            builder.UseSetting("LogFiles:Directory", _logDirectory)))
        {
            using var client = factory.CreateClient();
            await client.GetAsync("/api/v1/financial/accounts/not-a-real-page");
        }

        var logFile = Directory.GetFiles(_logDirectory, "app-*.log").Should().ContainSingle().Which;
        (await File.ReadAllTextAsync(logFile)).Should().Contain("not-a-real-page");
    }

    public void Dispose()
    {
        if (Directory.Exists(_logDirectory))
        {
            Directory.Delete(_logDirectory, recursive: true);
        }
    }
}
