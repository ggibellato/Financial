using ClosedXML.Excel;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Infrastructure.Tools.CashFlowSpreadsheetImport.AssetsImport;
using Financial.Shared.Abstractions.Currencies;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlowSpreadsheetImport.Tests.AssetsImport;

[Trait("Category", "Unit")]
public sealed class AssetsWorkbookReaderTests : IDisposable
{
    private static readonly DateOnly July2026 = new(2026, 7, 1);
    private static readonly DateOnly January2026 = new(2026, 1, 1);
    private static readonly DateOnly July2025 = new(2025, 7, 1);
    private static readonly DateOnly January2024 = new(2024, 1, 1);

    private readonly XLWorkbook _workbook = SmallAssetsWorkbook.Create();
    private readonly IXLWorksheet _sheet;

    public AssetsWorkbookReaderTests() => _sheet = _workbook.Worksheet(1);

    public void Dispose() => _workbook.Dispose();

    [Fact]
    [Trait("AC", "P78-F06-spreadsheet-import-02")]
    public void Read_ThreeSections_ReturnsTheLinesInSheetOrderWithSectionCurrencyAndNote()
    {
        var assets = AssetsWorkbookReader.Read(_sheet);

        assets.AssetLines.Select(line => (line.Name, line.Section, line.Currency, line.Note)).Should().Equal(
            ("Beach Hut", AssetSection.Brazil, Currency.BRL, null),
            ("Apartamento Debora", AssetSection.Brazil, Currency.BRL, null),
            ("Blue Broker", AssetSection.Brazil, Currency.BRL, "Sell with care"),
            ("Green Pension (workplace)", AssetSection.UnitedKingdom, Currency.GBP, null),
            ("Harbour Bank", AssetSection.UnitedKingdom, Currency.GBP, null),
            ("North Mutual", AssetSection.LifeInsurance, Currency.BRL, null),
            ("FundApps", AssetSection.LifeInsurance, Currency.GBP, null));
    }

    [Fact]
    [Trait("AC", "P78-F06-spreadsheet-import-02")]
    public void Read_SixDateColumns_ReturnsOneRecordPerDateOldestFirst()
    {
        var assets = AssetsWorkbookReader.Read(_sheet);

        assets.AssetRecords.Select(record => record.Date).Should().Equal(
            January2024, new DateOnly(2024, 7, 1), new DateOnly(2025, 1, 4), July2025, January2026, July2026);
    }

    [Fact]
    [Trait("AC", "P78-F06-spreadsheet-import-03")]
    public void Read_UnitedKingdomColumnDated30June2025_GoesIntoTheRecordOf1July2025()
    {
        var assets = AssetsWorkbookReader.Read(_sheet);

        using (new AssertionScope())
        {
            ValueOf(assets, July2025, "Green Pension (workplace)").Should().Be(800m);
            ValueOf(assets, July2025, "Blue Broker").Should().Be(40m);
        }
    }

    [Fact]
    [Trait("AC", "P78-F06-spreadsheet-import-04")]
    public void Read_ArithmeticCells_ReturnsTheirResult()
    {
        var assets = AssetsWorkbookReader.Read(_sheet);

        using (new AssertionScope())
        {
            ValueOf(assets, July2026, "Blue Broker").Should().Be(60.5m);
            ValueOf(assets, January2026, "FundApps").Should().Be(300m);
        }
    }

    [Fact]
    [Trait("AC", "P78-F06-spreadsheet-import-05")]
    public void Read_EmptyAndZeroCells_AreNoValueAndZero()
    {
        var assets = AssetsWorkbookReader.Read(_sheet);

        using (new AssertionScope())
        {
            ValueOf(assets, July2026, "FundApps").Should().BeNull();
            ValueOf(assets, January2024, "Harbour Bank").Should().BeNull();
            assets.AssetRecords.Should().OnlyContain(record => record.Values.All(value => value.Line.Name != "Beach Hut"));
            ValueOf(assets, July2026, "Apartamento Debora").Should().Be(0m);
            ValueOf(assets, January2024, "Blue Broker").Should().Be(0m);
        }
    }

    [Fact]
    public void Read_ValueStoredWithMoreThanTwoDecimals_IsRoundedToCents()
    {
        _sheet.Cell("D10").Value = 900.004999;

        ValueOf(AssetsWorkbookReader.Read(_sheet), January2026, "Green Pension (workplace)").Should().Be(900m);
    }

