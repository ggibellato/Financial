using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Financial.Integrations.WebPageParser;

internal static class DelimitedText
{
    private const int CnpjDigitCount = 14;
    private const int ReadBufferSize = 64 * 1024;

    public static int? FindColumn(string[] header, string column)
    {
        var index = Array.FindIndex(header, name => string.Equals(name.Trim(), column, StringComparison.OrdinalIgnoreCase));
        return index >= 0 ? index : null;
    }

    public static int RequireColumn(string[] header, string column, Func<string, Exception> missingColumn) =>
        FindColumn(header, column) ?? throw missingColumn(column);

    public static int[]? FindColumns(string[]? header, IReadOnlyList<string> columns)
    {
        if (header is null)
        {
            return null;
        }

        var indexes = columns.Select(column => FindColumn(header, column)).ToList();
        return indexes.All(index => index is not null) ? [.. indexes.Select(index => index!.Value)] : null;
    }

    public static StreamReader OpenLatin1(ZipArchiveEntry entry) =>
        new(entry.Open(), Encoding.Latin1, detectEncodingFromByteOrderMarks: false, ReadBufferSize);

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

    public static bool CellHasDigits(string line, int index, char separator, string digits) =>
        HasDigits(CellAt(line, index, separator), digits);

    private static ReadOnlySpan<char> CellAt(string line, int index, char separator)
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

    private static bool HasDigits(ReadOnlySpan<char> cell, string digits)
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
