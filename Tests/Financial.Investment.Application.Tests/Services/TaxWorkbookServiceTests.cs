using Financial.Investment.Application.Services;
using Financial.Investment.Domain.Entities;
using Financial.Shared.Abstractions.Currencies;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Investment.Application.Tests.Services;

[Trait("Category", "Unit")]
public class TaxWorkbookServiceTests
{
    private readonly StubInvestmentRepository _repository = new() { Investments = Investments.Create() };
    private readonly RecordingTelemetryTracer _tracer = new();
    private readonly RecordingLogger<TaxWorkbookService> _logger = new();

    [Fact]
    public void GetWorkbook_ExcludesEntriesForADifferentJurisdiction()
    {
        var asset = SeedAsset();
        asset.AddCredit(Credit.Create(new DateTime(2026, 6, 1), Credit.CreditType.Dividend, 100m, 0m, Currency.BRL), _repository.Investments);
        asset.AddCredit(Credit.Create(new DateTime(2026, 6, 1), Credit.CreditType.Dividend, 50m, 0m, Currency.GBP), _repository.Investments);

        var result = CreateService().GetWorkbook("BR", "2026");

        result.Entries.Should().ContainSingle().Which.GrossAmount.Should().Be(100m);
    }

    [Fact]
    public void GetWorkbook_ExcludesEntriesForADifferentTaxYear()
    {
        var asset = SeedAsset();
        asset.AddCredit(Credit.Create(new DateTime(2026, 6, 1), Credit.CreditType.Dividend, 100m, 0m, Currency.BRL), _repository.Investments);
        asset.AddCredit(Credit.Create(new DateTime(2025, 6, 1), Credit.CreditType.Dividend, 50m, 0m, Currency.BRL), _repository.Investments);

        var result = CreateService().GetWorkbook("BR", "2026");

        result.Entries.Should().ContainSingle().Which.GrossAmount.Should().Be(100m);
    }

    [Fact]
    public void GetWorkbook_ExcludesASupersededSaleClassification()
    {
        var asset = SeedAsset();
        asset.AddTransaction(Transaction.Create(new DateTime(2021, 1, 1), Transaction.TransactionType.Buy, 10m, 50m, 0m));
        var sell = Transaction.Create(new DateTime(2026, 6, 1), Transaction.TransactionType.Sell, 5m, 100m, 0m);
        asset.RecordTransaction(sell, investments: _repository.Investments);
        var taxYear = asset.RealisedGains.Single().TaxYear;

        asset.RetractTransaction(sell.Id, investments: _repository.Investments);

        var result = CreateService().GetWorkbook("BR", taxYear);

        result.Entries.Should().BeEmpty();
    }

    [Fact]
    public void GetWorkbook_GroupsAndTotalsByEventCategory()
    {
        var asset = SeedAsset();
        asset.AddCredit(Credit.Create(new DateTime(2026, 1, 1), Credit.CreditType.Dividend, 100m, 10m, Currency.BRL), _repository.Investments);
        asset.AddCredit(Credit.Create(new DateTime(2026, 2, 1), Credit.CreditType.Dividend, 50m, 5m, Currency.BRL), _repository.Investments);
        asset.AddTransaction(Transaction.Create(new DateTime(2021, 1, 1), Transaction.TransactionType.Buy, 10m, 60m, 0m));
        asset.RecordTransaction(Transaction.Create(new DateTime(2026, 3, 1), Transaction.TransactionType.Sell, 10m, 100m, 0m), investments: _repository.Investments);

        var result = CreateService().GetWorkbook("BR", "2026");

        using (new AssertionScope())
        {
            result.CategoryTotals.Should().HaveCount(2);
            var dividendTotal = result.CategoryTotals.Should().ContainSingle(t => t.EventCategory == EventCategory.Dividend).Subject;
            dividendTotal.TotalGrossAmount.Should().Be(150m);
            dividendTotal.TotalWithheldAmount.Should().Be(15m);
            dividendTotal.TotalNetAmount.Should().Be(135m);
            dividendTotal.TotalProceeds.Should().BeNull();

            var capitalGainTotal = result.CategoryTotals.Should().ContainSingle(t => t.EventCategory == EventCategory.CapitalGain).Subject;
            capitalGainTotal.TotalProceeds.Should().Be(1000m);
            capitalGainTotal.TotalCostBasis.Should().Be(600m);
            capitalGainTotal.TotalGainLoss.Should().Be(400m);
        }
    }

