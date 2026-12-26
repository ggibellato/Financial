using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Services;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using Microsoft.Extensions.Time.Testing;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Logging.Abstractions;
using static Financial.TestUtilities.TestBalanceFlows;

namespace Financial.Investment.Application.Tests.Services;

[Trait("Category", "Unit")]
public class HoldingValuationServiceTests
{
    private static readonly DateTimeOffset Today = new(2026, 8, 14, 12, 0, 0, TimeSpan.Zero);

    private static Asset MakeAsset(string name = "AAAA") => Asset.Create(name, "ISIN", "BVMF", name);

    private HoldingValuationService CreateService(ITelemetryTracer? tracer = null, DateTimeOffset? today = null) =>
        new(new XirrCalculationService(TestClock.At(today)), tracer ?? new RecordingTelemetryTracer(), NullLogger<HoldingValuationService>.Instance, new FakeTimeProvider(today ?? Today));

    [Fact]
    public void GetValuation_ActiveWithNoRecordedPrice_ReportsMarketValueUnavailable()
    {
        var asset = MakeAsset();
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        var service = CreateService();

        var result = service.GetValuation(asset, InvestmentScope.Active);

        using var _ = new AssertionScope();
        result.MarketValue.Should().BeNull();
        result.PriceOnlyReturn.Should().BeNull();
        result.TotalReturn.Should().BeNull();
        result.TotalReturnNetOfTax.Should().BeNull();
    }

    [Fact]
    public void GetValuation_ActiveWithRecordedPrice_ReportsMarketValue()
    {
        var asset = MakeAsset();
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        asset.SetPrice(new DateOnly(2026, 8, 14), 8m, isManual: false);
        var service = CreateService();

        var result = service.GetValuation(asset, InvestmentScope.Active);

        result.MarketValue.Should().Be(80m);
    }

    [Fact]
    [Trait("AC", "P69-F01-balance-tracked-holding-option-05")]
    public void GetValuation_PassesTheAssetsMethod()
    {
        var asset = BalanceHolding();
        asset.RecordTransaction(Deposit(new DateTime(2026, 1, 1), 4000m));
        asset.SetPrice(new DateOnly(2026, 8, 14), 5000m, isManual: false);

        var result = CreateService().GetValuation(asset, InvestmentScope.Active);

        result.MarketValue.Should().Be(5000m);
    }

    [Fact]
    [Trait("AC", "P69-F04-balance-holding-valuation-and-performance-04")]
    public void GetValuation_BalanceHolding_XirrFromDepositsWithdrawalsNetOfIrAndValue()
    {
        var asset = BalanceHolding();
        asset.RecordTransaction(Deposit(new DateTime(2025, 8, 14), 10000m));
        asset.RecordTransaction(Withdrawal(new DateTime(2026, 2, 14), 1100m, balanceBefore: 11000m, withheld: 100m));
        asset.SetPrice(new DateOnly(2026, 8, 14), 9900m, isManual: false);

        var result = CreateService().GetValuation(asset, InvestmentScope.Active);

        using var _ = new AssertionScope();
        result.MarketValue.Should().Be(9900m);
        result.PriceOnlyReturn.Should().BeApproximately(0.082862m, 0.000001m);
        result.TotalReturn.Should().Be(result.PriceOnlyReturn);
    }

