using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Financial.Integrations.WebPageParser;

public sealed record CvmQuote(DateOnly CompetenceDate, decimal QuotaValue, string FundIdentifier);

public sealed record CvmMonthQuotes(IReadOnlyDictionary<DateOnly, CvmQuote> Quotes, IReadOnlySet<DateOnly> SubclassRowDates);

public enum CvmQuoteOutcome
{
    Found,
    NotFound,
    FundHasSubclasses,
}

public sealed record CvmQuoteResult(CvmQuoteOutcome Outcome, CvmQuote? Quote = null);

public static class CvmDailyReport
{
    public const string BaseAddress = "https://dados.cvm.gov.br/dados/FI/DOC/INF_DIARIO/DADOS/";
    public const int MaxLookbackDays = 5;
    public static readonly DateOnly FirstAvailableMonth = new(2021, 1, 1);
    public const string MonthFilePattern = MonthFilePrefix + "*" + MonthFileExtension;

    private const string MonthFilePrefix = "inf_diario_fi_";
    private const string MonthFileExtension = ".zip";
    private const string MonthFormat = "yyyyMM";
    private const string IdentifierColumn = "CNPJ_FUNDO_CLASSE";
    private const string LegacyIdentifierColumn = "CNPJ_FUNDO";
    private const string SubclassColumn = "ID_SUBCLASSE";
    private const string CompetenceDateColumn = "DT_COMPTC";
    private const string QuotaColumn = "VL_QUOTA";
    private const int ReadBufferSize = 64 * 1024;

    private const char Separator = ';';
    private const int CnpjDigitCount = 14;
    private const string CompetenceDateFormat = "yyyy-MM-dd";
    private static readonly Encoding FileEncoding = Encoding.Latin1;

    public static string MonthFileName(int year, int month) =>
        MonthFilePrefix + new DateOnly(year, month, 1).ToString(MonthFormat, CultureInfo.InvariantCulture) + MonthFileExtension;

    public static DateOnly? MonthOf(string fileName) =>
        fileName.StartsWith(MonthFilePrefix, StringComparison.Ordinal)
        && fileName.EndsWith(MonthFileExtension, StringComparison.Ordinal)
        && DateOnly.TryParseExact(fileName[MonthFilePrefix.Length..^MonthFileExtension.Length], MonthFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var month)
            ? month
            : null;

    public static CvmMonthQuotes ReadQuotes(string zipPath, string cnpjDigits)
    {
        if (cnpjDigits.Length != CnpjDigitCount || !cnpjDigits.All(char.IsAsciiDigit))
        {
            throw new ArgumentException($"A CNPJ is {CnpjDigitCount} digits with no punctuation.", nameof(cnpjDigits));
        }

        var monthFile = Path.GetFileName(zipPath);
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            var csvEntries = zip.Entries.Where(entry => entry.FullName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)).ToList();
            if (csvEntries.Count != 1)
            {
                throw new CvmReportException(CvmReportFailure.FormatNotRecognised, monthFile);
            }

            using var reader = new StreamReader(csvEntries[0].Open(), FileEncoding, detectEncodingFromByteOrderMarks: false, ReadBufferSize);
            return ParseQuotes(reader, cnpjDigits, monthFile);
        }
        catch (InvalidDataException)
        {
            throw new CvmReportException(CvmReportFailure.FormatNotRecognised, monthFile);
        }
    }

    internal static CvmMonthQuotes ParseQuotes(TextReader csv, string cnpjDigits, string monthFile)
    {
        var header = csv.ReadLine()?.Split(Separator)
            ?? throw new CvmReportException(CvmReportFailure.FormatNotRecognised, monthFile);
        Func<string, Exception> missingColumn = _ => new CvmReportException(CvmReportFailure.FormatNotRecognised, monthFile);

        var identifierIndex = DelimitedText.FindColumn(header, IdentifierColumn)
            ?? DelimitedText.RequireColumn(header, LegacyIdentifierColumn, missingColumn);
        var dateIndex = DelimitedText.RequireColumn(header, CompetenceDateColumn, missingColumn);
        var quotaIndex = DelimitedText.RequireColumn(header, QuotaColumn, missingColumn);
        var subclassIndex = DelimitedText.FindColumn(header, SubclassColumn);
        var lastIndex = new[] { identifierIndex, dateIndex, quotaIndex, subclassIndex ?? 0 }.Max();

        var quotes = new Dictionary<DateOnly, CvmQuote>();
        var subclassRowDates = new HashSet<DateOnly>();
        while (csv.ReadLine() is { } line)
        {
            if (!HasDigits(CellAt(line, identifierIndex), cnpjDigits))
            {
                continue;
            }

            var cells = line.Split(Separator);
            if (cells.Length <= lastIndex)
            {
                continue;
            }

            if (!DelimitedText.TryParseDate(cells[dateIndex], CompetenceDateFormat, out var date))
            {
                continue;
            }

            if (subclassIndex is { } subclass && !string.IsNullOrWhiteSpace(cells[subclass]))
            {
                subclassRowDates.Add(date);
            }
            else if (DelimitedText.TryParseDecimal(cells[quotaIndex], out var quota) && quota > 0)
            {
                quotes[date] = new CvmQuote(date, quota, cells[identifierIndex]);
            }
        }

        return new CvmMonthQuotes(quotes, subclassRowDates);
    }

    public static CvmQuoteResult LatestOnOrBefore(CvmMonthQuotes quotes, DateOnly date) =>
        LatestBetween(quotes, DateOnly.MinValue, date);

    public static CvmQuoteResult OnOrNearestBefore(CvmMonthQuotes quotes, DateOnly date) =>
        LatestBetween(quotes, date.AddDays(-MaxLookbackDays), date);

    private static CvmQuoteResult LatestBetween(CvmMonthQuotes quotes, DateOnly from, DateOnly to)
    {
        var latest = quotes.Quotes.Values
            .Where(quote => quote.CompetenceDate >= from && quote.CompetenceDate <= to)
            .MaxBy(quote => quote.CompetenceDate);

        if (latest is not null)
        {
            return new CvmQuoteResult(CvmQuoteOutcome.Found, latest);
        }

        var hasSubclassRows = quotes.SubclassRowDates.Any(date => date >= from && date <= to);
        return new CvmQuoteResult(hasSubclassRows ? CvmQuoteOutcome.FundHasSubclasses : CvmQuoteOutcome.NotFound);
    }

    private static ReadOnlySpan<char> CellAt(string line, int index)
    {
        var rest = line.AsSpan();
        for (var skipped = 0; skipped < index; skipped++)
        {
            var separator = rest.IndexOf(Separator);
            if (separator < 0)
            {
                return [];
            }

            rest = rest[(separator + 1)..];
        }

        var end = rest.IndexOf(Separator);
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
