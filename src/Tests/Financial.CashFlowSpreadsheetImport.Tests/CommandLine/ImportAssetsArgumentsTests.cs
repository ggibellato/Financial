using Financial.CashFlow.Infrastructure.Tools.CashFlowSpreadsheetImport.CommandLine;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlowSpreadsheetImport.Tests.CommandLine;

[Trait("Category", "Unit")]
public class ImportAssetsArgumentsTests
{
    [Theory]
    [InlineData(false, "--workbook", "w.xlsx", "--data", "d.json")]
    [InlineData(true, "--write", "--data", "d.json", "--workbook", "w.xlsx")]
    public void TryParse_BothPaths_ReturnsThemAndWhetherToWrite(bool expectedWrite, params string[] args)
    {
        var parsed = ImportAssetsArguments.TryParse(args, out var arguments, out var refusal);

        using (new AssertionScope())
        {
            parsed.Should().BeTrue();
            arguments.Should().Be(new ImportAssetsArguments("w.xlsx", "d.json", expectedWrite));
            refusal.Should().BeNull();
        }
    }

    [Theory]
    [InlineData]
    [InlineData("--workbook", "w.xlsx")]
    [InlineData("--data", "d.json")]
    [InlineData("--workbook", "--data", "d.json")]
    [InlineData("--workbook", "w.xlsx", "--data")]
    [InlineData("--workbook", "w.xlsx", "--data", " ")]
    [InlineData("--workbook", "w.xlsx", "--data", "d.json", "--force")]
    [InlineData("w.xlsx", "--data", "d.json")]
    public void TryParse_MissingOrUnknownArgument_ReturnsTheUsage(params string[] args)
    {
        var parsed = ImportAssetsArguments.TryParse(args, out var arguments, out var refusal);

        using (new AssertionScope())
        {
            parsed.Should().BeFalse();
            arguments.Should().BeNull();
            refusal.Should().Be("Usage: CashFlowSpreadsheetImport import-assets --workbook <workbook.xlsx> --data <path> [--write]");
        }
    }
}
