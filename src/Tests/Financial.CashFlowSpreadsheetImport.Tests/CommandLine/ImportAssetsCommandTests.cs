using System.Text.Json.Nodes;
using Financial.CashFlow.Infrastructure.Persistence;
using Financial.CashFlow.Infrastructure.Tools.CashFlowSpreadsheetImport.CommandLine;
using Financial.CashFlowSpreadsheetImport.Tests.AssetsImport;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlowSpreadsheetImport.Tests.CommandLine;

[Trait("Category", "Integration")]
public sealed class ImportAssetsCommandTests : IDisposable
{
    private const string DataJson = $$"""
        {
          "Unknown": { "Text": "Pão", "Number": 1.10 },
          "Accounts": [
            { "Id": "7b0f0000-0000-0000-0000-000000000001", "Name": "{{SmallAssetsWorkbook.AccountName}}", "Template": "Bank", "Currency": "GBP", "IsActive": true, "OpeningBalance": { "Amount": 100.50, "StartDate": "2026-01-01" }, "RoundUp": { "Enabled": false }, "Pots": null, "CategoryId": null }
          ],
          "InvestmentAccounts": [],
          "Version": 5
        }
        """;

    private const string Report = """
        Brazil: 3 lines
          Beach Hut (BRL)
          Apartamento Debora (BRL, inactive)
          Blue Broker (BRL): Sell with care

        United Kingdom: 2 lines
          Green Pension (workplace) (GBP)
          Harbour Bank (GBP)

        Life insurance: 2 lines
          North Mutual (BRL)
          FundApps (GBP, inactive)

        Records: 6
          2024-01-01: 4 values, Brazil BRL 200.00, United Kingdom GBP 500.00
          2024-07-01: 4 values, Brazil BRL 220.00, United Kingdom GBP 600.00
          2025-01-04: 4 values, Brazil BRL 230.00, United Kingdom GBP 700.00
          2025-07-01: 6 values, Brazil BRL 240.00, United Kingdom GBP 830.00
          2026-01-01: 6 values, Brazil BRL 250.25, United Kingdom GBP 920.00
          2026-07-01: 5 values, Brazil BRL 60.50, United Kingdom GBP 1,010.30
        """;

    private readonly string _root = Directory.CreateTempSubdirectory("cf-assets-").FullName;
    private readonly string _toolDirectory;
    private readonly string _livePath;
    private readonly string _copies;
    private readonly string _workbookPath;
    private readonly string _dataPath;
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    public ImportAssetsCommandTests()
    {
        _toolDirectory = Path.Combine(_root, "src", "Tools");
        _copies = Path.Combine(_root, "copies");
        _livePath = Path.Combine(_root, "data", "data-cashflow.json");
        _workbookPath = Path.Combine(_root, "assets.xlsx");
        _dataPath = Path.Combine(_copies, "copy.json");
        Directory.CreateDirectory(_toolDirectory);
        Directory.CreateDirectory(_copies);
        Directory.CreateDirectory(Path.Combine(_root, "data"));
        File.WriteAllText(Path.Combine(_root, "src", "Financial.slnx"), "<Solution />");
        File.WriteAllText(_dataPath, DataJson);
        SaveWorkbook();
    }

