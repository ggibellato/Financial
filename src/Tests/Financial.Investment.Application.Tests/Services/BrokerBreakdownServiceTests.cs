using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Services;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using Financial.Investment.Domain.Entities;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Financial.Investment.Application.Tests.Services;

[Trait("Category", "Unit")]
public class BrokerBreakdownServiceTests
{
    private const string SpanName = "Investment.BrokerBreakdownService.GetBrokerBreakdown";

    private readonly RecordingTelemetryTracer _tracer = new();

    private readonly StubInvestmentRepository _repository = new();

    [Theory]
    [InlineData(InvestmentScope.Active)]
    [InlineData(InvestmentScope.Historic)]
    public void GetBrokerBreakdown_ReturnsAssetsWithinPortfolio(InvestmentScope scope)
    {
        var asset1 = MakeAsset("AAAA", "AAAA");
        asset1.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 10m, 10m, 0m));
        var asset2 = MakeAsset("BBBB", "BBBB");
        asset2.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 20m, 10m, 0m));
        _repository.Brokers = [MakeBrokerWithAssets("XPI", "Default", asset1, asset2)];

        var result = CreateService().GetBrokerBreakdown("XPI", scope);

        var portfolio = result.Single();
        portfolio.Assets.Should().HaveCount(2);
        portfolio.Assets.Should().Contain(a => a.AssetName == "AAAA" && a.TotalInvested == 100m);
        portfolio.Assets.Should().Contain(a => a.AssetName == "BBBB" && a.TotalInvested == 200m);
        _tracer.ShouldHaveSucceededSpan(SpanName);
    }

    [Fact]
    public void GetBrokerBreakdown_ActiveScope_UsesCostOfUnitsHeld_NotBoughtMinusSold()
    {
        var asset = MakeAsset("AAAA", "AAAA");
        asset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 20m, 10m, 0m));
        asset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Sell, 5m, 40m, 0m));
        _repository.Brokers = [MakeBrokerWithAssets("XPI", "Default", asset)];

        var result = CreateService().GetBrokerBreakdown("XPI", InvestmentScope.Active);

        var portfolio = result.Single();
        portfolio.Assets.Should().ContainSingle(a => a.AssetName == "AAAA" && a.TotalInvested == 150m);
        portfolio.TotalInvested.Should().Be(150m);
    }

    [Fact]
    public void GetBrokerBreakdown_HistoricScope_UsesTotalBought()
    {
        var asset = MakeAsset("AAAA", "AAAA");
        asset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 20m, 10m, 0m));
        asset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Sell, 20m, 40m, 0m));
        _repository.Brokers = [MakeBrokerWithAssets("XPI", "Default", asset)];

        var result = CreateService().GetBrokerBreakdown("XPI", InvestmentScope.Historic);

        var portfolio = result.Single();
        portfolio.Assets.Should().ContainSingle(a => a.AssetName == "AAAA" && a.TotalInvested == 200m);
    }

    [Theory]
    [InlineData(InvestmentScope.Active)]
    [InlineData(InvestmentScope.Historic)]
    public void GetBrokerBreakdown_ExcludesAssetsWithNonPositiveTotalInvested(InvestmentScope scope)
    {
        var neverBoughtAsset = MakeAsset("NOBUY", "NOBUY");
        var boughtAsset = MakeAsset("BOUGHT", "BOUGHT");
        boughtAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 10m, 10m, 0m));
        _repository.Brokers = [MakeBrokerWithAssets("XPI", "Default", neverBoughtAsset, boughtAsset)];

        var result = CreateService().GetBrokerBreakdown("XPI", scope);

        result.Single().Assets.Should().ContainSingle(a => a.AssetName == "BOUGHT");
    }

    [Theory]
    [InlineData(InvestmentScope.Active)]
    [InlineData(InvestmentScope.Historic)]
    public void GetBrokerBreakdown_SortsPortfoliosAlphabetically(InvestmentScope scope)
    {
        var zetaAsset = MakeAsset("ZETA-A", "ZETA-A");
        zetaAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 10m, 10m, 0m));
        var alphaAsset = MakeAsset("ALPHA-A", "ALPHA-A");
        alphaAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 10m, 10m, 0m));

        var broker = Broker.Create("XPI", "BRL");
        broker.AddPortfolio("Zeta").AddAsset(zetaAsset);
        broker.AddPortfolio("Alpha").AddAsset(alphaAsset);
        _repository.Brokers = [broker];

        var result = CreateService().GetBrokerBreakdown("XPI", scope);

        result.Select(p => p.PortfolioName).Should().Equal("Alpha", "Zeta");
    }

    [Theory]
    [InlineData(InvestmentScope.Active)]
    [InlineData(InvestmentScope.Historic)]
    public void GetBrokerBreakdown_ReturnsEmptyForUnknownBroker(InvestmentScope scope)
    {
        _repository.Brokers = [MakeBrokerWithAssets("XPI", "Default", MakeAsset())];

        var result = CreateService().GetBrokerBreakdown("UNKNOWN", scope);

        result.Should().BeEmpty();
        _tracer.ShouldHaveSucceededSpan(SpanName);
    }

    [Theory]
    [InlineData(InvestmentScope.Active, null)]
    [InlineData(InvestmentScope.Active, "")]
    [InlineData(InvestmentScope.Active, "   ")]
    [InlineData(InvestmentScope.Historic, null)]
    [InlineData(InvestmentScope.Historic, "")]
    [InlineData(InvestmentScope.Historic, "   ")]
    public void GetBrokerBreakdown_ReturnsEmptyOnNullOrWhitespaceBrokerName(InvestmentScope scope, string? brokerName)
    {
        var result = CreateService().GetBrokerBreakdown(brokerName!, scope);

        result.Should().BeEmpty();
        _tracer.ShouldHaveSucceededSpan(SpanName);
    }

    [Fact]
    public void GetBrokerBreakdown_WhenRepositoryThrows_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnGetBrokerList = new InvalidOperationException("simulated failure");

        var act = () => CreateService().GetBrokerBreakdown("XPI");

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>(SpanName);
    }

    [Fact]
    public void GetBrokerBreakdown_ActiveScope_UsesNetInvestedAsSelectedAmount()
    {
        var asset = MakeAsset();
        asset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 50m, 10m, 0m));
        asset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Sell, 10m, 10m, 0m));
        _repository.Brokers = [MakeBrokerWithAssets("XPI", "Default", asset)];

        var result = CreateService().GetBrokerBreakdown("XPI", InvestmentScope.Active);

        result.Should().ContainSingle(p => p.PortfolioName == "Default" && p.TotalInvested == 400m);
    }

    [Fact]
    public void GetBrokerBreakdown_ActiveScope_ExcludesAssetsWithNegativeNetInvested()
    {
        var positiveAsset = MakeAsset("POS", "POS");
        positiveAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 10m, 10m, 0m));
        var negativeAsset = MakeAsset("NEG", "NEG");
        negativeAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 5m, 10m, 0m));
        negativeAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Sell, 5m, 100m, 0m));
        _repository.Brokers = [MakeBrokerWithAssets("XPI", "Default", positiveAsset, negativeAsset)];

        var result = CreateService().GetBrokerBreakdown("XPI", InvestmentScope.Active);

        result.Single().Assets.Should().ContainSingle(a => a.AssetName == "POS");
    }

    [Fact]
    public void GetBrokerBreakdown_ActiveScope_ExcludesInactiveAssets()
    {
        var activeAsset = MakeAsset("ACTIVE", "ACTIVE");
        activeAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 10m, 10m, 0m));
        var inactiveAsset = MakeZeroQuantityAsset();
        _repository.Brokers = [MakeBrokerWithAssets("XPI", "Default", activeAsset, inactiveAsset)];

        var result = CreateService().GetBrokerBreakdown("XPI", InvestmentScope.Active);

        result.Single().Assets.Should().ContainSingle(a => a.AssetName == "ACTIVE");
    }

    [Fact]
    public void GetBrokerBreakdown_HistoricScope_UsesGrossTotalBoughtAsSelectedAmount()
    {
        var asset = MakeAsset();
        asset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 50m, 10m, 0m));
        asset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Sell, 10m, 10m, 0m));
        _repository.Brokers = [MakeBrokerWithAssets("XPI", "Default", asset)];

        var result = CreateService().GetBrokerBreakdown("XPI", InvestmentScope.Historic);

        result.Should().ContainSingle(p => p.PortfolioName == "Default" && p.TotalInvested == 500m);
    }

    [Fact]
    public void GetBrokerBreakdown_HistoricScope_IncludesFullyClosedPositionWithNonZeroTotalBought()
    {
        var closedAsset = MakeAsset("CLOSEDASSET", "CLOSEDASSET");
        closedAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 5m, 60m, 0m));
        closedAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Sell, 5m, 50m, 0m));
        _repository.Brokers = [MakeBrokerWithAssets("XPI", "Default", closedAsset)];

        var result = CreateService().GetBrokerBreakdown("XPI", InvestmentScope.Historic);

        result.Single().Assets.Should().ContainSingle(a => a.AssetName == "CLOSEDASSET" && a.TotalInvested == 300m);
    }

    [Fact]
    public void GetBrokerBreakdown_DoesNotFilterByPortfolioName_ScopePurityComesFromRepository()
    {
        var defaultAsset = MakeAsset("DEFAULT", "DEF");
        defaultAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 10m, 10m, 0m));
        var otherAsset = MakeAsset("OTHER", "OTH");
        otherAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 100m, 5m, 0m));

        var broker = Broker.Create("XPI", "BRL");
        broker.AddPortfolio("Default").AddAsset(defaultAsset);
        broker.AddPortfolio("Encerradas").AddAsset(otherAsset);
        _repository.Brokers = [broker];

        var result = CreateService().GetBrokerBreakdown("XPI");

        result.Should().HaveCount(2);
        result.Select(p => p.PortfolioName).Should().Contain(["Default", "Encerradas"]);
    }

    [Fact]
    public void GetBrokerBreakdown_OmitsPortfolioWithNoQualifyingAssets()
    {
        var qualifyingAsset = MakeAsset("QUAL", "QUAL");
        qualifyingAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 10m, 10m, 0m));
        var inactiveAsset = MakeZeroQuantityAsset();

        var broker = Broker.Create("XPI", "BRL");
        broker.AddPortfolio("Default").AddAsset(qualifyingAsset);
        broker.AddPortfolio("EmptyPortfolio").AddAsset(inactiveAsset);
        _repository.Brokers = [broker];

        var result = CreateService().GetBrokerBreakdown("XPI");

        result.Should().ContainSingle();
        result.Single().PortfolioName.Should().Be("Default");
    }

    [Fact]
    public void GetBrokerBreakdown_ReturnsEmptyWhenNoEligiblePortfolios()
    {
        var broker = Broker.Create("XPI", "BRL");
        broker.AddPortfolio("EmptyPortfolio").AddAsset(MakeZeroQuantityAsset());
        _repository.Brokers = [broker];

        var result = CreateService().GetBrokerBreakdown("XPI");

        result.Should().BeEmpty();
    }

    [Fact]
    public void GetBrokerBreakdown_SortsAssetsAlphabeticallyWithinPortfolio()
    {
        var zzzz = MakeAsset("ZZZZ3", "ZZZZ3");
        zzzz.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 10m, 10m, 0m));
        var aaaa = MakeAsset("AAAA3", "AAAA3");
        aaaa.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 10m, 10m, 0m));
        _repository.Brokers = [MakeBrokerWithAssets("XPI", "Default", zzzz, aaaa)];

        var result = CreateService().GetBrokerBreakdown("XPI");

        result.Single().Assets.Select(a => a.AssetName).Should().Equal("AAAA3", "ZZZZ3");
    }

    [Fact]
    public void GetBrokerBreakdown_CarriesEachAssetsSegment()
    {
        var asset = Asset.Create("AAAA11", "ISIN", "BVMF", "AAAA11", CountryCode.BR, "FII", GlobalAssetClass.RealEstate);
        asset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 10m, 10m, 0m));
        asset.SetSegment("Logistics");
        _repository.Brokers = [MakeBrokerWithAssets("XPI", "FII", asset)];

        var result = CreateService().GetBrokerBreakdown("XPI", InvestmentScope.Active);

        result.Single().Assets.Single().Segment.Should().Be("Logistics");
    }

    [Fact]
    public void GetBrokerBreakdown_ActiveScope_AddsUpTheValuedAssets_AndLeavesUnvaluedOnesWithoutMarketValue()
    {
        var priced = MakeBoughtAsset("AAAA");
        priced.SetPrice(TestClock.Today, 15m, isManual: false);
        var alsoPriced = MakeBoughtAsset("BBBB");
        alsoPriced.SetPrice(TestClock.Today, 12m, isManual: false);
        _repository.Brokers = [MakeBrokerWithAssets("XPI", "Default", priced, alsoPriced, MakeBoughtAsset("CCCC"))];

        var portfolio = CreateService().GetBrokerBreakdown("XPI").Single();

        portfolio.Assets.Select(a => a.MarketValue).Should().Equal(150m, 120m, null);
        portfolio.MarketValue.Should().Be(270m);
        portfolio.TotalInvested.Should().Be(300m);
    }

    [Fact]
    public void GetBrokerBreakdown_HistoricScope_HasNoMarketValue_EvenWithASavedPrice()
    {
        var asset = MakeBoughtAsset("AAAA");
        asset.SetPrice(TestClock.Today, 15m, isManual: false);
        _repository.Brokers = [MakeBrokerWithAssets("XPI", "Default", asset)];

        var portfolio = CreateService().GetBrokerBreakdown("XPI", InvestmentScope.Historic).Single();

        portfolio.MarketValue.Should().BeNull();
        portfolio.Assets.Single().MarketValue.Should().BeNull();
    }

    [Fact]
    public void GetBrokerBreakdown_ActiveScope_HasNoPortfolioMarketValue_WhenNoAssetHasOne()
    {
        _repository.Brokers = [MakeBrokerWithAssets("XPI", "Default", MakeBoughtAsset("AAAA"))];

        CreateService().GetBrokerBreakdown("XPI").Single().MarketValue.Should().BeNull();
    }

    [Fact]
    public void GetBrokerBreakdown_CarriesEachPortfoliosArcaBucket()
    {
        var broker = MakeBrokerWithAssets("XPI", "FII", MakeBoughtAsset("AAAA"));
        broker.Portfolios.Single().SetArcaBucket(ArcaBucket.RealEstate);
        _repository.Brokers = [broker];

        CreateService().GetBrokerBreakdown("XPI").Single().ArcaBucket.Should().Be(ArcaBucket.RealEstate);
    }

    private BrokerBreakdownService CreateService() =>
        new(_repository, _tracer, NullLogger<BrokerBreakdownService>.Instance, TestHoldingValuationService.Create());

    private static Asset MakeAsset(string name = "TEST", string ticker = "TEST") =>
        Asset.Create(name, "ISIN", "BVMF", ticker);

    private static Asset MakeBoughtAsset(string name)
    {
        var asset = MakeAsset(name, name);
        asset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 10m, 10m, 0m));
        return asset;
    }

    private static Asset MakeZeroQuantityAsset()
    {
        var asset = Asset.Create("INACTIVE", "ISIN2", "BVMF", "INACT");
        asset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 5m, 10m, 0m));
        asset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Sell, 5m, 10m, 0m));
        return asset;
    }

    private static Broker MakeBrokerWithAssets(string brokerName, string portfolioName, params Asset[] assets)
    {
        var broker = Broker.Create(brokerName, "BRL");
        var portfolio = broker.AddPortfolio(portfolioName);
        foreach (var asset in assets)
        {
            portfolio.AddAsset(asset);
        }
        return broker;
    }
}
