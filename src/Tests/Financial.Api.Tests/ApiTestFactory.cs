using Financial.CashFlow.Application.Interfaces;
using Financial.Integrations.WebPageParser;
using Financial.Investment.Application.Interfaces;
using Financial.Shared.Abstractions.Currencies;
using Financial.TestUtilities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Financial.Api.Tests;

internal sealed record DataFiles(string? Investment, string? CashFlow, string? ExchangeRates, string? CalendarConnection);

internal sealed class ApiTestFactory : WebApplicationFactory<Program>
{
    private const decimal DefaultExchangeRate = 1m;

    private readonly string _dataFilePath;
    private readonly string _cashFlowDataFilePath;
    private readonly string _fxRatesDataFilePath;
    private readonly string _calendarCredentialsPath;
    private readonly IExchangeRateProvider? _exchangeRateProvider;
    private readonly TimeProvider _timeProvider;
    private readonly ICalendarProvider? _calendarProviderOverride;
    private readonly IAssetPriceService? _assetPriceServiceOverride;
    private readonly IDividendService? _dividendServiceOverride;
    private readonly string? _webRootPath;
    private readonly string _cvmCacheDirectory;
    private readonly HttpMessageHandler _cvmHandler;
    private bool _disposed;

    public ApiTestFactory(
        IExchangeRateProvider? exchangeRateProviderOverride = null,
        TimeProvider? timeProviderOverride = null,
        ICalendarProvider? calendarProviderOverride = null,
        bool useRealExchangeRates = false,
        IReadOnlyDictionary<string, string>? webRootFiles = null,
        IAssetPriceService? assetPriceServiceOverride = null,
        IDividendService? dividendServiceOverride = null,
        HttpMessageHandler? cvmHandlerOverride = null)
    {
        if (webRootFiles is not null)
        {
            _webRootPath = Path.Combine(Path.GetTempPath(), $"financial-api-webroot-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_webRootPath);
            foreach (var (name, content) in webRootFiles)
            {
                var filePath = Path.Combine(_webRootPath, name);
                Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
                File.WriteAllText(filePath, content);
            }
        }

        _dataFilePath = CreateTempDataFile();
        _cashFlowDataFilePath = CreateTempCashFlowDataFilePath();
        _fxRatesDataFilePath = Path.Combine(Path.GetTempPath(), $"financial-api-fxrates-{Guid.NewGuid():N}.json");
        _calendarCredentialsPath = Path.Combine(Path.GetTempPath(), $"financial-api-calendar-{Guid.NewGuid():N}.json");
        _exchangeRateProvider = useRealExchangeRates
            ? null
            : exchangeRateProviderOverride ?? new StubExchangeRateProvider(DefaultExchangeRate);
        _timeProvider = timeProviderOverride ?? TestClock.At();
        _calendarProviderOverride = calendarProviderOverride;
        _assetPriceServiceOverride = assetPriceServiceOverride;
        _dividendServiceOverride = dividendServiceOverride;
        _cvmCacheDirectory = Path.Combine(Path.GetTempPath(), $"financial-api-cvm-{Guid.NewGuid():N}");
        _cvmHandler = cvmHandlerOverride ?? new FakeHttpMessageHandler(_ => throw new HttpRequestException("Tests never reach CVM."));
    }

    public void ReplaceCashFlowData(string json) => File.WriteAllText(_cashFlowDataFilePath, json);

    public string ReadCashFlowData() => File.ReadAllText(_cashFlowDataFilePath);

    public string ReadInvestmentData() => File.ReadAllText(_dataFilePath);

    public DataFiles ReadDataFiles() => new(
        ReadWhenThere(_dataFilePath), ReadWhenThere(_cashFlowDataFilePath), ReadWhenThere(_fxRatesDataFilePath), ReadWhenThere(_calendarCredentialsPath));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        if (_webRootPath is not null)
        {
            builder.UseWebRoot(_webRootPath);
        }

        builder.UseSetting("LogFiles:Directory", "logs");

        builder.ConfigureAppConfiguration((context, config) =>
        {
            var settings = new Dictionary<string, string?>
            {
                ["Investment:Repository:Provider"] = "LocalJson",
                ["Investment:DataJsonFile"] = _dataFilePath,
                ["CashFlow:Repository:Provider"] = "LocalJson",
                ["CashFlow:DataJsonFile"] = _cashFlowDataFilePath,
                ["CashFlow:GoogleCalendar:CredentialsPath"] = _calendarCredentialsPath,
                ["FxRates:Repository:Provider"] = "LocalJson",
                ["FxRates:DataJsonFile"] = _fxRatesDataFilePath,
                ["Investment:PriceQuotes:Cvm:CacheDirectory"] = _cvmCacheDirectory
            };
            config.AddInMemoryCollection(settings);
        });

        if (_exchangeRateProvider is not null)
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IExchangeRateProvider>();
                services.AddSingleton(_exchangeRateProvider);
            });
        }

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton(_timeProvider);
            services.AddHttpClient(CvmFileStore.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _cvmHandler);
        });

        if (_calendarProviderOverride is not null)
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ICalendarProvider>();
                services.AddSingleton(_calendarProviderOverride);
            });
        }

        if (_assetPriceServiceOverride is not null)
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IAssetPriceService>();
                services.AddSingleton(_assetPriceServiceOverride);
            });
        }

        if (_dividendServiceOverride is not null)
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IDividendService>();
                services.AddSingleton(_dividendServiceOverride);
            });
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing && !_disposed)
        {
            _disposed = true;
            TryDeleteTempFile(_dataFilePath);
            TryDeleteTempFile(_cashFlowDataFilePath);
            TryDeleteTempFile(_fxRatesDataFilePath);
            TryDeleteTempFile(_calendarCredentialsPath);
            TryDeleteWebRoot();
            TryDeleteDirectory(_cvmCacheDirectory);
        }
    }

    private static string? ReadWhenThere(string path) => File.Exists(path) ? File.ReadAllText(path) : null;

    private static string CreateTempDataFile()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"financial-api-{Guid.NewGuid():N}.json");
        File.Copy(TestDataPaths.DataJsonFile, tempPath, true);
        return tempPath;
    }

    private static string CreateTempCashFlowDataFilePath()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"financial-api-cashflow-{Guid.NewGuid():N}.json");
        File.WriteAllText(tempPath, SeededCashFlowJson);
        return tempPath;
    }

    // Mirrors the banks, credit cards, income sources, reserve buckets, and investment accounts a
    // real deployment would have after running the CashFlowSpreadsheetImport migration tool once
    // (see BankMigrator / CreditCardMigrator / IncomeSourceMigrator / ReserveBucketMigrator /
    // InvestmentAccountMigrator).
    private const string SeededCashFlowJson = """
        {
          "Accounts": [
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-100000000001", "Name": "Barclays", "Template": "Bank", "Currency": "GBP", "IsActive": true, "OpeningBalance": { "Amount": 0, "StartDate": "0001-01-01" }, "RoundUp": { "Enabled": false } },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-100000000002", "Name": "Trading212", "Template": "Bank", "Currency": "GBP", "IsActive": true, "OpeningBalance": { "Amount": 0, "StartDate": "0001-01-01" }, "RoundUp": { "Enabled": true } },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-100000000003", "Name": "Chase", "Template": "Bank", "Currency": "GBP", "IsActive": true, "OpeningBalance": { "Amount": 0, "StartDate": "0001-01-01" }, "RoundUp": { "Enabled": true } },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-500000000001", "Name": "BarclaysPlatinumVisa8003", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-500000000002", "Name": "BarclaysPlatinumVisa6007", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-500000000003", "Name": "ChaseMaster4023", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-500000000004", "Name": "BaAmex", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-500000000005", "Name": "PaypalCredit", "Template": "CreditCard", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-500000000006", "Name": "RetiredTestCard", "Template": "CreditCard", "Currency": "GBP", "IsActive": false, "OpeningBalance": null, "RoundUp": null },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-900000000001", "Name": "Reserva", "Template": "Pots", "Currency": "GBP", "IsActive": true, "OpeningBalance": null, "RoundUp": null, "Pots": [
              { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-300000000001", "Name": "Investimento", "IsActive": true, "SplitPercentage": 33.33 },
              { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-300000000002", "Name": "HouseTreats", "IsActive": true, "SplitPercentage": 33.33 },
              { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-300000000003", "Name": "Ariana", "IsActive": true, "SplitPercentage": 16.67 },
              { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-300000000004", "Name": "Gleison", "IsActive": true, "SplitPercentage": 16.67 }
            ], "CategoryId": "8f3b1c1a-2e3a-4b1a-9a7f-600000000014" }
          ],
          "IncomeSources": [
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-000000000001", "Name": "Gleison", "IsActive": true, "Group": "Salary", "PotsAccountId": null },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-000000000002", "Name": "Ariana", "IsActive": true, "Group": "Salary", "PotsAccountId": "8f3b1c1a-2e3a-4b1a-9a7f-900000000001" },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-000000000003", "Name": "Lottery", "IsActive": true, "Group": "NonReportable", "PotsAccountId": null },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-000000000004", "Name": "DividendoJuros", "IsActive": true, "Group": "DividendoJuros", "PotsAccountId": null }
          ],
          "InvestmentAccounts": [
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-200000000001", "Name": "BlueRewardsSaver", "IsActive": true, "IsLiability": false },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-200000000002", "Name": "PlatinumVisa8003", "IsActive": true, "IsLiability": true },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-200000000003", "Name": "PlatinumVisa6007", "IsActive": true, "IsLiability": true },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-200000000004", "Name": "ChaseMaster4023", "IsActive": true, "IsLiability": true },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-200000000005", "Name": "BaAmex", "IsActive": true, "IsLiability": true },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-200000000006", "Name": "PaypalCredit", "IsActive": true, "IsLiability": true },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-200000000007", "Name": "ChipCashIsaGleison", "IsActive": true, "IsLiability": false },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-200000000008", "Name": "ChaseSave", "IsActive": true, "IsLiability": false },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-200000000009", "Name": "ChipCashIsaAriana", "IsActive": true, "IsLiability": false },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-200000000010", "Name": "Trading212Invested", "IsActive": true, "IsLiability": false },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-200000000011", "Name": "ReservasPessoais", "IsActive": true, "IsLiability": true }
          ],
          "Categories": [
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-600000000001", "Name": "Ariana", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-600000000002", "Name": "Carro", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-600000000003", "Name": "Casa", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-600000000004", "Name": "Estudo", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-600000000005", "Name": "Extras", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-600000000006", "Name": "Familia", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-600000000007", "Name": "Gleison", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-600000000008", "Name": "Mercado", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-600000000009", "Name": "Samuel", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-600000000010", "Name": "Saude", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-600000000011", "Name": "Viagem", "Active": true, "IsInvestment": false, "IsTithe": false },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-600000000012", "Name": "Dizimo", "Active": true, "IsInvestment": false, "IsTithe": true },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-600000000013", "Name": "Investimento", "Active": true, "IsInvestment": true, "IsTithe": false },
            { "Id": "8f3b1c1a-2e3a-4b1a-9a7f-600000000014", "Name": "Reserva", "Active": true, "IsInvestment": false, "IsTithe": false }
          ],
          "Version": 5
        }
        """;

    private void TryDeleteWebRoot()
    {
        if (_webRootPath is not null)
        {
            TryDeleteDirectory(_webRootPath);
        }
    }

    private static void TryDeleteDirectory(string path)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        try
        {
            Directory.Delete(path, true);
        }
        catch (IOException ex)
        {
            Console.Error.WriteLine($"Failed to delete temp folder '{path}': {ex.Message}");
        }
    }

    private static void TryDeleteTempFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException ex)
        {
            Console.Error.WriteLine($"Failed to delete temp data file '{path}': {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            Console.Error.WriteLine($"Failed to delete temp data file '{path}': {ex.Message}");
        }
    }
}
