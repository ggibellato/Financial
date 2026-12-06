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
    public void CalculateForCredit_UnrecognizedCreditType_IsUnrecognized()
    {
        var credit = Credit.Create(new DateTime(2026, 6, 1), (Credit.CreditType)99, 100m, 0m, Currency.BRL);

        var classification = TaxClassificationCalculator.CalculateForCredit(credit, TestClock.Default);

        classification.EventCategory.Should().Be(EventCategory.Unrecognized);
    }
}
