using System.Net;
using System.Net.Http.Json;
using Financial.Investment.Application.DTOs;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Api.Tests.Acceptance;

[Trait("Category", "Integration")]
public class BalanceEntriesAcceptanceTests : ApiEndpointTests
{
    private const string AssetsRoute = "/api/v1/financial/assets";
    private const string PricesRoute = "/api/v1/financial/prices";
    private const string Broker = "XPI";
    private const string Portfolio = "Default";
    private const string HoldingName = "PREV69";

    [Fact]
    [Trait("AC", "P69-F03-balance-entries-02")]
    public async Task SaveBalance_WithDateValueAndNote_IsStoredAsAProviderValuation()
    {
        await CreateBalanceHoldingAsync();

        var response = await SaveBalanceAsync(TestClock.Today.AddDays(-3), 12000.55m, "  XP app 01/11  ");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var entry = (await GetDetailsAsync()).PriceSnapshots.Single();
        using (new AssertionScope())
        {
            entry.Price.Should().Be(12000.55m);
            entry.SourceReference.Should().Be("XP app 01/11");
            entry.Source.Should().Be(PriceSource.ProviderValuation);
            entry.IsManual.Should().BeTrue();
        }
    }

    [Theory]
    [Trait("AC", "P69-F03-balance-entries-06")]
    [InlineData(ValuationRules.BalanceStaleAfterDays, MarketStatus.Current)]
    [InlineData(ValuationRules.BalanceStaleAfterDays + 1, MarketStatus.Stale)]
    public async Task LatestBalanceAge_DecidesTheMarketStatus(int daysOld, MarketStatus expected)
    {
        await CreateBalanceHoldingAsync();
        (await SaveBalanceAsync(TestClock.Today.AddDays(-daysOld), 12000m, null)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await GetDetailsAsync()).MarketStatus.Should().Be(expected);
    }

    [Fact]
    [Trait("AC", "P69-F03-balance-entries-06")]
    [Trait("AC", "P69-F04-balance-holding-valuation-and-performance-10")]
    public async Task BalanceAsset_Entry36DaysOld_IsStaleInDetailsAndHoldings()
    {
        await CreateBalanceHoldingAsync();
        var entryDate = TestClock.Today.AddDays(-(ValuationRules.BalanceStaleAfterDays + 1));
        await SaveBalanceAsync(entryDate, 12000m, null);

        var holding = (await Client.GetFromJsonAsync<List<PortfolioAssetSummaryItemDTO>>(
            $"/api/v1/financial/summary/portfolio/{Broker}/{Portfolio}/assets"))!.Single(item => item.AssetName == HoldingName);

        using (new AssertionScope())
        {
            holding.IsTrackedByBalance.Should().BeTrue();
            holding.MarketStatus.Should().Be(MarketStatus.Stale);
            holding.PriceAsOfDate.Should().Be(entryDate);
            (await GetDetailsAsync()).MarketStatus.Should().Be(MarketStatus.Stale);
        }
    }

    [Fact]
    [Trait("AC", "P69-F03-balance-entries-07")]
    public async Task CurrentPrice_BalanceHolding_ReturnsTheLatestEntryWithoutFetching()
    {
        await CreateBalanceHoldingAsync();
        await SaveBalanceAsync(TestClock.Today.AddDays(-40), 11000m, null);
        await SaveBalanceAsync(TestClock.Today.AddDays(-10), 12000m, null);

        var price = await Client.GetFromJsonAsync<AssetPriceDTO>(
            $"{PricesRoute}/current?exchange=BVMF&ticker={HoldingName}&brokerName={Broker}&portfolioName={Portfolio}&assetName={HoldingName}");

        using (new AssertionScope())
        {
            price!.Price.Should().Be(12000m);
            price.Source.Should().Be(PriceSource.ProviderValuation);
        }
    }

    [Theory]
    [Trait("AC", "P69-F03-balance-entries-08")]
    [InlineData(-1, -1)]
    [InlineData(1, 100)]
    public async Task SaveBalance_NegativeValueOrFutureDate_IsRefused(int daysFromToday, int value)
    {
        await CreateBalanceHoldingAsync();

        var response = await SaveBalanceAsync(TestClock.Today.AddDays(daysFromToday), value, null);

        using (new AssertionScope())
        {
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await GetDetailsAsync()).PriceSnapshots.Should().BeEmpty();
        }
    }

    private async Task CreateBalanceHoldingAsync()
    {
        var response = await Client.PostAsJsonAsync(AssetsRoute, new AssetAdminCreateDTO
        {
            BrokerName = Broker,
            PortfolioName = Portfolio,
            Name = HoldingName,
            Exchange = "BVMF",
            Ticker = HoldingName,
            Country = CountryCode.BR,
            Class = GlobalAssetClass.Pension,
            ValuationMethod = ValuationMethod.ProviderValue
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private Task<HttpResponseMessage> SaveBalanceAsync(DateOnly date, decimal balance, string? note) =>
        Client.PutAsJsonAsync(PricesRoute, new SetAssetPriceDTO
        {
            BrokerName = Broker,
            PortfolioName = Portfolio,
            AssetName = HoldingName,
            Date = date,
            Price = balance,
            SourceReference = note
        });

    private async Task<AssetDetailsDTO> GetDetailsAsync() =>
        (await Client.GetFromJsonAsync<AssetDetailsDTO>($"{AssetsRoute}/{Broker}/{Portfolio}/{HoldingName}"))!;
}
