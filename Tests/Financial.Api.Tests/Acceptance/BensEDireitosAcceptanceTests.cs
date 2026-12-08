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
        await CreateAssetAsync(Xpi, "BTCI11", CountryCode.BR, GlobalAssetClass.RealEstate);
        await CreateAssetAsync(Xpi, "PETR4", CountryCode.BR, GlobalAssetClass.Equity);
        await CreateAssetAsync(Xpi, "BOVA11", CountryCode.BR, GlobalAssetClass.ETF);
        await CreateAssetAsync(Xpi, "GUEPARDO", CountryCode.BR, GlobalAssetClass.Fund);
        await CreateBrokerAsync(Trading212, "GBP");
        await CreateAssetAsync(Trading212, "LAND", CountryCode.UK, GlobalAssetClass.RealEstate);
        foreach (var (broker, asset) in new[] { (Xpi, "BTCI11"), (Xpi, "PETR4"), (Xpi, "BOVA11"), (Xpi, "GUEPARDO"), (Trading212, "LAND") })
        {
            await PostDividendAsync(broker, asset);
        }

        var brazil = await WorkbookAsync(Jurisdiction.BR, "2025");
        var ukYear = (await Client.GetFromJsonAsync<List<TaxWorkbookOptionDTO>>($"{Api}/tax-workbook/options"))!
            .Single(option => option.Jurisdiction == Jurisdiction.UK).TaxYear;
        var uk = await WorkbookAsync(Jurisdiction.UK, ukYear);

        brazil.Assets.Where(row => row.IsFii).Select(row => row.AssetName).Should().Equal("BTCI11");
        brazil.Assets.Select(row => row.AssetName).Should().Contain(["PETR4", "BOVA11", "GUEPARDO"]);
        uk.Assets.Should().ContainSingle(row => row.AssetName == "LAND").Which.IsFii.Should().BeFalse();
    }

    private async Task CreateBrokerAsync(string name, string currency)
    {
        var broker = await Client.PostAsJsonAsync($"{Api}/brokers", new BrokerCreateDTO { Name = name, Currency = currency });
        broker.StatusCode.Should().Be(HttpStatusCode.OK);
        var portfolio = await Client.PostAsJsonAsync($"{Api}/portfolios", new PortfolioCreateDTO { BrokerName = name, Name = Portfolio });
        portfolio.StatusCode.Should().Be(HttpStatusCode.OK);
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
