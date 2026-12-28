using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Services;
using Financial.Investment.Domain.Entities;
using Financial.Shared.Abstractions.Currencies;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using static Financial.TestUtilities.TestBalanceFlows;

namespace Financial.Investment.Application.Tests.Services;

[Trait("Category", "Unit")]
public class BrokerHoldingsQueryServiceTests
{
    private static readonly DateOnly RecordDate = new(2027, 1, 1);

    private readonly StubInvestmentRepository _repository;
    private readonly RecordingTelemetryTracer _tracer;
    private readonly RecordingLogger<BrokerHoldingsQueryService> _logger;
    private readonly BrokerHoldingsQueryService _sut;
    private readonly Broker _xpi;

    public BrokerHoldingsQueryServiceTests()
    {
        _xpi = Broker.Create("XPI", "BRL");
        _repository = new StubInvestmentRepository { Investments = Investments.Create() };
        _repository.Investments.AddActiveBroker(_xpi);
        _tracer = new RecordingTelemetryTracer();
        _logger = new RecordingLogger<BrokerHoldingsQueryService>();
        _sut = new BrokerHoldingsQueryService(_repository, _tracer, _logger);
    }

    [Fact]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-01")]
    public void GetBrokers_JoinsActiveAndHistoricPortfoliosByName()
    {
        _xpi.AddPortfolio("FII");
        _xpi.AddPortfolio("Acoes");
        var historic = AddHistoricXpi();
        historic.AddPortfolio("Fundo");
        historic.AddPortfolio("FII");

        var result = _sut.GetBrokers();

        result.Should().BeEquivalentTo(
            [new BrokerPortfolioNamesDTO("XPI", Currency.BRL, [new("FII", false), new("Acoes", false), new("Fundo", true)])],
            options => options.WithStrictOrdering());
        _tracer.ShouldHaveSucceededSpan("Investment.BrokerHoldingsQueryService.GetBrokers");
    }

    [Fact]
    public void GetBrokers_SameNameInTwoCurrencies_AreListedApart()
    {
        AddHistoricXpi(currency: "GBP");

        _sut.GetBrokers().Select(broker => broker.Currency).Should().Equal(Currency.BRL, Currency.GBP);
    }

