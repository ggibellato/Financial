using System.Globalization;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Rules;

namespace Financial.CashFlow.Infrastructure.Tools.CashFlowSpreadsheetImport.Reporting;

public static class AssetsImportReport
{
    public static string Render(CashFlowData assets)
    {
        ArgumentNullException.ThrowIfNull(assets);

        var lines = new List<string>();
        foreach (var section in assets.AssetLines.GroupBy(line => line.Section))
        {
            lines.Add($"{AssetSections.DisplayName(section.Key)}: {section.Count()} lines");
            lines.AddRange(section.Select(Describe));
            lines.Add(string.Empty);
        }

        lines.Add($"Records: {assets.AssetRecords.Count}");
        lines.AddRange(assets.AssetRecords.Select(Describe));
        return string.Join(Environment.NewLine, lines);
    }

    private static string Describe(AssetLine line)
    {
        var inactive = line.IsActive ? string.Empty : ", inactive";
        var note = line.Note is null ? string.Empty : $": {line.Note}";
        return $"  {line.Name} ({line.Currency}{inactive}){note}";
    }

    private static string Describe(AssetRecord record)
    {
        var totals = AssetSectionTotals.Of(record.Values).Select(total => string.Create(
            CultureInfo.InvariantCulture,
            $"{AssetSections.DisplayName(total.Section)} {total.Currency} {total.Total ?? 0m:N2}"));
        return string.Create(
            CultureInfo.InvariantCulture,
            $"  {record.Date:yyyy-MM-dd}: {record.Values.Count} values, {string.Join(", ", totals)}");
    }
}
