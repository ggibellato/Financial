using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class CardBreakdownTests
{
    private static readonly DateOnly FifthOfFebruary = new(2027, 2, 5);
    private static readonly DateOnly EleventhOfDecember = new(2026, 12, 11);

    private readonly TrackedCardScenario _scenario = new();

    private static void ShouldAddUp(CardBreakdown breakdown, decimal totalOwed, params (CardBreakdownLineKind Kind, decimal Amount)[] lines)
    {
        using (new AssertionScope())
        {
            breakdown.Lines.Select(line => (line.Kind, line.Amount)).Should().Equal(lines);
            breakdown.TotalOwed.Should().Be(totalOwed);
            breakdown.AddsUp.Should().BeTrue();
        }
    }

    [Fact]
    [Trait("AC", "P74-F04-balance-breakdown-01")]
    public void Lines_AddUpToTheBalance_StatementsOffersAndNewPurchases()
    {
        _scenario.Charge(new(2026, 10, 20), 52.93m);
        _scenario.Charge(new(2026, 11, 20), 30m);
        _scenario.Charge(new(2026, 12, 8), 7.45m);
        _scenario.Offer(new(2026, 10, 10), 102.94m, FifthOfFebruary);
        _scenario.Payment(new(2026, 11, 20), 20m);

        ShouldAddUp(
            _scenario.BreakdownOn(EleventhOfDecember),
            173.32m,
            (CardBreakdownLineKind.Statement, 32.93m),
            (CardBreakdownLineKind.Statement, 30m),
            (CardBreakdownLineKind.Offer, 102.94m),
            (CardBreakdownLineKind.NewPurchases, 7.45m));
    }

    [Fact]
    [Trait("AC", "P74-F04-balance-breakdown-01")]
    public void Lines_AddUpToTheBalance_WhenOnlyTheMinimumIsRequired()
    {
        _scenario.Offer(new(2026, 10, 10), 102.94m, FifthOfFebruary);

        var breakdown = _scenario.BreakdownOn(new(2026, 11, 20));

        ShouldAddUp(breakdown, 102.94m, (CardBreakdownLineKind.Offer, 102.94m));
        breakdown.ToPay!.AmountToPay.Should().Be(5m);
    }

    [Fact]
    [Trait("AC", "P74-F04-balance-breakdown-01")]
    public void Lines_AddUpToTheBalance_WithCardCredit()
    {
        _scenario.Charge(new(2026, 10, 20), 52.93m);
        _scenario.Payment(new(2026, 11, 20), 80m);

        ShouldAddUp(_scenario.BreakdownOn(EleventhOfDecember), -27.07m, (CardBreakdownLineKind.Credit, -27.07m));
    }

    [Fact]
    [Trait("AC", "P74-F04-balance-breakdown-01")]
    public void Lines_AddUpToTheBalance_WhenARefundMakesNewPurchasesNegative()
    {
        _scenario.Charge(new(2026, 11, 20), 52.93m);
        _scenario.Charge(new(2026, 12, 8), -12.50m);

        ShouldAddUp(
            _scenario.BreakdownOn(EleventhOfDecember),
            40.43m,
            (CardBreakdownLineKind.Statement, 52.93m),
            (CardBreakdownLineKind.NewPurchases, -12.50m));
    }

    [Fact]
    [Trait("AC", "P74-F04-balance-breakdown-01")]
    public void Lines_AddUpToTheBalance_WhenAnEarlierStatementWasPaidShort()
    {
        _scenario.Charge(new(2026, 9, 20), 60m);
        _scenario.PreTrackingPayment(2026, 10, new(2026, 10, 10), 45m);
        _scenario.Charge(new(2026, 11, 20), 30m);

        ShouldAddUp(
            _scenario.BreakdownOn(EleventhOfDecember),
            45m,
            (CardBreakdownLineKind.Statement, 30m),
            (CardBreakdownLineKind.EarlierStatements, 15m));
    }

    [Fact]
    public void Lines_AddUpToTheBalance_WithAPurchaseDatedAhead()
    {
        _scenario.Charge(new(2026, 12, 8), 7.45m);
        _scenario.Charge(new(2026, 12, 20), 10m);
        _scenario.Charge(new(2027, 1, 10), 20m);

        var breakdown = _scenario.BreakdownOn(EleventhOfDecember);

        ShouldAddUp(breakdown, 37.45m, (CardBreakdownLineKind.NewPurchases, 37.45m));
        breakdown.Lines[0].Statement.Should().BeEquivalentTo(new { Year = 2027, Month = 1 });
    }

    [Fact]
    [Trait("AC", "P74-F04-balance-breakdown-01")]
    public void AddsUp_IsFalse_WhenTheBalanceDiffers()
    {
        _scenario.Charge(new(2026, 11, 20), 30m);

        var breakdown = CardBreakdown.For(_scenario.PictureOn(EleventhOfDecember), 30.01m, EleventhOfDecember);

        using (new AssertionScope())
        {
            breakdown.AddsUp.Should().BeFalse();
            breakdown.TotalOwed.Should().Be(30.01m);
            breakdown.Lines.Select(line => line.Amount).Should().Equal(30m);
        }
    }

    [Fact]
    public void Offers_AreOrderedByEndDateThenPurchaseDate_WithTheDaysLeft()
    {
        _scenario.Offer(new(2026, 10, 12), 100m, FifthOfFebruary, "Second");
        _scenario.Offer(new(2026, 10, 10), 110m, FifthOfFebruary, "First");
        _scenario.Offer(new(2026, 10, 15), 120m, new(2026, 12, 9), "Ended");
        var paidOff = _scenario.Offer(new(2026, 9, 10), 130m, new(2026, 12, 1), "Paid off");
        _scenario.Payment(new(2026, 9, 20), paidOff.Value);

        _scenario.BreakdownOn(EleventhOfDecember).Lines
            .Select(line => (line.Offer!.Charge.Description, line.DaysLeft))
            .Should().Equal(("Ended", -2), ("First", 56), ("Second", 56));
    }

    [Fact]
    [Trait("AC", "P74-F04-balance-breakdown-02")]
    public void ToPay_SkipsTheOverdueStatement()
    {
        _scenario.Charge(new(2026, 10, 20), 52.93m);
        _scenario.Charge(new(2026, 11, 20), 30m);

        _scenario.BreakdownOn(EleventhOfDecember).ToPay.Should().BeEquivalentTo(new { Year = 2026, Month = 12, AmountToPay = 30m });
    }

    [Fact]
    [Trait("AC", "P74-F04-balance-breakdown-02")]
    public void ToPay_WithoutADueDate_IsTheOldestStatementStillShort()
    {
        _scenario.Card.SetStatementSchedule(StatementSchedule.Create(5, null));
        _scenario.Charge(new(2026, 10, 20), 52.93m);
        _scenario.Charge(new(2026, 11, 20), 30m);

        _scenario.BreakdownOn(EleventhOfDecember).ToPay.Should().BeEquivalentTo(
            new { Year = 2026, Month = 11, AmountToPay = 52.93m, DueDate = (ResolvedDueDate?)null });
    }

    [Theory]
    [Trait("AC", "P74-F04-balance-breakdown-02")]
    [InlineData(5)]
    [InlineData(6)]
    public void ToPay_IsAskedForOnlyOnceTheStatementHasClosed(int day)
    {
        _scenario.Charge(new(2026, 11, 20), 30m);

        var toPay = _scenario.BreakdownOn(new(2026, 12, day)).ToPay;

        (toPay is not null).Should().Be(day == 6);
    }

    [Fact]
    [Trait("AC", "P74-F04-balance-breakdown-02")]
    public void ToPay_IsNull_WhenTheStatementIsPaid()
    {
        _scenario.Charge(new(2026, 11, 20), 30m);
        _scenario.Payment(new(2026, 12, 10), 30m);

        _scenario.BreakdownOn(EleventhOfDecember).ToPay.Should().BeNull();
    }
}