    [Fact]
    public void GetValuation_PriceOlderThanThePreviousWeekday_IsStaleAgainstTheClocksToday()
    {
        var asset = MakeAsset();
        asset.AddTransaction(Transaction.Create(new DateTime(2026, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        asset.SetPrice(new DateOnly(2026, 8, 10), 8m, isManual: false);
        var service = CreateService();

        var result = service.GetValuation(asset, InvestmentScope.Active);

        using var _ = new AssertionScope();
        result.MarketValue.Should().Be(80m);
        result.MarketStatus.Should().Be(MarketStatus.Stale);
    }

    [Fact]
    public void GetValuation_ActiveWithRecordedPrice_ComputesPriceOnlyAndTotalReturn()
    {
        var asset = MakeAsset();
        asset.AddTransaction(Transaction.Create(new DateTime(2025, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        asset.AddCredit(Credit.Create(new DateTime(2025, 6, 1), Credit.CreditType.Dividend, 5m));
        asset.SetPrice(new DateOnly(2026, 8, 14), 8m, isManual: false);
        var service = CreateService();

        var result = service.GetValuation(asset, InvestmentScope.Active);

        using var _ = new AssertionScope();
        result.PriceOnlyReturn.Should().NotBeNull();
        result.TotalReturn.Should().NotBeNull();
        result.TotalReturn.Should().BeGreaterThan(result.PriceOnlyReturn!.Value, "the total return series also carries the dividend the price-only series does not");
    }

    [Fact]
    public void GetValuation_HoldingWithDividends_CountsThemOnceInTheTotalReturn()
    {
        var asset = MakeAsset("TASA4");
        asset.AddTransaction(Transaction.Create(new DateTime(2023, 8, 30), Transaction.TransactionType.Buy, 100m, 15.33m, 6.15m));
        asset.AddTransaction(Transaction.Create(new DateTime(2023, 12, 1), Transaction.TransactionType.Buy, 100m, 14.36m, 3.691667m));
        asset.AddTransaction(Transaction.Create(new DateTime(2025, 5, 12), Transaction.TransactionType.Buy, 20m, 7.89m, 0m));
        asset.AddCredit(Credit.Create(new DateTime(2024, 7, 17), Credit.CreditType.Dividend, 60.69m));
        asset.AddCredit(Credit.Create(new DateTime(2025, 5, 20), Credit.CreditType.Dividend, 13.51m));
        asset.AddCredit(Credit.Create(new DateTime(2025, 7, 20), Credit.CreditType.Dividend, 13.51m));
        asset.AddCredit(Credit.Create(new DateTime(2025, 9, 23), Credit.CreditType.Dividend, 13.51m));
        asset.AddCredit(Credit.Create(new DateTime(2026, 6, 15), Credit.CreditType.Dividend, 0.68m));
        asset.SetPrice(new DateOnly(2026, 8, 20), 4.91m, isManual: false);
        var service = CreateService(today: new DateTimeOffset(2026, 8, 20, 12, 0, 0, TimeSpan.Zero));

        var result = service.GetValuation(asset, InvestmentScope.Active);

        using var _ = new AssertionScope();
        result.PriceOnlyReturn.Should().BeApproximately(-0.3221m, 0.0005m);
        result.TotalReturn.Should().BeApproximately(-0.3094m, 0.0005m, "adding the dividends to the market value as well would give -28.65%");
    }

    [Fact]
    public void GetValuation_NoWithholdingEver_TotalReturnNetOfTaxEqualsTotalReturn()
    {
        var asset = MakeAsset();
        asset.AddTransaction(Transaction.Create(new DateTime(2025, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        asset.AddCredit(Credit.Create(new DateTime(2025, 6, 1), Credit.CreditType.Dividend, 5m));
        asset.SetPrice(new DateOnly(2026, 8, 14), 8m, isManual: false);
        var service = CreateService();

        var result = service.GetValuation(asset, InvestmentScope.Active);

        result.TotalReturnNetOfTax.Should().NotBeNull();
        result.TotalReturnNetOfTax.Should().Be(result.TotalReturn, "FR-018: gross and net-of-tax must be numerically identical, not merely close, when nothing was ever withheld");
    }

    [Fact]
    public void GetValuation_DividendWithholding_TotalReturnNetOfTaxDiffersFromTotalReturn()
    {
        var asset = MakeAsset();
        asset.AddTransaction(Transaction.Create(new DateTime(2025, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        asset.AddCredit(Credit.Create(new DateTime(2025, 6, 1), Credit.CreditType.Dividend, 100m, withheld: 15m));
        asset.SetPrice(new DateOnly(2026, 8, 14), 8m, isManual: false);
        var service = CreateService();

        var result = service.GetValuation(asset, InvestmentScope.Active);

        result.TotalReturnNetOfTax.Should().NotBeNull();
        result.TotalReturn.Should().NotBeNull();
        result.TotalReturnNetOfTax.Should().BeLessThan(result.TotalReturn!.Value);
    }

    [Fact]
    public void GetValuation_Historic_IgnoresAnyRecordedPriceAndReturnsFromItsOwnFlows()
    {
        var asset = MakeAsset();
        asset.AddTransaction(Transaction.Create(new DateTime(2025, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        asset.AddTransaction(Transaction.Create(new DateTime(2025, 6, 1), Transaction.TransactionType.Sell, 10m, 6m, 0m));
        asset.SetPrice(new DateOnly(2026, 8, 14), 8m, isManual: false);
        var service = CreateService();

        var result = service.GetValuation(asset, InvestmentScope.Historic);

        using var _ = new AssertionScope();
        result.MarketValue.Should().Be(0m);
        result.PriceAsOfDate.Should().BeNull();
        result.UnrealisedGain.Should().BeNull();
        result.TotalReturn.Should().NotBeNull("a closed holding still has a return from its own flows");
    }

    [Fact]
    public void GetValuation_ValidRequest_RecordsSuccessfulSpan()
    {
        var asset = MakeAsset();
        var tracer = new RecordingTelemetryTracer();
        var service = CreateService(tracer);

        service.GetValuation(asset, InvestmentScope.Active);

        var span = tracer.Spans.Should().ContainSingle().Which;
        span.Name.Should().Be("Investment.HoldingValuationService.GetValuation");
        span.Attributes[TelemetryAttributeKeys.BoundedContext].Should().Be("Investment");
        span.Attributes[TelemetryAttributeKeys.EntityType].Should().Be("HoldingValuation");
        span.Attributes[TelemetryAttributeKeys.OperationResult].Should().Be(TelemetryOperationResults.Success);
    }
}
