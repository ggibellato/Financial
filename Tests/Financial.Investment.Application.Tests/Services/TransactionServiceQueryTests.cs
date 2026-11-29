using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Application.Services;
using Financial.Shared.Abstractions.Currencies;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Exceptions;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Financial.Investment.Application.Tests.Services;

[Trait("Category", "Unit")]
public class TransactionServiceQueryTests
{
    private readonly RecordingTelemetryTracer _tracer = new();
    private readonly IExchangeRateProvider _exchangeRateProvider = new StubExchangeRateProvider(0.15m);
    private readonly IReportingCurrencyProvider _reportingCurrencyProvider = new StubReportingCurrencyProvider();

    private readonly StubInvestmentRepository _repository = new();

    [Fact]
    public void GetTransactionsByBroker_ReturnsAllTransactionsAcrossAssets()
    {
        var asset1 = MakeAsset("AAAA");
        asset1.AddTransaction(Transaction.Create(new DateTime(2026, 1, 5), Transaction.TransactionType.Buy, 10m, 10m, 0m));
        var asset2 = MakeAsset("BBBB");
        asset2.AddTransaction(Transaction.Create(new DateTime(2026, 1, 6), Transaction.TransactionType.Sell, 5m, 20m, 0m));
        _repository.AssetsByBroker = [asset1, asset2];

        var result = CreateService().GetTransactionsByBroker("XPI");

        result.Should().HaveCount(2);
        result.Should().Contain(t => t.AssetName == "AAAA" && t.Type == "Buy" && t.NetCash == -100m);
        result.Should().Contain(t => t.AssetName == "BBBB" && t.Type == "Sell" && t.NetCash == 100m);
        _tracer.ShouldHaveSucceededSpan("Investment.TransactionService.GetTransactionsByBroker");
    }

