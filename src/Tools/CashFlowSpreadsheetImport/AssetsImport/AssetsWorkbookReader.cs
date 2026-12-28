using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using Financial.Shared.Abstractions.Money;

namespace Financial.CashFlow.Infrastructure.Tools.CashFlowSpreadsheetImport.AssetsImport;

public static partial class AssetsWorkbookReader
{
    private const string DateFormat = "yyyy-MM-dd";

    private sealed record SheetLine(AssetLine Line, int Row);

    private sealed record DateColumn(string Column, DateOnly Date);

    private sealed record SectionBlock(AssetSection Section, int DateRow, IReadOnlyList<SheetLine> Lines, int RowAfterLines);

    public static CashFlowData Read(IXLWorksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);

        var blocks = ReadBlocks(sheet);
        var dateColumns = ReadDateColumns(sheet, blocks);

        var assets = CashFlowData.Create();
        foreach (var sheetLine in blocks.SelectMany(block => block.Lines))
        {
            assets.AddAssetLine(sheetLine.Line);
        }

        foreach (var dateColumn in dateColumns.OrderBy(dateColumn => dateColumn.Date))
        {
            assets.AddAssetRecord(ReadRecord(sheet, blocks, dateColumn));
        }

        EnsureTotalsMatch(sheet, blocks, dateColumns, assets.AssetRecords);

