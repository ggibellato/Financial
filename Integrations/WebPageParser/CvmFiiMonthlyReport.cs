using System.Globalization;
using System.IO.Compression;

namespace Financial.Integrations.WebPageParser;

public sealed record CvmFiiMonthlyEntry(DateOnly ReferenceMonth, string? FundName, string? AdministratorName, string? AdministratorCnpjDigits);

public static class CvmFiiMonthlyReport
{
    public const string BaseAddress = "https://dados.cvm.gov.br/dados/FII/DOC/INF_MENSAL/DADOS/";

    private const string FilePrefix = "inf_mensal_fii_";
    private const string FileExtension = ".zip";
    private const string GeneralEntryPrefix = "inf_mensal_fii_geral_";
    private const string CsvExtension = ".csv";
    private const string ReferenceDateFormat = "yyyy-MM-dd";
    private const char Separator = ';';

    private static readonly string[] RequiredColumns =
    [
        "CNPJ_Fundo_Classe", "Data_Referencia", "Versao", "Nome_Fundo_Classe", "Nome_Administrador", "CNPJ_Administrador",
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

            using var reader = DelimitedText.OpenLatin1(entry);
            return Columns(reader) is not null;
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
            using var reader = DelimitedText.OpenLatin1(entry);
            return ParseFund(reader, cnpjDigits, year, fileName);
        }
        catch (InvalidDataException)
        {
            throw Unrecognised(fileName);
        }
    }

    internal static CvmFiiMonthlyEntry? ParseFund(TextReader csv, string cnpjDigits, int year, string fileName)
    {
        var columns = Columns(csv) ?? throw Unrecognised(fileName);
        var (cnpjIndex, dateIndex, versionIndex, nameIndex, administratorNameIndex, administratorCnpjIndex) =
            (columns[0], columns[1], columns[2], columns[3], columns[4], columns[5]);
        var lastIndex = columns.Max();

        (CvmFiiMonthlyEntry Entry, int Version)? latest = null;
        while (csv.ReadLine() is { } line)
        {
            if (!DelimitedText.CellHasDigits(line, cnpjIndex, Separator, cnpjDigits))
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
            if (latest is { } current && (month, version).CompareTo((current.Entry.ReferenceMonth, current.Version)) <= 0)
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

    private static int[]? Columns(TextReader csv) => DelimitedText.FindColumns(csv.ReadLine()?.Split(Separator), RequiredColumns);

    private static ZipArchiveEntry? GeneralEntry(ZipArchive zip)
    {
        var entries = zip.Entries
            .Where(entry => entry.FullName.StartsWith(GeneralEntryPrefix, StringComparison.OrdinalIgnoreCase)
                && entry.FullName.EndsWith(CsvExtension, StringComparison.OrdinalIgnoreCase))
            .ToList();
        return entries.Count == 1 ? entries[0] : null;
    }

    private static string? NullIfBlank(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static CvmReportException Unrecognised(string fileName) => new(CvmReportFailure.FormatNotRecognised, fileName);
}
