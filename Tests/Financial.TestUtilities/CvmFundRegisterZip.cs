namespace Financial.TestUtilities;

public static class CvmFundRegisterZip
{
    public const string ClassEntryName = "registro_classe.csv";
    public const string FundEntryName = "registro_fundo.csv";
    public const string ClassHeader = "ID_Registro_Fundo;ID_Registro_Classe;CNPJ_Classe;Codigo_CVM;Tipo_Classe;Denominacao_Social;Situacao";
    public const string FundHeader = "ID_Registro_Fundo;CNPJ_Fundo;Codigo_CVM;Tipo_Fundo;Denominacao_Social;Data_Cancelamento;Situacao";

    public static string ClassRow(string cnpjDigits, string name, string status = "Em Funcionamento Normal") =>
        $"1;2;{cnpjDigits};3;Classes de Cotas de Fundos FII;{name};{status}";

    public static string FundRow(string cnpjDigits, string name, string status = "Em Funcionamento Normal") =>
        $"1;{cnpjDigits};3;FII;{name};;{status}";

    public static byte[] Build(IEnumerable<string> classRows, IEnumerable<string> fundRows) =>
        BuildCsvs(ClassHeader, classRows, FundHeader, fundRows);

    public static byte[] BuildCsvs(string classHeader, IEnumerable<string> classRows, string fundHeader, IEnumerable<string> fundRows) =>
        CvmDailyReportZip.BuildEntries(
            (ClassEntryName, CvmFiiMonthlyReportZip.Latin1Csv(classHeader, classRows)),
            (FundEntryName, CvmFiiMonthlyReportZip.Latin1Csv(fundHeader, fundRows)));
}
