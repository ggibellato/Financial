using System.Globalization;

namespace Financial.Integrations.WebPageParser;

internal static class DelimitedText
{
    private const int CnpjDigitCount = 14;

    public static int? FindColumn(string[] header, string column)
    {
        var index = Array.FindIndex(header, name => string.Equals(name.Trim(), column, StringComparison.OrdinalIgnoreCase));
        return index >= 0 ? index : null;
    }

    public static int RequireColumn(string[] header, string column, Func<string, Exception> missingColumn) =>
        FindColumn(header, column) ?? throw missingColumn(column);

    public static bool HasColumns(string[] header, IEnumerable<string> columns) =>
        columns.All(column => FindColumn(header, column) is not null);

    public static void RequireCnpjDigits(string cnpjDigits)
    {
        if (cnpjDigits.Length != CnpjDigitCount || !cnpjDigits.All(char.IsAsciiDigit))
        {
            throw new ArgumentException($"A CNPJ is {CnpjDigitCount} digits with no punctuation.", nameof(cnpjDigits));
        }
    }

    public static bool TryParseDate(string cell, string format, out DateOnly date) =>
        DateOnly.TryParseExact(cell, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    public static bool TryParseDecimal(string cell, out decimal value) =>
        decimal.TryParse(cell, NumberStyles.Number, CultureInfo.InvariantCulture, out value);

    public static ReadOnlySpan<char> CellAt(string line, int index, char separator)
    {
        var rest = line.AsSpan();
        for (var skipped = 0; skipped < index; skipped++)
        {
            var next = rest.IndexOf(separator);
            if (next < 0)
            {
                return [];
            }

            rest = rest[(next + 1)..];
        }

        var end = rest.IndexOf(separator);
        return end < 0 ? rest : rest[..end];
    }

    public static bool HasDigits(ReadOnlySpan<char> cell, string digits)
    {
        var matched = 0;
        foreach (var character in cell)
        {
            if (!char.IsAsciiDigit(character))
            {
                continue;
            }

            if (matched == digits.Length || character != digits[matched])
            {
                return false;
            }

            matched++;
        }

        return matched == digits.Length;
    }
}
