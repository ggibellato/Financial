using System.Net;
using Financial.Integrations.WebPageParser;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Exceptions;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Infrastructure.Services;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Financial.Investment.Infrastructure.Tests.Services;

[Trait("Category", "Integration")]
public sealed class CvmQuotaPriceFetcherTests : IDisposable
{
    private const string Cnpj = "11222333000181";
    private const string MaskedCnpj = "11.222.333/0001-81";
    private const string November = "inf_diario_fi_202611.zip";
    private const string October = "inf_diario_fi_202610.zip";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "cvm-fetcher-tests-" + Guid.NewGuid().ToString("N"));
    private readonly FakeTimeProvider _clock = TestClock.At(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero));
    private readonly RecordingLogger<CvmQuotaPriceFetcher> _logger = new();
    private readonly FakeCvmServer _cvm = new();
    private readonly CvmQuotaPriceFetcher _sut;

    public CvmQuotaPriceFetcherTests()
    {
        _sut = CreateSut(_cvm.Handler);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void Supports_OnlyRequestsCarryingACvmFundCnpj()
    {
        using (new AssertionScope())
        {
            _sut.Supports(Request()).Should().BeTrue();
            _sut.Supports(new AssetPriceRequestDTO { Exchange = "BVMF", Ticker = "F", AssetClass = GlobalAssetClass.Fund }).Should().BeFalse();
        }
    }

    [Fact]
    public void GetSnapshot_CurrentMonthHasAQuote_UsesItAndNeverReadsThePreviousMonth()
    {
        _cvm.Serve(November, CvmDailyReportZip.Build(
            CvmDailyReportZip.Row(MaskedCnpj, "2026-11-26", "1.262345678912"),
            CvmDailyReportZip.Row(MaskedCnpj, "2026-11-30", "9")));

        var snapshot = _sut.GetSnapshot(Request());

        using (new AssertionScope())
        {
            snapshot.Price.Should().Be(1.262345678912m);
            snapshot.Source.Should().Be(PriceSource.Cvm);
            snapshot.EffectiveDate.Should().Be(new DateOnly(2026, 11, 26));
            snapshot.SourceReference.Should().Be("CNPJ 11.222.333/0001-81 · competence 26/11/2026");
            snapshot.Ticker.Should().Be("GUEP");
            snapshot.Name.Should().Be("Guepardo");
            _cvm.Requests.Should().Equal(November);
        }
    }

    [Fact]
    public void GetSnapshot_CurrentMonthHasNoRowForTheFund_UsesThePreviousMonth()
    {
        _cvm.Serve(November, CvmDailyReportZip.Build(CvmDailyReportZip.Row("99.999.999/0001-91", "2026-11-26", "5")));
        _cvm.Serve(October, CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-10-30", "1.2")));

        var snapshot = _sut.GetSnapshot(Request());

        snapshot.EffectiveDate.Should().Be(new DateOnly(2026, 10, 30));
        _cvm.Requests.Should().Equal(November, October);
    }

    [Fact]
    public void GetSnapshot_CurrentMonthNotPublished_UsesThePreviousMonth()
    {
        _cvm.Serve(October, CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-10-30", "1.2")));

        _sut.GetSnapshot(Request()).Price.Should().Be(1.2m);
    }

    [Fact]
    public void GetSnapshot_CurrentMonthUnavailable_UsesThePreviousMonth()
    {
        var october = CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-10-30", "1.2"));
        var failingNovember = new FakeHttpMessageHandler(request => request.RequestUri!.Segments[^1] == November
            ? throw new HttpRequestException("down")
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(october) });
        var sut = CreateSut(failingNovember);

        sut.GetSnapshot(Request()).EffectiveDate.Should().Be(new DateOnly(2026, 10, 30));
    }

    [Fact]
    public void GetSnapshot_CnpjAbsent_ThrowsNotFound()
    {
        _cvm.Serve(November, CvmDailyReportZip.Build(CvmDailyReportZip.Row("99.999.999/0001-91", "2026-11-26", "5")));

        var act = () => _sut.GetSnapshot(Request());

        ShouldBeUnavailable(act, PriceLookupIssue.NotFound);
    }

    [Fact]
    public void GetSnapshot_SubclassesOnly_ThrowsFundHasSubclasses()
    {
        _cvm.Serve(November, CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-11-26", "5", subclass: "ABC")));

        var act = () => _sut.GetSnapshot(Request());

        ShouldBeUnavailable(act, PriceLookupIssue.FundHasSubclasses);
    }

    [Fact]
    public void GetSnapshot_Unavailable_ThrowsSourceUnreachable()
    {
        var down = new FakeHttpMessageHandler(_ => throw new HttpRequestException("down"));
        var sut = CreateSut(down);

        var act = () => sut.GetSnapshot(Request());

        ShouldBeUnavailable(act, PriceLookupIssue.SourceUnreachable).InnerException.Should().BeOfType<CvmReportException>();
    }

    [Fact]
    public void GetSnapshot_SameFileVersion_ParsesOnce()
    {
        _cvm.Serve(November, CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-11-26", "1.25")));
        _sut.GetSnapshot(Request());
        var cachedFile = Path.Combine(_folder, November);
        var lastWrite = File.GetLastWriteTimeUtc(cachedFile);
        File.WriteAllText(cachedFile, "not a zip any more");
        File.SetLastWriteTimeUtc(cachedFile, lastWrite);

        _sut.GetSnapshot(Request()).Price.Should().Be(1.25m);
        _cvm.Requests.Should().Equal(November);
    }

    [Fact]
    [Trait("AC", "P69-F07-cvm-daily-quota-price-source-11")]
    public void GetSnapshot_FormatNotRecognised_LogsAnErrorOncePerVersion()
    {
        _cvm.Serve(November, CvmDailyReportZip.BuildCsv("TP_FUNDO_CLASSE;CNPJ_FUNDO_CLASSE;DT_COMPTC", $"x;{MaskedCnpj};2026-11-26"));

        var act = () => _sut.GetSnapshot(Request());

        ShouldBeUnavailable(act, PriceLookupIssue.SourceUnreachable);
        ShouldBeUnavailable(act, PriceLookupIssue.SourceUnreachable);
        var entry = _logger.Entries.Should().ContainSingle().Subject;
        entry.Level.Should().Be(LogLevel.Error);
        entry.Message.Should().Be("ReadCvmMonthFile could not read inf_diario_fi_202611.zip: CVM daily report format not recognised.");
    }

    [Fact]
    public void GetPriceOnDate_BeforeJanuary2021_IsBeforeAvailableHistoryWithoutARequest()
    {
        var price = _sut.GetPriceOnDate(Request(), new DateOnly(2020, 12, 31));

        using (new AssertionScope())
        {
            price.Issue.Should().Be(PriceLookupIssue.BeforeAvailableHistory);
            price.Quote.Should().BeNull();
            _cvm.Requests.Should().BeEmpty();
        }
    }

    [Fact]
    public void GetPriceOnDate_WindowCrossesAMonth_ReadsBothMonths()
    {
        _cvm.Serve(November, CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-11-26", "9")));
        _cvm.Serve(October, CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-10-30", "1.2")));

        var price = _sut.GetPriceOnDate(Request(), new DateOnly(2026, 11, 2));

        using (new AssertionScope())
        {
            price.Quote!.Date.Should().Be(new DateOnly(2026, 10, 30));
            price.Quote!.Price.Should().Be(1.2m);
            price.Issue.Should().BeNull();
            _cvm.Requests.Should().Equal(November, October);
        }
    }

    [Fact]
    public void GetPriceOnDate_WindowInsideTheMonth_ReadsOnlyThatMonth()
    {
        _cvm.Serve(November, CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-11-20", "1.5")));

        var price = _sut.GetPriceOnDate(Request(), new DateOnly(2026, 11, 22));

        using (new AssertionScope())
        {
            price.Quote!.Date.Should().Be(new DateOnly(2026, 11, 20));
            price.Quote!.SourceReference.Should().Be("CNPJ 11.222.333/0001-81 · competence 20/11/2026");
            _cvm.Requests.Should().Equal(November);
        }
    }

    [Fact]
    public void GetPriceOnDate_JanuaryTwentyTwentyOne_NeverReadsTheYearBefore()
    {
        _cvm.Serve("inf_diario_fi_202101.zip", CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2021-01-04", "1.1")));

        var price = _sut.GetPriceOnDate(Request(), new DateOnly(2021, 1, 3));

        using (new AssertionScope())
        {
            price.Issue.Should().Be(PriceLookupIssue.NotFound);
            _cvm.Requests.Should().Equal("inf_diario_fi_202101.zip");
        }
    }

    [Fact]
    public void GetPriceOnDate_OnlySubclassRowsInTheWindow_IsFundHasSubclasses()
    {
        _cvm.Serve(November, CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-11-20", "5", subclass: "ABC")));

        _sut.GetPriceOnDate(Request(), new DateOnly(2026, 11, 20)).Issue.Should().Be(PriceLookupIssue.FundHasSubclasses);
    }

    [Fact]
    public void GetPriceOnDate_PreviousMonthUnreachableAndNeeded_IsSourceUnreachable()
    {
        var november = CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-11-26", "9"));
        var sut = CreateSut(OctoberDown(november));

        sut.GetPriceOnDate(Request(), new DateOnly(2026, 11, 2)).Issue.Should().Be(PriceLookupIssue.SourceUnreachable);
    }

    [Fact]
    public void GetPriceOnDate_DatesMonthHasTheQuote_NeverReadsThePreviousMonth()
    {
        _cvm.Serve(November, CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-11-02", "1.4")));

        var price = _sut.GetPriceOnDate(Request(), new DateOnly(2026, 11, 2));

        using (new AssertionScope())
        {
            price.Quote!.Price.Should().Be(1.4m);
            _cvm.Requests.Should().Equal(November);
        }
    }

    [Fact]
    public void GetPriceSeries_ReturnsEveryClassQuoteOfTheMonthsInDateOrder()
    {
        _cvm.Serve(November, CvmDailyReportZip.Build(
            CvmDailyReportZip.Row(MaskedCnpj, "2026-11-26", "1.3"),
            CvmDailyReportZip.Row(MaskedCnpj, "2026-11-20", "1.25"),
            CvmDailyReportZip.Row(MaskedCnpj, "2026-11-19", "9", subclass: "ABC")));
        _cvm.Serve(October, CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-10-30", "1.2")));

        var series = _sut.GetPriceSeries(Request(), [new DateOnly(2026, 11, 1), new DateOnly(2026, 10, 15), new DateOnly(2026, 11, 3)]);

        using (new AssertionScope())
        {
            series.Prices.Select(point => (point.Date, point.Price)).Should().Equal(
                (new DateOnly(2026, 10, 30), 1.2m),
                (new DateOnly(2026, 11, 20), 1.25m),
                (new DateOnly(2026, 11, 26), 1.3m));
            series.Issue.Should().BeNull();
            _cvm.Requests.Should().BeEquivalentTo(November, October);
        }
    }

    [Fact]
    public void GetPriceSeries_MonthsBeforeJanuary2021_AddNothingWithoutARequest()
    {
        var series = _sut.GetPriceSeries(Request(), [new DateOnly(2020, 12, 1)]);

        using (new AssertionScope())
        {
            series.Prices.Should().BeEmpty();
            series.Issue.Should().BeNull();
            _cvm.Requests.Should().BeEmpty();
        }
    }

    [Fact]
    public void GetPriceSeries_MonthNotYetPublished_AddsNothing()
    {
        var series = _sut.GetPriceSeries(Request(), [new DateOnly(2026, 11, 1)]);

        using (new AssertionScope())
        {
            series.Prices.Should().BeEmpty();
            series.Issue.Should().BeNull();
        }
    }

    [Fact]
    public void GetPriceSeries_OnlySubclassRows_IsFundHasSubclasses()
    {
        _cvm.Serve(November, CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-11-20", "5", subclass: "ABC")));

        var series = _sut.GetPriceSeries(Request(), [new DateOnly(2026, 11, 1)]);

        using (new AssertionScope())
        {
            series.Prices.Should().BeEmpty();
            series.Issue.Should().Be(PriceLookupIssue.FundHasSubclasses);
        }
    }

    [Fact]
    public void GetPriceSeries_AMonthUnreachable_IsSourceUnreachable()
    {
        var november = CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-11-26", "9"));
        var sut = CreateSut(OctoberDown(november));

        ShouldBeUnavailable(() => sut.GetPriceSeries(Request(), [new DateOnly(2026, 11, 1), new DateOnly(2026, 10, 1)]), PriceLookupIssue.SourceUnreachable);
    }

    [Fact]
    public void GetPriceSeries_MoreThan24MonthsFromJanuary2021_IsRejectedWithoutARequest()
    {
        var months = Enumerable.Range(0, 25).Select(offset => new DateOnly(2024, 11, 1).AddMonths(offset)).ToList();
        var withOlderMonths = months.Skip(1).Concat([new DateOnly(2019, 1, 1), new DateOnly(2020, 6, 1)]).ToList();

        var act = () => _sut.GetPriceSeries(Request(), months);

        using (new AssertionScope())
        {
            act.Should().Throw<ArgumentException>().WithMessage("Ask for at most 24 months.*");
            _cvm.Requests.Should().BeEmpty();
            _sut.Invoking(sut => sut.GetPriceSeries(Request(), withOlderMonths)).Should().NotThrow();
        }
    }

    private static FakeHttpMessageHandler OctoberDown(byte[] november) =>
        new(request => request.RequestUri!.Segments[^1] == October
            ? throw new HttpRequestException("down")
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(november) });

    private static PriceSourceUnavailableException ShouldBeUnavailable(Func<object> act, PriceLookupIssue issue)
    {
        var thrown = act.Should().Throw<PriceSourceUnavailableException>().Which;
        thrown.PriceSource.Should().Be(PriceSource.Cvm);
        thrown.Issue.Should().Be(issue);
        return thrown;
    }

    private CvmQuotaPriceFetcher CreateSut(HttpMessageHandler handler) =>
        new(
            new CvmMonthFileStore(
                new HttpClient(handler),
                new CvmMonthFileStoreSettings(_folder, TimeSpan.FromHours(12), TimeSpan.FromMinutes(30), KeepMonths: 3),
                _clock,
                NullLogger<CvmMonthFileStore>.Instance),
            _clock,
            _logger);

    private static AssetPriceRequestDTO Request() => new()
    {
        Exchange = "BVMF",
        Ticker = "GUEP",
        Name = "Guepardo",
        AssetClass = GlobalAssetClass.Fund,
        CvmFundCnpj = Cnpj
    };
}