    [Fact]
    [Trait("AC", "P78-F06-spreadsheet-import-06")]
    public void Read_EndedLines_AreInactiveAndKeepTheirValues()
    {
        var assets = AssetsWorkbookReader.Read(_sheet);

        using (new AssertionScope())
        {
            assets.AssetLines.Where(line => !line.IsActive).Select(line => line.Name).Should().Equal("Apartamento Debora", "FundApps");
            ValueOf(assets, January2026, "Apartamento Debora").Should().Be(200m);
        }
    }

    [Theory]
    [Trait("AC", "P78-F06-spreadsheet-import-07")]
    [InlineData("A1", "Brazil", "Cell A1: expected the heading 'Brasil', found 'Brazil'.")]
    [InlineData("A8", "Inglaterra", "Cell A8: expected the heading 'Reino Unido', found 'Inglaterra'.")]
    [InlineData("A19", "Leftover", "Cell A19: 'Leftover' is not part of any section.")]
    [InlineData("D2", "soon", "Cell D2: expected a date, found 'soon'.")]
    [InlineData("B5", "60,50", "Cell B5: '60,50' is not a number.")]
    [InlineData("G12", "", "Cell G12: '' is not a number.")]
    [InlineData("A11", "GREEN PENSION (workplace)", "Cell A11: 'GREEN PENSION (workplace)' is already in this section.")]
    [InlineData("A16", "North Mutual", "Cell A16: 'North Mutual' must end with (R$) or (£).")]
    [InlineData("A16", "(R$)", "Cell A16: Name is required.")]
    [InlineData("A17", "Other (£)", "The line 'FundApps' was not found under Life insurance.")]
    public void Read_CellThatCannotBeRead_RefusesAndNamesIt(string address, string content, string expected)
    {
        _sheet.Cell(address).Value = content;

        ReadingTheSheet().Should().Throw<InvalidDataException>().WithMessage(expected);
    }

    [Fact]
    [Trait("AC", "P78-F06-spreadsheet-import-07")]
    public void Read_LifeInsuranceValueWithoutALineName_RefusesAndNamesTheCell()
    {
        _sheet.Cell("D18").Value = 100.0;

        ReadingTheSheet().Should().Throw<InvalidDataException>().WithMessage("Cell D18: this value has no line name.");
    }

    [Theory]
    [Trait("AC", "P78-F06-spreadsheet-import-07")]
    [InlineData("F9", "2025-06-29", "Cell F9: expected the date 2025-07-01, found 2025-06-29.")]
    [InlineData("F15", "2025-06-30", "Cell F15: expected the date 2025-07-01, found 2025-06-30.")]
    [InlineData("D2", "2026-07-01", "Cell D2: the date 2026-07-01 is already in another column.")]
    public void Read_DateThatDoesNotFit_RefusesAndNamesTheCell(string address, string date, string expected)
    {
        _sheet.Cell(address).Value = DateOnly.ParseExact(date, "yyyy-MM-dd").ToDateTime(TimeOnly.MinValue);

        ReadingTheSheet().Should().Throw<InvalidDataException>().WithMessage(expected);
    }

    [Fact]
    [Trait("AC", "P78-F06-spreadsheet-import-08")]
    public void Read_TotalsThatDiffer_RefusesAndNamesEachDateAndSection()
    {
        _sheet.Cell("B12").Value = 1010.31;
        _sheet.Cell("I6").Value = 199.0;

        ReadingTheSheet().Should().Throw<InvalidDataException>().WithMessage(string.Join(
            Environment.NewLine,
            "United Kingdom on 2026-07-01: the workbook's total is 1,010.31 (cell B12), its lines add up to 1,010.30.",
            "Brazil on 2024-01-01: the workbook's total is 199.00 (cell I6), its lines add up to 200.00."));
    }

    private Action ReadingTheSheet() => () => AssetsWorkbookReader.Read(_sheet);

    private static decimal? ValueOf(CashFlowData assets, DateOnly date, string lineName) =>
        assets.AssetRecords.Single(record => record.Date == date).ValueOf(assets.AssetLines.Single(line => line.Name == lineName).Id);
}
