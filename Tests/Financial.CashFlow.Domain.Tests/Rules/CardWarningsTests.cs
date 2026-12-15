using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using FluentAssertions;

namespace Financial.CashFlow.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class CardWarningsTests
{
    private static readonly DateOnly FifthOfFebruary = new(2027, 2, 5);
    private static readonly DateOnly ThirtiethOfDecember = new(2026, 12, 30);

    private readonly TrackedCardScenario _scenario = new();

    private void WithoutMinimumPayment() => _scenario.Card.SetMinimumPayment(null);

    [Theory]
    [Trait("AC", "P74-F04-balance-breakdown-04")]
    [InlineData(30, true)]
    [InlineData(31, false)]
    public void EndingSoon_From30DaysBeforeTheEndDate(int daysLeft, bool warns)
    {
        WithoutMinimumPayment();
        var offer = _scenario.Offer(new(2026, 10, 10), 102.94m, FifthOfFebruary);

        var warnings = _scenario.WarningsOn(FifthOfFebruary.AddDays(-daysLeft));

        (CardWarningKind, DateOnly, decimal, string?)[] expected =
            warns ? [(CardWarningKind.EndingSoon, FifthOfFebruary, 102.94m, offer.Description)] : [];
        warnings.Select(warning => (warning.Kind, warning.Date, warning.Amount, warning.Offer?.Charge.Description)).Should().Equal(expected);
    }

