using System.IO.Compression;
using System.Text;

namespace Financial.TestUtilities;

public static class CvmDailyReportZip
{
    public const string Header =
        "TP_FUNDO_CLASSE;CNPJ_FUNDO_CLASSE;ID_SUBCLASSE;DT_COMPTC;VL_TOTAL;VL_QUOTA;VL_PATRIM_LIQ;CAPTC_DIA;RESG_DIA;NR_COTST";

    public static string Row(string cnpj, string date, string quota, string subclass = "") =>
        $"CLASSES - FIF;{cnpj};{subclass};{date};1000.00;{quota};1000.00;0.00;0.00;1";

    public static byte[] Build(params string[] rows) => BuildCsv(Header, rows);

    public static byte[] BuildCsv(string header, params string[] rows) =>
        BuildEntries(("inf_diario_fi.csv", Latin1Csv(header, rows)));

    public static byte[] Latin1Csv(string header, IEnumerable<string> rows) =>
        Encoding.Latin1.GetBytes(string.Join("\r\n", rows.Prepend(header)) + "\r\n");

    public static byte[] BuildEntries(params (string Name, byte[] Content)[] entries)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                using var stream = zip.CreateEntry(name).Open();
                stream.Write(content, 0, content.Length);
            }
        }

        return buffer.ToArray();
    }
}
