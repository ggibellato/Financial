using System.Net;
using Financial.Shared.Abstractions.Persistence;
using Financial.TestUtilities;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Financial.Api.Tests;

// Each download holds a thread until all three begin, so on a busy runner the parallel tests could starve it.
[CollectionDefinition(nameof(DataFileLoadingTests), DisableParallelization = true)]
[Collection(nameof(DataFileLoadingTests))]
[Trait("Category", "Integration")]
public class DataFileLoadingTests
{
    private const string InvestmentPath = "investment.json";
    private const string CashFlowPath = "cashflow.json";
    private const string FxRatesPath = "fx-rates.json";

    [Fact]
    public async Task Startup_DownloadsTheThreeDataFilesAtTheSameTime()
    {
        await using var apiFactory = new ApiTestFactory();
        using var allDownloadsStarted = new CountdownEvent(3);
        await using var factory = WithRemoteFiles(apiFactory, path =>
        {
            allDownloadsStarted.Signal();
            if (!allDownloadsStarted.Wait(TimeSpan.FromSeconds(30)))
                throw new TimeoutException($"'{path}' was downloaded before the others started.");
            return ContentOf(path, apiFactory);
        });
        using var client = factory.CreateClient();

        var accounts = await client.GetAsync("/api/v1/financial/accounts");
        var brokers = await client.GetAsync("/api/v1/financial/brokers");

        accounts.StatusCode.Should().Be(HttpStatusCode.OK);
        brokers.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(InvestmentPath)]
    [InlineData(CashFlowPath)]
    [InlineData(FxRatesPath)]
    public async Task Startup_FailsAndLogsTheReason_WhenOneDataFileCannotBeDownloaded(string brokenPath)
    {
        await using var apiFactory = new ApiTestFactory();
        using var logs = new RecordingLoggerProvider();
        await using var factory = WithRemoteFiles(apiFactory, path => path == brokenPath
            ? throw new HttpRequestException("Drive is unreachable.")
            : ContentOf(path, apiFactory))
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<ILoggerProvider>(logs)));

        var start = () => factory.CreateClient();

        start.Should().Throw<HttpRequestException>().WithMessage("Drive is unreachable.");
        logs.Entries.Should().Contain(entry => entry.Level == LogLevel.Error && entry.Exception is HttpRequestException);
    }

    private static string ContentOf(string path, ApiTestFactory apiFactory) => path switch
    {
        InvestmentPath => File.ReadAllText(TestDataPaths.DataJsonFile),
        CashFlowPath => apiFactory.ReadCashFlowData(),
        _ => throw new FileNotFoundException("No rates saved yet.", path)
    };

    private static WebApplicationFactory<Program> WithRemoteFiles(ApiTestFactory apiFactory, Func<string, string> download) =>
        apiFactory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                RemoteSettings("Investment", InvestmentPath)
                    .Concat(RemoteSettings("CashFlow", CashFlowPath))
                    .Concat(RemoteSettings("FxRates", FxRatesPath))));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IRemoteFileClientFactory>();
                services.AddSingleton<IRemoteFileClientFactory>(new StubRemoteFileClientFactory(new StubRemoteFileClient(download)));
            });
        });

    private static Dictionary<string, string?> RemoteSettings(string section, string path) => new()
    {
        [$"{section}:Repository:Provider"] = "GoogleDriveJson",
        [$"{section}:GoogleDrive:CredentialsPath"] = TestDataPaths.DataJsonFile,
        [$"{section}:GoogleDrive:FilePath"] = path
    };
}
