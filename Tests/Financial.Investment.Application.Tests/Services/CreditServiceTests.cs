using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Application.Services;
using Financial.Shared.Abstractions.Currencies;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using Financial.Investment.Domain.Entities;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Financial.Investment.Application.Tests.Services;

[Trait("Category", "Unit")]
public class CreditServiceTests
{
    private readonly RecordingTelemetryTracer _tracer = new();
    private readonly IExchangeRateProvider _exchangeRateProvider = new StubExchangeRateProvider(0.15m);
    private readonly IReportingCurrencyProvider _reportingCurrencyProvider = new StubReportingCurrencyProvider();

    private readonly StubInvestmentRepository _repository = new()
    {
        Brokers = [Broker.Create("XPI", "BRL")]
    };

    [Fact]
    public async Task AddCreditAsync_ValidRequest_AddsCreditAndReturnsAssetDetails()
    {
        var asset = MakeAsset();
        _repository.Asset = asset;

        var result = await CreateService().AddCreditAsync(new CreditCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Date = new DateTime(2024, 1, 1),
            Type = "Dividend",
            Value = 10m
        });

        result.Should().NotBeNull();
        asset.Credits.Should().ContainSingle(c => c.Value == 10m);
        _repository.WriteCallCount.Should().Be(1);
        _tracer.ShouldHaveSucceededSpan("Investment.CreditService.AddCredit");
    }

    [Fact]
    public async Task AddCreditAsync_CapturesCurrencyAndFxRateSnapshotFromTheBroker()
    {
        var asset = MakeAsset();
        _repository.Asset = asset;

        await CreateService().AddCreditAsync(new CreditCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Date = new DateTime(2024, 1, 1),
            Type = "Dividend",
            Value = 10m
        });

        var credit = asset.Credits.Should().ContainSingle().Subject;
        credit.Currency.Should().Be(Currency.BRL, "XPI's broker currency differs from the fixed GBP reporting currency");
        credit.FxRateSnapshot.Should().NotBeNull();
        credit.FxRateSnapshot!.ToCurrency.Should().Be(Currency.GBP);
        credit.FxRateSnapshot.RetrievedAt.Should().Be(TestClock.Default);
    }

    [Fact]
    public async Task AddCreditAsync_UnrecognisedScope_ThrowsAndWritesNothing()
    {
        _repository.Asset = MakeAsset();

        var act = () => CreateService().AddCreditAsync(new CreditCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Scope = "archive",
            Date = new DateTime(2024, 1, 1),
            Type = "Dividend",
            Value = 10m
        });

        await act.Should().ThrowAsync<ArgumentException>();
        _repository.WriteCallCount.Should().Be(0);
        _tracer.ShouldHaveFailedSpan<ArgumentException>("Investment.CreditService.AddCredit");
    }

    [Fact]
    public async Task AddCreditAsync_InvalidCreditType_ReturnsNull()
    {
        _repository.Asset = MakeAsset();

        var result = await CreateService().AddCreditAsync(new CreditCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Type = "NotARealType",
            Value = 10m
        });

        result.Should().BeNull();
        _repository.WriteCallCount.Should().Be(0);
    }

    [Fact]
    public async Task AddCreditAsync_BlankBrokerName_ReturnsNull()
    {
        _repository.Asset = MakeAsset();

        var result = await CreateService().AddCreditAsync(new CreditCreateDTO
        {
            BrokerName = "",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Type = "Dividend",
            Value = 10m
        });

        result.Should().BeNull();
        _tracer.ShouldHaveRejectedSpan("Investment.CreditService.AddCredit");
    }

    [Fact]
    public async Task AddCreditAsync_AssetNotFound_ReturnsNull()
    {
        _repository.Asset = null;

        var result = await CreateService().AddCreditAsync(new CreditCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "UNKNOWN",
            Type = "Dividend",
            Value = 10m
        });

        result.Should().BeNull();
        _tracer.ShouldHaveRejectedSpan("Investment.CreditService.AddCredit");
    }

    [Fact]
    public async Task UpdateCreditAsync_EmptyId_ReturnsNull()
    {
        _repository.Asset = MakeAsset();

        var result = await CreateService().UpdateCreditAsync(new CreditUpdateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = Guid.Empty,
            Type = "Dividend",
            Value = 10m
        });

        result.Should().BeNull();
        _tracer.ShouldHaveRejectedSpan("Investment.CreditService.UpdateCredit");
    }

    [Fact]
    public async Task UpdateCreditAsync_ExistingId_UpdatesAndReturnsAssetDetails()
    {
        var asset = MakeAsset();
        var creditId = Guid.NewGuid();
        asset.AddCredit(Credit.CreateWithId(creditId, new DateTime(2024, 1, 1), Credit.CreditType.Dividend, 5m));
        _repository.Asset = asset;

        var result = await CreateService().UpdateCreditAsync(new CreditUpdateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = creditId,
            Date = new DateTime(2024, 1, 1),
            Type = "Dividend",
            Value = 25m
        });

        result.Should().NotBeNull();
        asset.Credits.Should().ContainSingle().Which.Value.Should().Be(25m);
        _tracer.ShouldHaveSucceededSpan("Investment.CreditService.UpdateCredit")
            .Attributes[TelemetryAttributeKeys.EntityId].Should().Be(creditId.ToString());
    }

    [Fact]
    public async Task UpdateCreditAsync_PassesEveryRequestFieldToTheCredit()
    {
        var asset = MakeAsset();
        var creditId = Guid.NewGuid();
        asset.AddCredit(Credit.CreateWithId(creditId, new DateTime(2024, 1, 1), Credit.CreditType.Dividend, 5m));
        _repository.Asset = asset;

        await CreateService().UpdateCreditAsync(new CreditUpdateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = creditId,
            Date = new DateTime(2024, 2, 1),
            Type = "SecuritiesLendingIncome",
            Value = 0.16m,
            Withheld = 0.03m,
            IntermediationFee = 0.04m,
            SharesForDividend = 500m
        });

        var credit = asset.Credits.Should().ContainSingle().Subject;
        credit.Type.Should().Be(Credit.CreditType.SecuritiesLendingIncome);
        credit.Date.Should().Be(new DateTime(2024, 2, 1));
        credit.IntermediationFee.Should().Be(0.04m);
        credit.SharesForDividend.Should().Be(500m);
        credit.NetAmount.Should().Be(0.09m);
    }
    [Fact]
    public async Task UpdateCreditAsync_PreservesTheOriginalCurrencyAndFxRateSnapshot_WithoutCallingTheProvider()
    {
        var asset = MakeAsset();
        var creditId = Guid.NewGuid();
        var originalSnapshot = FxRateSnapshot.Create(Currency.GBP, 0.146m, FxRateSource.Frankfurter, TestClock.Default);
        asset.AddCredit(Credit.CreateWithId(creditId, new DateTime(2024, 1, 1), Credit.CreditType.Dividend, 5m, currency: Currency.USD, fxRateSnapshot: originalSnapshot));
        _repository.Asset = asset;
        var provider = new StubExchangeRateProvider(0.99m);
        var service = new CreditService(_repository, new NavigationService(_repository, TestHoldingValuationService.Create(), _tracer, NullLogger<NavigationService>.Instance), provider, _reportingCurrencyProvider, TestClock.At(), _tracer, NullLogger<CreditService>.Instance);

        await service.UpdateCreditAsync(new CreditUpdateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = creditId,
            Date = new DateTime(2024, 1, 1),
            Type = "Dividend",
            Value = 25m
        });

        var updated = asset.Credits.Should().ContainSingle().Subject;
        updated.Currency.Should().Be(Currency.USD);
        updated.FxRateSnapshot.Should().Be(originalSnapshot);
        provider.CallCount.Should().Be(0, "revising a credit must not recapture its entry-time FX rate");
    }

    [Fact]
    public async Task UpdateCreditAsync_UnknownId_ReturnsNull()
    {
        _repository.Asset = MakeAsset();

        var result = await CreateService().UpdateCreditAsync(new CreditUpdateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = Guid.NewGuid(),
            Type = "Dividend",
            Value = 10m
        });

        result.Should().BeNull();
        _tracer.ShouldHaveRejectedSpan("Investment.CreditService.UpdateCredit");
        _repository.WriteCallCount.Should().Be(0);
    }

    [Fact]
    public async Task DeleteCreditAsync_EmptyId_ReturnsNull()
    {
        _repository.Asset = MakeAsset();

        var result = await CreateService().DeleteCreditAsync(new CreditDeleteDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = Guid.Empty
        });

        result.Should().BeNull();
        _tracer.ShouldHaveRejectedSpan("Investment.CreditService.DeleteCredit");
    }

    [Fact]
    public async Task DeleteCreditAsync_ExistingId_RemovesAndReturnsAssetDetails()
    {
        var asset = MakeAsset();
        var creditId = Guid.NewGuid();
        asset.AddCredit(Credit.CreateWithId(creditId, new DateTime(2024, 1, 1), Credit.CreditType.Dividend, 5m));
        _repository.Asset = asset;

        var result = await CreateService().DeleteCreditAsync(new CreditDeleteDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = creditId
        });

        result.Should().NotBeNull();
        asset.Credits.Should().BeEmpty();
        _tracer.ShouldHaveSucceededSpan("Investment.CreditService.DeleteCredit")
            .Attributes[TelemetryAttributeKeys.EntityId].Should().Be(creditId.ToString());
    }

    [Fact]
    public async Task DeleteCreditAsync_UnknownId_ReturnsNull()
    {
        _repository.Asset = MakeAsset();

        var result = await CreateService().DeleteCreditAsync(new CreditDeleteDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = Guid.NewGuid()
        });

        result.Should().BeNull();
        _tracer.ShouldHaveRejectedSpan("Investment.CreditService.DeleteCredit");
    }

    [Fact]
    public void GetCreditsByBroker_ReturnsCreditsFromAsset()
    {
        var asset = MakeAsset();
        asset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 1m, 10m, 0m));
        asset.AddCredit(Credit.Create(new DateTime(2024, 1, 1), Credit.CreditType.Dividend, 5m));
        _repository.AssetsByBroker = [asset];

        var result = CreateService().GetCreditsByBroker("XPI");

        result.Should().ContainSingle(c => c.Value == 5m);
        _tracer.ShouldHaveSucceededSpan("Investment.CreditService.GetCreditsByBroker");
    }

    [Fact]
    public void GetCreditsByBroker_IncludesCreditsFromFlatAndShortAssetsNewestFirst()
    {
        var flatAsset = MakeAsset("FLAT");
        flatAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 1m, 10m, 0m));
        flatAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Sell, 1m, 10m, 0m));
        flatAsset.AddCredit(Credit.Create(new DateTime(2024, 1, 1), Credit.CreditType.Dividend, 3m));

        var shortAsset = MakeAsset("SHORT");
        shortAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Sell, 1m, 10m, 0m));
        shortAsset.AddCredit(Credit.Create(new DateTime(2024, 1, 2), Credit.CreditType.SecuritiesLendingIncome, 7m));

        _repository.AssetsByBroker = [flatAsset, shortAsset];

        var result = CreateService().GetCreditsByBroker("XPI");

        result.Select(c => c.Value).Should().Equal(7m, 3m);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void GetCreditsByBroker_ReturnsEmptyOnNullOrWhitespaceBrokerName(string? brokerName)
    {
        var result = CreateService().GetCreditsByBroker(brokerName!);

        result.Should().BeEmpty();
        _tracer.ShouldHaveSucceededSpan("Investment.CreditService.GetCreditsByBroker");
    }

    [Fact]
    public void GetCreditsByPortfolio_ReturnsCreditsFromAsset()
    {
        var asset = MakeAsset();
        asset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 1m, 10m, 0m));
        asset.AddCredit(Credit.Create(new DateTime(2024, 1, 1), Credit.CreditType.Dividend, 5m));
        _repository.AssetsByBrokerPortfolio = [asset];

        var result = CreateService().GetCreditsByPortfolio("XPI", "Default");

        result.Should().ContainSingle(c => c.Value == 5m);
        _tracer.ShouldHaveSucceededSpan("Investment.CreditService.GetCreditsByPortfolio");
    }

    [Fact]
    public void GetCreditsByPortfolio_IncludesCreditsFromFlatAndShortAssets_NewestFirst()
    {
        var flatAsset = MakeAsset("FLAT");
        flatAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Buy, 1m, 10m, 0m));
        flatAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Sell, 1m, 10m, 0m));
        flatAsset.AddCredit(Credit.Create(new DateTime(2024, 1, 1), Credit.CreditType.Dividend, 3m));

        var shortAsset = MakeAsset("SHORT");
        shortAsset.AddTransaction(Transaction.Create(TestClock.LocalToday, Transaction.TransactionType.Sell, 1m, 10m, 0m));
        shortAsset.AddCredit(Credit.Create(new DateTime(2024, 1, 2), Credit.CreditType.SecuritiesLendingIncome, 7m));

        _repository.AssetsByBrokerPortfolio = [flatAsset, shortAsset];

        var result = CreateService().GetCreditsByPortfolio("XPI", "Default");

        result.Select(c => c.Value).Should().Equal(7m, 3m);
    }

    [Theory]
    [InlineData(null, "Default")]
    [InlineData("XPI", null)]
    public void GetCreditsByPortfolio_ReturnsEmptyOnNullOrWhitespaceParameters(string? brokerName, string? portfolioName)
    {
        var asset = MakeAsset();
        asset.AddCredit(Credit.Create(new DateTime(2024, 1, 1), Credit.CreditType.Dividend, 5m));
        _repository.AssetsByBrokerPortfolio = [asset];

        var result = CreateService().GetCreditsByPortfolio(brokerName!, portfolioName!);

        result.Should().BeEmpty();
        _tracer.ShouldHaveSucceededSpan("Investment.CreditService.GetCreditsByPortfolio");
    }

    [Fact]
    public async Task AddCreditAsync_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.Asset = MakeAsset();
        _repository.ThrowOnApplyAndSaveAsync = new InvalidOperationException("simulated failure");

        var act = async () => await CreateService().AddCreditAsync(new CreditCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Date = new DateTime(2024, 1, 1),
            Type = "Dividend",
            Value = 10m
        });

        await act.Should().ThrowAsync<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("Investment.CreditService.AddCredit");
    }

    [Fact]
    public async Task UpdateCreditAsync_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.Asset = MakeAsset();
        _repository.ThrowOnApplyAndSaveAsync = new InvalidOperationException("simulated failure");

        var act = async () => await CreateService().UpdateCreditAsync(new CreditUpdateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = Guid.NewGuid(),
            Type = "Dividend",
            Value = 10m
        });

        await act.Should().ThrowAsync<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("Investment.CreditService.UpdateCredit");
    }

    [Fact]
    public async Task DeleteCreditAsync_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.Asset = MakeAsset();
        _repository.ThrowOnApplyAndSaveAsync = new InvalidOperationException("simulated failure");

        var act = async () => await CreateService().DeleteCreditAsync(new CreditDeleteDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = Guid.NewGuid()
        });

        await act.Should().ThrowAsync<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("Investment.CreditService.DeleteCredit");
    }

    [Fact]
    public void GetCreditsByBroker_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnGetAssetsByBroker = new InvalidOperationException("simulated failure");

        Action act = () => CreateService().GetCreditsByBroker("XPI");

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("Investment.CreditService.GetCreditsByBroker");
    }

    [Fact]
    public void GetCreditsByPortfolio_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnGetAssetsByBrokerPortfolio = new InvalidOperationException("simulated failure");

        Action act = () => CreateService().GetCreditsByPortfolio("XPI", "Default");

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("Investment.CreditService.GetCreditsByPortfolio");
    }

    [Fact]
    public async Task AddCreditAsync_PassesEveryRequestFieldToTheCredit()
    {
        var asset = MakeAsset();
        _repository.Asset = asset;

        await CreateService().AddCreditAsync(new CreditCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Date = new DateTime(2024, 1, 1),
            Type = "Coupon",
            Value = 100m,
            Withheld = 15m,
            IntermediationFee = 4m,
            SharesForDividend = 800m
        });

        var credit = asset.Credits.Should().ContainSingle().Subject;
        credit.Type.Should().Be(Credit.CreditType.Coupon);
        credit.Date.Should().Be(new DateTime(2024, 1, 1));
        credit.Withheld.Should().Be(15m);
        credit.IntermediationFee.Should().Be(4m);
        credit.SharesForDividend.Should().Be(800m);
        credit.NetAmount.Should().Be(81m);
    }
    [Fact]
    [Trait("AC", "P51-F02-tax-profile-and-classification-02")]
    public async Task AddCreditAsync_ClassifiesItInTheSameCall()
    {
        var asset = MakeAsset();
        _repository.Asset = asset;

        await CreateService().AddCreditAsync(new CreditCreateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Date = new DateTime(2024, 1, 1),
            Type = "Dividend",
            Value = 10m
        });

        var classification = asset.TaxClassifications.Should().ContainSingle().Subject;
        classification.SourceType.Should().Be(SourceType.Credit);
        classification.EventCategory.Should().Be(EventCategory.Dividend);
        classification.Status.Should().Be(TaxClassificationStatus.Active);
    }

    [Fact]
    public async Task UpdateCreditAsync_ReplacesTheExistingClassification()
    {
        var asset = MakeAsset();
        var creditId = Guid.NewGuid();
        asset.AddCredit(Credit.CreateWithId(creditId, new DateTime(2024, 1, 1), Credit.CreditType.Dividend, 5m));
        var originalClassification = asset.TaxClassifications.Single();
        _repository.Asset = asset;

        await CreateService().UpdateCreditAsync(new CreditUpdateDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = creditId,
            Date = new DateTime(2024, 1, 1),
            Type = "Coupon",
            Value = 25m
        });

        var updated = asset.TaxClassifications.Should().ContainSingle().Subject;
        updated.Id.Should().NotBe(originalClassification.Id);
        updated.EventCategory.Should().Be(EventCategory.Interest);
    }

    [Fact]
    public async Task DeleteCreditAsync_RemovesTheMatchingClassification()
    {
        var asset = MakeAsset();
        var creditId = Guid.NewGuid();
        asset.AddCredit(Credit.CreateWithId(creditId, new DateTime(2024, 1, 1), Credit.CreditType.Dividend, 5m));
        _repository.Asset = asset;

        await CreateService().DeleteCreditAsync(new CreditDeleteDTO
        {
            BrokerName = "XPI",
            PortfolioName = "Default",
            AssetName = "AAAA",
            Id = creditId
        });

        asset.TaxClassifications.Should().BeEmpty();
    }

    [Fact]
    public void GetTitheCreditsBetween_ReturnsCreditsOfIncludedActiveAndHistoricBrokers()
    {
        var active = IncludedGbpBroker("Trading 212", Credit.Create(new DateTime(2027, 1, 10), Credit.CreditType.Dividend, 10m, currency: Currency.GBP));
        var historic = IncludedGbpBroker("Trading 212", Credit.Create(new DateTime(2027, 1, 20), Credit.CreditType.Dividend, 5m, currency: Currency.GBP));
        _repository.Investments = InvestmentsWith(active, historic);

        var result = CreateService().GetTitheCreditsBetween(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31));

        result.Select(credit => credit.NetAmount).Should().Equal(10m, 5m);
        _tracer.ShouldHaveSucceededSpan("Investment.CreditService.GetTitheCreditsBetween");
    }

    [Fact]
    public void GetTitheCreditsBetween_LeavesOutBrokersNotIncluded()
    {
        var included = IncludedGbpBroker("Trading 212", Credit.Create(new DateTime(2027, 1, 10), Credit.CreditType.Dividend, 10m, currency: Currency.GBP));
        var excluded = BrokerWithCredit("FreeTrade", "GBP", Credit.Create(new DateTime(2027, 1, 10), Credit.CreditType.Dividend, 7m, currency: Currency.GBP));
        _repository.Investments = InvestmentsWith([included, excluded], []);

        var result = CreateService().GetTitheCreditsBetween(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31));

        result.Should().ContainSingle().Which.BrokerName.Should().Be("Trading 212");
    }

    [Fact]
    public void GetTitheCreditsBetween_IncludesBothRangeEndsAndLeavesOutDatesOutside()
    {
        var broker = IncludedGbpBroker(
            "Trading 212",
            Credit.Create(new DateTime(2026, 12, 31), Credit.CreditType.Dividend, 1m, currency: Currency.GBP),
            Credit.Create(new DateTime(2027, 1, 1), Credit.CreditType.Dividend, 2m, currency: Currency.GBP),
            Credit.Create(new DateTime(2027, 1, 31), Credit.CreditType.Dividend, 3m, currency: Currency.GBP),
            Credit.Create(new DateTime(2027, 2, 1), Credit.CreditType.Dividend, 4m, currency: Currency.GBP));
        _repository.Investments = InvestmentsWith([broker], []);

        var result = CreateService().GetTitheCreditsBetween(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31));

        result.Select(credit => credit.NetAmount).Should().Equal(2m, 3m);
    }

    [Fact]
    public void GetTitheCreditsBetween_MapsNetAmountCurrencyDateAndBroker()
    {
        var credit = Credit.Create(new DateTime(2027, 1, 10), Credit.CreditType.Dividend, 18.24m, withheld: 3.22m, currency: Currency.GBP, intermediationFee: 0.02m);
        _repository.Investments = InvestmentsWith([IncludedGbpBroker("Trading 212", credit)], []);

        var result = CreateService().GetTitheCreditsBetween(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31));

        result.Should().ContainSingle().Which.Should().BeEquivalentTo(new PeriodCreditDTO
        {
            Id = credit.Id,
            Date = new DateOnly(2027, 1, 10),
            NetAmount = 15m,
            Currency = Currency.GBP,
            BrokerName = "Trading 212"
        });
    }

    [Fact]
    public void GetTitheCreditsBetween_WithNoCredits_ReturnsEmpty()
    {
        _repository.Investments = InvestmentsWith([IncludedGbpBroker("Trading 212")], []);

        CreateService().GetTitheCreditsBetween(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31)).Should().BeEmpty();
    }

    [Fact]
    public void GetTitheCreditsBetween_WhenTheRepositoryThrows_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnGetInvestments = new InvalidOperationException("boom");

        Action act = () => CreateService().GetTitheCreditsBetween(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 31));

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("Investment.CreditService.GetTitheCreditsBetween");
    }

    private static Broker IncludedGbpBroker(string name, params Credit[] credits)
    {
        var broker = BrokerWithCredit(name, "GBP", credits);
        broker.SetIncludeInTithe(true);
        return broker;
    }

    private static Broker BrokerWithCredit(string name, string currency, params Credit[] credits)
    {
        var broker = Broker.Create(name, currency);
        var asset = MakeAsset();
        foreach (var credit in credits)
        {
            asset.AddCredit(credit);
        }

        broker.AddPortfolio("Default").AddAsset(asset);
        return broker;
    }

    private static Investments InvestmentsWith(Broker active, Broker historic) => InvestmentsWith([active], [historic]);

    private static Investments InvestmentsWith(Broker[] active, Broker[] historic)
    {
        var investments = Investments.Create();
        foreach (var broker in active)
        {
            investments.AddActiveBroker(broker);
        }

        foreach (var broker in historic)
        {
            investments.AddHistoricBroker(broker);
        }

        return investments;
    }

    private CreditService CreateService() => new(_repository, new NavigationService(_repository, TestHoldingValuationService.Create(), _tracer, NullLogger<NavigationService>.Instance), _exchangeRateProvider, _reportingCurrencyProvider, TestClock.At(), _tracer, NullLogger<CreditService>.Instance);

    private static Asset MakeAsset(string name = "AAAA") =>
        Asset.Create(name, "ISIN", "BVMF", name);
}