    [Fact]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-02")]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-09")]
    public void GetHoldingsOn_SumsUnitsAndBalancesAsHeldAndPricedOnTheDate()
    {
        var portfolio = _xpi.AddPortfolio("Mixed");
        var share = AddShare(portfolio, "KLBN4", units: 10m, boughtOn: new DateTime(2026, 9, 1));
        share.AddTransaction(Transaction.Create(new DateTime(2027, 1, 2), Transaction.TransactionType.Buy, 90m, 5m, 0m));
        share.SetPrice(new DateOnly(2026, 12, 1), 4m, isManual: false);
        share.SetPrice(new DateOnly(2026, 12, 24), 5m, isManual: false);
        share.SetPrice(new DateOnly(2027, 1, 2), 50m, isManual: false);
        var pension = BalanceHolding("Pension");
        pension.RecordTransaction(Deposit(new DateTime(2026, 10, 1), 1000m));
        pension.SetPrice(new DateOnly(2026, 12, 17), 1100m, isManual: true);
        pension.RecordTransaction(Deposit(new DateTime(2026, 12, 20), 200m));
        portfolio.AddAsset(pension);

        var result = HoldingsOn(RecordDate, "Mixed");

        using (new AssertionScope())
        {
            result.Should().BeEquivalentTo(new BrokerHoldingsOnDateDTO(1350m, new DateOnly(2026, 12, 17), [], 1, 1));
            _repository.WriteCallCount.Should().Be(0);
            _tracer.ShouldHaveSucceededSpan("Investment.BrokerHoldingsQueryService.GetHoldingsOn");
        }
    }

    [Fact]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-02")]
    public void GetHoldingsOn_BalanceAssetFullyWithdrawn_CountsForNothing()
    {
        var portfolio = _xpi.AddPortfolio("Previdencia");
        var pension = BalanceHolding("Pension");
        pension.RecordTransaction(Deposit(new DateTime(2026, 10, 1), 1000m));
        pension.SetPrice(new DateOnly(2026, 11, 1), 1100m, isManual: true);
        pension.RecordTransaction(Withdrawal(new DateTime(2026, 11, 5), 1050m, balanceBefore: 1050m));
        portfolio.AddAsset(pension);

        HoldingsOn(RecordDate, "Previdencia").Should().BeEquivalentTo(new BrokerHoldingsOnDateDTO(null, null, [], 0, 0));
    }

    [Fact]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-07")]
    public void GetHoldingsOn_CountsOnlyChosenPortfoliosAndSaysHowManyHeldSomething()
    {
        AddPricedShare(_xpi.AddPortfolio("FII"), "BRCO11", 100m);
        AddPricedShare(_xpi.AddPortfolio("Inco"), "Inco", 7m);
        _xpi.AddPortfolio("Empty");

        var result = HoldingsOn(RecordDate, "FII", "Empty");

        result.Should().BeEquivalentTo(new { Value = 100m, ChosenPortfoliosHeld = 1, PortfoliosHeld = 2 });
    }

    [Fact]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-01")]
    public void GetHoldingsOn_AddsTheHistoricPortfolioOfTheSameName()
    {
        AddPricedShare(_xpi.AddPortfolio("Renda Fixa"), "Active bond", 100m);
        var closed = AddPricedShare(AddHistoricXpi().AddPortfolio("Renda Fixa"), "Sold bond", 30m);
        closed.AddTransaction(Transaction.Create(new DateTime(2027, 1, 5), Transaction.TransactionType.Sell, 1m, 30m, 0m));

        using (new AssertionScope())
        {
            HoldingsOn(RecordDate, "Renda Fixa").Should().BeEquivalentTo(new { Value = 130m, ChosenPortfoliosHeld = 1, PortfoliosHeld = 1 });
            HoldingsOn(new DateOnly(2027, 1, 5), "Renda Fixa").Value.Should().Be(100m);
        }
    }

    [Fact]
    public void GetHoldingsOn_LeavesOutRecordsInAnotherCurrency()
    {
        AddPricedShare(_xpi.AddPortfolio("FII"), "BRCO11", 100m);
        AddPricedShare(AddHistoricXpi(currency: "GBP").AddPortfolio("FII"), "In pounds", 30m);

        HoldingsOn(RecordDate, "FII").Value.Should().Be(100m);
    }

    [Fact]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-03")]
    public void GetHoldingsOn_NamesTheAssetsWithoutAPriceInTheCurrencyByTheDate()
    {
        var portfolio = _xpi.AddPortfolio("Acoes");
        AddPricedShare(portfolio, "KLBN4", 4m);
        AddShare(portfolio, "Never priced", 1m, new DateTime(2026, 9, 1));
        AddShare(portfolio, "Priced later", 1m, new DateTime(2026, 9, 1)).SetPrice(RecordDate.AddDays(1), 9m, isManual: false);
        AddShare(portfolio, "In pounds", 1m, new DateTime(2026, 9, 1))
            .SetPrice(new DateOnly(2026, 12, 24), 9m, PriceSource.Manual, "GBP", null, TestClock.Default, RecordDate);
        AddShare(portfolio, "In reais", 1m, new DateTime(2026, 9, 1))
            .SetPrice(new DateOnly(2026, 12, 24), 9m, PriceSource.Manual, "BRL", null, TestClock.Default, RecordDate);

        var result = HoldingsOn(RecordDate, "Acoes");

        using (new AssertionScope())
        {
            result.Value.Should().BeNull();
            result.AssetsWithoutPrice.Should().Equal("Never priced", "Priced later", "In pounds");
        }
    }

    [Fact]
    public void Queries_WhenTheReadFails_RecordTheFailedSpan()
    {
        _repository.ThrowOnGetInvestments = new InvalidOperationException("Simulated read failure.");

        var brokers = () => _sut.GetBrokers();
        var holdings = () => HoldingsOn(RecordDate, "FII");

        brokers.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("Investment.BrokerHoldingsQueryService.GetBrokers");
        holdings.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("Investment.BrokerHoldingsQueryService.GetHoldingsOn");
    }

    private BrokerHoldingsOnDateDTO HoldingsOn(DateOnly date, params string[] portfolios) =>
        _sut.GetHoldingsOn("XPI", Currency.BRL, portfolios, date);

    private Broker AddHistoricXpi(string currency = "BRL")
    {
        var historic = Broker.Create("XPI", currency);
        _repository.Investments!.AddHistoricBroker(historic);
        return historic;
    }

    private static Asset AddPricedShare(Portfolio portfolio, string name, decimal price)
    {
        var asset = AddShare(portfolio, name, 1m, new DateTime(2026, 9, 1));
        asset.SetPrice(new DateOnly(2026, 12, 24), price, isManual: false);
        return asset;
    }

    private static Asset AddShare(Portfolio portfolio, string name, decimal units, DateTime boughtOn)
    {
        var asset = Asset.Create(name, "ISIN", "BVMF", name);
        asset.AddTransaction(Transaction.Create(boughtOn, Transaction.TransactionType.Buy, units, 3m, 0m));
        portfolio.AddAsset(asset);
        return asset;
    }
}
