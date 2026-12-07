using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Interfaces;
using Financial.TestUtilities;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class CvmFundRegisterAcceptanceTests : ApiEndpointTests
{
    private const string Btci11 = "09552812000114";
    private const string MaskedBtci11 = "09.552.812/0001-14";
    private const string RegisterName = "BTG PACTUAL CRÉDITO IMOBILIÁRIO - FUNDO DE CRI - FI IMOBILIÁRIO RESPONSABILIDADE LIMITADA";
    private const string MonthlyName = "BTG CRÉDITO IMOB FII";
    private const string Administrator = "BTG PACTUAL SERVICOS FINANCEIROS S.A. DISTRIBUIDOR";
    private const string AdministratorCnpj = "59281253000123";
    private const string RegisterFile = "registro_fundo_classe.zip";
    private const string Report2025 = "inf_mensal_fii_2025.zip";
    private const int TaxYear = 2025;

    private readonly FakeTimeProvider _clock;
    private readonly FakeCvmServer _cvm;

    public CvmFundRegisterAcceptanceTests()
        : this(TestClock.At(new DateTimeOffset(2026, 3, 14, 12, 0, 0, TimeSpan.Zero)), new FakeCvmServer())
    {
    }

    private CvmFundRegisterAcceptanceTests(FakeTimeProvider clock, FakeCvmServer cvm)
        : base(timeProvider: clock, cvmHandler: cvm.Handler)
    {
        _clock = clock;
        _cvm = cvm;
    }

    private IFundRegisterLookup Lookup => Services.GetRequiredService<IFundRegisterLookup>();

    [Fact]
    [Trait("AC", "P73-F03-cvm-fund-register-01")]
    public async Task FindAsync_Btci11For2025_ReturnsTheRegisterNameAndTheDecemberAdministrator()
    {
        ServeRegister();
        ServeReport(TaxYear, Row("2025-11-01", "OLD ADMINISTRATOR"), Row("2025-12-01", Administrator));

        var entry = await Lookup.FindAsync(MaskedBtci11, TaxYear);

        entry.Should().Be(new FundRegisterEntryDTO(
            FundRegisterStatus.Found, new DateOnly(2025, 12, 1), new DateOnly(2026, 3, 14), RegisterName, true, Administrator, AdministratorCnpj));
    }

    [Fact]
    [Trait("AC", "P73-F03-cvm-fund-register-02")]
    public async Task TwoLookupsWithin12Hours_DownloadEachFileOnce()
    {
        ServeRegister();
        ServeReport(TaxYear, Row("2025-12-01", Administrator));

        await Lookup.FindAsync(Btci11, TaxYear);
        _clock.Advance(TimeSpan.FromHours(11));
        await Lookup.FindAsync(Btci11, TaxYear);

        _cvm.Requests.Should().BeEquivalentTo(Report2025, RegisterFile);
    }

    [Fact]
    [Trait("AC", "P73-F03-cvm-fund-register-03")]
    public async Task CvmDownWithACachedCopy_SucceedsAndReportsTheCopyDate()
    {
        ServeRegister();
        ServeReport(TaxYear, Row("2025-12-01", Administrator));
        var first = await Lookup.FindAsync(Btci11, TaxYear);
        _cvm.IsDown = true;
        _clock.Advance(TimeSpan.FromHours(13));

        var offline = await Lookup.FindAsync(Btci11, TaxYear);

        offline.Should().Be(first);
        offline.CopyDate.Should().Be(new DateOnly(2026, 3, 14));
    }

    [Fact]
    [Trait("AC", "P73-F03-cvm-fund-register-04")]
    public async Task CvmDownWithNoCopy_ReturnsNoCopy()
    {
        _cvm.IsDown = true;

        var entry = await Lookup.FindAsync(Btci11, TaxYear);

        entry.Should().Be(FundRegisterEntryDTO.NoCopy);
    }

    [Fact]
    [Trait("AC", "P73-F03-cvm-fund-register-05")]
    public async Task DownloadWithoutCnpjAdministrador_KeepsThePreviousCopy()
    {
        ServeRegister();
        ServeReport(TaxYear, Row("2025-12-01", Administrator));
        var first = await Lookup.FindAsync(Btci11, TaxYear);
        _cvm.Serve(Report2025, CvmFiiMonthlyReportZip.BuildCsv(
            TaxYear,
            CvmFiiMonthlyReportZip.Header.Replace(";CNPJ_Administrador", ""),
            $"Classe;{MaskedBtci11};2025-12-01;2;2025-12-01;{MonthlyName};BR;NEW ADMINISTRATOR;www.example.com"));
        _clock.Advance(TimeSpan.FromHours(13));

        await Lookup.FindAsync(Btci11, TaxYear);
        await Eventually.HoldsAsync(() => _cvm.Requests.Count(request => request == Report2025) == 2);
        var after = await Lookup.FindAsync(Btci11, TaxYear);

        after.Should().Be(first);
    }

    [Fact]
    [Trait("AC", "P73-F03-cvm-fund-register-06")]
    public async Task LatestReportIsOctober_ReturnsOctober()
    {
        ServeRegister();
        ServeReport(TaxYear, [.. Enumerable.Range(1, 10).Select(month => Row($"2025-{month:00}-01", Administrator))]);

        var entry = await Lookup.FindAsync(Btci11, TaxYear);

        entry.Status.Should().Be(FundRegisterStatus.Found);
        entry.ReferenceMonth.Should().Be(new DateOnly(2025, 10, 1));
    }

    [Fact]
    [Trait("AC", "P73-F03-cvm-fund-register-07")]
    public async Task AdministratorChangedInJanuary_ReturnsTheDecemberOne()
    {
        ServeRegister();
        ServeReport(TaxYear, Row("2025-12-01", Administrator));
        ServeReport(2026, CvmFiiMonthlyReportZip.Row(MaskedBtci11, "2026-01-01", MonthlyName, "NEW ADMINISTRATOR", "11222333000181"));

        var entry = await Lookup.FindAsync(Btci11, TaxYear);

        entry.AdministratorName.Should().Be(Administrator);
        entry.AdministratorCnpj.Should().Be(AdministratorCnpj);
    }

    [Theory]
    [Trait("AC", "P73-F03-cvm-fund-register-08")]
    [InlineData("register without the fund")]
    [InlineData("register not published")]
    public async Task RegisterMissingTheFundOrUnavailable_ReturnsTheMonthlyName(string register)
    {
        if (register == "register without the fund")
        {
            _cvm.Serve(RegisterFile, CvmFundRegisterZip.Build([CvmFundRegisterZip.ClassRow("11222333000181", "OTHER FUND")], []));
        }

        ServeReport(TaxYear, Row("2025-12-01", Administrator));

        var entry = await Lookup.FindAsync(Btci11, TaxYear);

        entry.FundName.Should().Be(MonthlyName);
        entry.IsFundNameFromRegister.Should().BeFalse();
    }

    private void ServeRegister() => _cvm.Serve(RegisterFile, CvmFundRegisterZip.Build([CvmFundRegisterZip.ClassRow(Btci11, RegisterName)], []));

    private void ServeReport(int year, params string[] rows) => _cvm.Serve($"inf_mensal_fii_{year}.zip", CvmFiiMonthlyReportZip.Build(year, rows));

    private static string Row(string referenceDate, string administratorName) =>
        CvmFiiMonthlyReportZip.Row(MaskedBtci11, referenceDate, MonthlyName, administratorName, AdministratorCnpj);
}
