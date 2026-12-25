using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Exceptions;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.ValueObjects;
using Financial.Investment.Infrastructure.Interfaces;
using Financial.Investment.Infrastructure.Services;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Investment.Infrastructure.Tests.Services;

[Trait("Category", "Unit")]
public class AssetPriceServiceTests
{
    /// <summary>The fetcher-less service the guard-clause tests exercise; the dispatch tests build their own over specific fetchers.</summary>
    private readonly AssetPriceService _serviceWithoutFetchers;

    public AssetPriceServiceTests()
    {
        _serviceWithoutFetchers = new AssetPriceService([]);
    }

    [Fact]
    public void GetCurrentPrice_BlankTicker_ThrowsArgumentException()
    {
        var request = new AssetPriceRequestDTO { Exchange = "BVMF", Ticker = "" };

        Action act = () => _serviceWithoutFetchers.GetCurrentPrice(request);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void GetCurrentPrice_NoFetchersRegistered_ThrowsInvalidOperationException()
    {
        var request = new AssetPriceRequestDTO { Exchange = "BVMF", Ticker = "BCIA11" };

        Action act = () => _serviceWithoutFetchers.GetCurrentPrice(request);

        act.Should().Throw<InvalidOperationException>().WithMessage("*No asset price fetcher is registered*");
    }

    [Fact]
    public void GetCurrentPrice_CryptocurrencyAssetClass_DispatchesToMatchingFetcher()
    {
        var cryptoSnapshot = new AssetValueSnapshot("BTC", "Bitcoin", 50000m, TestClock.Default);
        var standardSnapshot = new AssetValueSnapshot("BCIA11", "Some ETF", 10.5m, TestClock.Default);
        var standardFetcher = new StubFetcher(request => request.AssetClass != GlobalAssetClass.Cryptocurrency, standardSnapshot);
        var cryptoFetcher = new StubFetcher(request => request.AssetClass == GlobalAssetClass.Cryptocurrency, cryptoSnapshot);
        var service = new AssetPriceService([standardFetcher, cryptoFetcher]);
        var request = new AssetPriceRequestDTO { Exchange = "", Ticker = "BTC", AssetClass = GlobalAssetClass.Cryptocurrency };

        var result = service.GetCurrentPrice(request);

        result.Name.Should().Be("Bitcoin");
        result.Price.Should().Be(50000m);
    }

    [Fact]
    public void GetCurrentPrice_NonCryptocurrencyAssetClass_DispatchesToMatchingFetcher()
    {
        var cryptoSnapshot = new AssetValueSnapshot("BTC", "Bitcoin", 50000m, TestClock.Default);
        var standardSnapshot = new AssetValueSnapshot("BCIA11", "Some ETF", 10.5m, TestClock.Default);
        var standardFetcher = new StubFetcher(request => request.AssetClass != GlobalAssetClass.Cryptocurrency, standardSnapshot);
        var cryptoFetcher = new StubFetcher(request => request.AssetClass == GlobalAssetClass.Cryptocurrency, cryptoSnapshot);
        var service = new AssetPriceService([standardFetcher, cryptoFetcher]);
        var request = new AssetPriceRequestDTO { Exchange = "BVMF", Ticker = "BCIA11", AssetClass = GlobalAssetClass.Equity };

        var result = service.GetCurrentPrice(request);

        result.Name.Should().Be("Some ETF");
        result.Price.Should().Be(10.5m);
    }

    [Fact]
    public void GetCurrentPrice_NoFetcherSupportsAssetClass_ThrowsNamingTheClass()
    {
        var snapshot = new AssetValueSnapshot("XXX", "First Fetcher", 1m, TestClock.Default);
        var service = new AssetPriceService([new StubFetcher(_ => false, snapshot), new StubFetcher(_ => false, snapshot)]);
        var request = new AssetPriceRequestDTO { Exchange = "BVMF", Ticker = "XXX", AssetClass = GlobalAssetClass.PrivateCredit };

        var act = () => service.GetCurrentPrice(request);

        act.Should().Throw<UnsupportedAssetClassException>().WithMessage("*PrivateCredit*");
    }

    /// <summary>
    /// Falling back to the first registered fetcher meant an unsupported class was looked up as
    /// something it is not - a private-credit holding asked for as an equity ticker - and the
    /// resulting provider error hid the real cause.
    /// </summary>
    [Fact]
    public void GetCurrentPrice_NoFetcherSupportsAssetClass_DoesNotCallAnyFetcher()
    {
        var snapshot = new AssetValueSnapshot("XXX", "First Fetcher", 1m, TestClock.Default);
        var fetcher = new StubFetcher(_ => false, snapshot);
        var service = new AssetPriceService([fetcher]);
        var request = new AssetPriceRequestDTO { Exchange = "BVMF", Ticker = "XXX", AssetClass = GlobalAssetClass.Pension };

        var act = () => service.GetCurrentPrice(request);

        act.Should().Throw<UnsupportedAssetClassException>();
        fetcher.SnapshotCallCount.Should().Be(0);
    }

    [Fact]
    public void GetCurrentPrice_CryptocurrencyRequest_ReachesRealCryptocurrencyAssetPriceFetcher()
    {
        var fetchers = new IAssetPriceFetcher[]
        {
            new StandardAssetPriceFetcher(new StubFinanceService()),
            new CryptocurrencyAssetPriceFetcher(new StubInvestmentRepository([]), new StubFinanceService())
        };
        var service = new AssetPriceService(fetchers);
        var request = new AssetPriceRequestDTO
        {
            Exchange = "",
            Ticker = "BTC",
            AssetClass = GlobalAssetClass.Cryptocurrency,
            BrokerName = "NotABroker"
        };

        Action act = () => service.GetCurrentPrice(request);

        act.Should().Throw<InvalidOperationException>().WithMessage("*NotABroker*");
    }

    [Fact]
    public void GetCurrentPrice_NonCryptocurrencyRequest_ReachesRealStandardAssetPriceFetcher()
    {
        var fetchers = new IAssetPriceFetcher[]
        {
            new StandardAssetPriceFetcher(new StubFinanceService()),
            new CryptocurrencyAssetPriceFetcher(new StubInvestmentRepository([]), new StubFinanceService())
        };
        var service = new AssetPriceService(fetchers);
        var request = new AssetPriceRequestDTO { Exchange = "", Ticker = "BCIA11", AssetClass = GlobalAssetClass.Equity };

        Action act = () => service.GetCurrentPrice(request);

        act.Should().Throw<ArgumentException>().WithMessage("Exchange is required.*");
    }

    [Fact]
    public void GetCurrentPrice_SelectsTheFirstFetcherSupportingTheRequest()
    {
        var refusesCvm = new StubFetcher(request => request.CvmFundCnpj is null, new AssetValueSnapshot("FUND", "Standard", 1m, TestClock.Default));
        var acceptsCvm = new StubFetcher(request => request.CvmFundCnpj is not null, new AssetValueSnapshot("FUND", "Cvm", 2m, TestClock.Default));
        var service = new AssetPriceService([refusesCvm, acceptsCvm]);
        var request = new AssetPriceRequestDTO { Exchange = "", Ticker = "FUND", AssetClass = GlobalAssetClass.Fund, CvmFundCnpj = "11222333000181" };

        service.GetCurrentPrice(request).Price.Should().Be(2m);

        using (new AssertionScope())
        {
            refusesCvm.SnapshotCallCount.Should().Be(0);
            acceptsCvm.SnapshotCallCount.Should().Be(1);
        }
    }

    [Fact]
    public void GetCurrentPrice_DatedSnapshot_ReportsAsOfDateNotAsOf()
    {
        var dated = new AssetValueSnapshot("FUND", "Fund", 3.48m, TestClock.Default, PriceSource.Unknown, new DateOnly(2026, 11, 26), "competence 26/11/2026");
        var service = new AssetPriceService([new StubFetcher(_ => true, dated)]);

        var result = service.GetCurrentPrice(new AssetPriceRequestDTO { Exchange = "", Ticker = "FUND" });

        using (new AssertionScope())
        {
            result.AsOf.Should().BeNull();
            result.AsOfDate.Should().Be(new DateOnly(2026, 11, 26));
            result.PublishedOn.Should().Be(new DateOnly(2026, 11, 26));
            result.SourceReference.Should().Be("competence 26/11/2026");
        }
    }

    [Fact]
    public void GetCurrentPrice_UndatedSnapshot_KeepsTheQuoteTime()
    {
        var service = new AssetPriceService([new StubFetcher(_ => true, new AssetValueSnapshot("BCIA11", "Fund", 10m, TestClock.Default))]);

        var result = service.GetCurrentPrice(new AssetPriceRequestDTO { Exchange = "BVMF", Ticker = "BCIA11" });

        using (new AssertionScope())
        {
            result.AsOf.Should().Be(TestClock.Default);
            result.AsOfDate.Should().BeNull();
            result.SourceReference.Should().BeNull();
        }
    }

    [Fact]
    public void GetCurrentPrice_SourcePublishesADate_ReportsItWithoutDatingThePrice()
    {
        var published = new AssetValueSnapshot("BCIA11", "Fund", 10m, TestClock.Default, PublishedOn: new DateOnly(2026, 11, 20));
        var service = new AssetPriceService([new StubFetcher(_ => true, published)]);

        var result = service.GetCurrentPrice(new AssetPriceRequestDTO { Exchange = "BVMF", Ticker = "BCIA11" });

        result.PublishedOn.Should().Be(new DateOnly(2026, 11, 20));
        result.AsOfDate.Should().BeNull();
    }

    [Theory]
    [InlineData("BCIA11", true, true)]
    [InlineData("BCIA11", false, false)]
    [InlineData(" ", true, false)]
    public void SupportsCurrentPrice_NeedsATickerAndAFetcher(string ticker, bool fetcherSupports, bool expected)
    {
        var service = new AssetPriceService([new StubFetcher(_ => fetcherSupports, new AssetValueSnapshot("X", "X", 1m, TestClock.Default))]);

        service.SupportsCurrentPrice(new AssetPriceRequestDTO { Exchange = "BVMF", Ticker = ticker }).Should().Be(expected);
    }

    [Fact]
    public void GetPriceOnDate_SkipsFetchersWithoutDatedPrices_AndReturnsTheHistoricalAnswer()
    {
        var standard = new StubFetcher(_ => true, new AssetValueSnapshot("FUND", "Standard", 1m, TestClock.Default));
        var historical = new HistoricalStubFetcher();
        var service = new AssetPriceService([standard, historical]);
        var request = new AssetPriceRequestDTO { Exchange = "", Ticker = "FUND", CvmFundCnpj = "11222333000181" };

        var result = service.GetPriceOnDate(request, new DateOnly(2026, 11, 20));

        using (new AssertionScope())
        {
            result.Quote!.Price.Should().Be(3.5m);
            historical.RequestedDates.Should().Equal(new DateOnly(2026, 11, 20));
        }
    }

    [Fact]
    public void GetPriceOnDate_NoHistoricalFetcherSupportsTheRequest_ThrowsUnsupported()
    {
        var service = new AssetPriceService([new StubFetcher(_ => true, new AssetValueSnapshot("FUND", "Standard", 1m, TestClock.Default)), new HistoricalStubFetcher()]);

        Action act = () => service.GetPriceOnDate(new AssetPriceRequestDTO { Exchange = "", Ticker = "FUND" }, new DateOnly(2026, 11, 20));

        act.Should().Throw<UnsupportedAssetClassException>().WithMessage("No price source provides a price on a date for this holding.");
    }

    [Fact]
    public void GetPriceOnDate_NoFetcherSupportsTheRequest_ThrowsUnsupported()
    {
        Action act = () => _serviceWithoutFetchers.GetPriceOnDate(new AssetPriceRequestDTO { Exchange = "", Ticker = "FUND" }, new DateOnly(2026, 11, 20));

        act.Should().Throw<UnsupportedAssetClassException>();
    }

    [Fact]
    public void GetPriceSeries_SkipsFetchersWithoutDatedPrices_AndReturnsTheHistoricalSeries()
    {
        var standard = new StubFetcher(_ => true, new AssetValueSnapshot("FUND", "Standard", 1m, TestClock.Default));
        var historical = new HistoricalStubFetcher();
        var service = new AssetPriceService([standard, historical]);
        var request = new AssetPriceRequestDTO { Exchange = "", Ticker = "FUND", CvmFundCnpj = "11222333000181" };

        var result = service.GetPriceSeries(request, [new DateOnly(2026, 11, 1)]);

        using (new AssertionScope())
        {
            result.Prices.Should().ContainSingle().Which.Price.Should().Be(3.5m);
            historical.RequestedMonths.Should().Equal(new DateOnly(2026, 11, 1));
        }
    }

    [Fact]
    public void GetPriceSeries_NoHistoricalFetcherSupportsTheRequest_ThrowsUnsupported()
    {
        var service = new AssetPriceService([new StubFetcher(_ => true, new AssetValueSnapshot("FUND", "Standard", 1m, TestClock.Default))]);

        Action act = () => service.GetPriceSeries(new AssetPriceRequestDTO { Exchange = "", Ticker = "FUND" }, [new DateOnly(2026, 11, 1)]);

        act.Should().Throw<UnsupportedAssetClassException>().WithMessage("No price source provides a price on a date for this holding.");
    }

    private sealed class HistoricalStubFetcher : IHistoricalAssetPriceFetcher
    {
        public List<DateOnly> RequestedDates { get; } = [];

        public List<DateOnly> RequestedMonths { get; } = [];

        public AssetPriceSeriesDTO GetPriceSeries(AssetPriceRequestDTO request, IReadOnlyCollection<DateOnly> monthStarts)
        {
            RequestedMonths.AddRange(monthStarts);
            return new AssetPriceSeriesDTO { Prices = [new AssetPricePointDTO { Date = monthStarts.First(), Price = 3.5m }] };
        }

        public bool Supports(AssetPriceRequestDTO request) => request.CvmFundCnpj is not null;

        public AssetValueSnapshot GetSnapshot(AssetPriceRequestDTO request) => throw new NotSupportedException();

        public AssetQuoteOnDate GetPriceOnDate(AssetPriceRequestDTO request, DateOnly date)
        {
            RequestedDates.Add(date);
            return AssetQuoteOnDate.Found(date, 3.5m, "reference");
        }
    }

    private sealed class StubFetcher : IAssetPriceFetcher
    {
        private readonly Func<AssetPriceRequestDTO, bool> _supports;
        private readonly AssetValueSnapshot _snapshot;

        public StubFetcher(Func<AssetPriceRequestDTO, bool> supports, AssetValueSnapshot snapshot)
        {
            _supports = supports;
            _snapshot = snapshot;
        }

        public int SnapshotCallCount { get; private set; }

        public bool Supports(AssetPriceRequestDTO request) => _supports(request);

        public AssetValueSnapshot GetSnapshot(AssetPriceRequestDTO request)
        {
            SnapshotCallCount++;
            return _snapshot;
        }
    }
}
