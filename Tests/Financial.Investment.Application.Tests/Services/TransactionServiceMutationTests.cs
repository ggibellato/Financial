using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Application.Services;
using Financial.Investment.Domain.Exceptions;
using Financial.Shared.Abstractions.Currencies;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using Financial.Investment.Domain.Entities;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Financial.Investment.Application.Tests.Services;

[Trait("Category", "Unit")]
public class TransactionServiceMutationTests
{
    private readonly RecordingTelemetryTracer _tracer = new();
    private readonly RecordingLogger<TransactionService> _logger = new();
    private readonly IExchangeRateProvider _exchangeRateProvider = new StubExchangeRateProvider(0.15m);
    private readonly IReportingCurrencyProvider _reportingCurrencyProvider = new StubReportingCurrencyProvider();

    private readonly StubInvestmentRepository _repository = new()
    {
        Brokers = [Broker.Create("XPI", "BRL")]
    };

    [Fact]
    public async Task AddTransactionAsync_ValidRequest_AddsTransactionAndReturnsAssetDetails()
    {
        var asset = MakeAsset();
        _repository.Asset = asset;

        var result = await CreateService().AddTransactionAsync(new TransactionCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Date = new DateTime(2024, 1, 1),
            Type = "Buy",
            Quantity = 10m,
            UnitPrice = 5m,
            Fees = 0m
        });

