using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Financial.Integrations.WebPageParser;

public sealed record CvmFiiMonthlyEntry(DateOnly ReferenceMonth, string? FundName, string? AdministratorName, string? AdministratorCnpjDigits);

public static class CvmFiiMonthlyReport
{
    public const string BaseAddress = "https://dados.cvm.gov.br/dados/FII/DOC/INF_MENSAL/DADOS/";

    private const string FilePrefix = "inf_mensal_fii_";
    private const string FileExtension = ".zip";
    private const string GeneralEntryPrefix = "inf_mensal_fii_geral_";
    private const string CsvExtension = ".csv";
    private const string FundCnpjColumn = "CNPJ_Fundo_Classe";
    private const string ReferenceDateColumn = "Data_Referencia";
    private const string VersionColumn = "Versao";
    private const string FundNameColumn = "Nome_Fundo_Classe";
    private const string AdministratorNameColumn = "Nome_Administrador";
    private const string AdministratorCnpjColumn = "CNPJ_Administrador";
    private const string ReferenceDateFormat = "yyyy-MM-dd";
    private const char Separator = ';';
    private const int ReadBufferSize = 64 * 1024;
    private static readonly Encoding FileEncoding = Encoding.Latin1;

    private static readonly string[] RequiredColumns =
    [
        FundCnpjColumn, ReferenceDateColumn, VersionColumn, FundNameColumn, AdministratorNameColumn, AdministratorCnpjColumn,
    ];

    public static CvmRemoteFile FileFor(int year) =>
        new(new Uri(BaseAddress + FilePrefix + year.ToString(CultureInfo.InvariantCulture) + FileExtension), IsReadable);

    public static bool IsReadable(string zipPath)
    {
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            if (GeneralEntry(zip) is not { } entry)
            {
                return false;
            }

            using var reader = Open(entry);
            return reader.ReadLine()?.Split(Separator) is { } header && DelimitedText.HasColumns(header, RequiredColumns);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            return false;
        }
    }

    public static CvmFiiMonthlyEntry? ReadFund(string zipPath, string cnpjDigits, int year)
    {
        DelimitedText.RequireCnpjDigits(cnpjDigits);
        var fileName = Path.GetFileName(zipPath);
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            var entry = GeneralEntry(zip) ?? throw Unrecognised(fileName);
            using var reader = Open(entry);
            return ParseFund(reader, cnpjDigits, year, fileName);
        }
        catch (InvalidDataException)
        {
            throw Unrecognised(fileName);
        }
    }

    internal static CvmFiiMonthlyEntry? ParseFund(TextReader csv, string cnpjDigits, int year, string fileName)
    {
        var header = csv.ReadLine()?.Split(Separator) ?? throw Unrecognised(fileName);
        Func<string, Exception> missingColumn = _ => Unrecognised(fileName);
        var cnpjIndex = DelimitedText.RequireColumn(header, FundCnpjColumn, missingColumn);
        var dateIndex = DelimitedText.RequireColumn(header, ReferenceDateColumn, missingColumn);
        var versionIndex = DelimitedText.RequireColumn(header, VersionColumn, missingColumn);
        var nameIndex = DelimitedText.RequireColumn(header, FundNameColumn, missingColumn);
        var administratorNameIndex = DelimitedText.RequireColumn(header, AdministratorNameColumn, missingColumn);
        var administratorCnpjIndex = DelimitedText.RequireColumn(header, AdministratorCnpjColumn, missingColumn);
        var lastIndex = new[] { cnpjIndex, dateIndex, versionIndex, nameIndex, administratorNameIndex, administratorCnpjIndex }.Max();

        (CvmFiiMonthlyEntry Entry, int Version)? latest = null;
        while (csv.ReadLine() is { } line)
        {
            if (!DelimitedText.HasDigits(DelimitedText.CellAt(line, cnpjIndex, Separator), cnpjDigits))
            {
                continue;
            }

            var cells = line.Split(Separator);
            if (cells.Length <= lastIndex
                || !DelimitedText.TryParseDate(cells[dateIndex], ReferenceDateFormat, out var date)
                || date.Year != year
                || !int.TryParse(cells[versionIndex], NumberStyles.None, CultureInfo.InvariantCulture, out var version))
            {
                continue;
            }

            var month = new DateOnly(date.Year, date.Month, 1);
            if (latest is { } current && (month < current.Entry.ReferenceMonth || (month == current.Entry.ReferenceMonth && version <= current.Version)))
            {
                continue;
            }

            var entry = new CvmFiiMonthlyEntry(
                month,
                NullIfBlank(cells[nameIndex]),
                NullIfBlank(cells[administratorNameIndex]),
                NullIfBlank(new string(cells[administratorCnpjIndex].Where(char.IsAsciiDigit).ToArray())));
            latest = (entry, version);
        }

        return latest?.Entry;
    }

    private static ZipArchiveEntry? GeneralEntry(ZipArchive zip)
    {
        var entries = zip.Entries
            .Where(entry => entry.FullName.StartsWith(GeneralEntryPrefix, StringComparison.OrdinalIgnoreCase)
                && entry.FullName.EndsWith(CsvExtension, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return entries.Count == 1 ? entries[0] : null;
    }

    private static StreamReader Open(ZipArchiveEntry entry) =>
        new(entry.Open(), FileEncoding, detectEncodingFromByteOrderMarks: false, ReadBufferSize);

    private static string? NullIfBlank(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static CvmReportException Unrecognised(string fileName) => new(CvmReportFailure.FormatNotRecognised, fileName);
}
