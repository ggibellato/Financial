using System.Net;
using FluentAssertions;
using Financial.Integrations.WebPageParser;
using Financial.TestUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Financial.WebPageParser.Tests;

[Trait("Category", "Integration")]
public sealed class CvmFileStoreTests : IDisposable
{
    private const string MonthFile = "inf_diario_fi_202611.zip";
    private static readonly TimeSpan RevalidateAfter = TimeSpan.FromHours(12);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(30);
    private const int KeepMonths = 3;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "cvm-store-tests-" + Guid.NewGuid().ToString("N"));
    private readonly FakeTimeProvider _clock = TestClock.At(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero));
    private readonly RecordingLogger<CvmFileStore> _logger = new();
    private readonly List<HttpRequestMessage> _requests = [];
    private Func<HttpRequestMessage, Task<HttpResponseMessage>> _respond = _ => Task.FromResult(Ok("new"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private string CachedPath => Path.Combine(_folder, MonthFile);

    [Fact]
    public async Task GetAsync_NoCache_DownloadsAndStoresTheFile()
    {
        var file = await CreateStore().GetAsync(CvmDailyReport.MonthFile(2026, 11));

        file.LocalPath.Should().Be(CachedPath);
        File.ReadAllText(CachedPath).Should().Be("new");
        _requests.Should().ContainSingle();
        _requests[0].RequestUri.Should().Be(new Uri("https://dados.cvm.gov.br/dados/FI/DOC/INF_DIARIO/DADOS/inf_diario_fi_202611.zip"));
        _requests[0].Headers.IfModifiedSince.Should().BeNull();
        File.Exists(CachedPath + ".download").Should().BeFalse();
    }

    [Fact]
    public async Task GetAsync_CachedYoungerThanRevalidateAfter_MakesNoRequest()
    {
        Cache("old", age: RevalidateAfter - TimeSpan.FromMinutes(1));

        var file = await CreateStore().GetAsync(CvmDailyReport.MonthFile(2026, 11));

        file.LocalPath.Should().Be(CachedPath);
        _requests.Should().BeEmpty();
    }

    [Fact]
    [Trait("AC", "P69-F07-cvm-daily-quota-price-source-08")]
    public async Task GetAsync_NewStoreInstance_ReusesTheCachedFile()
    {
        await CreateStore().GetAsync(CvmDailyReport.MonthFile(2026, 11));
        _clock.Advance(TimeSpan.FromHours(1));

        var file = await CreateStore().GetAsync(CvmDailyReport.MonthFile(2026, 11));

        file.LocalPath.Should().Be(CachedPath);
        _requests.Should().ContainSingle();
    }

    [Fact]
    [Trait("AC", "P69-F07-cvm-daily-quota-price-source-08")]
    public async Task GetAsync_CachedOlderThanRevalidateAfter_ReturnsTheCachedFileAndSendsIfModifiedSince()
    {
        var lastWrite = Cache("old", age: RevalidateAfter);
        var answer = new TaskCompletionSource<HttpResponseMessage>();
        _respond = _ => answer.Task;

        var file = await CreateStore().GetAsync(CvmDailyReport.MonthFile(2026, 11));

        file.LocalPath.Should().Be(CachedPath);
        await Eventually.HoldsAsync(() => _requests.Count == 1);
        _requests[0].Headers.IfModifiedSince.Should().Be(new DateTimeOffset(lastWrite, TimeSpan.Zero));
        answer.SetResult(new HttpResponseMessage(HttpStatusCode.NotModified));
        await Eventually.HoldsAsync(() => File.GetLastWriteTimeUtc(CachedPath) == _clock.GetUtcNow().UtcDateTime);
    }

    [Fact]
    public async Task GetAsync_NotModified_KeepsTheFileAndItsVersionAndTouchesIt()
    {
        Cache("old", age: RevalidateAfter);
        _respond = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotModified));
        var store = CreateStore();

        var before = await store.GetAsync(CvmDailyReport.MonthFile(2026, 11));
        await Eventually.HoldsAsync(() => File.GetLastWriteTimeUtc(CachedPath) == _clock.GetUtcNow().UtcDateTime);
        var after = await store.GetAsync(CvmDailyReport.MonthFile(2026, 11));

        File.ReadAllText(CachedPath).Should().Be("old");
        after.Version.Should().Be(before.Version);
        before.CheckedAt.Should().Be(before.Version);
        after.CheckedAt.Should().Be(_clock.GetUtcNow().UtcDateTime);
        _requests.Should().ContainSingle();
    }

    [Fact]
    [Trait("AC", "P73-F03-cvm-fund-register-05")]
    public async Task GetAsync_DownloadFailsTheReadabilityCheck_KeepsThePreviousCopyAndLogs()
    {
        var report = CvmFiiMonthlyReport.FileFor(2025);
        var cachedPath = Path.Combine(_folder, report.FileName);
        var previous = CvmFiiMonthlyReportZip.Build(2025);
        Cache(previous, age: RevalidateAfter, report.FileName);
        var withoutAdministratorCnpj = CvmFiiMonthlyReportZip.BuildCsv(2025, CvmFiiMonthlyReportZip.Header.Replace(";CNPJ_Administrador", ""));
        _respond = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(withoutAdministratorCnpj) });
        var store = CreateStore();

        await store.GetAsync(report);
        await Eventually.HoldsAsync(() => _logger.Entries.Count == 1);
        var again = await store.GetAsync(report);

        File.ReadAllBytes(cachedPath).Should().Equal(previous);
        File.Exists(cachedPath + ".download").Should().BeFalse();
        again.LocalPath.Should().Be(cachedPath);
        _logger.Entries.Single().Message.Should().Be("DownloadCvmFile discarded inf_mensal_fii_2025.zip: format not recognised");
        _requests.Should().ContainSingle();
    }

    [Fact]
    public async Task GetAsync_NoCopyAndTheDownloadFailsTheCheck_ThrowsFormatNotRecognisedAndCachesNothing()
    {
        var file = new CvmRemoteFile(new Uri(CvmFiiMonthlyReport.BaseAddress + "inf_mensal_fii_2025.zip"), _ => false);

        var act = () => CreateStore().GetAsync(file);

        (await act.Should().ThrowAsync<CvmReportException>()).Which.Failure.Should().Be(CvmReportFailure.FormatNotRecognised);
        Directory.EnumerateFiles(_folder).Should().BeEmpty();
    }

    [Fact]
    public async Task GetAsync_AnyDescriptor_RequestsItsAddressAndCachesUnderItsFileName()
    {
        var file = new CvmRemoteFile(new Uri("https://dados.cvm.gov.br/dados/FI/CAD/DADOS/registro_fundo_classe.zip"), CvmRemoteFile.AcceptsAnyFile);

        var cached = await CreateStore().GetAsync(file);

        _requests.Single().RequestUri.Should().Be(file.Source);
        cached.LocalPath.Should().Be(Path.Combine(_folder, "registro_fundo_classe.zip"));
    }
    [Fact]
    public async Task GetAsync_Download_LeavesYearlyReportsAndTheRegisterAlone()
    {
        string[] cached = ["inf_diario_fi_202601.zip", "inf_mensal_fii_2023.zip", "registro_fundo_classe.zip"];
        foreach (var name in cached)
        {
            WriteCached(name);
        }

        await CreateStore().GetAsync(CvmDailyReport.MonthFile(2026, 11));

        Directory.EnumerateFiles(_folder).Select(Path.GetFileName).Should().BeEquivalentTo(
            "inf_mensal_fii_2023.zip", "registro_fundo_classe.zip", MonthFile);
    }

    [Fact]
    public async Task GetAsync_Modified_ReplacesTheFileAndChangesItsVersion()
    {
        var lastWrite = Cache("old", age: RevalidateAfter);
        var answer = new TaskCompletionSource<HttpResponseMessage>();
        _respond = _ => answer.Task;
        var store = CreateStore();

        var before = await store.GetAsync(CvmDailyReport.MonthFile(2026, 11));
        var content = new DisposalTrackingContent("new");
        answer.SetResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        await Eventually.HoldsAsync(() => content.IsDisposed);
        var after = await store.GetAsync(CvmDailyReport.MonthFile(2026, 11));

        before.Version.Should().Be(lastWrite);
        after.Version.Should().NotBe(before.Version);
        File.ReadAllText(CachedPath).Should().Be("new");
        _requests.Should().ContainSingle();
    }

    [Fact]
    [Trait("AC", "P69-F07-cvm-daily-quota-price-source-08")]
    public async Task GetAsync_ConcurrentCallsForOneMonth_DownloadOnce()
    {
        var answer = new TaskCompletionSource<HttpResponseMessage>();
        _respond = _ => answer.Task;
        var store = CreateStore();

        var first = store.GetAsync(CvmDailyReport.MonthFile(2026, 11));
        var second = store.GetAsync(CvmDailyReport.MonthFile(2026, 11));
        await Eventually.HoldsAsync(() => _requests.Count == 1);
        answer.SetResult(Ok("new"));

        (await first).LocalPath.Should().Be(CachedPath);
        (await second).LocalPath.Should().Be(CachedPath);
        _requests.Should().ContainSingle();
    }

    public static TheoryData<string> Failures => ["timeout", "500", "HttpRequestException"];

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task GetAsync_Failure_RemembersTheFailureForTheRetryDelay(string failure)
    {
        _respond = _ => Fail(failure);
        var store = CreateStore();

        await ShouldBeUnavailable(store);
        _clock.Advance(RetryDelay - TimeSpan.FromSeconds(1));
        await ShouldBeUnavailable(store);
        _requests.Should().ContainSingle();

        _clock.Advance(TimeSpan.FromSeconds(1));
        await ShouldBeUnavailable(store);
        _requests.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetAsync_Failure_LogsTheMonthFileAndErrorTypeOnce()
    {
        _respond = _ => throw new HttpRequestException("secret detail");
        var store = CreateStore();

        await ShouldBeUnavailable(store);
        await ShouldBeUnavailable(store);

        var entry = _logger.Entries.Should().ContainSingle().Subject;
        entry.Level.Should().Be(LogLevel.Warning);
        entry.Message.Should().Be("DownloadCvmFile could not download inf_diario_fi_202611.zip after HttpRequestException");
    }

    [Fact]
    public async Task GetAsync_FailureWithACachedCopy_ReturnsTheCachedCopy()
    {
        Cache("old", age: RevalidateAfter);
        _respond = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
        var store = CreateStore();

        var file = await store.GetAsync(CvmDailyReport.MonthFile(2026, 11));
        await Eventually.HoldsAsync(() => _logger.Entries.Count == 1);
        var again = await store.GetAsync(CvmDailyReport.MonthFile(2026, 11));

        file.LocalPath.Should().Be(CachedPath);
        again.LocalPath.Should().Be(CachedPath);
        File.ReadAllText(CachedPath).Should().Be("old");
        _requests.Should().ContainSingle();
    }

    [Fact]
    public async Task GetAsync_NotPublished_ReturnsNoFileWithoutLogging()
    {
        _respond = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        var store = CreateStore();

        var file = await store.GetAsync(CvmDailyReport.MonthFile(2026, 11));
        var again = await store.GetAsync(CvmDailyReport.MonthFile(2026, 11));

        file.IsPublished.Should().BeFalse();
        again.IsPublished.Should().BeFalse();
        _requests.Should().ContainSingle();
        _logger.Entries.Should().BeEmpty();
        Directory.Exists(_folder).Should().BeFalse();
    }

    [Fact]
    public async Task GetAsync_FailedDownload_LeavesTheCachedFileIntact()
    {
        Cache("old", age: RevalidateAfter);
        _respond = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BrokenStream()) });

        await CreateStore().GetAsync(CvmDailyReport.MonthFile(2026, 11));
        await Eventually.HoldsAsync(() => _logger.Entries.Count == 1);

        File.ReadAllText(CachedPath).Should().Be("old");
        File.Exists(CachedPath + ".download").Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetAsync_FailedDownload_LogsOnlyAfterRemovingThePartialFile(bool connectionBreaks)
    {
        _respond = _ => Task.FromResult(connectionBreaks
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BrokenStream()) }
            : Ok("unreadable"));
        var file = new CvmRemoteFile(CvmDailyReport.MonthFile(2026, 11).Source, _ => false);
        var partialFileExistedWhenLogged = new List<bool>();
        var logger = new CallbackLogger(() => partialFileExistedWhenLogged.Add(File.Exists(CachedPath + ".download")));

        var act = () => CreateStore(logger).GetAsync(file);

        await act.Should().ThrowAsync<CvmReportException>();
        partialFileExistedWhenLogged.Should().Equal(false);
    }

    [Fact]
    public async Task GetAsync_FailedFirstDownload_LeavesNoPartialFile()
    {
        _respond = _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BrokenStream()) });

        await ShouldBeUnavailable(CreateStore());

        File.Exists(CachedPath).Should().BeFalse();
        File.Exists(CachedPath + ".download").Should().BeFalse();
    }

    [Fact]
    public async Task GetAsync_Download_RemovesCachedMonthsBeforeTheLastThree()
    {
        string[] cached = ["inf_diario_fi_202608.zip", "inf_diario_fi_202609.zip", "inf_diario_fi_202610.zip", "notes.txt"];
        foreach (var name in cached)
        {
            WriteCached(name);
        }

        await CreateStore().GetAsync(CvmDailyReport.MonthFile(2026, 11));

        Directory.EnumerateFiles(_folder).Select(Path.GetFileName).Should().BeEquivalentTo(
            "inf_diario_fi_202609.zip", "inf_diario_fi_202610.zip", "inf_diario_fi_202611.zip", "notes.txt");
    }

    [Fact]
    public async Task GetAsync_DownloadOfAnOlderMonth_KeepsItAndTheRecentMonths()
    {
        WriteCached("inf_diario_fi_202610.zip");
        WriteCached(MonthFile);

        var file = await CreateStore().GetAsync(CvmDailyReport.MonthFile(2021, 1));

        using (new FluentAssertions.Execution.AssertionScope())
        {
            File.Exists(file.LocalPath).Should().BeTrue();
            Directory.EnumerateFiles(_folder).Select(Path.GetFileName).Should().BeEquivalentTo(
                "inf_diario_fi_202101.zip", "inf_diario_fi_202610.zip", MonthFile);
        }
    }

    [Fact]
    public async Task GetAsync_OlderMonthsReadWithinADay_SurviveOtherDownloads()
    {
        var store = CreateStore();
        await store.GetAsync(CvmDailyReport.MonthFile(2021, 1));
        _clock.Advance(TimeSpan.FromHours(23));

        await store.GetAsync(CvmDailyReport.MonthFile(2021, 2));

        Directory.EnumerateFiles(_folder).Select(Path.GetFileName).Should().BeEquivalentTo("inf_diario_fi_202101.zip", "inf_diario_fi_202102.zip");
    }

    [Fact]
    public async Task GetAsync_OlderMonthUnusedForADay_IsRemovedByTheNextDownload()
    {
        var store = CreateStore();
        await store.GetAsync(CvmDailyReport.MonthFile(2021, 1));
        _clock.Advance(TimeSpan.FromDays(1));

        await store.GetAsync(CvmDailyReport.MonthFile(2021, 2));

        Directory.EnumerateFiles(_folder).Select(Path.GetFileName).Should().BeEquivalentTo("inf_diario_fi_202102.zip");
    }

    [Theory]
    [InlineData("inf_diario_fi_202611.zip", 2026, 11)]
    [InlineData("inf_diario_fi_2026.zip", null, null)]
    [InlineData("inf_diario_fi_202613.zip", null, null)]
    [InlineData("notes.zip", null, null)]
    public void MonthOf_ReadsTheMonthFromTheFileName(string fileName, int? year, int? month)
    {
        CvmDailyReport.MonthOf(fileName).Should().Be(year is null ? null : new DateOnly(year.Value, month!.Value, 1));
    }

    private void WriteCached(string fileName)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, fileName), "old");
    }

    private CvmFileStore CreateStore(ILogger<CvmFileStore>? logger = null)
    {
        var handler = new FakeHttpMessageHandler((request, _) =>
        {
            lock (_requests)
            {
                _requests.Add(request);
            }

            return _respond(request);
        });
        return new CvmFileStore(
            new HttpClient(handler),
            new CvmFileStoreSettings(_folder, RevalidateAfter, RetryDelay, KeepMonths),
            _clock,
            logger ?? _logger);
    }

    private DateTime Cache(string content, TimeSpan age) => Cache(System.Text.Encoding.UTF8.GetBytes(content), age, MonthFile);

    private DateTime Cache(byte[] content, TimeSpan age, string fileName)
    {
        var path = Path.Combine(_folder, fileName);
        Directory.CreateDirectory(_folder);
        File.WriteAllBytes(path, content);
        var lastWrite = (_clock.GetUtcNow() - age).UtcDateTime;
        File.SetLastWriteTimeUtc(path, lastWrite);
        return lastWrite;
    }

    private static async Task ShouldBeUnavailable(CvmFileStore store)
    {
        var act = () => store.GetAsync(CvmDailyReport.MonthFile(2026, 11));

        (await act.Should().ThrowAsync<CvmReportException>()).Which.Failure.Should().Be(CvmReportFailure.Unavailable);
    }

    private static HttpResponseMessage Ok(string content) => new(HttpStatusCode.OK) { Content = new StringContent(content) };

    private static Task<HttpResponseMessage> Fail(string failure) => failure switch
    {
        "timeout" => Task.FromException<HttpResponseMessage>(new TaskCanceledException("timed out", new TimeoutException())),
        "500" => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)),
        _ => Task.FromException<HttpResponseMessage>(new HttpRequestException("unreachable")),
    };

    private sealed class DisposalTrackingContent(string content) : StringContent(content)
    {
        private volatile bool _isDisposed;

        public bool IsDisposed => _isDisposed;

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            _isDisposed = true;
        }
    }

    private sealed class CallbackLogger(Action onLog) : ILogger<CvmFileStore>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => onLog();
    }

    private sealed class BrokenStream : Stream
    {
        private bool _sentFirstChunk;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_sentFirstChunk)
            {
                throw new IOException("connection reset");
            }

            _sentFirstChunk = true;
            buffer[offset] = (byte)'x';
            return 1;
        }

        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