    [Fact]
    public void GetWorkbook_AggregateStatus_IncompleteWhenNoRuleAppliesToAnyEntry()
    {
        var asset = SeedAsset();
        asset.AddCredit(Credit.Create(new DateTime(2026, 1, 1), Credit.CreditType.Dividend, 100m, 0m, Currency.BRL), _repository.Investments);
        asset.AddCredit(Credit.Create(new DateTime(2026, 2, 1), Credit.CreditType.Coupon, 50m, 0m, Currency.BRL), _repository.Investments);

        var result = CreateService().GetWorkbook("BR", "2026");

        result.CalculationStatus.Should().Be(CalculationStatus.Incomplete);
    }

    [Fact]
    public void GetWorkbook_AggregateStatus_IsIncompleteWhenOnlySomeEntriesHaveAnApplicableRule()
    {
        var asset = SeedAsset();
        _repository.Investments!.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "BR dividend rule", "desc", new DateOnly(2026, 1, 1), null);
        asset.AddCredit(Credit.Create(new DateTime(2026, 1, 1), Credit.CreditType.Dividend, 100m, 0m, Currency.BRL), _repository.Investments);
        asset.AddCredit(Credit.Create(new DateTime(2026, 2, 1), Credit.CreditType.Coupon, 50m, 0m, Currency.BRL), _repository.Investments);

        var result = CreateService().GetWorkbook("BR", "2026");