    [Theory]
    [Trait("AC", "P74-F04-balance-breakdown-05")]
    [InlineData(0, CardWarningKind.EndingSoon)]
    [InlineData(1, CardWarningKind.EndedUnpaid)]
    public void EndedUnpaid_FromTheDayAfterTheEndDate(int daysAfter, CardWarningKind kind)
    {
        WithoutMinimumPayment();
        _scenario.Offer(new(2026, 10, 10), 102.94m, FifthOfFebruary);

        _scenario.WarningsOn(FifthOfFebruary.AddDays(daysAfter)).Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { Kind = kind, Date = FifthOfFebruary, Amount = 102.94m });
    }

    [Fact]
    [Trait("AC", "P74-F04-balance-breakdown-05")]
    public void EndedUnpaid_PaidOffOffer_HasNoWarning()
    {
        WithoutMinimumPayment();
        _scenario.Offer(new(2026, 10, 10), 102.94m, FifthOfFebruary);
        _scenario.Payment(new(2027, 1, 20), 102.94m);

        _scenario.WarningsOn(FifthOfFebruary.AddDays(1)).Should().BeEmpty();
    }

    [Theory]
    [Trait("AC", "P74-F04-balance-breakdown-06")]
    [InlineData(7, true)]
    [InlineData(8, false)]
    public void DueSoon_From7DaysBeforeTheDueDate(int daysLeft, bool warns)
    {
        _scenario.Charge(new(2026, 11, 20), 113.24m);

        var warnings = _scenario.WarningsOn(ThirtiethOfDecember.AddDays(-daysLeft));

        (CardWarningKind, DateOnly, decimal, int)[] expected = warns ? [(CardWarningKind.DueSoon, ThirtiethOfDecember, 113.24m, 12)] : [];
        warnings.Select(warning => (warning.Kind, warning.Date, warning.Amount, warning.Statement!.Month)).Should().Equal(expected);
    }

    [Fact]
    [Trait("AC", "P74-F04-balance-breakdown-06")]
    public void DueSoon_PaidStatement_HasNoWarning()
    {
        _scenario.Charge(new(2026, 11, 20), 113.24m);
        _scenario.Payment(new(2026, 12, 20), 113.24m);

        _scenario.WarningsOn(new(2026, 12, 28)).Should().BeEmpty();
    }

    [Fact]
    public void DueSoon_StatementWithoutADueDate_HasNoWarning()
    {
        _scenario.Card.SetStatementSchedule(StatementSchedule.Create(5, null));
        _scenario.Charge(new(2026, 11, 20), 113.24m);

        _scenario.WarningsOn(new(2026, 12, 28)).Should().BeEmpty();
    }

    [Theory]
    [Trait("AC", "P74-F04-balance-breakdown-07")]
    [InlineData(0, CardWarningKind.MinimumAtRisk, 5)]
    [InlineData(3, CardWarningKind.MinimumAtRisk, 5)]
    [InlineData(4, CardWarningKind.DueSoon, 113.24)]
    public void MinimumAtRisk_From3DaysBefore_ReplacesDueSoon(int daysLeft, CardWarningKind kind, decimal amount)
    {
        _scenario.Offer(new(2026, 11, 10), 102.94m, FifthOfFebruary);
        _scenario.Charge(new(2026, 11, 20), 113.24m);

        _scenario.WarningsOn(ThirtiethOfDecember.AddDays(-daysLeft)).Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { Kind = kind, Date = ThirtiethOfDecember, Amount = amount });
    }

    [Theory]
    [Trait("AC", "P74-F04-balance-breakdown-07")]
    [InlineData(2, CardWarningKind.MinimumAtRisk, 3)]
    [InlineData(5, CardWarningKind.DueSoon, 108.24)]
    public void MinimumAtRisk_AsksForWhatIsMissingFromTheMinimum(decimal paid, CardWarningKind kind, decimal amount)
    {
        _scenario.Offer(new(2026, 11, 10), 102.94m, FifthOfFebruary);
        _scenario.Charge(new(2026, 11, 20), 113.24m);
        _scenario.Payment(new(2026, 12, 20), paid);

        _scenario.WarningsOn(new(2026, 12, 28)).Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { Kind = kind, Amount = amount });
    }

    [Fact]
    [Trait("AC", "P74-F04-balance-breakdown-07")]
    public void MinimumAtRisk_NeedsAnOpenOffer()
    {
        _scenario.Offer(new(2026, 11, 10), 102.94m, new(2026, 12, 20));
        _scenario.Charge(new(2026, 11, 20), 113.24m);

        _scenario.WarningsOn(new(2026, 12, 28)).Select(warning => warning.Kind)
            .Should().Equal(CardWarningKind.EndedUnpaid, CardWarningKind.DueSoon);
    }

    [Theory]
    [Trait("AC", "P74-F04-balance-breakdown-08")]
    [InlineData(true)]
    [InlineData(false)]
    public void Overdue_MinimumMissed_ComesFirstAndSaysWhetherAnOfferIsOpen(bool hasOpenOffer)
    {
        _scenario.Charge(new(2026, 11, 20), 113.24m);
        _scenario.Offer(new(2026, 11, 10), 102.94m, hasOpenOffer ? new(2027, 1, 5) : new(2026, 12, 20));

        _scenario.WarningsOn(new(2026, 12, 31)).Should().BeEquivalentTo(
            new object[]
            {
                new
                {
                    Kind = CardWarningKind.Overdue,
                    Date = ThirtiethOfDecember,
                    Amount = 113.24m,
                    Statement = new { Year = 2026, Month = 12 },
                    MinimumMissed = true,
                    HasOpenOffer = hasOpenOffer
                },
                new { Kind = hasOpenOffer ? CardWarningKind.EndingSoon : CardWarningKind.EndedUnpaid }
            },
            options => options.WithStrictOrdering());
    }

    [Fact]
    [Trait("AC", "P74-F04-balance-breakdown-09")]
    public void Overdue_MinimumPaid_AsksForTheRest()
    {
        _scenario.Charge(new(2026, 11, 20), 113.24m);
        _scenario.Payment(new(2026, 12, 20), 5m);

        _scenario.WarningsOn(new(2026, 12, 31)).Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { Kind = CardWarningKind.Overdue, Amount = 108.24m, MinimumMissed = false });
    }

    [Fact]
    [Trait("AC", "P74-F04-balance-breakdown-10")]
    public void Overdue_SeveralStatements_GiveOneWarningWithTheOldestDateAndTheTotal()
    {
        _scenario.Charge(new(2026, 10, 20), 52.93m);
        _scenario.Charge(new(2026, 11, 20), 30m);
        _scenario.Payment(new(2026, 11, 20), 5m);

        _scenario.WarningsOn(new(2026, 12, 31)).Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { Kind = CardWarningKind.Overdue, Date = new DateOnly(2026, 11, 30), Amount = 77.93m, MinimumMissed = true });
    }

    [Theory]
    [Trait("AC", "P74-F04-balance-breakdown-10")]
    [InlineData(-20, 32.93)]
    [InlineData(-52.93, null)]
    public void Overdue_NeverAsksForMoreThanTheCardOwes(decimal refund, double? amount)
    {
        _scenario.Charge(new(2026, 10, 20), 52.93m);
        _scenario.Charge(new(2026, 11, 10), refund);

        decimal[] expected = amount is { } asked ? [(decimal)asked] : [];
        _scenario.WarningsOn(new(2026, 12, 1)).Select(warning => warning.Amount).Should().Equal(expected);
    }
}
