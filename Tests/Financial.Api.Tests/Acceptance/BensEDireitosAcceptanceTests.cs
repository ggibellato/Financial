using System.Net;
using System.Net.Http.Json;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Domain.Entities;
using Financial.TestUtilities;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class BensEDireitosAcceptanceTests : ApiEndpointTests
{
    private const string Xpi = "XPI";
    private const string Trading212 = "Trading 212";
    private const string Portfolio = "Default";
    private const string XpLegalName = "XP INVESTIMENTOS CCTVM S/A";
    private const string XpCnpj = "02332886000104";
    private const string Btci11Cnpj = "09552812000114";
    private const string Bcia11Cnpj = "20216935000117";
    private const string Hglg11Cnpj = "11728688000147";
    private const string RegisterName = "BTG PACTUAL CRÉDITO IMOBILIÁRIO - FUNDO DE CRI - FI IMOBILIÁRIO RESPONSABILIDADE LIMITADA";
    private const string MonthlyName = "BTG CRÉDITO IMOB FII";
    private const string Administrator = "BTG PACTUAL SERVIÇOS FINANCEIROS S.A. DTVM";
    private const string AdministratorCnpj = "59281253000123";
    private const int TaxYear = 2025;

    private readonly FakeTimeProvider _clock;
    private readonly FakeCvmServer _cvm;

    public BensEDireitosAcceptanceTests()
        : this(TestClock.At(new DateTimeOffset(2026, 3, 14, 12, 0, 0, TimeSpan.Zero)), new FakeCvmServer())
    {
    }

    private BensEDireitosAcceptanceTests(FakeTimeProvider clock, FakeCvmServer cvm)
        : base(timeProvider: clock, cvmHandler: cvm.Handler)
    {
        _clock = clock;
        _cvm = cvm;
    }

    [Fact]
    [Trait("AC", "P73-F05-discriminacao-text-generator-01")]
    [Trait("AC", "P73-CF-cross-feature-01")]
    [Trait("AC", "P73-CF-cross-feature-02")]
    public async Task Btci11_2025_IsVariationAWithTheBrokerPart()
    {
        await SetXpLegalIdentityAsync();
        await CreateFiiAsync("BTCI11", Btci11Cnpj);
        await TradeAsync("BTCI11", new DateTime(2024, 3, 6), "Buy", 365m, 10.26m, fees: 1.11m);
        ServeRegister(Btci11Cnpj, RegisterName);
        ServeReport(Row(Btci11Cnpj, "2025-12-01", Administrator, AdministratorCnpj));

        var result = await BensEDireitosAsync("BTCI11");

        result.Variation.Should().Be(DiscriminacaoVariation.A);
        result.Text.Should().Be(
            "BTCI11, BTG PACTUAL CREDITO IMOBILIARIO - FUNDO DE CRI - FI IMOBILIARIO RESPONSABILIDADE LIMITADA, "
            + "BTG PACTUAL SERVICOS FINANCEIROS S.A. DTVM 59.281.253/0001-23, "
            + "XP INVESTIMENTOS CCTVM S/A 02.332.886/0001-04. CUSTO MEDIO: R$ 10,26 TOTAL DE COTAS: 365");
        result.Warnings.Should().BeEmpty();
    }

    [Fact]
    [Trait("AC", "P73-F05-discriminacao-text-generator-02")]
    public async Task Bcia11_2025_HasTheAdministratorCnpj()
    {
        await SetXpLegalIdentityAsync();
        await CreateFiiAsync("BCIA11-1", Bcia11Cnpj);
        ServeRegister(Bcia11Cnpj, "BRADESCO CARTEIRA IMOBILIÁRIA ATIVA - FII");
        ServeReport(Row(Bcia11Cnpj, "2025-12-01", "BANCO BRADESCO S.A.", "60746948000112"));

        var result = await BensEDireitosAsync("BCIA11-1");

        result.Text.Should().Contain("BANCO BRADESCO S.A. 60.746.948/0001-12, ");
    }

    [Fact]
    [Trait("AC", "P73-F05-discriminacao-text-generator-03")]
    public async Task FundWithoutAdministrator_IsVariationCWithTheFundCnpj()
    {
        await CreateFiiAsync("BTCI11", Btci11Cnpj);
        ServeRegister(Btci11Cnpj, RegisterName);
        ServeReport(Row(Btci11Cnpj, "2025-12-01", "", ""));

        var result = await BensEDireitosAsync("BTCI11");

        result.Variation.Should().Be(DiscriminacaoVariation.C);
        result.Text.Should().StartWith("BTCI11, BTG PACTUAL CREDITO IMOBILIARIO - FUNDO DE CRI - FI IMOBILIARIO RESPONSABILIDADE LIMITADA 09.552.812/0001-14");
    }

    [Fact]
    [Trait("AC", "P73-F05-discriminacao-text-generator-04")]
    [Trait("AC", "P73-CF-cross-feature-02")]
    public async Task NoReportCopy_IsVariationCWithoutAName()
    {
        await SetXpLegalIdentityAsync();
        await CreateFiiAsync("BTCI11", Btci11Cnpj);
        _cvm.IsDown = true;

        var result = await BensEDireitosAsync("BTCI11");

        result.Variation.Should().Be(DiscriminacaoVariation.C);
        result.Text.Should().StartWith("BTCI11, 09.552.812/0001-14, XP INVESTIMENTOS CCTVM S/A");
        result.Warnings.Should().Equal("CVM report unavailable: fund name and administrator are missing.");
    }

    [Fact]
    [Trait("AC", "P73-F05-discriminacao-text-generator-05")]
    public async Task BrokerWithoutLegalName_HasNoBrokerPart()
    {
        await CreateFiiAsync("BTCI11", Btci11Cnpj);
        ServeRegister(Btci11Cnpj, RegisterName);
        ServeReport(Row(Btci11Cnpj, "2025-12-01", Administrator, AdministratorCnpj));

        var result = await BensEDireitosAsync("BTCI11");

        result.Text.Should().Contain("59.281.253/0001-23. CUSTO MEDIO");
        result.Warnings.Should().Equal("The broker has no legal name or CNPJ. Add them on the Brokers page.");
    }

    [Fact]
    [Trait("AC", "P73-F05-discriminacao-text-generator-06")]
    public async Task Text_HasNoLowercaseOrAccents()
    {
        await SetXpLegalIdentityAsync();
        await CreateFiiAsync("BTCI11", Btci11Cnpj);
        ServeRegister(Btci11Cnpj, "Fundo de Investimento Imobiliário Crédito Ação");
        ServeReport(Row(Btci11Cnpj, "2025-12-01", "Serviços Financeiros Ltda", AdministratorCnpj));

        var result = await BensEDireitosAsync("BTCI11");

        result.Text.Should().NotMatchRegex("[a-z]").And.MatchRegex("^[\\x20-\\x7E]+$");
    }

    [Fact]
    [Trait("AC", "P73-F05-discriminacao-text-generator-07")]
    public async Task FiiWithoutCnpj_ReturnsTheMessage()
    {
        await CreateFiiAsync("BTCI11", cnpj: null);

        var result = await BensEDireitosAsync("BTCI11");

        result.Text.Should().BeNull();
        result.Message.Should().Be("Set the fund CNPJ in the asset form to generate this text.");
    }

    [Fact]
    [Trait("AC", "P73-F05-discriminacao-text-generator-08")]
    public async Task NonFiiOrUkYear_IsABadRequest()
    {
        await CreateFiiAsync("BTCI11", Btci11Cnpj);
        await CreateAssetAsync(Xpi, "PETR4", CountryCode.BR, GlobalAssetClass.Equity);

        var share = await Client.GetAsync(Route("PETR4", "BR", "2025"));
        var ukYear = await Client.GetAsync(Route("BTCI11", "UK", "2025/26"));

        share.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        ukYear.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    [Trait("AC", "P73-F05-discriminacao-text-generator-09")]
    public async Task NoRegisterCopy_UsesTheShortNameAndWarns()
    {
        await SetXpLegalIdentityAsync();
        await CreateFiiAsync("BTCI11", Btci11Cnpj);
        ServeReport(Row(Btci11Cnpj, "2025-12-01", Administrator, AdministratorCnpj));

        var result = await BensEDireitosAsync("BTCI11");

        result.Text.Should().StartWith("BTCI11, BTG CREDITO IMOB FII, ");
        result.Warnings.Should().Equal("Using CVM's short fund name from the monthly report.");
    }

    [Fact]
    [Trait("AC", "P73-F05-discriminacao-text-generator-10")]
    public async Task Hglg11Dash2_UsesTheBaseTicker()
    {
        await CreateFiiAsync("HGLG11-2", Hglg11Cnpj);

        var result = await BensEDireitosAsync("HGLG11-2");

        result.Ticker.Should().Be("HGLG11");
        result.Text.Should().StartWith("HGLG11, ");
    }

    [Fact]
    [Trait("AC", "P73-F05-discriminacao-text-generator-11")]
    public async Task CopyDate_WarnsOnlyWhenCheckedBeforeYesterday()
    {
        await SetXpLegalIdentityAsync();
        await CreateFiiAsync("BTCI11", Btci11Cnpj);
        ServeRegister(Btci11Cnpj, RegisterName);
        ServeReport(Row(Btci11Cnpj, "2025-12-01", Administrator, AdministratorCnpj));
        await BensEDireitosAsync("BTCI11");
        _cvm.IsDown = true;

        _clock.Advance(TimeSpan.FromDays(1));
        var checkedYesterday = await BensEDireitosAsync("BTCI11");
        _clock.Advance(TimeSpan.FromDays(1));
        var checkedTwoDaysAgo = await BensEDireitosAsync("BTCI11");

        checkedYesterday.Warnings.Should().BeEmpty();
        checkedTwoDaysAgo.Warnings.Should().Equal("Using a CVM copy from 14/03/2026.");
    }

    [Fact]
    [Trait("AC", "P73-CF-cross-feature-03")]
    public async Task F04Values_AreReturned()
    {
        await CreateFiiAsync("HGLG11", Hglg11Cnpj);
        await TradeAsync("HGLG11", new DateTime(2024, 2, 2), "Buy", 13m, 163.89m);
        await TradeAsync("HGLG11", new DateTime(2025, 5, 2), "Buy", 7m, 150m);

        var result = await BensEDireitosAsync("HGLG11");

        var position = Services.GetRequiredService<IFundPositionService>().GetPosition(Hglg11Cnpj, Xpi, TaxYear);
        result.YearEnd.Should().Be(position.YearEnd);
        result.PreviousYearEnd.Should().Be(position.PreviousYearEnd);
        result.CombinedAssets.Should().Equal(position.CombinedAssets);
        result.Text.Should().EndWith("CUSTO MEDIO: R$ 159,03 TOTAL DE COTAS: 20");
    }

    [Fact]
    [Trait("AC", "P73-F05-discriminacao-text-generator-12")]
    public async Task Workbook_MarksFiiRowsOnly()
    {
        await CreateAssetWithDividendAsync(Xpi, "BTCI11", CountryCode.BR, GlobalAssetClass.RealEstate);
        await CreateAssetWithDividendAsync(Xpi, "PETR4", CountryCode.BR, GlobalAssetClass.Equity);
        await CreateAssetWithDividendAsync(Xpi, "BOVA11", CountryCode.BR, GlobalAssetClass.ETF);
        await CreateAssetWithDividendAsync(Xpi, "GUEPARDO", CountryCode.BR, GlobalAssetClass.Fund);
        await CreateBrokerAsync(Trading212, "GBP");
        await CreateAssetWithDividendAsync(Trading212, "LAND", CountryCode.UK, GlobalAssetClass.RealEstate);

        var brazil = await WorkbookAsync(Jurisdiction.BR, "2025");
        var uk = await WorkbookAsync(Jurisdiction.UK, "2025/26");

        brazil.Assets.Select(row => (row.AssetName, row.IsFii)).Should()
            .Contain([("BTCI11", true), ("PETR4", false), ("BOVA11", false), ("GUEPARDO", false)]);
        uk.Assets.Select(row => (row.AssetName, row.IsFii)).Should().Contain(("LAND", false));
    }

    private async Task<BensEDireitosDTO> BensEDireitosAsync(string asset)
    {
        var response = await Client.GetAsync(Route(asset, "BR", TaxYear.ToString()));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<BensEDireitosDTO>())!;
    }

    private static string Route(string asset, string jurisdiction, string taxYear) =>
        $"{Api}/tax-workbook/bens-e-direitos/{Xpi}/{Portfolio}/{asset}?jurisdiction={jurisdiction}&taxYear={Uri.EscapeDataString(taxYear)}";

    private async Task SetXpLegalIdentityAsync()
    {
        var response = await Client.PutAsJsonAsync($"{Api}/brokers/{Xpi}", new BrokerUpdateDTO { Name = Xpi, Currency = "BRL", LegalName = XpLegalName, Cnpj = XpCnpj });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task CreateBrokerAsync(string name, string currency)
    {
        var broker = await Client.PostAsJsonAsync($"{Api}/brokers", new BrokerCreateDTO { Name = name, Currency = currency });
        broker.StatusCode.Should().Be(HttpStatusCode.OK);
        var portfolio = await Client.PostAsJsonAsync($"{Api}/portfolios", new PortfolioCreateDTO { BrokerName = name, Name = Portfolio });
        portfolio.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private Task CreateFiiAsync(string ticker, string? cnpj) => CreateAssetAsync(Xpi, ticker, CountryCode.BR, GlobalAssetClass.RealEstate, cnpj);

    private async Task CreateAssetWithDividendAsync(string broker, string ticker, CountryCode country, GlobalAssetClass assetClass)
    {
        await CreateAssetAsync(broker, ticker, country, assetClass);
        await PostDividendAsync(broker, ticker);
    }

    private async Task CreateAssetAsync(string broker, string ticker, CountryCode country, GlobalAssetClass assetClass, string? cnpj = null)
    {
        var response = await Client.PostAsJsonAsync($"{Api}/assets", new AssetAdminCreateDTO
        {
            BrokerName = broker,
            PortfolioName = Portfolio,
            Name = ticker,
            Exchange = country == CountryCode.BR ? "BVMF" : "LSE",
            Ticker = ticker,
            Country = country,
            Class = assetClass,
            Cnpj = cnpj
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task TradeAsync(string asset, DateTime date, string type, decimal quantity, decimal unitPrice, decimal fees = 0m)
    {
        var response = await Client.PostAsJsonAsync($"{Api}/transactions", new TransactionCreateDTO
        {
            BrokerName = Xpi,
            PortfolioName = Portfolio,
            AssetName = asset,
            Date = date,
            Type = type,
            Quantity = quantity,
            UnitPrice = unitPrice,
            Fees = fees
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task PostDividendAsync(string broker, string asset)
    {
        var response = await Client.PostAsJsonAsync($"{Api}/credits", new CreditCreateDTO
        {
            BrokerName = broker,
            PortfolioName = Portfolio,
            AssetName = asset,
            Date = new DateTime(2025, 6, 2),
            Type = "Dividend",
            Value = 10m
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<TaxWorkbookDTO> WorkbookAsync(Jurisdiction jurisdiction, string taxYear) =>
        (await Client.GetFromJsonAsync<TaxWorkbookDTO>($"{Api}/tax-workbook?jurisdiction={jurisdiction}&taxYear={Uri.EscapeDataString(taxYear)}"))!;

    private void ServeRegister(string cnpj, string name) =>
        _cvm.Serve("registro_fundo_classe.zip", CvmFundRegisterZip.Build([CvmFundRegisterZip.ClassRow(cnpj, name)], []));

    private void ServeReport(params string[] rows) => _cvm.Serve($"inf_mensal_fii_{TaxYear}.zip", CvmFiiMonthlyReportZip.Build(TaxYear, rows));

    private static string Row(string cnpj, string referenceDate, string administratorName, string administratorCnpj) =>
        CvmFiiMonthlyReportZip.Row(Masked(cnpj), referenceDate, MonthlyName, administratorName, administratorCnpj);

    private static string Masked(string digits) => $"{digits[..2]}.{digits[2..5]}.{digits[5..8]}/{digits[8..12]}-{digits[12..]}";
}
