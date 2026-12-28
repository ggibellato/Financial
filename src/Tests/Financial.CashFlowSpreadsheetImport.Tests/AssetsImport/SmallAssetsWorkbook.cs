using ClosedXML.Excel;

namespace Financial.CashFlowSpreadsheetImport.Tests.AssetsImport;

internal static class SmallAssetsWorkbook
{
    public const string AccountName = "Harbour Bank";

    private static readonly string[] ValueColumns = ["B", "D", "F", "G", "H", "I"];

    private static readonly DateTime[] Dates =
        [new(2026, 7, 1), new(2026, 1, 1), new(2025, 7, 1), new(2025, 1, 4), new(2024, 7, 1), new(2024, 1, 1)];

    public static XLWorkbook Create()
    {
        var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Sheet1");

        sheet.Cell("A1").Value = "Brasil";
        WriteDates(sheet, 2);
        WriteLine(sheet, 3, "Beach Hut");
        WriteLine(sheet, 4, "Apartamento Debora", 0, 200, 200, 200, 200, 200);
        WriteLine(sheet, 5, "Blue Broker", 60.5, 50.25, 40, 30, 20, 0);
        sheet.Cell("B5").FormulaA1 = "=40.25+20.25";
        sheet.Cell("C5").Value = 0.2;
        sheet.Cell("J5").Value = "Sell with care";
        WriteTotals(sheet, 6, "3:5");

        sheet.Cell("A8").Value = "Reino Unido";
        WriteDates(sheet, 9);
        sheet.Cell("F9").Value = new DateTime(2025, 6, 30);
        WriteLine(sheet, 10, "Green  Pension   (workplace)", 1000.1, 900, 800, 700, 600, 500);
        WriteLine(sheet, 11, AccountName, 10.2, 20, 30);
        WriteTotals(sheet, 12, "10:11");

        sheet.Cell("A14").Value = "Seguros de Vida";
        WriteDates(sheet, 15);
        WriteLine(sheet, 16, "North Mutual (R$)", 5000, 5000, 5000, 5000, 5000, 5000);
        WriteLine(sheet, 17, "FundApps (£)", null, 300, 300);
        sheet.Cell("D17").FormulaA1 = "=100*3";

        return workbook;
    }

    private static void WriteDates(IXLWorksheet sheet, int row)
    {
        sheet.Cell(row, "A").Value = "Aonde";
        foreach (var (column, date) in ValueColumns.Zip(Dates))
        {
            sheet.Cell(row, column).Value = date;
        }
    }

    private static void WriteLine(IXLWorksheet sheet, int row, string name, params double?[] values)
    {
        sheet.Cell(row, "A").Value = name;
        foreach (var (column, value) in ValueColumns.Zip(values))
        {
            sheet.Cell(row, column).Value = value;
        }
    }

    private static void WriteTotals(IXLWorksheet sheet, int row, string rows)
    {
        var bounds = rows.Split(':');
        foreach (var column in ValueColumns)
        {
            sheet.Cell(row, column).FormulaA1 = $"=SUM({column}{bounds[0]}:{column}{bounds[1]})";
        }
    }
}
