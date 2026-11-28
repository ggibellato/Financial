using System.Globalization;

namespace Financial.Integrations.WebPageParser;

internal static class DelimitedText
{
    public static int? FindColumn(string[] header, string column)
    {
        var index = Array.FindIndex(header, name => string.Equals(name.Trim(), column, StringComparison.OrdinalIgnoreCase));
        return index >= 0 ? index : null;
    }

    public static int RequireColumn(string[] header, string column, Func<string, Exception> missingColumn) =>
        FindColumn(header, column) ?? throw missingColumn(column);

    public static bool TryParseDate(string cell, string format, out DateOnly date) =>
        DateOnly.TryParseExact(cell, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    public static bool TryParseDecimal(string cell, out decimal value) =>
        decimal.TryParse(cell, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
}