    [Fact]
    public void GetTransactionsByBroker_FeeTransaction_ReportsNegativeNetCash()
    {
        var asset = MakeAsset("AAAA");
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 1, 5), Transaction.TransactionType.Fee, 0m, 0m, fees: 10m));
        _repository.AssetsByBroker = [asset];

        var result = CreateService().GetTransactionsByBroker("XPI");

        result.Should().ContainSingle(t => t.Type == "Fee" && t.NetCash == -10m);
    }

    [Fact]
    public void GetTransactionsByBroker_IncludesInactiveAssets()
    {
        var activeAsset = MakeAsset("AAAA");
        activeAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 10m, 10m, 0m));

        var inactiveAsset = MakeAsset("BBBB");
        inactiveAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 5m, 10m, 0m));
        inactiveAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Sell, 5m, 10m, 0m));
        _repository.AssetsByBroker = [activeAsset, inactiveAsset];

        var result = CreateService().GetTransactionsByBroker("XPI");

        result.Should().HaveCount(3);
        result.Should().Contain(t => t.AssetName == "BBBB");
    }

    [Fact]
    public void GetTransactionsByBroker_SortsByDateAscending()
    {
        var asset = MakeAsset("AAAA");
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 3, 1), Transaction.TransactionType.Buy, 1m, 10m, 0m));
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 1, 1), Transaction.TransactionType.Buy, 1m, 10m, 0m));
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 2, 1), Transaction.TransactionType.Buy, 1m, 10m, 0m));
        _repository.AssetsByBroker = [asset];

        var result = CreateService().GetTransactionsByBroker("XPI");

        result.Select(t => t.Date).Should().BeInAscendingOrder();
        result[0].Date.Should().Be(new DateTime(2026, 1, 1));
        result[2].Date.Should().Be(new DateTime(2026, 3, 1));
    }

    [Fact]
    public void GetTransactionsByBroker_SortsByAssetNameOnDateTie()
    {
        var sameDate = new DateTime(2026, 1, 5);
        var assetZ = MakeAsset("ZZZZ3");
        assetZ.AddTransaction(Transaction.Create(sameDate, Transaction.TransactionType.Buy, 1m, 10m, 0m));
        var assetA = MakeAsset("AAAA3");
        assetA.AddTransaction(Transaction.Create(sameDate, Transaction.TransactionType.Buy, 1m, 10m, 0m));
        _repository.AssetsByBroker = [assetZ, assetA];

        var result = CreateService().GetTransactionsByBroker("XPI");

        result[0].AssetName.Should().Be("AAAA3");
        result[1].AssetName.Should().Be("ZZZZ3");
    }

    [Fact]
    public void GetTransactionsByBroker_ReturnsEmptyForBrokerWithNoAssets()
    {
        var result = CreateService().GetTransactionsByBroker("UNKNOWN");

        result.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void GetTransactionsByBroker_ReturnsEmptyOnNullOrWhitespaceBrokerName(string? brokerName)
    {
        var asset = MakeAsset("AAAA");
        asset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 1m, 10m, 0m));
        _repository.AssetsByBroker = [asset];

        var result = CreateService().GetTransactionsByBroker(brokerName!);

        result.Should().BeEmpty();
        _tracer.ShouldHaveSucceededSpan("Investment.TransactionService.GetTransactionsByBroker");
    }

    [Fact]
    public void GetTransactionsByPortfolio_ReturnsThatPortfoliosTransactions()
    {
        var asset = MakeAsset("AAAA");
        asset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 10m, 10m, 0m));
        _repository.AssetsByBrokerPortfolio = [asset];
        _repository.AssetsByBroker = [MakeAsset("SHOULD_NOT_APPEAR")];

        var result = CreateService().GetTransactionsByPortfolio("XPI", "Default");

        result.Should().ContainSingle(t => t.AssetName == "AAAA");
        _tracer.ShouldHaveSucceededSpan("Investment.TransactionService.GetTransactionsByPortfolio");
    }

    [Fact]
    public void GetTransactionsByPortfolio_ReturnsEmptyForUnknownPortfolio()
    {
        var result = CreateService().GetTransactionsByPortfolio("XPI", "UNKNOWN");

        result.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null, "Default")]
    [InlineData("", "Default")]
    [InlineData("   ", "Default")]
    [InlineData("XPI", null)]
    [InlineData("XPI", "")]
    [InlineData("XPI", "   ")]
    public void GetTransactionsByPortfolio_ReturnsEmptyOnNullOrWhitespaceParameters(string? brokerName, string? portfolioName)
    {
        var asset = MakeAsset("AAAA");
        asset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 1m, 10m, 0m));
        _repository.AssetsByBrokerPortfolio = [asset];

        var result = CreateService().GetTransactionsByPortfolio(brokerName!, portfolioName!);

        result.Should().BeEmpty();
        _tracer.ShouldHaveSucceededSpan("Investment.TransactionService.GetTransactionsByPortfolio");
    }

    [Fact]
    public void GetTransactionsByBroker_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnGetAssetsByBroker = new InvalidOperationException("simulated failure");

        Action act = () => CreateService().GetTransactionsByBroker("XPI");

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("Investment.TransactionService.GetTransactionsByBroker");
    }

    [Fact]
    public void GetTransactionsByPortfolio_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnGetAssetsByBrokerPortfolio = new InvalidOperationException("simulated failure");

        Action act = () => CreateService().GetTransactionsByPortfolio("XPI", "Default");

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("Investment.TransactionService.GetTransactionsByPortfolio");
    }

    [Fact]
    public void GetTransactionTypeEffects_ListsEveryTypeOnceWithItsQuantityAndCashEffect()
    {
        var result = CreateService().GetTransactionTypeEffects();

        result.Select(effect => effect.Type).Should().BeEquivalentTo(Enum.GetNames<Transaction.TransactionType>());
        var buy = result.Single(effect => effect.Type == "Buy");
        buy.QuantityEffect.Should().Be("Increase");
        buy.CashEffect.Should().Be("Out");
    }

    [Fact]
    public void PreviewWithdrawal_BalanceHolding_MapsThePreviewAndSucceedsTheSpan()
    {
        var asset = TestBalanceFlows.BalanceHolding();
        asset.RecordTransaction(TestBalanceFlows.Deposit(new DateTime(2026, 9, 1), 10000m));
        asset.SetPrice(new DateOnly(2026, 9, 15), 12000m, PriceSource.ProviderValuation, "BRL", null, TestClock.Default, TestClock.Today);
        _repository.Asset = asset;

        var result = CreateService().PreviewWithdrawal(PreviewRequest("XPI"));

        result.Should().BeEquivalentTo(new WithdrawalPreviewDTO
        {
            BalanceOnDate = 12000m,
            BalanceEntryDate = new DateOnly(2026, 9, 15),
            CostRemoved = 2500m,
            RealisedGain = 500m,
            RealisedGainNet = 425m
        });
        _tracer.ShouldHaveSucceededSpan("Investment.TransactionService.PreviewWithdrawal");
    }

    [Theory]
    [InlineData("")]
    [InlineData("XPI")]
    public void PreviewWithdrawal_MissingContextOrUnknownHolding_ReturnsNull(string brokerName)
    {
        _repository.Asset = null;

        var result = CreateService().PreviewWithdrawal(PreviewRequest(brokerName));

        result.Should().BeNull();
        _tracer.ShouldHaveSucceededSpan("Investment.TransactionService.PreviewWithdrawal");
    }

    [Fact]
    public void PreviewWithdrawal_QuantityHolding_FailsTheSpanAndRethrows()
    {
        _repository.Asset = MakeAsset("AAAA");

        Action act = () => CreateService().PreviewWithdrawal(PreviewRequest("XPI"));

        act.Should().Throw<InvestmentRuleViolationException>();
        _tracer.ShouldHaveFailedSpan<InvestmentRuleViolationException>("Investment.TransactionService.PreviewWithdrawal");
    }

    private static WithdrawalPreviewRequestDTO PreviewRequest(string brokerName) => new()
    {
        BrokerName = brokerName,
        PortfolioName = "Default",
        AssetName = "Grão ARCA",
        Date = new DateTime(2026, 9, 20),
        Amount = 3000m,
        Withheld = 75m,
        BalanceBefore = 12000m
    };

    private TransactionService CreateService() => new(_repository, new NavigationService(_repository, TestHoldingValuationService.Create(), _tracer, NullLogger<NavigationService>.Instance), _exchangeRateProvider, _reportingCurrencyProvider, TestClock.At(), _tracer, NullLogger<TransactionService>.Instance);

    private static Asset MakeAsset(string name = "TEST") =>
        Asset.Create(name, "ISIN", "BVMF", name);
}
