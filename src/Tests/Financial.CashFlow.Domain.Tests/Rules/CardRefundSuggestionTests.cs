using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using FluentAssertions;

namespace Financial.CashFlow.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class CardRefundSuggestionTests
{
    private static readonly DateOnly RobertDyasEnd = new(2027, 2, 5);
    private static readonly DateOnly RefundDate = new(2026, 12, 8);
    private static readonly DateOnly November = new(2026, 11, 1);
    private static readonly DateOnly December = new(2026, 12, 1);
    private static readonly DateOnly January = new(2027, 1, 1);

    private readonly TrackedCardScenario _card = new();

    private static SuggestedRefundTarget Credit(decimal suggested) => new(CardRefundTargetKind.Credit, null, suggested);

    private static SuggestedRefundTarget Offer(Expense charge, decimal owed, decimal suggested) =>
        new(CardRefundTargetKind.Offer, owed, suggested, Offer: charge);

    private static SuggestedRefundTarget Statement(DateOnly month, decimal owed, decimal suggested) =>
        new(CardRefundTargetKind.Statement, owed, suggested, month);

    private static SuggestedRefundTarget NewPurchases(DateOnly month, decimal owed, decimal suggested) =>
        new(CardRefundTargetKind.NewPurchases, owed, suggested, month);

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-01")]
    public void ExactOffer_IsFirst_BeforeAClosedStatementAndASoonerOffer()
    {
        _card.Charge(new DateOnly(2026, 11, 10), 40m);
        var robertDyas = _card.Offer(new DateOnly(2026, 10, 10), 102.94m, RobertDyasEnd);
        var wayfair = _card.Offer(new DateOnly(2026, 11, 27), 192.99m, new DateOnly(2027, 3, 27), "Wayfair");
        var refund = _card.Refund(RefundDate, 192.99m);

        _card.SuggestionFor(refund).Targets.Should().Equal(
            Offer(wayfair, 192.99m, 192.99m), Statement(December, 40m, 0m), Offer(robertDyas, 102.94m, 0m), Credit(0m));
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-01")]
    public void ExactOffer_IsFirst_UpToWhatItStillOwesWhenPaymentsReducedIt()
    {
        var wayfair = _card.Offer(new DateOnly(2026, 11, 27), 192.99m, new DateOnly(2027, 3, 27), "Wayfair");
        _card.Payment(new DateOnly(2026, 11, 30), 92.99m);
        _card.Charge(new DateOnly(2026, 12, 7), 40m);
        var refund = _card.Refund(RefundDate, 192.99m);

        _card.SuggestionFor(refund).Targets.Should().Equal(
            Offer(wayfair, 100m, 100m), NewPurchases(January, 40m, 40m), Credit(52.99m));
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-01")]
    public void ExactOffer_IsFirst_AndOfTwoTheOneEndingFirst()
    {
        var endingLater = _card.Offer(new DateOnly(2026, 11, 20), 120m, new DateOnly(2027, 3, 20), "Later");
        var endingFirst = _card.Offer(new DateOnly(2026, 11, 21), 120m, new DateOnly(2027, 3, 1), "First");
        var refund = _card.Refund(RefundDate, 120m);

        _card.SuggestionFor(refund).Targets.Should().Equal(
            Offer(endingFirst, 120m, 120m), Offer(endingLater, 120m, 0m), Credit(0m));
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-01")]
    public void ExactOffer_IsFirst_OnlyWhenBoughtByTheRefundDate()
    {
        _card.Offer(RefundDate.AddDays(1), 120m, new DateOnly(2027, 4, 9));
        var refund = _card.Refund(RefundDate, 120m);

        _card.SuggestionFor(refund).Targets.Should().Equal(Credit(120m));
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-02")]
    public void FollowsThePaymentOrder_AndLeavesTheRestAsCredit()
    {
        _card.Charge(new DateOnly(2026, 10, 20), 30m);
        _card.Charge(new DateOnly(2026, 11, 20), 50m);
        var endingLater = _card.Offer(new DateOnly(2026, 10, 10), 102.94m, RobertDyasEnd);
        var endingFirst = _card.Offer(new DateOnly(2026, 10, 12), 100m, new DateOnly(2027, 1, 10), "Backmarket");
        _card.Charge(new DateOnly(2026, 12, 7), 20m);
        _card.Charge(new DateOnly(2026, 12, 9), 15m);
        var refund = _card.Refund(RefundDate, 310m);

        _card.SuggestionFor(refund).Targets.Should().Equal(
            Statement(November, 30m, 30m),
            Statement(December, 50m, 50m),
            Offer(endingFirst, 100m, 100m),
            Offer(endingLater, 102.94m, 102.94m),
            NewPurchases(January, 20m, 20m),
            Credit(7.06m));
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-02")]
    public void FollowsThePaymentOrder_WithoutThatDaysPaymentsOrLaterOnes()
    {
        _card.Charge(new DateOnly(2026, 11, 20), 50m);
        _card.Payment(RefundDate.AddDays(-1), 10m);
        _card.Payment(RefundDate, 15m);
        _card.CreditSentToTheBank(RefundDate, 12m);
        _card.Payment(RefundDate.AddDays(1), 25m);
        var refund = _card.Refund(RefundDate, 60m);

        _card.SuggestionFor(refund).Targets.Should().Equal(Statement(December, 40m, 40m), Credit(20m));
    }

    [Fact]
    public void PreTrackingStatementPaidOnTheRefundDate_IsStillPaid()
    {
        _card.Charge(new DateOnly(2026, 10, 20), 60m);
        _card.PreTrackingPayment(2026, 11, RefundDate, 80m);
        _card.Charge(new DateOnly(2026, 11, 20), 50m);
        var refund = _card.Refund(RefundDate, 60m);

        _card.SuggestionFor(refund).Targets.Should().Equal(Statement(December, 30m, 30m), Credit(30m));
    }

    [Fact]
    public void OtherRefundsDecidedOnTheSameDay_LeaveOnlyWhatTheyDidNotTake()
    {
        _card.Charge(new DateOnly(2026, 11, 20), 50m);
        _card.Refund(RefundDate, 35m, RefundTarget.ForStatement(2026, 12, 35m));
        var refund = _card.Refund(RefundDate, 35m);

        _card.SuggestionFor(refund).Targets.Should().Equal(Statement(December, 15m, 15m), Credit(20m));
    }

    [Fact]
    public void AnEarlierChoice_DoesNotChangeTheSuggestion()
    {
        _card.Charge(new DateOnly(2026, 11, 20), 50m);
        var refund = _card.Refund(RefundDate, 35m, RefundTarget.ForStatement(2026, 12, 20m));

        _card.SuggestionFor(refund).Targets.Should().Equal(Statement(December, 50m, 35m), Credit(0m));
    }

    [Fact]
    public void EverySuggestion_IsAllowedAndAppliesInFullWithoutExcess()
    {
        _card.Charge(new DateOnly(2026, 11, 20), 50m);
        var robertDyas = _card.Offer(new DateOnly(2026, 10, 10), 102.94m, RobertDyasEnd);
        _card.Charge(new DateOnly(2026, 12, 7), 20m);
        var refund = _card.Refund(RefundDate, 200m);
        RefundTarget[] suggested =
        [
            RefundTarget.ForStatement(2026, 12, 50m),
            RefundTarget.ForOffer(robertDyas.Id, 102.94m),
            RefundTarget.ForStatement(2027, 1, 20m),
            RefundTarget.ForCardCredit(27.06m)
        ];

        _card.SuggestionFor(refund).EnsureAllows(suggested);
        refund.DecideRefund(suggested);

        _card.PictureOn(RefundDate).Refunds.Single().Should().Be(new CardRefundFigures(refund, 0m));
    }

    [Theory]
    [Trait("AC", "P74-F05-refund-applications-06")]
    [InlineData("statement", "December statement only owes £50.00.")]
    [InlineData("offer", "Robert Dyas (0% until 5 Feb 2027) only owes £102.94.")]
    [InlineData("new purchases", "Not yet on a statement only owes £20.00.")]
    [InlineData("unknown charge", "This refund can't be applied there.")]
    [InlineData("statement that owes nothing", "This refund can't be applied there.")]
    public void EnsureAllows_RefusesMoreThanATargetOwesOrATargetThatIsNotThere(string target, string message)
    {
        _card.Charge(new DateOnly(2026, 11, 20), 50m);
        var robertDyas = _card.Offer(new DateOnly(2026, 10, 10), 102.94m, RobertDyasEnd);
        _card.Charge(new DateOnly(2026, 12, 7), 20m);
        var suggestion = _card.SuggestionFor(_card.Refund(RefundDate, 300m));
        var chosen = target switch
        {
            "statement" => RefundTarget.ForStatement(2026, 12, 50.01m),
            "offer" => RefundTarget.ForOffer(robertDyas.Id, 102.95m),
            "new purchases" => RefundTarget.ForStatement(2027, 1, 20.01m),
            "unknown charge" => RefundTarget.ForOffer(Guid.NewGuid(), 1m),
            _ => RefundTarget.ForStatement(2026, 11, 1m)
        };

        var act = () => suggestion.EnsureAllows([chosen]);

        act.Should().Throw<ArgumentException>().WithMessage(message);
    }

    [Theory]
    [Trait("AC", "P74-F05-refund-applications-08")]
    [InlineData("purchase")]
    [InlineData("untracked card")]
    [InlineData("statement closed before tracking")]
    public void For_AnythingButARefundThatCanBeApplied_IsRefused(string scenario)
    {
        var expense = scenario switch
        {
            "purchase" => _card.Charge(RefundDate, 10m),
            "untracked card" => _card.Refund(RefundDate, 10m),
            _ => _card.Refund(new DateOnly(2026, 10, 20), 10m)
        };
        _card.PreTrackingPayment(2026, 11, new DateOnly(2026, 11, 20), 50m);
        if (scenario == "untracked card")
        {
            _card.Card.SetZeroPercentOffers(null);
        }

        var act = () => _card.SuggestionFor(expense);

        act.Should().Throw<ArgumentException>().WithMessage("Only a refund on a card that tracks part payments can be applied.");
    }
}