        DeactivateEndedLines(assets);
        return assets;
    }

    private static List<SectionBlock> ReadBlocks(IXLWorksheet sheet)
    {
        var blocks = new List<SectionBlock>();
        var row = 1;
        foreach (var section in AssetsSheetLayout.Sections)
        {
            var block = ReadBlock(sheet, section, row);
            blocks.Add(block);
            row = block.RowAfterLines;
        }

        return NextNamedRow(sheet, row) is { } unexpectedRow
            ? throw Refusal(NameCell(sheet, unexpectedRow), $"'{NameIn(sheet, unexpectedRow)}' is not part of any section")
            : blocks;
    }

    private static SectionBlock ReadBlock(IXLWorksheet sheet, AssetsSheetSection section, int fromRow)
    {
        var headingRow = NextNamedRow(sheet, fromRow) ?? fromRow;
        var heading = NameIn(sheet, headingRow);
        if (!string.Equals(heading, section.Heading, StringComparison.OrdinalIgnoreCase))
        {
            throw Refusal(NameCell(sheet, headingRow), $"expected the heading '{section.Heading}', found '{heading}'");
        }

        var dateRow = headingRow + 1;
        var lines = new List<SheetLine>();
        var row = dateRow + 1;
        for (; NameIn(sheet, row).Length > 0; row++)
        {
            var line = ReadLine(sheet, row, section.Section);
            if (lines.Any(existing => string.Equals(existing.Line.Name, line.Name, StringComparison.OrdinalIgnoreCase)))
            {
                throw Refusal(NameCell(sheet, row), $"'{line.Name}' is already in this section");
            }

            lines.Add(new SheetLine(line, row));
        }

        if (!AssetSections.Totalled.Contains(section.Section))
        {
            EnsureHasNoValues(sheet, row);
        }

        return new SectionBlock(section.Section, dateRow, lines, row);
    }

    private static void EnsureHasNoValues(IXLWorksheet sheet, int row)
    {
        var valueCell = AssetsSheetLayout.ValueColumns.Select(column => sheet.Cell(row, column)).FirstOrDefault(cell => !cell.Value.IsBlank);
        if (valueCell is not null)
        {
            throw Refusal(valueCell, "this value has no line name");
        }
    }

    private static AssetLine ReadLine(IXLWorksheet sheet, int row, AssetSection section)
    {
        var cell = NameCell(sheet, row);
        var (name, currency) = AssetSections.AllowedCurrencies(section) is [var onlyCurrency]
            ? (NameIn(sheet, row), onlyCurrency)
            : NameAndCurrencyIn(cell, NameIn(sheet, row));

        return Refusing(cell, () => AssetLine.Create(name, section, currency, sheet.Cell(row, AssetsSheetLayout.NoteColumn).GetString()));
    }

    private static (string Name, Currency Currency) NameAndCurrencyIn(IXLCell cell, string text)
    {
        if (text.EndsWith(AssetsSheetLayout.RealSuffix, StringComparison.Ordinal))
        {
            return (text[..^AssetsSheetLayout.RealSuffix.Length], Currency.BRL);
        }

        return text.EndsWith(AssetsSheetLayout.PoundSuffix, StringComparison.Ordinal)
            ? (text[..^AssetsSheetLayout.PoundSuffix.Length], Currency.GBP)
            : throw Refusal(cell, $"'{text}' must end with {AssetsSheetLayout.RealSuffix} or {AssetsSheetLayout.PoundSuffix}");
    }

    private static List<DateColumn> ReadDateColumns(IXLWorksheet sheet, List<SectionBlock> blocks)
    {
        var dateColumns = new List<DateColumn>();
        foreach (var column in AssetsSheetLayout.ValueColumns)
        {
            var date = RecordDateIn(sheet, blocks[0], column);
            if (dateColumns.Any(existing => existing.Date == date))
            {
                throw Refusal(sheet.Cell(blocks[0].DateRow, column), $"the date {Text(date)} is already in another column");
            }

            dateColumns.Add(new DateColumn(column, date));
            foreach (var block in blocks.Skip(1))
            {
                var otherDate = RecordDateIn(sheet, block, column);
                if (otherDate != date)
                {
                    throw Refusal(sheet.Cell(block.DateRow, column), $"expected the date {Text(date)}, found {Text(otherDate)}");
                }
            }
        }

        return dateColumns;
    }

    private static DateOnly RecordDateIn(IXLWorksheet sheet, SectionBlock block, string column)
    {
        var cell = sheet.Cell(block.DateRow, column);
        return cell.Value.IsDateTime
            ? AssetsSheetLayout.RecordDateOf(block.Section, DateOnly.FromDateTime(cell.Value.GetDateTime()))
            : throw Refusal(cell, $"expected a date, found '{cell.GetString()}'");
    }

    private static AssetRecord ReadRecord(IXLWorksheet sheet, List<SectionBlock> blocks, DateColumn dateColumn)
    {
        var (column, date) = dateColumn;
        var values = new List<AssetValue>();
        foreach (var (line, row) in blocks.SelectMany(block => block.Lines))
        {
            var cell = sheet.Cell(row, column);
            if (!cell.Value.IsBlank)
            {
                values.Add(AssetValue.Create(line, AmountIn(cell)));
            }
        }

        return Refusing(sheet.Cell(blocks[0].DateRow, column), () => AssetRecord.Create(date, values));
    }

    private static decimal AmountIn(IXLCell cell) =>
        cell.Value.IsNumber
            ? MoneyRounding.ToCents((decimal)cell.Value.GetNumber())
            : throw Refusal(cell, $"'{cell.GetString()}' is not a number");

    private static void EnsureTotalsMatch(
        IXLWorksheet sheet, List<SectionBlock> blocks, List<DateColumn> dateColumns, IReadOnlyCollection<AssetRecord> records)
    {
        var differences = new List<string>();
        foreach (var (column, date) in dateColumns)
        {
            var record = records.Single(candidate => candidate.Date == date);
            foreach (var total in AssetSectionTotals.Of(record.Values))
            {
                var cell = sheet.Cell(blocks.Single(block => block.Section == total.Section).RowAfterLines, column);
                var workbookTotal = AmountIn(cell);
                var linesTotal = total.Total ?? 0m;
                if (workbookTotal != linesTotal)
                {
                    differences.Add(string.Create(
                        CultureInfo.InvariantCulture,
                        $"{AssetSections.DisplayName(total.Section)} on {Text(date)}: the workbook's total is {workbookTotal:N2} (cell {cell.Address}), its lines add up to {linesTotal:N2}."));
                }
            }
        }

        if (differences.Count > 0)
        {
            throw new InvalidDataException(string.Join(Environment.NewLine, differences));
        }
    }

    private static void DeactivateEndedLines(CashFlowData assets)
    {
        foreach (var (section, name) in AssetsSheetLayout.EndedLines)
        {
            var line = assets.AssetLines.FirstOrDefault(candidate => candidate.Section == section && candidate.Name == name)
                ?? throw new InvalidDataException($"The line '{name}' was not found under {AssetSections.DisplayName(section)}.");
            assets.UpdateAssetLine(line.Id, line.Name, line.Section, line.Currency, line.Note, isActive: false);
        }
    }

    private static int? NextNamedRow(IXLWorksheet sheet, int fromRow)
    {
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
        for (var row = fromRow; row <= lastRow; row++)
        {
            if (NameIn(sheet, row).Length > 0)
            {
                return row;
            }
        }

        return null;
    }

    private static IXLCell NameCell(IXLWorksheet sheet, int row) => sheet.Cell(row, AssetsSheetLayout.NameColumn);

    private static string NameIn(IXLWorksheet sheet, int row) => RepeatedSpaces().Replace(NameCell(sheet, row).GetString(), " ").Trim();

    private static string Text(DateOnly date) => date.ToString(DateFormat, CultureInfo.InvariantCulture);

    private static T Refusing<T>(IXLCell cell, Func<T> create)
    {
        try
        {
            return create();
        }
        catch (ArgumentException ex)
        {
            throw Refusal(cell, ex.Message.TrimEnd('.'));
        }
    }

    private static InvalidDataException Refusal(IXLCell cell, string reason) => new($"Cell {cell.Address}: {reason}.");

    [GeneratedRegex(@"\s+")]
    private static partial Regex RepeatedSpaces();
}
