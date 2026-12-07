using System.IO.Compression;
using System.Text;

namespace Financial.Integrations.WebPageParser;

public static class CvmFundRegister
{
    public const string BaseAddress = "https://dados.cvm.gov.br/dados/FI/CAD/DADOS/";

    private const string FileName = "registro_fundo_classe.zip";
    private const string ClassEntryName = "registro_classe.csv";
    private const string FundEntryName = "registro_fundo.csv";
    private const string ClassCnpjColumn = "CNPJ_Classe";
    private const string FundCnpjColumn = "CNPJ_Fundo";
    private const string NameColumn = "Denominacao_Social";
    private const string StatusColumn = "Situacao";
    private const string CancelledStatus = "Cancelado";
    private const char Separator = ';';
    private const int ReadBufferSize = 64 * 1024;
    private static readonly Encoding FileEncoding = Encoding.Latin1;

    public static CvmRemoteFile RemoteFile { get; } = new(new Uri(BaseAddress + FileName), IsReadable);

    public static bool IsReadable(string zipPath)
    {
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            return HasColumns(zip, ClassEntryName, ClassCnpjColumn) && HasColumns(zip, FundEntryName, FundCnpjColumn);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            return false;
        }
    }

    public static string? ReadName(string zipPath, string cnpjDigits)
    {
        DelimitedText.RequireCnpjDigits(cnpjDigits);
        var fileName = Path.GetFileName(zipPath);
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            return NameIn(zip, ClassEntryName, ClassCnpjColumn, cnpjDigits, fileName)
                ?? NameIn(zip, FundEntryName, FundCnpjColumn, cnpjDigits, fileName);
        }
        catch (InvalidDataException)
        {
            throw Unrecognised(fileName);
        }
    }

    internal static string? ParseName(TextReader csv, string cnpjColumn, string cnpjDigits, string fileName)
    {
        var header = csv.ReadLine()?.Split(Separator) ?? throw Unrecognised(fileName);
        Func<string, Exception> missingColumn = _ => Unrecognised(fileName);
        var cnpjIndex = DelimitedText.RequireColumn(header, cnpjColumn, missingColumn);
        var nameIndex = DelimitedText.RequireColumn(header, NameColumn, missingColumn);
        var statusIndex = DelimitedText.RequireColumn(header, StatusColumn, missingColumn);
        var lastIndex = Math.Max(cnpjIndex, Math.Max(nameIndex, statusIndex));

        string? lastName = null;
        string? lastActiveName = null;
        while (csv.ReadLine() is { } line)
        {
            if (!DelimitedText.HasDigits(DelimitedText.CellAt(line, cnpjIndex, Separator), cnpjDigits))
            {
                continue;
            }

            var cells = line.Split(Separator);
            if (cells.Length <= lastIndex || string.IsNullOrWhiteSpace(cells[nameIndex]))
            {
                continue;
            }

            lastName = cells[nameIndex].Trim();
            if (!string.Equals(cells[statusIndex].Trim(), CancelledStatus, StringComparison.OrdinalIgnoreCase))
            {
                lastActiveName = lastName;
            }
        }

        return lastActiveName ?? lastName;
    }

    private static string? NameIn(ZipArchive zip, string entryName, string cnpjColumn, string cnpjDigits, string fileName)
    {
        var entry = Entry(zip, entryName) ?? throw Unrecognised(fileName);
        using var reader = Open(entry);
        return ParseName(reader, cnpjColumn, cnpjDigits, fileName);
    }

    private static bool HasColumns(ZipArchive zip, string entryName, string cnpjColumn)
    {
        if (Entry(zip, entryName) is not { } entry)
        {
            return false;
        }

        using var reader = Open(entry);
        return reader.ReadLine()?.Split(Separator) is { } header
            && DelimitedText.HasColumns(header, [cnpjColumn, NameColumn, StatusColumn]);
    }

    private static ZipArchiveEntry? Entry(ZipArchive zip, string entryName) =>
        zip.Entries.FirstOrDefault(entry => string.Equals(entry.FullName, entryName, StringComparison.OrdinalIgnoreCase));

    private static StreamReader Open(ZipArchiveEntry entry) =>
        new(entry.Open(), FileEncoding, detectEncodingFromByteOrderMarks: false, ReadBufferSize);

    private static CvmReportException Unrecognised(string fileName) => new(CvmReportFailure.FormatNotRecognised, fileName);
}
