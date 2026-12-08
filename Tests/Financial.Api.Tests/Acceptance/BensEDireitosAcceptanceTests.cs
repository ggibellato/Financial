using System.Net;
using System.Net.Http.Json;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Domain.Entities;
using FluentAssertions;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class BensEDireitosAcceptanceTests : ApiEndpointTests
{
    private const string Xpi = "XPI";
    private const string Trading212 = "Trading 212";
    private const string Portfolio = "Default";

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

    private async Task CreateBrokerAsync(string name, string currency)
    {
        var broker = await Client.PostAsJsonAsync($"{Api}/brokers", new BrokerCreateDTO { Name = name, Currency = currency });
        broker.StatusCode.Should().Be(HttpStatusCode.OK);
        var portfolio = await Client.PostAsJsonAsync($"{Api}/portfolios", new PortfolioCreateDTO { BrokerName = name, Name = Portfolio });
        portfolio.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task CreateAssetWithDividendAsync(string broker, string ticker, CountryCode country, GlobalAssetClass assetClass)
    {
        await CreateAssetAsync(broker, ticker, country, assetClass);
        await PostDividendAsync(broker, ticker);
    }

    private async Task CreateAssetAsync(string broker, string ticker, CountryCode country, GlobalAssetClass assetClass)
    {
        var response = await Client.PostAsJsonAsync($"{Api}/assets", new AssetAdminCreateDTO
        {
            BrokerName = broker,
            PortfolioName = Portfolio,
            Name = ticker,
            Exchange = country == CountryCode.BR ? "BVMF" : "LSE",
            Ticker = ticker,
            Country = country,
            Class = assetClass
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
}