        result.Should().NotBeNull();
        asset.Transactions.Should().ContainSingle();
        _repository.WriteCallCount.Should().Be(1);
    }

    [Fact]
    public async Task AddTransactionAsync_CapturesCurrencyAndFxRateSnapshotFromTheBroker()
    {
        var asset = MakeAsset();
        _repository.Asset = asset;

        await CreateService().AddTransactionAsync(new TransactionCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Date = new DateTime(2024, 1, 1),
            Type = "Buy",
            Quantity = 10m,
            UnitPrice = 5m,
            Fees = 0m
        });

        var transaction = asset.Transactions.Should().ContainSingle().Subject;
        transaction.Currency.Should().Be(Currency.BRL, "XPI's broker currency differs from the fixed GBP reporting currency");
        transaction.FxRateSnapshot.Should().NotBeNull();
        transaction.FxRateSnapshot!.ToCurrency.Should().Be(Currency.GBP);
        transaction.FxRateSnapshot.RetrievedAt.Should().Be(TestClock.Default);
    }

    [Fact]
    public async Task AddTransactionAsync_ValidRequest_RecordsSuccessfulSpan()
    {
        _repository.Asset = MakeAsset();
        var tracer = new RecordingTelemetryTracer();
        var service = new TransactionService(_repository, new NavigationService(_repository, TestHoldingValuationService.Create(), _tracer, NullLogger<NavigationService>.Instance), _exchangeRateProvider, _reportingCurrencyProvider, TestClock.At(), tracer, NullLogger<TransactionService>.Instance);

        await service.AddTransactionAsync(new TransactionCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Date = new DateTime(2024, 1, 1),
            Type = "Buy",
            Quantity = 10m,
            UnitPrice = 5m,
            Fees = 0m
        });

        var span = tracer.Spans.Should().ContainSingle().Which;
        span.Name.Should().Be("Investment.TransactionService.AddTransaction");
        span.Attributes[TelemetryAttributeKeys.BoundedContext].Should().Be("Investment");
        span.Attributes[TelemetryAttributeKeys.EntityType].Should().Be("Transaction");
        span.Attributes[TelemetryAttributeKeys.OperationResult].Should().Be(TelemetryOperationResults.Success);
    }

    [Fact]
    public async Task AddTransactionAsync_InvalidTransactionType_ReturnsNull()
    {
        _repository.Asset = MakeAsset();

        var result = await CreateService().AddTransactionAsync(new TransactionCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Type = "NotARealType",
            Quantity = 10m,
            UnitPrice = 5m
        });

        result.Should().BeNull();
        _repository.WriteCallCount.Should().Be(0);
    }

    [Fact]
    public async Task AddTransactionAsync_BlankAssetName_ReturnsNull()
    {
        _repository.Asset = MakeAsset();

        var result = await CreateService().AddTransactionAsync(new TransactionCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "",
            Type = "Buy",
            Quantity = 10m,
            UnitPrice = 5m
        });

        result.Should().BeNull();
    }

    [Fact]
    public async Task AddTransactionAsync_AssetNotFound_ReturnsNull()
    {
        _repository.Asset = null;

        var result = await CreateService().AddTransactionAsync(new TransactionCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "UNKNOWN",
            Type = "Buy",
            Quantity = 10m,
            UnitPrice = 5m
        });

        result.Should().BeNull();
        _tracer.ShouldHaveRejectedSpan("Investment.TransactionService.AddTransaction");
    }

    [Fact]
    public async Task AddTransactionAsync_UnknownBroker_ReturnsNullAndWritesNothing()
    {
        _repository.Asset = MakeAsset();

        var result = await CreateService().AddTransactionAsync(new TransactionCreateDTO
        {
            BrokerName = "NotABroker",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Date = new DateTime(2024, 1, 1),
            Type = "Buy",
            Quantity = 10m,
            UnitPrice = 5m
        });

        result.Should().BeNull();
        _repository.WriteCallCount.Should().Be(0);
        _tracer.ShouldHaveRejectedSpan("Investment.TransactionService.AddTransaction");
    }

    [Fact]
    public async Task UpdateTransactionAsync_EmptyId_ReturnsNull()
    {
        _repository.Asset = MakeAsset();

        var result = await CreateService().UpdateTransactionAsync(new TransactionUpdateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = Guid.Empty,
            Type = "Buy",
            Quantity = 10m,
            UnitPrice = 5m
        });

        result.Should().BeNull();
        _tracer.ShouldHaveRejectedSpan("Investment.TransactionService.UpdateTransaction");
    }

    [Fact]
    public async Task UpdateTransactionAsync_ExistingId_UpdatesAndReturnsAssetDetails()
    {
        var asset = MakeAsset();
        var txId = Guid.NewGuid();
        asset.AddTransaction(Transaction.CreateWithId(txId, new DateTime(2024, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        _repository.Asset = asset;

        var result = await CreateService().UpdateTransactionAsync(new TransactionUpdateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = txId,
            Date = new DateTime(2024, 1, 1),
            Type = "Buy",
            Quantity = 20m,
            UnitPrice = 5m
        });

        result.Should().NotBeNull();
        asset.Quantity.Should().Be(20m);
        _tracer.ShouldHaveSucceededSpan("Investment.TransactionService.UpdateTransaction")
            .Attributes[TelemetryAttributeKeys.EntityId].Should().Be(txId.ToString());
    }

    [Fact]
    public async Task UpdateTransactionAsync_PreservesTheOriginalCurrencyAndFxRateSnapshot_WithoutCallingTheProvider()
    {
        var asset = MakeAsset();
        var txId = Guid.NewGuid();
        var originalSnapshot = FxRateSnapshot.Create(Currency.GBP, 0.146m, FxRateSource.Frankfurter, TestClock.Default);
        asset.AddTransaction(Transaction.CreateWithId(txId, new DateTime(2024, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m, currency: Currency.USD, fxRateSnapshot: originalSnapshot));
        _repository.Asset = asset;
        var provider = new StubExchangeRateProvider(0.99m);
        var service = new TransactionService(_repository, new NavigationService(_repository, TestHoldingValuationService.Create(), _tracer, NullLogger<NavigationService>.Instance), provider, _reportingCurrencyProvider, TestClock.At(), _tracer, NullLogger<TransactionService>.Instance);

        await service.UpdateTransactionAsync(new TransactionUpdateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = txId,
            Date = new DateTime(2024, 1, 1),
            Type = "Buy",
            Quantity = 20m,
            UnitPrice = 5m
        });

        var updated = asset.Transactions.Should().ContainSingle().Subject;
        updated.Currency.Should().Be(Currency.USD);
        updated.FxRateSnapshot.Should().Be(originalSnapshot);
        provider.CallCount.Should().Be(0, "revising a transaction must not recapture its entry-time FX rate");
    }

    [Fact]
    public async Task UpdateTransactionAsync_UnknownId_ReturnsNull()
    {
        _repository.Asset = MakeAsset();

        var result = await CreateService().UpdateTransactionAsync(new TransactionUpdateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = Guid.NewGuid(),
            Type = "Buy",
            Quantity = 10m,
            UnitPrice = 5m
        });

        result.Should().BeNull();
        _tracer.ShouldHaveRejectedSpan("Investment.TransactionService.UpdateTransaction");
        _repository.WriteCallCount.Should().Be(0);
    }

    [Fact]
    public async Task DeleteTransactionAsync_EmptyId_ReturnsNull()
    {
        _repository.Asset = MakeAsset();

        var result = await CreateService().DeleteTransactionAsync(new TransactionDeleteDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = Guid.Empty
        });

        result.Should().BeNull();
        _tracer.ShouldHaveRejectedSpan("Investment.TransactionService.DeleteTransaction");
        ShouldHaveLoggedLast(LogLevel.Warning, "DeleteTransaction rejected");
    }

    [Fact]
    public async Task DeleteTransactionAsync_ExistingId_RemovesAndReturnsAssetDetails()
    {
        var asset = MakeAsset();
        var txId = Guid.NewGuid();
        asset.AddTransaction(Transaction.CreateWithId(txId, new DateTime(2024, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        _repository.Asset = asset;

        var result = await CreateService().DeleteTransactionAsync(new TransactionDeleteDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = txId
        });

        result.Should().NotBeNull();
        asset.Transactions.Should().BeEmpty();
        _tracer.ShouldHaveSucceededSpan("Investment.TransactionService.DeleteTransaction")
            .Attributes[TelemetryAttributeKeys.EntityId].Should().Be(txId.ToString());
        ShouldHaveLoggedLast(LogLevel.Information, "DeleteTransaction completed");
    }

    [Fact]
    public async Task DeleteTransactionAsync_UnknownId_ReturnsNullAndRecordsARejectedSpan()
    {
        _repository.Asset = MakeAsset();

        var result = await CreateService().DeleteTransactionAsync(new TransactionDeleteDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = Guid.NewGuid()
        });

        result.Should().BeNull();
        _tracer.ShouldHaveRejectedSpan("Investment.TransactionService.DeleteTransaction");
    }

    [Fact]
    public async Task DeleteTransactionAsync_UnknownAsset_ReturnsNullAndRecordsARejectedSpan()
    {
        var result = await CreateService().DeleteTransactionAsync(new TransactionDeleteDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "MISSING",
            Id = Guid.NewGuid()
        });

        result.Should().BeNull();
        _tracer.ShouldHaveRejectedSpan("Investment.TransactionService.DeleteTransaction");
        ShouldHaveLoggedLast(LogLevel.Warning, "DeleteTransaction rejected");
    }

    [Fact]
    public async Task AddTransactionAsync_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.Asset = MakeAsset();
        _repository.ThrowOnApplyAndSaveAsync = new InvalidOperationException("simulated failure");

        var act = async () => await CreateService().AddTransactionAsync(new TransactionCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Date = new DateTime(2024, 1, 1),
            Type = "Buy",
            Quantity = 1m,
            UnitPrice = 10m,
            Fees = 0m
        });

        await act.Should().ThrowAsync<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("Investment.TransactionService.AddTransaction");
    }

    [Fact]
    public async Task UpdateTransactionAsync_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.Asset = MakeAsset();
        _repository.ThrowOnApplyAndSaveAsync = new InvalidOperationException("simulated failure");

        var act = async () => await CreateService().UpdateTransactionAsync(new TransactionUpdateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = Guid.NewGuid(),
            Type = "Buy",
            Quantity = 1m,
            UnitPrice = 10m,
            Fees = 0m
        });

        await act.Should().ThrowAsync<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("Investment.TransactionService.UpdateTransaction");
    }

    [Fact]
    public async Task DeleteTransactionAsync_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.Asset = MakeAsset();
        _repository.ThrowOnApplyAndSaveAsync = new InvalidOperationException("simulated failure");

        var act = async () => await CreateService().DeleteTransactionAsync(new TransactionDeleteDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = Guid.NewGuid()
        });

        await act.Should().ThrowAsync<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("Investment.TransactionService.DeleteTransaction");
    }

    [Fact]
    public async Task AddTransactionAsync_SaleExceedsHeldQuantity_ThrowsAndWritesNothing()
    {
        var asset = MakeAsset();
        asset.AddTransaction(Transaction.Create(new DateTime(2024, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        _repository.Asset = asset;

        var act = async () => await CreateService().AddTransactionAsync(new TransactionCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Date = new DateTime(2024, 2, 1),
            Type = "Sell",
            Quantity = 15m,
            UnitPrice = 6m,
            Fees = 0m
        });

        (await act.Should().ThrowAsync<InvestmentRuleViolationException>()).WithMessage("*10*");
        asset.Transactions.Should().ContainSingle();
        _repository.WriteCallCount.Should().Be(0);
    }

    [Fact]
    public async Task UpdateTransactionAsync_EditLeavesALaterSaleShort_ThrowsNamingTheLaterSaleAndWritesNothing()
    {
        var asset = MakeAsset();
        var purchaseId = Guid.NewGuid();
        asset.AddTransaction(Transaction.CreateWithId(purchaseId, new DateTime(2024, 1, 1), Transaction.TransactionType.Buy, 100m, 5m, 0m));
        asset.AddTransaction(Transaction.Create(new DateTime(2024, 6, 1), Transaction.TransactionType.Sell, 80m, 6m, 0m));
        _repository.Asset = asset;

        var act = async () => await CreateService().UpdateTransactionAsync(new TransactionUpdateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = purchaseId,
            Date = new DateTime(2024, 1, 1),
            Type = "Buy",
            Quantity = 50m,
            UnitPrice = 5m,
            Fees = 0m
        });

        (await act.Should().ThrowAsync<InvestmentRuleViolationException>()).WithMessage("*30*");
        asset.Transactions.Should().Contain(t => t.Id == purchaseId && t.Quantity == 100m);
        _repository.WriteCallCount.Should().Be(0);
    }

    [Fact]
    public async Task DeleteTransactionAsync_DeletingThePurchaseThatFundedALaterSale_ThrowsAndWritesNothing()
    {
        var asset = MakeAsset();
        var purchaseId = Guid.NewGuid();
        asset.AddTransaction(Transaction.CreateWithId(purchaseId, new DateTime(2024, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        asset.AddTransaction(Transaction.Create(new DateTime(2024, 2, 1), Transaction.TransactionType.Sell, 10m, 6m, 0m));
        _repository.Asset = asset;

        var act = async () => await CreateService().DeleteTransactionAsync(new TransactionDeleteDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = purchaseId
        });

        await act.Should().ThrowAsync<InvestmentRuleViolationException>();
        asset.Transactions.Should().HaveCount(2);
        _repository.WriteCallCount.Should().Be(0);
    }

    [Theory]
    [InlineData("Fee", 0, 0)]
    [InlineData("CapitalCall", 0, 0)]
    [InlineData("ReturnOfCapital", 0, 0)]
    [InlineData("TransferIn", 5, 10)]
    [InlineData("TransferOut", 5, 10)]
    [InlineData("Redemption", 5, 10)]
    public async Task AddTransactionAsync_EachNewTransactionType_AddsSuccessfully(string type, decimal quantity, decimal unitPrice)
    {
        var asset = MakeAsset();
        if (type is "TransferOut" or "Redemption")
        {
            asset.AddTransaction(Transaction.Create(new DateTime(2023, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        }
        _repository.Asset = asset;

        var result = await CreateService().AddTransactionAsync(new TransactionCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Date = new DateTime(2024, 1, 1),
            Type = type,
            Quantity = quantity,
            UnitPrice = unitPrice,
            Fees = 1m
        });

        result.Should().NotBeNull();
        asset.Transactions.Should().Contain(t => t.Type.ToString() == type);
    }

    [Fact]
    [Trait("AC", "P51-F02-tax-profile-and-classification-01")]
    public async Task AddTransactionAsync_SellingTransaction_ClassifiesItInTheSameCall()
    {
        var asset = MakeAsset();
        asset.AddTransaction(Transaction.Create(new DateTime(2024, 1, 1), Transaction.TransactionType.Buy, 10m, 5m, 0m));
        _repository.Asset = asset;

        await CreateService().AddTransactionAsync(new TransactionCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Date = new DateTime(2024, 6, 1),
            Type = "Sell",
            Quantity = 5m,
            UnitPrice = 6m,
            Fees = 0m
        });

        var classification = asset.TaxClassifications.Should().ContainSingle().Subject;
        classification.SourceType.Should().Be(SourceType.RealisedGain);
        classification.SourceId.Should().Be(asset.RealisedGains.Single().Id);
        classification.EventCategory.Should().Be(EventCategory.CapitalGain);
        classification.Status.Should().Be(TaxClassificationStatus.Active);
    }

    [Fact]
    public async Task AddTransaction_Deposit_UsesLocalTodayForTheFutureRule()
    {
        var asset = TestBalanceFlows.BalanceHolding("AAAA");
        _repository.Asset = asset;

        var act = async () => await CreateService().AddTransactionAsync(BalanceFlowRequest("Deposit", TestClock.LocalToday.AddDays(1), 100m));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(Transaction.FutureDateMessage);
        _tracer.ShouldHaveFailedSpan<ArgumentException>("Investment.TransactionService.AddTransaction");
        asset.Transactions.Should().BeEmpty();
        _repository.WriteCallCount.Should().Be(0);
    }

    [Fact]
    public async Task AddTransaction_DepositToday_StoresTheAmountWithNoUnits()
    {
        var asset = TestBalanceFlows.BalanceHolding("AAAA");
        _repository.Asset = asset;

        await CreateService().AddTransactionAsync(BalanceFlowRequest("Deposit", TestClock.LocalToday, 1000m, fees: 5m));

        var deposit = asset.Transactions.Should().ContainSingle().Subject;
        deposit.Amount.Should().Be(1000m);
        deposit.Fees.Should().Be(5m);
        asset.RemainingInvested.Should().Be(1005m);
    }

    [Fact]
    public async Task UpdateTransaction_Withdrawal_StoresTheNewAmountAndBalanceBefore()
    {
        var asset = TestBalanceFlows.BalanceHolding("AAAA");
        asset.AddTransaction(TestBalanceFlows.Deposit(new DateTime(2024, 1, 1), 1000m));
        var withdrawal = TestBalanceFlows.Withdrawal(new DateTime(2024, 2, 1), 100m, balanceBefore: 1200m);
        asset.AddTransaction(withdrawal);
        _repository.Asset = asset;

        await CreateService().UpdateTransactionAsync(new TransactionUpdateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = withdrawal.Id,
            Date = new DateTime(2024, 2, 1),
            Type = "Withdrawal",
            Amount = 600m,
            BalanceBefore = 1200m
        });

        var updated = asset.Transactions.Single(t => t.Id == withdrawal.Id);
        updated.Amount.Should().Be(600m);
        updated.BalanceBefore.Should().Be(1200m);
        asset.RemainingInvested.Should().Be(500m);
    }

    [Fact]
    [Trait("AC", "P69-F02-deposits-and-withdrawals-14")]
    public async Task AddTransaction_BuyOnBalanceHolding_FailsSpanAndSavesNothing()
    {
        var asset = TestBalanceFlows.BalanceHolding("AAAA");
        _repository.Asset = asset;

        var act = async () => await CreateService().AddTransactionAsync(new TransactionCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Date = new DateTime(2024, 1, 1),
            Type = "Buy",
            Quantity = 1m,
            UnitPrice = 10m
        });

        await act.Should().ThrowAsync<InvestmentRuleViolationException>().WithMessage(Asset.TrackedByBalanceMessage);
        _tracer.ShouldHaveFailedSpan<InvestmentRuleViolationException>("Investment.TransactionService.AddTransaction");
        asset.Transactions.Should().BeEmpty();
        _repository.WriteCallCount.Should().Be(0);
    }

    private static TransactionCreateDTO BalanceFlowRequest(string type, DateTime date, decimal amount, decimal fees = 0m) => new()
    {
        BrokerName = "XPI",
        PortfolioName = "Default",
        AssetName = "AAAA",
        Date = date,
        Type = type,
        Fees = fees,
        Amount = amount
    };

    private void ShouldHaveLoggedLast(LogLevel level, string message)
    {
        var last = _logger.Entries.Last();
        last.Level.Should().Be(level);
        last.Message.Should().Be(message);
    }

    private TransactionService CreateService() => new(_repository, new NavigationService(_repository, TestHoldingValuationService.Create(), _tracer, NullLogger<NavigationService>.Instance), _exchangeRateProvider, _reportingCurrencyProvider, TestClock.At(), _tracer, _logger);

    private static Asset MakeAsset(string name = "AAAA") =>
        Asset.Create(name, "ISIN", "BVMF", name);
}
