using Financial.Investment.Application.DTOs;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.ValueObjects;
using Financial.Investment.Infrastructure.Interfaces;
using Financial.Investment.Infrastructure.Services;
using FluentAssertions;

namespace Financial.Investment.Infrastructure.Tests.Services;

[Trait("Category", "Unit")]
public class StandardAssetPriceFetcherTests
{
    private readonly StandardAssetPriceFetcher _sut;

    public StandardAssetPriceFetcherTests()
    {
        _sut = new StandardAssetPriceFetcher(new StubFinanceService());
    }

    [Theory]
    [InlineData(ValuationMethod.Unspecified)]
    [InlineData(ValuationMethod.MarketPrice)]
    public void Supports_RequestCarryingACvmFundCnpj_ReturnsFalse(ValuationMethod method)
    {
        var request = PriceRequests.For(GlobalAssetClass.Fund, method);
        request.CvmFundCnpj = "11222333000181";

        _sut.Supports(request).Should().BeFalse();
    }

    [Fact]
    public void Supports_Cryptocurrency_ReturnsFalse()
    {
        var result = _sut.Supports(PriceRequests.For(GlobalAssetClass.Cryptocurrency, ValuationMethod.Unspecified));

        result.Should().BeFalse();
    }

    [Fact]
    public void Supports_Equity_ReturnsTrue()
    {
        var result = _sut.Supports(PriceRequests.For(GlobalAssetClass.Equity, ValuationMethod.Unspecified));

        result.Should().BeTrue();
    }

    [Fact]
    public void Supports_Unknown_ReturnsTrue()
    {
        var result = _sut.Supports(PriceRequests.For(GlobalAssetClass.Unknown, ValuationMethod.Unspecified));

        result.Should().BeTrue();
    }

    [Fact]
    public void Supports_Bond_ReturnsFalse()
    {
        var result = _sut.Supports(PriceRequests.For(GlobalAssetClass.Bond, ValuationMethod.Unspecified));

        result.Should().BeFalse();
    }

    [Fact]
    public void Supports_ExplicitMarketPrice_ReturnsTrueRegardlessOfAssetClass()
    {
        var result = _sut.Supports(PriceRequests.For(GlobalAssetClass.PrivateCredit, ValuationMethod.MarketPrice));

        result.Should().BeTrue("an explicit method overrides class-based routing");
    }

    [Fact]
    public void Supports_ExplicitBondQuote_ReturnsFalse()
    {
        var result = _sut.Supports(PriceRequests.For(GlobalAssetClass.Equity, ValuationMethod.BondQuote));

        result.Should().BeFalse("BondQuote is routed to the bond fetcher, not this one");
    }

    [Fact]
    public void GetSnapshot_BlankExchange_ThrowsArgumentException()
    {
        var request = new AssetPriceRequestDTO { Exchange = "", Ticker = "BCIA11" };

        Action act = () => _sut.GetSnapshot(request);

        act.Should().Throw<ArgumentException>().WithMessage("Exchange is required.*");
    }

    [Fact]
    public void GetSnapshot_ValidExchange_DelegatesToFinanceService()
    {
        var snapshot = new AssetValueSnapshot("BCIA11", "Some ETF", 10.5m, TestClock.Default);
        var financeService = new StubFinanceService(snapshot);
        var fetcher = new StandardAssetPriceFetcher(financeService);
        var request = new AssetPriceRequestDTO { Exchange = "BVMF", Ticker = "BCIA11" };

        var result = fetcher.GetSnapshot(request);

        result.Should().Be(snapshot);
        financeService.LastRequest.Should().BeEquivalentTo(new { Exchange = "BVMF", Ticker = "BCIA11" });
    }

    [Theory]
    [InlineData(GlobalAssetClass.RealEstate)]
    [InlineData(GlobalAssetClass.Fund)]
    [InlineData(GlobalAssetClass.ETF)]
    public void Supports_RemainingExchangeListedClasses_ReturnsTrue(GlobalAssetClass assetClass)
    {
        _sut.Supports(PriceRequests.For(assetClass, ValuationMethod.Unspecified)).Should().BeTrue();
    }

    /// <summary>
    /// None of these is quoted on an exchange under a ticker. Supports used to be an exclusion
    /// list, so it claimed them and then asked the finance provider for a ticker that does not
    /// exist there - which is how a private-credit holding produced a provider error.
    /// </summary>
    [Theory]
    [InlineData(GlobalAssetClass.Cash)]
    [InlineData(GlobalAssetClass.Pension)]
    [InlineData(GlobalAssetClass.Other)]
    [InlineData(GlobalAssetClass.PrivateCredit)]
    public void Supports_ClassesWithoutAnExchangeQuote_ReturnsFalse(GlobalAssetClass assetClass)
    {
        _sut.Supports(PriceRequests.For(assetClass, ValuationMethod.Unspecified)).Should().BeFalse();
    }
}
