using System.Diagnostics.CodeAnalysis;

namespace Financial.CashFlow.Infrastructure.Tools.CashFlowSpreadsheetImport.CommandLine;

public sealed record ImportAssetsArguments(string WorkbookPath, string DataPath, bool Write)
{
    public const string CommandName = "import-assets";

    private const string WorkbookFlag = "--workbook";
    private const string DataFlag = "--data";
    private const string WriteFlag = "--write";

    public static readonly string UsageLine =
        $"Usage: CashFlowSpreadsheetImport {CommandName} {WorkbookFlag} <workbook.xlsx> {DataFlag} <path> [{WriteFlag}]";

    public static bool TryParse(
        string[] args,
        [NotNullWhen(true)] out ImportAssetsArguments? arguments,
        [NotNullWhen(false)] out string? refusal)
    {
        arguments = null;
        refusal = UsageLine;

        string? workbookPath = null;
        string? dataPath = null;
        var write = false;

        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == WriteFlag)
            {
                write = true;
                continue;
            }

            if (args[i] is not (WorkbookFlag or DataFlag) || i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                return false;
            }

            if (args[i] == WorkbookFlag)
            {
                workbookPath = args[++i];
            }
            else
            {
                dataPath = args[++i];
            }
        }

        if (string.IsNullOrWhiteSpace(workbookPath) || string.IsNullOrWhiteSpace(dataPath))
        {
            return false;
        }

        arguments = new ImportAssetsArguments(workbookPath, dataPath, write);
        refusal = null;
        return true;
    }
}
