using System.Text;
using FluentAssertions;
using Financial.Integrations.WebPageParser;
using Financial.TestUtilities;

namespace Financial.WebPageParser.Tests;

[Trait("Category", "Unit")]
public sealed class CvmDailyReportTests : IDisposable
{
    private const string SampleFund = "00017024000153";
    private const string MaskedSampleFund = "00.017.024/0001-53";
    private const string Fund = "11222333000181";
    private const string MaskedFund = "11.222.333/0001-81";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "cvm-report-tests-" + Guid.NewGuid().ToString("N"));

    public CvmDailyReportTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void MonthFileName_PadsTheMonth()
    {
        CvmDailyReport.MonthFileName(2026, 1).Should().Be("inf_diario_fi_202601.zip");
    }

    [Fact]
    [Trait("AC", "P69-F07-cvm-daily-quota-price-source-14")]
    public void ParseQuotes_RecentSample_PinsSeparatorEncodingAndColumns()
    {
        var quotes = ReadSample("inf_diario_fi_recent_sample.csv", SampleFund);

        quotes.SubclassRowDates.Should().BeEmpty();
        quotes.Quotes.Should().HaveCount(12);
        quotes.Quotes[new DateOnly(2026, 11, 3)].Should().Be(new CvmQuote(new DateOnly(2026, 11, 3), 45.3607553m, MaskedSampleFund));
        quotes.Quotes[new DateOnly(2026, 11, 18)].QuotaValue.Should().Be(45.5511423m);
    }

    [Fact]
    public void ParseQuotes_RecentSample_FundWithOnlySubclassRows_HasNoQuotes()
    {
        var quotes = ReadSample("inf_diario_fi_recent_sample.csv", "00888897000131");

        quotes.Quotes.Should().BeEmpty();
        quotes.SubclassRowDates.Should().Contain(new DateOnly(2026, 11, 3));
        CvmDailyReport.LatestOnOrBefore(quotes, new DateOnly(2026, 11, 30)).Outcome.Should().Be(CvmQuoteOutcome.FundHasSubclasses);
    }

    [Fact]
    public void ParseQuotes_2021Sample_PinsTheOlderLayout()
    {
        var quotes = ReadSample("inf_diario_fi_202101_sample.csv", SampleFund);

        quotes.Quotes.Should().HaveCount(12);
        quotes.Quotes[new DateOnly(2021, 1, 4)].QuotaValue.Should().Be(27.5033358m);
        quotes.Quotes[new DateOnly(2021, 1, 19)].QuotaValue.Should().Be(27.5051735m);
    }

    [Fact]
    [Trait("AC", "P69-F07-cvm-daily-quota-price-source-06")]
    public void ParseQuotes_MaskedIdentifier_MatchesTheFourteenDigits()
    {
        var quotes = Read(CvmDailyReportZip.Build(
            CvmDailyReportZip.Row(MaskedFund, "2026-11-02", "12.5"),
            CvmDailyReportZip.Row("11.222.333/0001-82", "2026-11-02", "99"),
            CvmDailyReportZip.Row("1.222.333/0001-81", "2026-11-02", "98")));

        quotes.Quotes.Values.Should().ContainSingle().Which.Should().Be(new CvmQuote(new DateOnly(2026, 11, 2), 12.5m, MaskedFund));
    }

    [Fact]
    public void ParseQuotes_DuplicateDate_KeepsTheLastRowRead()
    {
        var quotes = Read(CvmDailyReportZip.Build(
            CvmDailyReportZip.Row(MaskedFund, "2026-11-02", "12.5"),
            CvmDailyReportZip.Row(MaskedFund, "2026-11-02", "12.6")));

        quotes.Quotes[new DateOnly(2026, 11, 2)].QuotaValue.Should().Be(12.6m);
    }

    [Fact]
    public void ParseQuotes_FundWithClassAndSubclassRows_KeepsOnlyTheClassRows()
    {
        var quotes = Read(CvmDailyReportZip.Build(
            CvmDailyReportZip.Row(MaskedFund, "2026-11-02", "12.5"),
            CvmDailyReportZip.Row(MaskedFund, "2026-11-03", "50", subclass: "ABC123")));

        quotes.Quotes.Keys.Should().Equal(new DateOnly(2026, 11, 2));
        CvmDailyReport.LatestOnOrBefore(quotes, new DateOnly(2026, 11, 3)).Quote!.QuotaValue.Should().Be(12.5m);
    }

    [Fact]
    public void LatestOnOrBefore_SubclassRowsOnlyAfterTheDate_IsNotFound()
    {
        var quotes = Read(CvmDailyReportZip.Build(
            CvmDailyReportZip.Row(MaskedFund, "2026-11-20", "50", subclass: "ABC123")));

        CvmDailyReport.LatestOnOrBefore(quotes, new DateOnly(2026, 11, 19)).Outcome.Should().Be(CvmQuoteOutcome.NotFound);
        CvmDailyReport.LatestOnOrBefore(quotes, new DateOnly(2026, 11, 20)).Outcome.Should().Be(CvmQuoteOutcome.FundHasSubclasses);
    }

    [Fact]
    public void OnOrNearestBefore_ClassQuotesBeforeTheWindowAndSubclassRowsAfterIt_IsNotFound()
    {
        var quotes = Read(CvmDailyReportZip.Build(
            CvmDailyReportZip.Row(MaskedFund, "2026-11-02", "12.5"),
            CvmDailyReportZip.Row(MaskedFund, "2026-11-20", "50", subclass: "ABC123")));

        CvmDailyReport.OnOrNearestBefore(quotes, new DateOnly(2026, 11, 13)).Outcome.Should().Be(CvmQuoteOutcome.NotFound);
    }

    [Theory]
    [InlineData("11.222.333/0001-81")]
    [InlineData("")]
    [InlineData("1122233300018")]
    public void ReadQuotes_CnpjNotFourteenDigits_Throws(string cnpj)
    {
        var act = () => Read(CvmDailyReportZip.Build(), cnpj);

        act.Should().Throw<ArgumentException>();
    }

    public static TheoryData<string, byte[]> UnrecognisedLayouts => new()
    {
        { "no VL_QUOTA column", CvmDailyReportZip.BuildCsv("TP_FUNDO_CLASSE;CNPJ_FUNDO_CLASSE;ID_SUBCLASSE;DT_COMPTC", $"x;{MaskedFund};;2026-11-02") },
        { "comma separated", CvmDailyReportZip.BuildCsv(CvmDailyReportZip.Header.Replace(';', ','), CvmDailyReportZip.Row(MaskedFund, "2026-11-02", "1").Replace(';', ',')) },
        { "two csv entries", CvmDailyReportZip.BuildEntries(("a.csv", Encoding.Latin1.GetBytes(CvmDailyReportZip.Header)), ("b.csv", Encoding.Latin1.GetBytes(CvmDailyReportZip.Header))) },
        { "no csv entry", CvmDailyReportZip.BuildEntries(("readme.txt", Encoding.Latin1.GetBytes("x"))) },
        { "empty csv", CvmDailyReportZip.BuildEntries(("inf_diario_fi.csv", [])) },
        { "not a zip", Encoding.Latin1.GetBytes("<html>Service unavailable</html>") },
    };

    [Theory]
    [MemberData(nameof(UnrecognisedLayouts))]
    public void ParseQuotes_UnknownLayout_Throws(string layout, byte[] zip)
    {
        var act = () => Read(zip);

        act.Should().Throw<CvmReportException>(layout)
            .Where(ex => ex.Failure == CvmReportFailure.FormatNotRecognised && ex.MonthFile == "inf_diario_fi_202611.zip")
            .WithMessage("CVM daily report format not recognised.");
    }

    [Theory]
    [InlineData("2026-11-03", "0")]
    [InlineData("2026-11-03", "-1")]
    [InlineData("2026-11-03", "abc")]
    [InlineData("03/11/2026", "13")]
    public void ParseQuotes_InvalidQuota_IsSkipped(string date, string quota)
    {
        var quotes = Read(CvmDailyReportZip.Build(
            CvmDailyReportZip.Row(MaskedFund, "2026-11-02", "12.5"),
            CvmDailyReportZip.Row(MaskedFund, date, quota),
            "CLASSES - FIF;" + MaskedFund));

        CvmDailyReport.LatestOnOrBefore(quotes, new DateOnly(2026, 11, 3)).Quote!.CompetenceDate.Should().Be(new DateOnly(2026, 11, 2));
    }

    [Fact]
    public void LatestOnOrBefore_PicksTheLatestNotAfterTheDate()
    {
        var quotes = QuotesOn(24, 25, 26);

        CvmDailyReport.LatestOnOrBefore(quotes, new DateOnly(2026, 11, 25)).Quote!.CompetenceDate.Should().Be(new DateOnly(2026, 11, 25));
    }

    [Fact]
    public void LatestOnOrBefore_NothingOnOrBefore_IsNotFound()
    {
        CvmDailyReport.LatestOnOrBefore(QuotesOn(24), new DateOnly(2026, 11, 23)).Should().Be(new CvmQuoteResult(CvmQuoteOutcome.NotFound));
    }

    [Fact]
    public void OnOrNearestBefore_ExactDate_ReturnsIt()
    {
        CvmDailyReport.OnOrNearestBefore(QuotesOn(19, 20), new DateOnly(2026, 11, 20)).Quote!.CompetenceDate.Should().Be(new DateOnly(2026, 11, 20));
    }

    [Fact]
    public void OnOrNearestBefore_WeekendDate_ReturnsFriday()
    {
        CvmDailyReport.OnOrNearestBefore(QuotesOn(20, 23), new DateOnly(2026, 11, 22)).Quote!.CompetenceDate.Should().Be(new DateOnly(2026, 11, 20));
    }

    [Fact]
    public void OnOrNearestBefore_FiveDaysGap_IsFound()
    {
        CvmDailyReport.OnOrNearestBefore(QuotesOn(15), new DateOnly(2026, 11, 20)).Outcome.Should().Be(CvmQuoteOutcome.Found);
    }

    [Fact]
    public void OnOrNearestBefore_SixDaysGap_IsNotFound()
    {
        CvmDailyReport.OnOrNearestBefore(QuotesOn(14), new DateOnly(2026, 11, 20)).Outcome.Should().Be(CvmQuoteOutcome.NotFound);
    }

    private CvmMonthQuotes ReadSample(string sampleFile, string cnpjDigits)
    {
        var csv = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestData", sampleFile));
        return Read(CvmDailyReportZip.BuildEntries((sampleFile, csv)), cnpjDigits);
    }

    private CvmMonthQuotes Read(byte[] zip, string cnpjDigits = Fund)
    {
        var path = Path.Combine(_folder, "inf_diario_fi_202611.zip");
        File.WriteAllBytes(path, zip);
        return CvmDailyReport.ReadQuotes(path, cnpjDigits);
    }

    private static CvmMonthQuotes QuotesOn(params int[] days) =>
        new(days.ToDictionary(day => new DateOnly(2026, 11, day), day => new CvmQuote(new DateOnly(2026, 11, day), 10m + day, MaskedFund)), new HashSet<DateOnly>());
}
