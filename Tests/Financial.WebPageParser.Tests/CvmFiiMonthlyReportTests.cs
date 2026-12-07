using FluentAssertions;
using Financial.Integrations.WebPageParser;
using Financial.TestUtilities;

namespace Financial.WebPageParser.Tests;

[Trait("Category", "Unit")]
public sealed class CvmFiiMonthlyReportTests : IDisposable
{
    private const string Fund = "11222333000181";
    private const string MaskedFund = "11.222.333/0001-81";
    private const string OtherFund = "22.333.444/0001-55";
    private const int Year = 2025;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "cvm-fii-report-tests-" + Guid.NewGuid().ToString("N"));

    public CvmFiiMonthlyReportTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void FileFor_PointsAtTheYearsReport()
    {
        var file = CvmFiiMonthlyReport.FileFor(2025);

        file.Source.Should().Be(new Uri("https://dados.cvm.gov.br/dados/FII/DOC/INF_MENSAL/DADOS/inf_mensal_fii_2025.zip"));
        file.FileName.Should().Be("inf_mensal_fii_2025.zip");
    }

    [Fact]
    public void ReadFund_RealSample_PinsSeparatorEncodingAndColumns()
    {
        var csv = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestData", "inf_mensal_fii_geral_sample.csv"));
        var path = Save(CvmDailyReportZip.BuildEntries((CvmFiiMonthlyReportZip.GeneralEntryName(2026), csv)));

        var entry = CvmFiiMonthlyReport.ReadFund(path, "09552812000114", 2026);

        entry.Should().Be(new CvmFiiMonthlyEntry(
            new DateOnly(2026, 3, 1), "BTG CRÉDITO IMOB FII", "BTG PACTUAL SERVICOS FINANCEIROS S/A DTVM", "59281253000123"));
    }

    [Fact]
    public void ReadFund_DecemberPresent_ReturnsDecember()
    {
        var rows = Enumerable.Range(1, 12).Select(month => Row($"2025-{month:00}-01", $"ADMIN {month}")).ToArray();

        var entry = Read(rows);

        entry.Should().Be(new CvmFiiMonthlyEntry(new DateOnly(2025, 12, 1), "FUNDO TESTE FII", "ADMIN 12", "59281253000123"));
    }

    [Fact]
    public void ReadFund_LatestMonthIsOctober_ReturnsOctober()
    {
        var rows = Enumerable.Range(1, 10).Select(month => Row($"2025-{month:00}-01", $"ADMIN {month}")).ToArray();

        var entry = Read(rows);

        entry!.ReferenceMonth.Should().Be(new DateOnly(2025, 10, 1));
        entry.AdministratorName.Should().Be("ADMIN 10");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadFund_Resubmission_UsesTheHighestVersion(bool resubmissionFirst)
    {
        string[] rows = [Row("2025-12-01", "FIRST", version: 1), Row("2025-12-01", "RESUBMITTED", version: 2)];

        var entry = Read(resubmissionFirst ? [.. rows.Reverse()] : rows);

        entry!.AdministratorName.Should().Be("RESUBMITTED");
    }

    [Fact]
    public void ReadFund_RowsOfAnotherYearOrUnreadable_AreIgnored()
    {
        var entry = Read(
            Row("2025-11-01", "NOVEMBER"),
            Row("2026-01-01", "NEXT YEAR"),
            Row("2025-12-xx", "BAD DATE"),
            CvmFiiMonthlyReportZip.Row(MaskedFund, "2025-12-01", "FUNDO TESTE FII", "BAD VERSION", "59281253000123").Replace(";1;", ";v2;"),
            $"Classe;{MaskedFund};2025-12-01");

        entry!.AdministratorName.Should().Be("NOVEMBER");
    }

    [Fact]
    public void ReadFund_BlankAdministrator_ReturnsNoAdministrator()
    {
        var entry = Read(CvmFiiMonthlyReportZip.Row(MaskedFund, "2025-12-01", "FUNDO TESTE FII", " ", ""));

        entry.Should().Be(new CvmFiiMonthlyEntry(new DateOnly(2025, 12, 1), "FUNDO TESTE FII", null, null));
    }

    [Fact]
    public void ReadFund_MaskedAdministratorCnpj_ReturnsItsDigits()
    {
        var entry = Read(CvmFiiMonthlyReportZip.Row(MaskedFund, "2025-12-01", "FUNDO TESTE FII", "ADMIN", "59.281.253/0001-23"));

        entry!.AdministratorCnpjDigits.Should().Be("59281253000123");
    }

    [Fact]
    public void ReadFund_BlankFundName_ReturnsNoName()
    {
        var entry = Read(CvmFiiMonthlyReportZip.Row(MaskedFund, "2025-12-01", " ", "ADMIN", "59281253000123"));

        entry!.FundName.Should().BeNull();
    }

    [Theory]
    [InlineData(MaskedFund)]
    [InlineData("")]
    public void ReadFund_CnpjNotFourteenDigits_Throws(string cnpj)
    {
        var path = Save(CvmFiiMonthlyReportZip.Build(Year, Row("2025-12-01", "ADMIN")));

        var act = () => CvmFiiMonthlyReport.ReadFund(path, cnpj, Year);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ReadFund_FundAbsent_ReturnsNull()
    {
        var entry = Read(CvmFiiMonthlyReportZip.Row(OtherFund, "2025-12-01", "OUTRO FII", "ADMIN", "59281253000123"));

        entry.Should().BeNull();
    }

    [Fact]
    public void ReadFund_MissingColumn_ThrowsFormatNotRecognised()
    {
        var path = Save(CvmFiiMonthlyReportZip.BuildCsv(Year, "CNPJ_Fundo_Classe;Data_Referencia;Versao", $"{MaskedFund};2025-12-01;1"));

        var act = () => CvmFiiMonthlyReport.ReadFund(path, Fund, Year);

        act.Should().Throw<CvmReportException>().Which.Failure.Should().Be(CvmReportFailure.FormatNotRecognised);
    }

    public static TheoryData<string, bool> Files => new()
    {
        { "complete", true },
        { "missing CNPJ_Administrador", false },
        { "no general file", false },
        { "two general files", false },
        { "not a zip", false },
    };

    [Theory]
    [MemberData(nameof(Files))]
    public void IsReadable_AcceptsOnlyACompleteReport(string file, bool expected)
    {
        var good = CvmFiiMonthlyReportZip.Latin1Csv(CvmFiiMonthlyReportZip.Header, []);
        var path = Save(file switch
        {
            "complete" => CvmFiiMonthlyReportZip.Build(Year),
            "missing CNPJ_Administrador" => CvmFiiMonthlyReportZip.BuildCsv(Year, CvmFiiMonthlyReportZip.Header.Replace(";CNPJ_Administrador", "")),
            "no general file" => CvmDailyReportZip.BuildEntries(("inf_mensal_fii_complemento_2025.csv", good)),
            "two general files" => CvmDailyReportZip.BuildEntries(("inf_mensal_fii_geral_2025.csv", good), ("inf_mensal_fii_geral_2024.csv", good)),
            _ => "not a zip"u8.ToArray(),
        });

        CvmFiiMonthlyReport.IsReadable(path).Should().Be(expected);
    }

    private static string Row(string referenceDate, string administratorName, int version = 1) =>
        CvmFiiMonthlyReportZip.Row(MaskedFund, referenceDate, "FUNDO TESTE FII", administratorName, "59281253000123", version);

    private CvmFiiMonthlyEntry? Read(params string[] rows) =>
        CvmFiiMonthlyReport.ReadFund(Save(CvmFiiMonthlyReportZip.Build(Year, rows)), Fund, Year);

    private string Save(byte[] zip)
    {
        var path = Path.Combine(_folder, "inf_mensal_fii_2025.zip");
        File.WriteAllBytes(path, zip);
        return path;
    }
}
