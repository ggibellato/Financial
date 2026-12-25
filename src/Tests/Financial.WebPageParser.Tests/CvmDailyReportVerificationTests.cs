using Financial.Integrations.WebPageParser;
using Financial.Shared.Abstractions.Time;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit.Abstractions;

namespace Financial.WebPageParser.Tests;

[Trait("Category", "Live")]
public sealed class CvmDailyReportVerificationTests : IDisposable
{
    private const string LongRunningPublicFund = "00017024000153";

    private readonly ITestOutputHelper _output;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "cvm-live-" + Guid.NewGuid().ToString("N"));

    public CvmDailyReportVerificationTests(ITestOutputHelper output)
    {
        _output = output;
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public async Task PreviousMonth_KnownPublicFund_HasAPositiveQuota()
    {
        var previousMonth = TimeProvider.System.GetUtcToday().AddMonths(-1);
        var store = new CvmFileStore(
            new HttpClient { Timeout = TimeSpan.FromMinutes(2) },
            new CvmFileStoreSettings(_folder, TimeSpan.FromHours(12), TimeSpan.FromMinutes(30), KeepMonths: 3),
            TimeProvider.System,
            NullLogger<CvmFileStore>.Instance);

        var file = await store.GetAsync(CvmDailyReport.MonthFile(previousMonth.Year, previousMonth.Month));
        var quotes = CvmDailyReport.ReadQuotes(file.LocalPath!, LongRunningPublicFund);
        var latest = CvmDailyReport.LatestOnOrBefore(quotes, previousMonth.AddMonths(1));

        _output.WriteLine($"{file.FileName}: {latest.Quote?.QuotaValue} on {latest.Quote?.CompetenceDate}");
        Assert.Equal(CvmQuoteOutcome.Found, latest.Outcome);
        Assert.True(latest.Quote!.QuotaValue > 0);
    }
}