    public void Dispose()
    {
        _output.Dispose();
        _error.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    [Trait("AC", "P78-F06-spreadsheet-import-01")]
    public async Task Run_WithoutWrite_PrintsTheReportAndChangesNoFile()
    {
        var exitCode = await RunAsync();

        using (new AssertionScope())
        {
            exitCode.Should().Be(0);
            Lines(_output).Should().Equal(
                [.. Report.ReplaceLineEndings("\n").Split('\n'), "", "Dry run: nothing was written. Run again with --write to save."]);
            ShouldHaveLeftTheCopyAsItWas(DataJson);
        }
    }

    [Fact]
    [Trait("AC", "P78-F06-spreadsheet-import-02")]
    public async Task Run_WithWrite_BacksUpAndSavesTheLinesAndRecords()
    {
        var exitCode = await RunAsync("--write");

        var saved = new CashFlowSerializerAdapter().Deserialize(File.ReadAllText(_dataPath));
        var backup = Directory.GetFiles(_copies, "copy.backup-migration-*").Should().ContainSingle().Which;
        using (new AssertionScope())
        {
            exitCode.Should().Be(0);
            File.ReadAllText(backup).Should().Be(DataJson);
            saved.AssetLines.Select(line => (line.Name, line.IsActive)).Should().Equal(
                ("Beach Hut", true), ("Apartamento Debora", false), ("Blue Broker", true),
                ("Green Pension (workplace)", true), ("Harbour Bank", true),
                ("North Mutual", true), ("FundApps", false));
            saved.AssetRecords.Should().HaveCount(6);
            saved.AssetRecords.Last().Values.Select(value => (value.Line.Name, value.Value)).Should().Equal(
                ("Apartamento Debora", 0m), ("Blue Broker", 60.5m), ("Green Pension (workplace)", 1000.1m), ("Harbour Bank", 10.2m), ("North Mutual", 5000m));
            Lines(_output)[^2..].Should().Equal($"Backed up {_dataPath} to {backup}.", $"Wrote {_dataPath}.");
        }
    }

    [Fact]
    [Trait("AC", "P78-F06-spreadsheet-import-09")]
    public async Task Run_WithWrite_LeavesEverythingElseAsItWasAndLinksNothing()
    {
        await RunAsync("--write");

        var saved = JsonNode.Parse(File.ReadAllText(_dataPath))!.AsObject();
        var lines = saved["AssetLines"]!.AsArray();
        var harbourBank = lines.Single(line => (string?)line!["Name"] == SmallAssetsWorkbook.AccountName)!.AsObject();
        saved.Remove("AssetLines");
        saved.Remove("AssetRecords");
        using (new AssertionScope())
        {
            saved.ToJsonString().Should().Be(JsonNode.Parse(DataJson)!.ToJsonString());
            harbourBank.Where(property => property.Value is not null).Select(property => property.Key)
                .Should().BeEquivalentTo("Id", "Name", "Section", "Currency", "IsActive");
            harbourBank["Id"]!.ToString().Should().NotBe("7b0f0000-0000-0000-0000-000000000001");
        }
    }

    [Fact]
    [Trait("AC", "P78-F06-spreadsheet-import-07")]
    public async Task Run_SecondTime_IsRefused()
    {
        await RunAsync("--write");
        var afterFirstRun = File.ReadAllText(_dataPath);

        var exitCode = await RunAsync("--write");

        using (new AssertionScope())
        {
            exitCode.Should().Be(1);
            Lines(_error).Should().Equal("This file already has asset lines or records. Nothing was written.");
            File.ReadAllText(_dataPath).Should().Be(afterFirstRun);
            Directory.GetFiles(_copies).Should().HaveCount(2);
        }
    }

    [Theory]
    [Trait("AC", "P78-F06-spreadsheet-import-07")]
    [Trait("AC", "P78-F06-spreadsheet-import-08")]
    [InlineData("B5", "sixty", "Cell B5: 'sixty' is not a number. Nothing was written.")]
    [InlineData("B6", 61.5, "Brazil on 2026-07-01: the workbook's total is 61.50 (cell B6), its lines add up to 60.50. Nothing was written.")]
    public async Task Run_WorkbookThatCannotBeImported_IsRefusedAndWritesNothing(string address, object content, string expected)
    {
        SaveWorkbook(address, content);

        var exitCode = await RunAsync("--write");

        using (new AssertionScope())
        {
            exitCode.Should().Be(1);
            Lines(_error).Should().Equal(expected);
            _output.ToString().Should().BeEmpty();
            ShouldHaveLeftTheCopyAsItWas(DataJson);
        }
    }

    [Fact]
    public async Task Run_FileThatIsNotAWorkbook_IsRefused()
    {
        File.WriteAllText(_workbookPath, "not a workbook");

        var exitCode = await RunAsync("--write");

        using (new AssertionScope())
        {
            exitCode.Should().Be(1);
            _error.ToString().Trim().Should().EndWith("Nothing was written.");
            ShouldHaveLeftTheCopyAsItWas(DataJson);
        }
    }

    [Fact]
    public async Task Run_OlderDataVersion_AsksForTheMigrateCommand()
    {
        const string older = """{ "Version": 4 }""";
        File.WriteAllText(_dataPath, older);

        var exitCode = await RunAsync("--write");

        using (new AssertionScope())
        {
            exitCode.Should().Be(1);
            Lines(_error).Should().Equal(
                $"{_dataPath} is version 4; this build needs version 5. Run the migrate command first. Nothing was written.");
            ShouldHaveLeftTheCopyAsItWas(older);
        }
    }

    [Fact]
    public async Task Run_LiveDataFile_IsRefused()
    {
        File.WriteAllText(_livePath, DataJson);

        var exitCode = await RunWithAsync("--workbook", _workbookPath, "--data", _livePath, "--write");

        using (new AssertionScope())
        {
            exitCode.Should().Be(1);
            Lines(_error).Should().Equal("Refusing to change the live data file. Pass a copy. Nothing was written.");
            File.ReadAllText(_livePath).Should().Be(DataJson);
            Directory.GetFiles(Path.GetDirectoryName(_livePath)!).Should().ContainSingle();
        }
    }

    [Fact]
    public async Task Run_MissingFile_IsNamed()
    {
        var missing = Path.Combine(_copies, "missing");

        var exitCodes = new[]
        {
            await RunWithAsync("--workbook", missing, "--data", _dataPath),
            await RunWithAsync("--workbook", _workbookPath, "--data", missing)
        };

        using (new AssertionScope())
        {
            exitCodes.Should().Equal(1, 1);
            Lines(_error).Should().Equal(
                $"Workbook not found: {missing}. Nothing was written.",
                $"Data file not found: {missing}. Nothing was written.");
        }
    }

    [Fact]
    public async Task Run_BadArguments_PrintsTheUsageAndExits2()
    {
        var exitCode = await RunWithAsync("--write");

        using (new AssertionScope())
        {
            exitCode.Should().Be(2);
            Lines(_error).Should().Equal(ImportAssetsArguments.UsageLine);
        }
    }

    private void SaveWorkbook(string? address = null, object? content = null)
    {
        using var workbook = SmallAssetsWorkbook.Create();
        if (address is not null)
        {
            workbook.Worksheet(1).Cell(address).Value = ClosedXML.Excel.XLCellValue.FromObject(content);
        }

        workbook.SaveAs(_workbookPath);
    }

    private void ShouldHaveLeftTheCopyAsItWas(string json)
    {
        File.ReadAllText(_dataPath).Should().Be(json);
        Directory.GetFiles(_copies).Should().ContainSingle();
    }

    private Task<int> RunAsync(params string[] extra) => RunWithAsync(["--workbook", _workbookPath, "--data", _dataPath, .. extra]);

    private Task<int> RunWithAsync(params string[] args) =>
        ImportAssetsCommand.RunAsync(args, _toolDirectory, _output, _error, TestClock.At());

    private static string[] Lines(StringWriter writer) => writer.ToString().TrimEnd().ReplaceLineEndings("\n").Split('\n');
}
