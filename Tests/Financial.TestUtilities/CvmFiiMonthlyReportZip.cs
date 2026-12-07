using System.Text;

namespace Financial.TestUtilities;

public static class CvmFiiMonthlyReportZip
{
    public const string Header =
        "Tipo_Fundo_Classe;CNPJ_Fundo_Classe;Data_Referencia;Versao;Data_Entrega;Nome_Fundo_Classe;Codigo_ISIN;Nome_Administrador;CNPJ_Administrador;Site";

    public static string Row(string fundCnpj, string referenceDate, string fundName, string administratorName, string administratorCnpj, int version = 1) =>
        $"Classe;{fundCnpj};{referenceDate};{version};{referenceDate};{fundName};BRXXXXCTF000;{administratorName};{administratorCnpj};www.example.com";

    public static byte[] Build(int year, params string[] rows) => BuildCsv(year, Header, rows);

    public static byte[] BuildCsv(int year, string header, params string[] rows) =>
        CvmDailyReportZip.BuildEntries((GeneralEntryName(year), Latin1Csv(header, rows)));

    public static string GeneralEntryName(int year) => $"inf_mensal_fii_geral_{year}.csv";

    public static byte[] Latin1Csv(string header, IEnumerable<string> rows) =>
        Encoding.Latin1.GetBytes(string.Join("\r\n", rows.Prepend(header)) + "\r\n");
}
