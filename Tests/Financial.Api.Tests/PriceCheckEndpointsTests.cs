using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Domain.Entities;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;

namespace Financial.Api.Tests;

[Trait("Category", "Integration")]
public class PriceCheckEndpointsTests : ApiEndpointTests
{
    private const string Route = "/api/v1/financial/price-check";
    private const string QuoteRoute = $"{Route}/quote?brokerName=XPI&portfolioName=Default&assetName=BCIA11";

    [Fact]
    public async Task GetAssets_ReturnsTheActiveAssets()
    {
        var assets = await Client.GetFromJsonAsync<PriceCheckAssetDTO[]>($"{Route}/assets");

        assets.Should().ContainSingle(asset => asset.BrokerName == "XPI" && asset.PortfolioName == "Default" && asset.AssetName == "BCIA11")
            .Which.CanReadAutomatically.Should().BeTrue();
    }

    [Fact]
    public async Task ReadPrice_ReturnsThePriceWithoutRecordingIt()
    {
        await using var factory = new ApiTestFactory(assetPriceServiceOverride: new FixedPriceSource());
        using var client = factory.CreateClient();

        var quote = await client.GetFromJsonAsync<PriceCheckQuoteDTO>(QuoteRoute);

        quote!.Price.Should().Be(10.5m);
        quote.Source.Should().Be(PriceSource.Google);
        factory.Services.GetRequiredService<IInvestmentRepository>().GetAsset("XPI", "Default", "BCIA11")!
            .GetPriceForDate(TestClock.Today).Should().BeNull();
    }

    [Theory]
    [InlineData("brokerName=XPI&portfolioName=Default", HttpStatusCode.BadRequest)]
    [InlineData("brokerName=XPI&portfolioName=Default&assetName=NoSuchAsset", HttpStatusCode.NotFound)]
    public async Task ReadPrice_MissingOrUnknownAsset_IsRefused(string query, HttpStatusCode expected)
    {
        var response = await Client.GetAsync($"{Route}/quote?{query}");

        response.StatusCode.Should().Be(expected);
    }

    [Fact]
    public async Task SavePrices_RecordsThePriceAndReportsTheCounts()
    {
        var response = await Client.PutAsJsonAsync($"{Route}/prices", new SaveCheckedPricesDTO { Prices = [Price("BCIA11"), Price("NoSuchAsset")] });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<SaveCheckedPricesResultDTO>();
        result!.SavedCount.Should().Be(1);
        result.Failures.Should().ContainSingle().Which.AssetName.Should().Be("NoSuchAsset");
        Services.GetRequiredService<IInvestmentRepository>().GetAsset("XPI", "Default", "BCIA11")!
            .GetPriceForDate(TestClock.Today)!.Price.Should().Be(123.45m);
    }

    [Fact]
    public async Task SavePrices_NoPrices_ReturnsBadRequest()
    {
        var response = await Client.PutAsJsonAsync($"{Route}/prices", new SaveCheckedPricesDTO { Prices = [] });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private static CheckedPriceDTO Price(string assetName) =>
        new() { BrokerName = "XPI", PortfolioName = "Default", AssetName = assetName, Price = 123.45m };

    private sealed class FixedPriceSource : IAssetPriceService
    {
        public bool SupportsCurrentPrice(AssetPriceRequestDTO request) => true;

        public AssetPriceDTO GetCurrentPrice(AssetPriceRequestDTO request) =>
            new() { Exchange = request.Exchange, Ticker = request.Ticker, Price = 10.5m, Source = PriceSource.Google };

        public AssetQuoteOnDate GetPriceOnDate(AssetPriceRequestDTO request, DateOnly date) => throw new NotSupportedException();

        public AssetPriceSeriesDTO GetPriceSeries(AssetPriceRequestDTO request, IReadOnlyCollection<DateOnly> monthStarts) => throw new NotSupportedException();
    }
}
