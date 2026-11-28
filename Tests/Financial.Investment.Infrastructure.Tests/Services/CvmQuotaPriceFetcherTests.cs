using System.Collections.Concurrent;
using System.Net;
using Financial.Integrations.WebPageParser;
using Financial.Investment.Application.DTOs;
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
    private readonly ConcurrentDictionary<string, byte[]?> _files = new();
    private readonly ConcurrentQueue<string> _requests = new();
    private readonly CvmQuotaPriceFetcher _sut;

    public CvmQuotaPriceFetcherTests()
    {
        var handler = new FakeHttpMessageHandler(request =>
        {
            var fileName = request.RequestUri!.Segments[^1];
            _requests.Enqueue(fileName);
            return _files.TryGetValue(fileName, out var zip) && zip is not null
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zip) }
                : new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var store = new CvmMonthFileStore(
            new HttpClient(handler),
            new CvmMonthFileStoreSettings(_folder, TimeSpan.FromHours(12), TimeSpan.FromMinutes(30)),
            _clock,
            NullLogger<CvmMonthFileStore>.Instance);
        _sut = new CvmQuotaPriceFetcher(store, _clock, _logger);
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
        _files[November] = CvmDailyReportZip.Build(
            CvmDailyReportZip.Row(MaskedCnpj, "2026-11-26", "1.262345678912"),
            CvmDailyReportZip.Row(MaskedCnpj, "2026-11-30", "9"));

        var snapshot = _sut.GetSnapshot(Request());

        using (new AssertionScope())
        {
            snapshot.Price.Should().Be(1.262345678912m);
            snapshot.Source.Should().Be(PriceSource.Cvm);
            snapshot.EffectiveDate.Should().Be(new DateOnly(2026, 11, 26));
            snapshot.SourceReference.Should().Be("CNPJ 11.222.333/0001-81 · competence 26/11/2026");
            snapshot.Ticker.Should().Be("GUEP");
            snapshot.Name.Should().Be("Guepardo");
            _requests.Should().Equal(November);
        }
    }

    [Fact]
    public void GetSnapshot_CurrentMonthHasNoRowForTheFund_UsesThePreviousMonth()
    {
        _files[November] = CvmDailyReportZip.Build(CvmDailyReportZip.Row("99.999.999/0001-91", "2026-11-26", "5"));
        _files[October] = CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-10-30", "1.2"));

        var snapshot = _sut.GetSnapshot(Request());

        snapshot.EffectiveDate.Should().Be(new DateOnly(2026, 10, 30));
        _requests.Should().Equal(November, October);
    }

    [Fact]
    public void GetSnapshot_CurrentMonthNotPublished_UsesThePreviousMonth()
    {
        _files[October] = CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-10-30", "1.2"));

        _sut.GetSnapshot(Request()).Price.Should().Be(1.2m);
    }

    [Fact]
    public void GetSnapshot_CurrentMonthUnavailable_UsesThePreviousMonth()
    {
        _files[October] = CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-10-30", "1.2"));
        var failingNovember = new FakeHttpMessageHandler(request => request.RequestUri!.Segments[^1] == November
            ? throw new HttpRequestException("down")
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_files[October]!) });
        var sut = new CvmQuotaPriceFetcher(
            new CvmMonthFileStore(new HttpClient(failingNovember), new CvmMonthFileStoreSettings(_folder, TimeSpan.FromHours(12), TimeSpan.FromMinutes(30)), _clock, NullLogger<CvmMonthFileStore>.Instance),
            _clock,
            _logger);

        sut.GetSnapshot(Request()).EffectiveDate.Should().Be(new DateOnly(2026, 10, 30));
    }

    [Fact]
    public void GetSnapshot_NoQuoteInEitherMonth_Throws()
    {
        _files[November] = CvmDailyReportZip.Build(CvmDailyReportZip.Row("99.999.999/0001-91", "2026-11-26", "5"));

        var act = () => _sut.GetSnapshot(Request());

        act.Should().Throw<InvalidOperationException>().WithMessage("*11.222.333/0001-81*");
    }

    [Fact]
    public void GetSnapshot_OnlySubclassRows_Throws()
    {
        _files[November] = CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-11-26", "5", subclass: "ABC"));

        var act = () => _sut.GetSnapshot(Request());

        act.Should().Throw<InvalidOperationException>().WithMessage("*subclass*");
    }

    [Fact]
    public void GetSnapshot_BothMonthsUnavailable_Throws()
    {
        var down = new FakeHttpMessageHandler(_ => throw new HttpRequestException("down"));
        var sut = new CvmQuotaPriceFetcher(
            new CvmMonthFileStore(new HttpClient(down), new CvmMonthFileStoreSettings(_folder, TimeSpan.FromHours(12), TimeSpan.FromMinutes(30)), _clock, NullLogger<CvmMonthFileStore>.Instance),
            _clock,
            _logger);

        var act = () => sut.GetSnapshot(Request());

        act.Should().Throw<InvalidOperationException>().WithInnerException<CvmReportException>();
    }

    [Fact]
    public void GetSnapshot_SameFileVersion_ParsesOnce()
    {
        _files[November] = CvmDailyReportZip.Build(CvmDailyReportZip.Row(MaskedCnpj, "2026-11-26", "1.25"));
        _sut.GetSnapshot(Request());
        var cachedFile = Path.Combine(_folder, November);
        var lastWrite = File.GetLastWriteTimeUtc(cachedFile);
        File.WriteAllText(cachedFile, "not a zip any more");
        File.SetLastWriteTimeUtc(cachedFile, lastWrite);

        _sut.GetSnapshot(Request()).Price.Should().Be(1.25m);
        _requests.Should().Equal(November);
    }

    [Fact]
    [Trait("AC", "P69-F07-cvm-daily-quota-price-source-11")]
    public void GetSnapshot_FormatNotRecognised_LogsAnErrorOncePerVersion()
    {
        _files[November] = CvmDailyReportZip.BuildCsv("TP_FUNDO_CLASSE;CNPJ_FUNDO_CLASSE;DT_COMPTC", $"x;{MaskedCnpj};2026-11-26");

        var act = () => _sut.GetSnapshot(Request());

        act.Should().Throw<InvalidOperationException>();
        act.Should().Throw<InvalidOperationException>();
        var entry = _logger.Entries.Should().ContainSingle().Subject;
        entry.Level.Should().Be(LogLevel.Error);
        entry.Message.Should().Be("ReadCvmMonthFile could not read inf_diario_fi_202611.zip: CVM daily report format not recognised.");
    }

    private static AssetPriceRequestDTO Request() => new()
    {
        Exchange = "BVMF",
        Ticker = "GUEP",
        Name = "Guepardo",
        AssetClass = GlobalAssetClass.Fund,
        CvmFundCnpj = Cnpj
    };
}
