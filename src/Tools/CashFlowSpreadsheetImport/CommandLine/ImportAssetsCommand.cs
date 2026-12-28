using System.Text.Json;
using ClosedXML.Excel;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Infrastructure.Tools.CashFlowSpreadsheetImport.AssetsImport;
using Financial.CashFlow.Infrastructure.Tools.CashFlowSpreadsheetImport.Reporting;
using Financial.Shared.Infrastructure.Persistence;

namespace Financial.CashFlow.Infrastructure.Tools.CashFlowSpreadsheetImport.CommandLine;

public static class ImportAssetsCommand
{
    private const string LiveFileRefusal = "Refusing to change the live data file. Pass a copy.";
    private const string NothingWritten = "Nothing was written.";
    private const string DryRunNote = "Dry run: nothing was written. Run again with --write to save.";

    public static async Task<int> RunAsync(string[] args, string startDirectory, TextWriter output, TextWriter error, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(clock);

        if (!ImportAssetsArguments.TryParse(args, out var arguments, out var usage))
        {
            error.WriteLine(usage);
            return 2;
        }

        if (RefusalFor(arguments, startDirectory) is { } refusal)
        {
            return Refuse(error, refusal);
        }

        string json;
        CashFlowData assets;
        try
        {
            json = File.ReadAllText(arguments.DataPath);
            AssetsDataFile.EnsureHasNoAssets(json);
            assets = ReadWorkbook(arguments.WorkbookPath);
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or FormatException or IOException or UnauthorizedAccessException)
        {
            return Refuse(error, ex.Message);
        }

        output.WriteLine(AssetsImportReport.Render(assets));
        output.WriteLine();
        if (!arguments.Write)
        {
            output.WriteLine(DryRunNote);
            return 0;
        }

        return await WriteAsync(arguments.DataPath, AssetsDataFile.WithAssets(json, assets), output, error, clock).ConfigureAwait(false);
    }

    private static string? RefusalFor(ImportAssetsArguments arguments, string startDirectory)
    {
        if (LiveDataFileGuard.IsLiveDataFile(arguments.DataPath, startDirectory, LiveDataFileGuard.CashFlowDataFile))
        {
            return LiveFileRefusal;
        }

        if (!File.Exists(arguments.WorkbookPath))
        {
            return $"Workbook not found: {arguments.WorkbookPath}.";
        }

        return File.Exists(arguments.DataPath)
            ? ExistingOutputVersionGuard.RefusalFor(arguments.DataPath)
            : $"Data file not found: {arguments.DataPath}.";
    }

    private static CashFlowData ReadWorkbook(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var workbook = new XLWorkbook(stream);
        return AssetsWorkbookReader.Read(workbook.Worksheet(1));
    }

    private static async Task<int> WriteAsync(string dataPath, string json, TextWriter output, TextWriter error, TimeProvider clock)
    {
        try
        {
            output.WriteLine($"Backed up {dataPath} to {MigrationBackup.Create(dataPath, clock)}.");
            await new LocalJsonStorage(Path.GetFullPath(dataPath)).WriteAsync(json).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"Couldn't write {dataPath}: {ex.Message}");
            return 1;
        }

        output.WriteLine($"Wrote {dataPath}.");
        return 0;
    }

    private static int Refuse(TextWriter error, string reason)
    {
        error.WriteLine($"{reason} {NothingWritten}");
        return 1;
    }
}
