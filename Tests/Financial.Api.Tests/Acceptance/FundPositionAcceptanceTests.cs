using System.Net;
using System.Net.Http.Json;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Domain.Entities;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class FundPositionAcceptanceTests : ApiEndpointTests
{
    private const string Xpi = "XPI";
    private const string Portfolio = "Default";
    private const string HistoricPortfolio = "Closed 2024";
    private const string Btci11Cnpj = "09552812000114";
    private const string Hglg11Cnpj = "11728688000147";
    private const string Fund = "11222333000181";

    private IFundPositionService Positions => Services.GetRequiredService<IFundPositionService>();

    [Fact]
    [Trait("AC", "P73-F04-fund-position-on-31-12-01")]
    public async Task Btci11_On31December2025_LeavesTheFeesOut()
    {
        await CreateFundAsync(Xpi, "BTCI11", Btci11Cnpj);
        await TradeAsync(Xpi, "BTCI11", new DateTime(2024, 3, 6), "Buy", 365m, 10.26m, fees: 1.11m);

        var position = Positions.GetPosition("09.552.812/0001-14", Xpi, 2025);

        position.YearEnd.Should().Be(new FundPositionOnDateDTO(new DateOnly(2025, 12, 31), 365m, 10.26m, 3744.90m));
        position.PreviousYearEnd.SituationValue.Should().Be(3744.90m);
    }

    [Fact]
    [Trait("AC", "P73-F04-fund-position-on-31-12-02")]
    public async Task Hglg11_On31December2025_CombinesOnlyWhatWasHeld()
    {
        await CreateFundAsync(Xpi, "HGLG11", Hglg11Cnpj);
        await TradeAsync(Xpi, "HGLG11", new DateTime(2024, 2, 2), "Buy", 13m, 163.89m);
        await CreateFundAsync(Xpi, "HGLG11-2", Hglg11Cnpj);
        await TradeAsync(Xpi, "HGLG11-2", new DateTime(2026, 6, 5), "Buy", 10.09m, 151.55m);

        var position = Positions.GetPosition(Hglg11Cnpj, Xpi, 2025);

        position.YearEnd.Quantity.Should().Be(13m);
        position.YearEnd.AverageCost.Should().Be(163.89m);
        position.CombinedAssets.Should().Equal("HGLG11");
    }

    [Fact]
    [Trait("AC", "P73-F04-fund-position-on-31-12-03")]
    public async Task FundSoldDuringTheYear_HasZeroOnThatYearEndAndAValueTheYearBefore()
    {
        await CreateFundAsync(Xpi, "AAAA11", Fund);
        await TradeAsync(Xpi, "AAAA11", new DateTime(2024, 5, 2), "Buy", 20m, 100m);
        await TradeAsync(Xpi, "AAAA11", new DateTime(2025, 7, 2), "Sell", 20m, 110m);

        var position = Positions.GetPosition(Fund, Xpi, 2025);

        position.YearEnd.Should().Be(new FundPositionOnDateDTO(new DateOnly(2025, 12, 31), 0m, 0m, 0m));
        position.PreviousYearEnd.SituationValue.Should().Be(2000m);
    }

    [Fact]
    [Trait("AC", "P73-F04-fund-position-on-31-12-04")]
    public async Task SameCnpjAtTwoBrokers_GivesTwoPositions()
    {
        await CreateBrokerAsync("Clear");
        await CreateFundAsync(Xpi, "AAAA11", Fund);
        await TradeAsync(Xpi, "AAAA11", new DateTime(2025, 2, 3), "Buy", 10m, 100m);
        await CreateFundAsync("Clear", "AAAA11", Fund);
        await TradeAsync("Clear", "AAAA11", new DateTime(2025, 2, 3), "Buy", 4m, 90m);

        var atXpi = Positions.GetPosition(Fund, Xpi, 2025);
        var atClear = Positions.GetPosition(Fund, "Clear", 2025);

        atXpi.YearEnd.Should().Be(new FundPositionOnDateDTO(new DateOnly(2025, 12, 31), 10m, 100m, 1000m));
        atClear.YearEnd.Should().Be(new FundPositionOnDateDTO(new DateOnly(2025, 12, 31), 4m, 90m, 360m));
    }

    [Fact]
    [Trait("AC", "P73-F04-fund-position-on-31-12-05")]
    public async Task ActiveAndHistoricRecordsOfOneBroker_GiveOnePosition()
    {
        await CreateFundAsync(Xpi, "AAAA11", Fund);
        await TradeAsync(Xpi, "AAAA11", new DateTime(2025, 2, 3), "Buy", 10m, 100m);
        await TradeAsync(Xpi, "AAAA11", new DateTime(2026, 2, 3), "Sell", 10m, 105m);
        await ArchiveAsync("AAAA11");
        await CreateFundAsync(Xpi, "AAAA11-2", Fund);
        await TradeAsync(Xpi, "AAAA11-2", new DateTime(2025, 6, 3), "Buy", 30m, 120m);

        var position = Positions.GetPosition(Fund, Xpi, 2025);

        position.YearEnd.Should().Be(new FundPositionOnDateDTO(new DateOnly(2025, 12, 31), 40m, 115m, 4600m));
        position.CombinedAssets.Should().Equal("AAAA11", "AAAA11-2");
    }

    [Fact]
    [Trait("AC", "P73-F04-fund-position-on-31-12-06")]
    public async Task PurchaseWithFeesAtAFifoBroker_GetsTheAverageOfTheUnitPrice()
    {
        await CreateBrokerAsync("Clear");
        var fifo = await Client.PutAsJsonAsync("/api/v1/financial/brokers/Clear/cost-basis-method", new SetCostBasisMethodRequestDTO { Method = CostBasisMethod.FIFO });
        fifo.StatusCode.Should().Be(HttpStatusCode.OK);
        await CreateFundAsync("Clear", "AAAA11", Fund);
        await TradeAsync("Clear", "AAAA11", new DateTime(2025, 2, 3), "Buy", 10m, 100m, fees: 7m);
        await TradeAsync("Clear", "AAAA11", new DateTime(2025, 4, 3), "Buy", 10m, 200m, fees: 3m);
        await TradeAsync("Clear", "AAAA11", new DateTime(2025, 6, 3), "Sell", 10m, 250m);

        var position = Positions.GetPosition(Fund, "Clear", 2025);

        position.YearEnd.Should().Be(new FundPositionOnDateDTO(new DateOnly(2025, 12, 31), 10m, 150m, 1500m));
    }

    private async Task CreateBrokerAsync(string name)
    {
        var broker = await Client.PostAsJsonAsync("/api/v1/financial/brokers", new BrokerCreateDTO { Name = name, Currency = "BRL" });
        broker.StatusCode.Should().Be(HttpStatusCode.OK);
        var portfolio = await Client.PostAsJsonAsync("/api/v1/financial/portfolios", new PortfolioCreateDTO { BrokerName = name, Name = Portfolio });
        portfolio.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task CreateFundAsync(string broker, string ticker, string cnpj)
    {
        var response = await Client.PostAsJsonAsync("/api/v1/financial/assets", new AssetAdminCreateDTO
        {
            BrokerName = broker,
            PortfolioName = Portfolio,
            Name = ticker,
            Exchange = "BVMF",
            Ticker = ticker,
            Country = CountryCode.BR,
            Class = GlobalAssetClass.RealEstate,
            Cnpj = cnpj
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task TradeAsync(string broker, string asset, DateTime date, string type, decimal quantity, decimal unitPrice, decimal fees = 0m)
    {
        var response = await Client.PostAsJsonAsync("/api/v1/financial/transactions", new TransactionCreateDTO
        {
            BrokerName = broker,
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

    private async Task ArchiveAsync(string asset)
    {
        var response = await Client.PostAsJsonAsync("/api/v1/financial/assets/archive", new ArchiveAssetRequestDTO
        {
            BrokerName = Xpi,
            SourcePortfolioName = Portfolio,
            AssetName = asset,
            DestinationPortfolioName = HistoricPortfolio
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
