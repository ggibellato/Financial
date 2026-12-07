using FluentAssertions;
using Financial.Integrations.WebPageParser;
using Financial.TestUtilities;

namespace Financial.WebPageParser.Tests;

[Trait("Category", "Unit")]
public sealed class CvmFundRegisterTests : IDisposable
{
    private const string Fund = "11222333000181";
    private const string Btci11 = "09552812000114";
    private const string Btci11Name = "BTG PACTUAL CRÉDITO IMOBILIÁRIO - FUNDO DE CRI - FI IMOBILIÁRIO RESPONSABILIDADE LIMITADA";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "cvm-register-tests-" + Guid.NewGuid().ToString("N"));

    public CvmFundRegisterTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void RemoteFile_PointsAtTheRegister()
    {
        CvmFundRegister.RemoteFile.Source.Should().Be(new Uri("https://dados.cvm.gov.br/dados/FI/CAD/DADOS/registro_fundo_classe.zip"));
        CvmFundRegister.RemoteFile.FileName.Should().Be("registro_fundo_classe.zip");
    }

    [Theory]
    [InlineData(Btci11, Btci11Name)]
    [InlineData("04684251000193", "ARPOADOR FUNDO DE INVESTIMENTO FINANCEIRO RENDA FIXA - RESPONSABILIDADE LIMITADA")]
    [InlineData("00000432000100", "COPESUL  - FUNDO DE INVESTIMENTO MULTIMERCADO  -  CREDITO PRIVADO")]
    public void ReadName_RealSample_PinsSeparatorEncodingAndColumns(string cnpj, string expected)
    {
        var path = Save(CvmDailyReportZip.BuildEntries(
            (CvmFundRegisterZip.ClassEntryName, Sample("registro_classe_sample.csv")),
            (CvmFundRegisterZip.FundEntryName, Sample("registro_fundo_sample.csv"))));

        CvmFundRegister.ReadName(path, cnpj).Should().Be(expected);
    }

    [Fact]
    public void ReadName_ClassAndFundRecords_ReturnsTheClassName()
    {
        var name = Read([CvmFundRegisterZip.ClassRow(Fund, "CLASS NAME")], [CvmFundRegisterZip.FundRow(Fund, "FUND NAME")]);

        name.Should().Be("CLASS NAME");
    }

    [Fact]
    public void ReadName_OnlyAFundRecord_ReturnsTheFundName()
    {
        var name = Read([CvmFundRegisterZip.ClassRow("22333444000155", "OTHER CLASS")], [CvmFundRegisterZip.FundRow(Fund, "FUND NAME")]);

        name.Should().Be("FUND NAME");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadName_CancelledAndActiveRows_ReturnsTheActiveOne(bool cancelledLast)
    {
        string[] rows = [CvmFundRegisterZip.ClassRow(Fund, "ACTIVE NAME"), CvmFundRegisterZip.ClassRow(Fund, "OLD NAME", "Cancelado")];

        var name = Read(cancelledLast ? rows : [.. rows.Reverse()], []);

        name.Should().Be("ACTIVE NAME");
    }

    [Fact]
    public void ReadName_OnlyCancelledRows_ReturnsTheLastOne()
    {
        var name = Read([], [CvmFundRegisterZip.FundRow(Fund, "FIRST", "Cancelado"), CvmFundRegisterZip.FundRow(Fund, "SECOND", "Cancelado")]);

        name.Should().Be("SECOND");
    }

    [Fact]
    public void ReadName_NotListed_ReturnsNull()
    {
        var name = Read([CvmFundRegisterZip.ClassRow("22333444000155", "OTHER CLASS")], [CvmFundRegisterZip.FundRow("22333444000155", "OTHER FUND")]);

        name.Should().BeNull();
    }

    [Theory]
    [InlineData("11.222.333/0001-81")]
    [InlineData("")]
    public void ReadName_CnpjNotFourteenDigits_Throws(string cnpj)
    {
        var path = Save(CvmFundRegisterZip.Build([CvmFundRegisterZip.ClassRow(Fund, "CLASS NAME")], []));

        var act = () => CvmFundRegister.ReadName(path, cnpj);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ReadName_MissingColumn_ThrowsFormatNotRecognised()
    {
        var path = Save(CvmFundRegisterZip.BuildCsvs("CNPJ_Classe;Situacao", [], CvmFundRegisterZip.FundHeader, []));

        var act = () => CvmFundRegister.ReadName(path, Fund);

        act.Should().Throw<CvmReportException>().Which.Failure.Should().Be(CvmReportFailure.FormatNotRecognised);
    }

    public static TheoryData<string, bool> Files => new()
    {
        { "complete", true },
        { "missing registro_fundo.csv", false },
        { "missing Denominacao_Social", false },
        { "not a zip", false },
    };

    [Theory]
    [MemberData(nameof(Files))]
    public void IsReadable_AcceptsOnlyACompleteRegister(string file, bool expected)
    {
        var path = Save(file switch
        {
            "complete" => CvmFundRegisterZip.Build([], []),
            "missing registro_fundo.csv" => CvmDailyReportZip.BuildEntries(
                (CvmFundRegisterZip.ClassEntryName, CvmFiiMonthlyReportZip.Latin1Csv(CvmFundRegisterZip.ClassHeader, []))),
            "missing Denominacao_Social" => CvmFundRegisterZip.BuildCsvs(
                CvmFundRegisterZip.ClassHeader, [], CvmFundRegisterZip.FundHeader.Replace(";Denominacao_Social", ""), []),
            _ => "not a zip"u8.ToArray(),
        });

        CvmFundRegister.IsReadable(path).Should().Be(expected);
    }

    private static byte[] Sample(string fileName) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestData", fileName));

    private string? Read(IEnumerable<string> classRows, IEnumerable<string> fundRows) =>
        CvmFundRegister.ReadName(Save(CvmFundRegisterZip.Build(classRows, fundRows)), Fund);

    private string Save(byte[] zip)
    {
        var path = Path.Combine(_folder, "registro_fundo_classe.zip");
        File.WriteAllBytes(path, zip);
        return path;
    }
}