        result.CalculationStatus.Should().Be(CalculationStatus.Incomplete);
    }

    [Fact]
    public void GetWorkbook_AggregateStatus_FinalWhenARuleAppliesToEveryEntry()
    {
        var asset = SeedAsset();
        _repository.Investments!.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "BR dividend rule", "desc", new DateOnly(2026, 1, 1), null);
        asset.AddCredit(Credit.Create(new DateTime(2026, 1, 1), Credit.CreditType.Dividend, 100m, 0m, Currency.BRL), _repository.Investments);
        asset.AddCredit(Credit.Create(new DateTime(2026, 2, 1), Credit.CreditType.Dividend, 50m, 0m, Currency.BRL), _repository.Investments);

        var result = CreateService().GetWorkbook("BR", "2026");

        result.CalculationStatus.Should().Be(CalculationStatus.Final);
    }

    [Fact]
    public void GetWorkbook_NoMatchingClassifications_ReturnsEmptyEntriesAndNullStatus()
    {
        SeedAsset();

        var result = CreateService().GetWorkbook("BR", "2099");

        using (new AssertionScope())
        {
            result.Entries.Should().BeEmpty();
            result.CategoryTotals.Should().BeEmpty();
            result.Assets.Should().BeEmpty();
            result.CalculationStatus.Should().BeNull();
        }
    }

    [Fact]
    public void GetWorkbook_SaleSourcedEntry_ResolvesDateAndEvidenceReferenceFromTheRealisedGain()
    {
        var asset = SeedAsset();
        asset.AddTransaction(Transaction.Create(new DateTime(2021, 1, 1), Transaction.TransactionType.Buy, 10m, 100m, 0m));
        asset.RecordTransaction(Transaction.Create(new DateTime(2026, 6, 1), Transaction.TransactionType.Sell, 5m, 110m, 0m), investments: _repository.Investments);
        var realisedGain = asset.RealisedGains.Single();

        var result = CreateService().GetWorkbook("BR", realisedGain.TaxYear);

        var entry = result.Entries.Should().ContainSingle().Subject;
        entry.Date.Should().Be(realisedGain.Date);
        entry.EvidenceReference.Should().Be(realisedGain.Id);
    }

    [Fact]
    public void GetWorkbook_CreditSourcedEntry_ResolvesDateAndEvidenceReferenceFromTheCredit()
    {
        var asset = SeedAsset();
        var credit = Credit.Create(new DateTime(2026, 6, 1), Credit.CreditType.Dividend, 100m, 0m, Currency.BRL);
        asset.AddCredit(credit, _repository.Investments);

        var result = CreateService().GetWorkbook("BR", "2026");

        var entry = result.Entries.Should().ContainSingle().Subject;
        entry.Date.Should().Be(credit.Date);
        entry.EvidenceReference.Should().Be(credit.Id);
    }

    [Fact]
    public void GetWorkbook_FinalEntry_ResolvesTheApplicableTaxRuleLabel()
    {
        var asset = SeedAsset();
        _repository.Investments!.CreateTaxRule(
            Jurisdiction.BR, EventCategory.Dividend, "BR dividend withholding", "desc", new DateOnly(2026, 1, 1), null);
        asset.AddCredit(Credit.Create(new DateTime(2026, 6, 1), Credit.CreditType.Dividend, 100m, 0m, Currency.BRL), _repository.Investments);

        var result = CreateService().GetWorkbook("BR", "2026");

        result.Entries.Should().ContainSingle().Which.TaxRuleLabel.Should().Be("BR dividend withholding");
    }

    [Fact]
    public void GetWorkbook_IncompleteEntry_HasNoTaxRuleLabel()
    {
        var asset = SeedAsset();
        asset.AddCredit(Credit.Create(new DateTime(2026, 6, 1), Credit.CreditType.Dividend, 100m, 0m, Currency.BRL), _repository.Investments);

        var result = CreateService().GetWorkbook("BR", "2026");

        result.Entries.Should().ContainSingle().Which.TaxRuleLabel.Should().BeNull();
    }

    [Fact]
    public void GetWorkbook_InvalidJurisdiction_ThrowsArgumentException()
    {
        var act = () => CreateService().GetWorkbook("NotAJurisdiction", "2026");

        act.Should().Throw<ArgumentException>();
        _tracer.ShouldHaveFailedSpan<ArgumentException>("Investment.TaxWorkbookService.GetWorkbook");
    }

    [Fact]
    public void GetWorkbookOptions_ListsEachActiveJurisdictionAndYearOnce_OrderedByJurisdictionThenYear()
    {
        var asset = SeedAsset();
        asset.AddCredit(Credit.Create(new DateTime(2026, 1, 1), Credit.CreditType.Dividend, 10m, 0m, Currency.BRL), _repository.Investments);
        asset.AddCredit(Credit.Create(new DateTime(2026, 2, 1), Credit.CreditType.Coupon, 10m, 0m, Currency.BRL), _repository.Investments);
        asset.AddCredit(Credit.Create(new DateTime(2025, 3, 1), Credit.CreditType.Dividend, 10m, 0m, Currency.BRL), _repository.Investments);
        var sell = Transaction.Create(new DateTime(2024, 6, 1), Transaction.TransactionType.Sell, 1m, 10m, 0m);
        asset.AddTransaction(Transaction.Create(new DateTime(2020, 1, 1), Transaction.TransactionType.Buy, 1m, 5m, 0m));
        asset.RecordTransaction(sell, investments: _repository.Investments);
        asset.RetractTransaction(sell.Id, investments: _repository.Investments);
        var historicAsset = SeedHistoricAsset();
        historicAsset.AddCredit(Credit.Create(new DateTime(2026, 3, 1), Credit.CreditType.Dividend, 10m, 0m, Currency.GBP), _repository.Investments);
        var ukTaxYear = historicAsset.TaxClassifications.Single().TaxYear;

        var result = CreateService().GetWorkbookOptions();

        using (new AssertionScope())
        {
            result.Select(o => (o.Jurisdiction, o.TaxYear)).Should().Equal(
                (Jurisdiction.BR, "2025"), (Jurisdiction.BR, "2026"), (Jurisdiction.UK, ukTaxYear));
            _tracer.ShouldHaveSucceededSpan("Investment.TaxWorkbookService.GetWorkbookOptions");
        }
    }

    [Fact]
    public void GetWorkbookOptions_WhenRepositoryThrows_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnGetInvestments = new InvalidOperationException("simulated failure");

        var act = () => CreateService().GetWorkbookOptions();

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("Investment.TaxWorkbookService.GetWorkbookOptions");
    }

    [Fact]
    public void GetWorkbook_HoldingAtAHistoricBroker_IsIncluded()
    {
        var asset = SeedHistoricAsset();
        asset.AddCredit(Credit.Create(new DateTime(2026, 6, 1), Credit.CreditType.Dividend, 100m, 0m, Currency.BRL), _repository.Investments);

        var result = CreateService().GetWorkbook("BR", "2026");

        using (new AssertionScope())
        {
            result.Entries.Should().ContainSingle().Which.GrossAmount.Should().Be(100m);
            result.Assets.Should().ContainSingle().Which.BrokerName.Should().Be("Closed broker");
            _tracer.ShouldHaveSucceededSpan("Investment.TaxWorkbookService.GetWorkbook");
        }
    }

    [Fact]
    public void GetWorkbook_GroupsEntriesByAsset_WithIdentity()
    {
        var broker = SeedBroker("XPI");
        var first = SeedAssetAt(broker, "Default", "Asset A", "AAA");
        var second = SeedAssetAt(broker, "Income", "Asset B", "BBB");
        AddDividend(first, new DateTime(2026, 1, 10), 100m);
        AddDividend(first, new DateTime(2026, 2, 10), 50m);
        AddDividend(second, new DateTime(2026, 3, 10), 30m);

        var result = CreateService().GetWorkbook("BR", "2026");

        using (new AssertionScope())
        {
            result.Assets.Should().HaveCount(2);
            var groupA = result.Assets[0];
            groupA.AssetName.Should().Be("Asset A");
            groupA.Ticker.Should().Be("AAA");
            groupA.BrokerName.Should().Be("XPI");
            groupA.PortfolioName.Should().Be("Default");
            groupA.EventCount.Should().Be(2);
            groupA.Entries.Select(e => e.GrossAmount).Should().Equal(100m, 50m);
            var groupB = result.Assets[1];
            groupB.AssetName.Should().Be("Asset B");
            groupB.PortfolioName.Should().Be("Income");
            groupB.EventCount.Should().Be(1);
            groupB.Entries.Should().ContainSingle().Which.GrossAmount.Should().Be(30m);
        }
    }

    [Fact]
    public void GetWorkbook_AssetWithoutMatchingClassifications_HasNoGroup()
    {
        var broker = SeedBroker("XPI");
        var otherYear = SeedAssetAt(broker, "Default", "Other year", "OY");
        AddDividend(otherYear, new DateTime(2025, 6, 1), 100m);
        var otherJurisdiction = SeedAssetAt(broker, "Default", "Other jurisdiction", "OJ");
        otherJurisdiction.AddCredit(Credit.Create(new DateTime(2026, 6, 1), Credit.CreditType.Dividend, 100m, 0m, Currency.GBP), _repository.Investments);
        var retracted = SeedAssetAt(broker, "Default", "Retracted", "RT");
        retracted.AddTransaction(Transaction.Create(new DateTime(2021, 1, 1), Transaction.TransactionType.Buy, 10m, 50m, 0m));
        var sell = Transaction.Create(new DateTime(2026, 6, 1), Transaction.TransactionType.Sell, 5m, 100m, 0m);
        retracted.RecordTransaction(sell, investments: _repository.Investments);
        retracted.RetractTransaction(sell.Id, investments: _repository.Investments);
        var included = SeedAssetAt(broker, "Default", "Included", "IN");
        AddDividend(included, new DateTime(2026, 6, 1), 10m);

        var result = CreateService().GetWorkbook("BR", "2026");

        result.Assets.Should().ContainSingle().Which.AssetName.Should().Be("Included");
    }

    [Fact]
    public void GetWorkbook_AssetTotals_SumNonNullValues_AndAreNullWhenAllNull()
    {
        var broker = SeedBroker("XPI");
        var mixed = SeedAssetAt(broker, "Default", "Asset A", "AAA");
        mixed.AddCredit(Credit.Create(new DateTime(2026, 1, 1), Credit.CreditType.Dividend, 100m, 10m, Currency.BRL), _repository.Investments);
        mixed.AddCredit(Credit.Create(new DateTime(2026, 2, 1), Credit.CreditType.Dividend, 50m, 5m, Currency.BRL), _repository.Investments);
        mixed.AddTransaction(Transaction.Create(new DateTime(2021, 1, 1), Transaction.TransactionType.Buy, 10m, 60m, 0m));
        mixed.RecordTransaction(Transaction.Create(new DateTime(2026, 3, 1), Transaction.TransactionType.Sell, 10m, 100m, 0m), investments: _repository.Investments);
        var dividendsOnly = SeedAssetAt(broker, "Default", "Asset B", "BBB");
        AddDividend(dividendsOnly, new DateTime(2026, 4, 1), 20m);

        var result = CreateService().GetWorkbook("BR", "2026");

        using (new AssertionScope())
        {
            var mixedGroup = result.Assets[0];
            mixedGroup.TotalProceeds.Should().Be(1000m);
            mixedGroup.TotalCostBasis.Should().Be(600m);
            mixedGroup.TotalGainLoss.Should().Be(400m);
            mixedGroup.TotalGrossAmount.Should().Be(150m);
            mixedGroup.TotalWithheldAmount.Should().Be(15m);
            mixedGroup.TotalNetAmount.Should().Be(135m);
            var dividendGroup = result.Assets[1];
            dividendGroup.TotalProceeds.Should().BeNull();
            dividendGroup.TotalCostBasis.Should().BeNull();
            dividendGroup.TotalGainLoss.Should().BeNull();
            dividendGroup.TotalGrossAmount.Should().Be(20m);
        }
    }

    [Fact]
    public void GetWorkbook_EventCategories_AreDistinctInEnumOrder()
    {
        var asset = SeedAssetAt(SeedBroker("XPI"), "Default", "Asset A", "AAA");
        AddDividend(asset, new DateTime(2026, 1, 1), 10m);
        AddDividend(asset, new DateTime(2026, 2, 1), 10m);
        asset.AddTransaction(Transaction.Create(new DateTime(2021, 1, 1), Transaction.TransactionType.Buy, 10m, 60m, 0m));
        asset.RecordTransaction(Transaction.Create(new DateTime(2026, 3, 1), Transaction.TransactionType.Sell, 10m, 100m, 0m), investments: _repository.Investments);

        var result = CreateService().GetWorkbook("BR", "2026");

        result.Assets.Should().ContainSingle().Which.EventCategories.Should().Equal("CapitalGain", "Dividend");
    }

    [Fact]
    public void GetWorkbook_AssetGroups_OrderedByAssetBrokerPortfolio_IgnoringCase()
    {
        var alpha = SeedBroker("alpha");
        var beta = SeedBroker("Beta");
        AddDividend(SeedAssetAt(beta, "Default", "zeta", "Z"), new DateTime(2026, 1, 1), 1m);
        AddDividend(SeedAssetAt(beta, "Default", "Shared", "S1"), new DateTime(2026, 1, 1), 2m);
        AddDividend(SeedAssetAt(alpha, "second", "Shared", "S2"), new DateTime(2026, 1, 1), 3m);
        AddDividend(SeedAssetAt(alpha, "First", "Shared", "S3"), new DateTime(2026, 1, 1), 4m);
        AddDividend(SeedAssetAt(beta, "Default", "apple", "A"), new DateTime(2026, 1, 1), 5m);

        var result = CreateService().GetWorkbook("BR", "2026");

        result.Assets.Select(a => a.Ticker).Should().Equal("A", "S3", "S2", "S1", "Z");
    }

    [Fact]
    public void GetWorkbook_GroupEntries_OrderedByDateThenCategory()
    {
        var asset = SeedAssetAt(SeedBroker("XPI"), "Default", "Asset A", "AAA");
        AddDividend(asset, new DateTime(2026, 5, 1), 1m);
        asset.AddCredit(Credit.Create(new DateTime(2026, 2, 1), Credit.CreditType.SecuritiesLendingIncome, 2m, 0m, Currency.BRL), _repository.Investments);
        AddDividend(asset, new DateTime(2026, 2, 1), 3m);
        AddDividend(asset, new DateTime(2026, 1, 1), 4m);

        var result = CreateService().GetWorkbook("BR", "2026");

        result.Assets.Should().ContainSingle().Which.Entries.Select(e => e.GrossAmount).Should().Equal(4m, 3m, 2m, 1m);
    }

    [Fact]
    public void GetWorkbook_SameTickerAtTwoBrokers_ProducesTwoGroups()
    {
        AddDividend(SeedAssetAt(SeedBroker("XPI"), "Default", "Asset A", "AAA"), new DateTime(2026, 1, 1), 10m);
        AddDividend(SeedAssetAt(SeedBroker("Rico"), "Default", "Asset A", "AAA"), new DateTime(2026, 1, 1), 20m);

        var result = CreateService().GetWorkbook("BR", "2026");

        result.Assets.Select(a => (a.BrokerName, a.TotalGrossAmount)).Should().Equal(("Rico", 20m), ("XPI", 10m));
    }

    [Fact]
    public void GetWorkbook_AssetTotals_MatchCategoryTotals()
    {
        var broker = SeedBroker("XPI");
        var first = SeedAssetAt(broker, "Default", "Asset A", "AAA");
        first.AddCredit(Credit.Create(new DateTime(2026, 1, 1), Credit.CreditType.Dividend, 100m, 10m, Currency.BRL), _repository.Investments);
        first.AddTransaction(Transaction.Create(new DateTime(2021, 1, 1), Transaction.TransactionType.Buy, 10m, 60m, 0m));
        first.RecordTransaction(Transaction.Create(new DateTime(2026, 3, 1), Transaction.TransactionType.Sell, 10m, 100m, 0m), investments: _repository.Investments);
        var second = SeedAssetAt(broker, "Default", "Asset B", "BBB");
        second.AddCredit(Credit.Create(new DateTime(2026, 2, 1), Credit.CreditType.Dividend, 40m, 4m, Currency.BRL), _repository.Investments);
        second.AddCredit(Credit.Create(new DateTime(2026, 4, 1), Credit.CreditType.SecuritiesLendingIncome, 7m, 1m, Currency.BRL), _repository.Investments);

        var result = CreateService().GetWorkbook("BR", "2026");

        using (new AssertionScope())
        {
            result.Assets.Sum(a => a.TotalProceeds ?? 0m).Should().Be(1000m);
            result.Assets.Sum(a => a.TotalCostBasis ?? 0m).Should().Be(600m);
            result.Assets.Sum(a => a.TotalGainLoss ?? 0m).Should().Be(400m);
            result.Assets.Sum(a => a.TotalGrossAmount ?? 0m).Should().Be(147m);
            result.Assets.Sum(a => a.TotalWithheldAmount ?? 0m).Should().Be(15m);
            result.Assets.Sum(a => a.TotalNetAmount ?? 0m).Should().Be(132m);
            result.CategoryTotals.Sum(t => t.TotalGrossAmount ?? 0m).Should().Be(147m);
            result.CategoryTotals.Sum(t => t.TotalProceeds ?? 0m).Should().Be(1000m);
        }
    }

    private Broker SeedBroker(string name)
    {
        var broker = Broker.Create(name, "BRL");
        _repository.Investments!.AddActiveBroker(broker);
        return broker;
    }

    private static Asset SeedAssetAt(Broker broker, string portfolioName, string assetName, string ticker)
    {
        var asset = Asset.Create(assetName, $"ISIN-{ticker}-{broker.Name}", "BVMF", ticker);
        var portfolio = broker.Portfolios.FirstOrDefault(p => p.Name == portfolioName) ?? broker.AddPortfolio(portfolioName);
        portfolio.AddAsset(asset);
        return asset;
    }

    private void AddDividend(Asset asset, DateTime date, decimal value) =>
        asset.AddCredit(Credit.Create(date, Credit.CreditType.Dividend, value, 0m, Currency.BRL), _repository.Investments);

    private Asset SeedAsset()
    {
        var asset = Asset.Create("Asset A", "ISIN123", "BVMF", "AAA");
        var broker = Broker.Create("XPI", "BRL");
        broker.AddPortfolio("Default").AddAsset(asset);
        _repository.Investments!.AddActiveBroker(broker);
        return asset;
    }

    private Asset SeedHistoricAsset()
    {
        var asset = Asset.Create("Asset H", "ISIN456", "BVMF", "HHH");
        var broker = Broker.Create("Closed broker", "BRL");
        broker.AddPortfolio("Closed").AddAsset(asset);
        _repository.Investments!.AddHistoricBroker(broker);
        return asset;
    }

    private TaxWorkbookService CreateService() => new(_repository, _tracer, _logger);
}
