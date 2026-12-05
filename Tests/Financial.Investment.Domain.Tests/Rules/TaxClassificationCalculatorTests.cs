using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;
using Financial.Shared.Abstractions.Currencies;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.Investment.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class TaxClassificationCalculatorTests
{
    private static RealisedGain CreateRealisedGain(Currency currency = Currency.BRL, DateTime? date = null) =>
        RealisedGain.Create(
            Guid.NewGuid(),
            date ?? new DateTime(2026, 6, 1),
            CostBasisMethod.AverageCost,
            [new RealisedGainLot(null, 10m, 60m)],
            10m,
            1000m,
            currency,
            "2026", TestClock.Default);

    [Fact]
    [Trait("AC", "P51-F02-tax-profile-and-classification-03")]
    public void CalculateForRealisedGain_DerivesJurisdictionFromCurrency_Brl()
    {
        var record = CreateRealisedGain(Currency.BRL);

        var classification = TaxClassificationCalculator.CalculateForRealisedGain(record, TestClock.Default);

        classification.Jurisdiction.Should().Be(Jurisdiction.BR);
    }

    [Theory]
    [InlineData(Currency.GBP)]
    [InlineData(Currency.USD)]
    [Trait("AC", "P51-F02-tax-profile-and-classification-03")]
    public void CalculateForRealisedGain_DerivesJurisdictionFromCurrency_NonBrlIsUk(Currency currency)
    {
        var record = CreateRealisedGain(currency);

        var classification = TaxClassificationCalculator.CalculateForRealisedGain(record, TestClock.Default);

        classification.Jurisdiction.Should().Be(Jurisdiction.UK);
    }

    [Fact]
    public void CalculateForRealisedGain_IsIncomplete()
    {
        var record = CreateRealisedGain();

        var classification = TaxClassificationCalculator.CalculateForRealisedGain(record, TestClock.Default);

        using (new AssertionScope())
        {
            classification.CalculationStatus.Should().Be(CalculationStatus.Incomplete);
        }
    }

    [Fact]
    public void CalculateForRealisedGain_CopiesFieldsFromTheRecordUnchanged()
    {
        var record = CreateRealisedGain();

        var classification = TaxClassificationCalculator.CalculateForRealisedGain(record, TestClock.Default);

        using (new AssertionScope())
        {
            classification.SourceType.Should().Be(SourceType.RealisedGain);
            classification.SourceId.Should().Be(record.Id);
            classification.TaxYear.Should().Be(record.TaxYear);
            classification.Proceeds.Should().Be(record.Proceeds);
            classification.CostBasis.Should().Be(record.CostBasis);
            classification.GainLoss.Should().Be(record.GainLoss);
            classification.EventCategory.Should().Be(EventCategory.CapitalGain);
        }
    }

    [Theory]
    [InlineData(Credit.CreditType.Dividend, EventCategory.Dividend)]
    [InlineData(Credit.CreditType.Coupon, EventCategory.Interest)]
    [InlineData(Credit.CreditType.JCP, EventCategory.Interest)]
    [InlineData(Credit.CreditType.SecuritiesLendingIncome, EventCategory.SecuritiesLendingIncome)]
    [Trait("AC", "P51-F02-tax-profile-and-classification-02")]
    public void CalculateForCredit_MapsEveryKnownCreditTypeToItsCategory(Credit.CreditType type, EventCategory expected)
    {
        var credit = Credit.Create(new DateTime(2026, 6, 1), type, 100m, 10m, Currency.BRL);

        var classification = TaxClassificationCalculator.CalculateForCredit(credit, TestClock.Default);

        classification.EventCategory.Should().Be(expected);
    }

    [Fact]
    public void CalculateForCredit_CopiesAmountsFromTheCredit()
    {
        var credit = Credit.Create(new DateTime(2026, 6, 1), Credit.CreditType.Dividend, 100m, 10m, Currency.BRL);

        var classification = TaxClassificationCalculator.CalculateForCredit(credit, TestClock.Default);

        using (new AssertionScope())
        {
            classification.GrossAmount.Should().Be(100m);
            classification.WithheldAmount.Should().Be(10m);
            classification.NetAmount.Should().Be(90m);
        }
    }

    [Fact]
    [Trait("AC", "P51-F02-tax-profile-and-classification-05")]
    public void CalculateForCredit_RecognisedType_IsIncomplete()
    {
        var credit = Credit.Create(new DateTime(2026, 6, 1), Credit.CreditType.Dividend, 100m, 0m, Currency.BRL);

        var classification = TaxClassificationCalculator.CalculateForCredit(credit, TestClock.Default);

        classification.CalculationStatus.Should().Be(CalculationStatus.Incomplete);
    }

    [Fact]
    [Trait("AC", "P51-F02-tax-profile-and-classification-04")]
    public void CalculateForCredit_NonBrlUsesUkTaxYear()
    {
        var credit = Credit.Create(new DateTime(2026, 3, 1), Credit.CreditType.Dividend, 100m, 0m, Currency.GBP);

        var classification = TaxClassificationCalculator.CalculateForCredit(credit, TestClock.Default);

        classification.TaxYear.Should().Be("2025/26");
    }

    [Fact]
    [Trait("AC", "P51-F02-tax-profile-and-classification-04")]
    public void CalculateForCredit_BrlUsesTheCalendarYear()
    {
        var credit = Credit.Create(new DateTime(2026, 3, 1), Credit.CreditType.Dividend, 100m, 0m, Currency.BRL);

        var classification = TaxClassificationCalculator.CalculateForCredit(credit, TestClock.Default);

        classification.TaxYear.Should().Be("2026");
    }

    [Fact]
    [Trait("AC", "P51-F02-tax-profile-and-classification-05")]
    public void CalculateForCredit_UnrecognizedCreditType_RequiresReview()
    {
        var credit = Credit.Create(new DateTime(2026, 6, 1), (Credit.CreditType)99, 100m, 0m, Currency.BRL);

        var classification = TaxClassificationCalculator.CalculateForCredit(credit, TestClock.Default);

        using (new AssertionScope())
        {
            classification.EventCategory.Should().Be(EventCategory.Unrecognized);
            classification.CalculationStatus.Should().Be(CalculationStatus.RequiresReview);
        }
    }

    private static CorporateAction CreateMergerTargetRecord(DateTime? effectiveDate = null) =>
        CorporateAction.CreateMergerTarget(
            effectiveDate ?? new DateTime(2026, 6, 1), null, Guid.NewGuid(), "XCORP", 40m, 1000m);

    [Fact]
    public void CalculateForCorporateAction_DerivesJurisdictionFromCurrency_Brl()
    {
        var target = CreateMergerTargetRecord();

        var classification = TaxClassificationCalculator.CalculateForCorporateAction(target, Currency.BRL, TestClock.Default);

        classification.Jurisdiction.Should().Be(Jurisdiction.BR);
    }

    [Theory]
    [InlineData(Currency.GBP)]
    [InlineData(Currency.USD)]
    public void CalculateForCorporateAction_DerivesJurisdictionFromCurrency_NonBrlIsUk(Currency currency)
    {
        var target = CreateMergerTargetRecord();

        var classification = TaxClassificationCalculator.CalculateForCorporateAction(target, currency, TestClock.Default);

        classification.Jurisdiction.Should().Be(Jurisdiction.UK);
    }

    [Fact]
    public void CalculateForCorporateAction_RequiresReview()
    {
        var target = CreateMergerTargetRecord();

        var classification = TaxClassificationCalculator.CalculateForCorporateAction(target, Currency.BRL, TestClock.Default);

        using (new AssertionScope())
        {
            classification.CalculationStatus.Should().Be(CalculationStatus.RequiresReview);
        }
    }

    [Fact]
    public void CalculateForCorporateAction_CopiesFieldsFromTheTargetRecord()
    {
        var target = CreateMergerTargetRecord();

        var classification = TaxClassificationCalculator.CalculateForCorporateAction(target, Currency.BRL, TestClock.Default);

        using (new AssertionScope())
        {
            classification.SourceType.Should().Be(SourceType.CorporateAction);
            classification.SourceId.Should().Be(target.Id);
            classification.EventCategory.Should().Be(EventCategory.CorporateAction);
            classification.CostBasis.Should().Be(target.CarriedCostBasis);
        }
    }

    [Fact]
    public void CalculateForCorporateAction_NonBrlUsesUkTaxYear()
    {
        var target = CreateMergerTargetRecord(new DateTime(2026, 3, 1));

        var classification = TaxClassificationCalculator.CalculateForCorporateAction(target, Currency.GBP, TestClock.Default);

        classification.TaxYear.Should().Be("2025/26");
    }

    private static CorporateAction CreateSpinOffNewRecord(DateTime? effectiveDate = null) =>
        CorporateAction.CreateSpinOffNew(
            effectiveDate ?? new DateTime(2026, 6, 1), null, Guid.NewGuid(), "SPINCO", 5m, 150m);

    [Fact]
    public void CalculateForCorporateAction_SpinOffNew_IsAccepted()
    {
        var spinOffNew = CreateSpinOffNewRecord();

        var classification = TaxClassificationCalculator.CalculateForCorporateAction(spinOffNew, Currency.BRL, TestClock.Default);

        using (new AssertionScope())
        {
            classification.SourceType.Should().Be(SourceType.CorporateAction);
            classification.SourceId.Should().Be(spinOffNew.Id);
            classification.EventCategory.Should().Be(EventCategory.CorporateAction);
            classification.CostBasis.Should().Be(spinOffNew.CarriedCostBasis);
            classification.CalculationStatus.Should().Be(CalculationStatus.RequiresReview);
        }
    }

    [Fact]
    public void CalculateForCorporateAction_SpinOffParent_ThrowsInvalidOperationException()
    {
        var spinOffParent = CorporateAction.CreateSpinOffParent(
            new DateTime(2026, 6, 1), 15m, null, Guid.NewGuid(), "SPINCO", 5m, 150m);

        Action act = () => TaxClassificationCalculator.CalculateForCorporateAction(spinOffParent, Currency.BRL, TestClock.Default);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void CalculateForCorporateAction_Split_ThrowsInvalidOperationException()
    {
        var split = CorporateAction.CreateSplit(new DateTime(2026, 6, 1), 2.0m);

        Action act = () => TaxClassificationCalculator.CalculateForCorporateAction(split, Currency.BRL, TestClock.Default);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void CalculateForCorporateAction_MergerSource_ThrowsInvalidOperationException()
    {
        var mergerSource = CorporateAction.CreateMergerSource(
            new DateTime(2026, 6, 1), 0.5m, null, null, Guid.NewGuid(), "XCORP", 40m, 1000m);

        Action act = () => TaxClassificationCalculator.CalculateForCorporateAction(mergerSource, Currency.BRL, TestClock.Default);

        act.Should().Throw<InvalidOperationException>();
    }
}
