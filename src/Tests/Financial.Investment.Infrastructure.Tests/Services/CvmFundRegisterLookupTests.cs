using Financial.Integrations.WebPageParser;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Infrastructure.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Financial.Investment.Infrastructure.Tests.Services;

[Trait("Category", "Integration")]
public sealed class CvmFundRegisterLookupTests : IDisposable
{
    private const string Fund = "11222333000181";
    private const string MaskedFund = "11.222.333/0001-81";
    private const string RegisterName = "FUNDO TESTE - FII RESPONSABILIDADE LIMITADA";
    private const string MonthlyName = "FUNDO TESTE FII";
    private const string Administrator = "ADMINISTRADORA S.A.";
    private const string AdministratorCnpj = "59281253000123";
    private const string RegisterFile = "registro_fundo_classe.zip";
    private const string Report2025 = "inf_mensal_fii_2025.zip";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "cvm-register-lookup-tests-" + Guid.NewGuid().ToString("N"));
    private readonly FakeTimeProvider _clock = TestClock.At(new DateTimeOffset(2026, 7, 1, 23, 30, 0, TimeSpan.Zero));
    private readonly RecordingLogger<CvmFundRegisterLookup> _logger = new();
    private readonly FakeCvmServer _cvm = new();
    private readonly CvmFundRegisterLookup _sut;

    public CvmFundRegisterLookupTests()
    {
        _sut = new CvmFundRegisterLookup(
            new CvmFileStore(
                new HttpClient(_cvm.Handler),
                new CvmFileStoreSettings(_folder, TimeSpan.FromHours(12), TimeSpan.FromMinutes(30), KeepMonths: 3),
                _clock,
                NullLogger<CvmFileStore>.Instance),
            _clock,
            _logger);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public async Task FindAsync_ReportAndRegisterListTheFund_ReturnsBothAndTheLocalCopyDate()
    {
        ServeRegister(RegisterName);
        ServeReport(Row(AdministratorCnpj));

        var entry = await _sut.FindAsync(MaskedFund, 2025);

        entry.Should().Be(new FundRegisterEntryDTO(
            FundRegisterStatus.Found, new DateOnly(2025, 12, 1), new DateOnly(2026, 7, 2), false, RegisterName, true, Administrator, AdministratorCnpj));
    }

    [Fact]
    public async Task FindAsync_CopyCheckedBeforeYesterday_IsOutdated()
    {
        ServeRegister(RegisterName);
        ServeReport(Row(AdministratorCnpj));
        await _sut.FindAsync(Fund, 2025);
        _cvm.IsDown = true;

        _clock.Advance(TimeSpan.FromDays(1));
        var checkedYesterday = await _sut.FindAsync(Fund, 2025);
        _clock.Advance(TimeSpan.FromDays(1));
        var checkedTwoDaysAgo = await _sut.FindAsync(Fund, 2025);

        checkedYesterday.IsCopyOutdated.Should().BeFalse();
        checkedTwoDaysAgo.IsCopyOutdated.Should().BeTrue();
        checkedTwoDaysAgo.CopyDate.Should().Be(new DateOnly(2026, 7, 2));
    }

    [Theory]
    [InlineData("59281252000123")]
    [InlineData("")]
    public async Task FindAsync_AdministratorCnpjMissingOrFailingTheCheckDigits_ReturnsNoAdministrator(string administratorCnpj)
    {
        ServeRegister(RegisterName);
        ServeReport(Row(administratorCnpj));

        var entry = await _sut.FindAsync(Fund, 2025);

        entry.Status.Should().Be(FundRegisterStatus.Found);
        entry.AdministratorName.Should().BeNull();
        entry.AdministratorCnpj.Should().BeNull();
    }

    [Fact]
    public async Task FindAsync_ReportDoesNotListTheFund_ReturnsNotListedWithTheRegisterName()
    {
        ServeRegister(RegisterName);
        ServeReport(CvmFiiMonthlyReportZip.Row("22.333.444/0001-55", "2025-12-01", "OUTRO FII", Administrator, AdministratorCnpj));

        var entry = await _sut.FindAsync(Fund, 2025);

        entry.Should().Be(new FundRegisterEntryDTO(FundRegisterStatus.NotListed, null, new DateOnly(2026, 7, 2), false, RegisterName, true, null, null));
    }

    [Fact]
    public async Task FindAsync_ReportNotPublished_ReturnsNoCopyEvenWithTheRegister()
    {
        ServeRegister(RegisterName);

        var entry = await _sut.FindAsync(Fund, 2025);

        entry.Should().Be(FundRegisterEntryDTO.NoCopy);
    }

    [Fact]
    public async Task FindAsync_UnreadableCachedReport_ReturnsNoCopyAndLogsOnce()
    {
        ServeRegister(RegisterName);
        Directory.CreateDirectory(_folder);
        var cachedReport = Path.Combine(_folder, Report2025);
        File.WriteAllText(cachedReport, "not a zip");
        File.SetLastWriteTimeUtc(cachedReport, _clock.GetUtcNow().UtcDateTime);

        var first = await _sut.FindAsync(Fund, 2025);
        var second = await _sut.FindAsync(Fund, 2025);

        first.Should().Be(FundRegisterEntryDTO.NoCopy);
        second.Should().Be(FundRegisterEntryDTO.NoCopy);
        var entry = _logger.Entries.Should().ContainSingle().Subject;
        entry.Level.Should().Be(LogLevel.Error);
        entry.Message.Should().Be("ReadCvmFundFile could not read inf_mensal_fii_2025.zip after CvmReportException");
    }

    [Fact]
    public async Task FindAsync_RegisterUnavailable_ReturnsTheMonthlyName()
    {
        ServeReport(Row(AdministratorCnpj));

        var entry = await _sut.FindAsync(Fund, 2025);

        entry.FundName.Should().Be(MonthlyName);
        entry.IsFundNameFromRegister.Should().BeFalse();
        _cvm.Requests.Should().Contain(RegisterFile);
    }

    [Theory]
    [InlineData("1122233300018")]
    [InlineData("11222333000182")]
    [InlineData(" ")]
    public async Task FindAsync_InvalidFundCnpj_Throws(string fundCnpj)
    {
        var act = () => _sut.FindAsync(fundCnpj, 2025);

        await act.Should().ThrowAsync<ArgumentException>();
        _cvm.Requests.Should().BeEmpty();
    }

    private void ServeRegister(string name) =>
        _cvm.Serve(RegisterFile, CvmFundRegisterZip.Build([CvmFundRegisterZip.ClassRow(Fund, name)], []));

    private void ServeReport(params string[] rows) => _cvm.Serve(Report2025, CvmFiiMonthlyReportZip.Build(2025, rows));

    private static string Row(string administratorCnpj) =>
        CvmFiiMonthlyReportZip.Row(MaskedFund, "2025-12-01", MonthlyName, Administrator, administratorCnpj);
}
