using Financial.Integrations.WebPageParser;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit.Abstractions;

namespace Financial.WebPageParser.Tests;

[Trait("Category", "Live")]
public sealed class CvmFiiFilesVerificationTests : IDisposable
{
    private const string Btci11 = "09552812000114";
    private const string Btci11RegisterName = "BTG PACTUAL CRÉDITO IMOBILIÁRIO - FUNDO DE CRI - FI IMOBILIÁRIO RESPONSABILIDADE LIMITADA";
    private const string BtgPactualServicosFinanceiros = "59281253000123";

    private readonly ITestOutputHelper _output;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "cvm-fii-live-" + Guid.NewGuid().ToString("N"));

    public CvmFiiFilesVerificationTests(ITestOutputHelper output)
    {
        _output = output;
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    [Trait("AC", "P73-F03-cvm-fund-register-01")]
    public async Task Btci11_2025_HasTheRegisterNameAndADecemberAdministrator()
    {
        var store = new CvmFileStore(
            new HttpClient { Timeout = TimeSpan.FromMinutes(2) },
            new CvmFileStoreSettings(_folder, TimeSpan.FromHours(12), TimeSpan.FromMinutes(30), KeepMonths: 3),
            TimeProvider.System,
            NullLogger<CvmFileStore>.Instance);

        var register = await store.GetAsync(CvmFundRegister.RemoteFile);
        var report = await store.GetAsync(CvmFiiMonthlyReport.FileFor(2025));
        var name = CvmFundRegister.ReadName(register.LocalPath!, Btci11);
        var entry = CvmFiiMonthlyReport.ReadFund(report.LocalPath!, Btci11, 2025);

        _output.WriteLine($"{name} | {entry}");
        Assert.Equal(Btci11RegisterName, name);
        Assert.NotNull(entry);
        Assert.Equal(new DateOnly(2025, 12, 1), entry.ReferenceMonth);
        Assert.Equal(BtgPactualServicosFinanceiros, entry.AdministratorCnpjDigits);
    }
}
