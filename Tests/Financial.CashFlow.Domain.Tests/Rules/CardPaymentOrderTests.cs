using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class CardPaymentOrderTests
{
    private static readonly DateOnly RobertDyasEnd = new(2027, 2, 5);

    private readonly Account _paypal = TrackedCard();
    private readonly Account _barclays = TestAccounts.Bank("Barclays");
    private readonly Category _extras = Category.Create("Extras");
    private readonly List<Expense> _expenses = [];
    private readonly List<CardStatement> _statements = [];
    private readonly List<Transfer> _transfers = [];

    private static Account TrackedCard(MinimumPaymentRule? rule = null, int? dueDays = 25)
    {
        var card = TestAccounts.CreditCard("Paypal Credit", zeroPercentOffers: ZeroPercentOfferRule.Create(99m, 4));
        card.SetStatementSchedule(StatementSchedule.Create(5, dueDays));
        card.SetMinimumPayment(rule ?? MinimumPaymentRule.Create(2m, 5m));
        return card;
    }

    private Expense Charge(int year, int month, int day, decimal value, string description = "Charge")
    {
        var charge = Expense.Create(new DateOnly(year, month, day), description, value, _extras, null, _paypal);
        _expenses.Add(charge);
        return charge;
    }

    private Expense Offer(int year, int month, int day, decimal value, DateOnly endDate, string description = "Robert Dyas")
    {
        var charge = Charge(year, month, day, value, description);
        charge.SetOfferEndDate(endDate);
        return charge;
    }

    private Transfer Payment(int year, int month, int day, decimal amount)
    {
        var date = new DateOnly(year, month, day);
        var payment = Transfer.CreateCardPayment(date, _barclays, _paypal, amount, null, date);
        _transfers.Add(payment);
        return payment;
    }

    private CardStatement StoredStatement(int year, int month)
    {
        var statement = CardStatement.Create(_paypal, year, month);
        _statements.Add(statement);
        return statement;
    }

    private void PreTrackingPayment(int year, int month, DateOnly date, decimal amount)
    {
        var linked = Transfer.CreateStatementPayment(date, _barclays, _paypal, amount, date);
        _transfers.Add(linked);
        StoredStatement(year, month).MarkPaidBy(linked.Id);
    }

    private void EarlierStatementPaidFifteenShort()
    {
        Charge(2026, 9, 20, 60m);
        PreTrackingPayment(2026, 10, new DateOnly(2026, 10, 10), 45m);
    }

    private CardPaymentPicture PictureOn(int year, int month, int day) =>
        CardPaymentOrder.For(_paypal, _expenses, _statements, _transfers, new DateOnly(year, month, day));

    private static CardStatementFigures StatementOf(CardPaymentPicture picture, int year, int month) =>
        picture.Statements.Single(statement => statement.Year == year && statement.Month == month);

    private static decimal TotalOwedIn(CardPaymentPicture picture) =>
        picture.Statements.Sum(statement => statement.StandardOwed)
            + picture.EarlierStatementsOwed
            + picture.Offers.Sum(offer => offer.AmountOwed)
            - picture.Credit;

    private static CardPaymentLine[] LinesOf(CardPaymentPicture picture, Transfer payment) =>
        [.. picture.Payments.Single(allocation => allocation.Payment == payment).Lines];

    [Fact]
    [Trait("AC", "P74-F03-part-payments-04")]
    public void Payment_PaysClosedStandardBalanceThenTheOffer()
    {
        Charge(2026, 10, 20, 52.93m);
        var robertDyas = Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
        var payment = Payment(2026, 11, 17, 78.01m);

        var picture = PictureOn(2026, 11, 20);

        using (new AssertionScope())
        {
            LinesOf(picture, payment).Should().Equal(
                new CardPaymentLine(CardPaymentLineKind.Statement, 52.93m, 2026, 11),
                new CardPaymentLine(CardPaymentLineKind.Offer, 25.08m, Offer: robertDyas, OfferOwedAfter: 77.86m));
            picture.Offers.Single().AmountOwed.Should().Be(77.86m);
            StatementOf(picture, 2026, 11).Status.Should().Be(CardStatementStatus.Paid);
            StatementOf(picture, 2026, 11).AmountPaid.Should().Be(78.01m);
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-05")]
    public void PaymentBeforeClosing_GoesToTheSoonestOffer()
    {
        var endingFirst = Offer(2026, 10, 12, 100m, new DateOnly(2027, 1, 10), "Backmarket");
        var endingLater = Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
        Charge(2026, 11, 20, 40m);
        var payment = Payment(2026, 11, 25, 30m);

        var picture = PictureOn(2026, 12, 11);

        using (new AssertionScope())
        {
            LinesOf(picture, payment).Should().Equal(
                new CardPaymentLine(CardPaymentLineKind.Offer, 30m, Offer: endingFirst, OfferOwedAfter: 70m));
            picture.Offers.Single(offer => offer.Charge == endingFirst).AmountOwed.Should().Be(70m);
            picture.Offers.Single(offer => offer.Charge == endingLater).AmountOwed.Should().Be(102.94m);
            StatementOf(picture, 2026, 12).StandardBalance.Should().Be(40m);
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-06")]
    public void LargePayment_CoversNewPurchasesThenCredit()
    {
        Charge(2026, 10, 20, 52.93m);
        var robertDyas = Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
        Charge(2026, 11, 10, 40m);
        Charge(2026, 11, 19, 25m);
        var payment = Payment(2026, 11, 17, 300m);

        var picture = PictureOn(2026, 11, 20);

        using (new AssertionScope())
        {
            LinesOf(picture, payment).Should().Equal(
                new CardPaymentLine(CardPaymentLineKind.Statement, 52.93m, 2026, 11),
                new CardPaymentLine(CardPaymentLineKind.Offer, 102.94m, Offer: robertDyas, OfferOwedAfter: 0m),
                new CardPaymentLine(CardPaymentLineKind.NewPurchases, 40m, 2026, 12),
                new CardPaymentLine(CardPaymentLineKind.Credit, 104.13m));
            picture.Credit.Should().Be(79.13m);
            StatementOf(picture, 2026, 12).StandardBalance.Should().Be(0m);
            TotalOwedIn(picture).Should().Be(-79.13m);
            picture.Offers.Single().Status.Should().Be(CardOfferStatus.PaidOff);
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-07")]
    public void MinimumOnly_RequiresTheMinimum()
    {
        var robertDyas = Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
        var payment = Payment(2026, 11, 30, 5m);

        var picture = PictureOn(2026, 12, 1);

        var november = StatementOf(picture, 2026, 11);
        using (new AssertionScope())
        {
            november.StandardBalance.Should().Be(0m);
            november.MinimumPayment.Should().Be(5m);
            november.RequiredAmount.Should().Be(5m);
            november.Status.Should().Be(CardStatementStatus.Paid);
            LinesOf(picture, payment).Should().Equal(
                new CardPaymentLine(CardPaymentLineKind.Offer, 5m, Offer: robertDyas, OfferOwedAfter: 97.94m));
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-08")]
    public void RefundBetweenClosingAndDue_IsNotPaid()
    {
        Charge(2026, 10, 20, 52.93m);
        Charge(2026, 11, 10, -20m, "Refund");

        var picture = PictureOn(2026, 12, 1);

        var november = StatementOf(picture, 2026, 11);
        using (new AssertionScope())
        {
            november.AmountPaid.Should().Be(0m);
            november.RemainingRequired.Should().Be(52.93m);
            november.Status.Should().Be(CardStatementStatus.Overdue);
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-10")]
    public void Status_PaidLate()
    {
        Charge(2026, 10, 20, 52.93m);
        Payment(2026, 12, 2, 52.93m);

        var november = StatementOf(PictureOn(2026, 12, 3), 2026, 11);

        using (new AssertionScope())
        {
            november.AmountPaid.Should().Be(52.93m);
            november.RemainingRequired.Should().Be(0m);
            november.Status.Should().Be(CardStatementStatus.PaidLate);
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-11")]
    public void Status_Overdue()
    {
        Charge(2026, 10, 20, 52.93m);
        Payment(2026, 11, 20, 20m);

        var november = StatementOf(PictureOn(2026, 12, 1), 2026, 11);

        using (new AssertionScope())
        {
            november.DueDate.Should().Be(new ResolvedDueDate(new DateOnly(2026, 11, 30), CardDueDateSource.Calculated));
            november.AmountPaid.Should().Be(20m);
            november.RemainingRequired.Should().Be(32.93m);
            november.Status.Should().Be(CardStatementStatus.Overdue);
        }
    }

    [Fact]
    public void NextToPay_IsTheOldestStatementStillShort_EvenOverdue()
    {
        Charge(2026, 10, 20, 52.93m);
        Charge(2026, 11, 20, 30m);
        Payment(2026, 11, 20, 20m);

        var next = PictureOn(2026, 12, 10).NextToPay!;

        using (new AssertionScope())
        {
            (next.Year, next.Month).Should().Be((2026, 11));
            next.AmountToPay.Should().Be(32.93m);
            next.AwaitsPayment.Should().BeTrue();
            next.IsCovered.Should().BeFalse();
        }
    }

    [Fact]
    public void NextToPay_OnlyARefundOnTheOpenStatement_IsNone()
    {
        Charge(2026, 11, 8, -35m);

        var picture = PictureOn(2026, 11, 15);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 12).AmountToPay.Should().Be(0m);
            picture.NextToPay.Should().BeNull();
        }
    }

    [Fact]
    public void Status_TypedDueDate_DecidesOverdue()
    {
        Charge(2026, 10, 20, 52.93m);
        StoredStatement(2026, 11).SetDueDate(new DateOnly(2026, 11, 20));

        var november = StatementOf(PictureOn(2026, 11, 25), 2026, 11);

        using (new AssertionScope())
        {
            november.DueDate.Should().Be(new ResolvedDueDate(new DateOnly(2026, 11, 20), CardDueDateSource.FromStatement));
            november.Status.Should().Be(CardStatementStatus.Overdue);
        }
    }

    [Fact]
    public void Status_BeforeTheDueDate_IsUnpaid()
    {
        Charge(2026, 10, 20, 52.93m);

        StatementOf(PictureOn(2026, 11, 30), 2026, 11).Status.Should().Be(CardStatementStatus.Unpaid);
    }

    [Fact]
    public void Status_Open_OnTheClosingDate_ShowsTheStandardBalanceSoFarAndNoFigures()
    {
        Charge(2026, 10, 20, 52.93m);
        Charge(2026, 11, 5, 10m);
        Payment(2026, 10, 25, 2.93m);

        var november = StatementOf(PictureOn(2026, 11, 5), 2026, 11);

        november.Should().BeEquivalentTo(new
        {
            ClosingDate = new DateOnly(2026, 11, 5),
            StandardBalance = 60m,
            StatementBalance = (decimal?)null,
            MinimumPayment = (decimal?)null,
            RequiredAmount = (decimal?)null,
            RemainingRequired = (decimal?)null,
            AmountPaid = 0m,
            Status = CardStatementStatus.Open
        });
    }

    [Fact]
    public void Status_NothingDue_WithoutARuleAndNoStandardBalance()
    {
        _paypal.SetMinimumPayment(null);
        Offer(2026, 10, 10, 102.94m, RobertDyasEnd);

        var november = StatementOf(PictureOn(2026, 12, 1), 2026, 11);

        using (new AssertionScope())
        {
            november.MinimumPayment.Should().Be(0m);
            november.RequiredAmount.Should().Be(0m);
            november.Status.Should().Be(CardStatementStatus.NothingDue);
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-14")]
    public void TypedMinimum_ReplacesTheEstimate()
    {
        Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
        StoredStatement(2026, 11).SetMinimumPayment(7.50m);

        var november = StatementOf(PictureOn(2026, 12, 1), 2026, 11);

        using (new AssertionScope())
        {
            november.MinimumPayment.Should().Be(7.50m);
            november.MinimumPaymentSource.Should().Be(MinimumPaymentSource.FromStatement);
            november.RequiredAmount.Should().Be(7.50m);
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-15")]
    public void RuleChange_ChangesEstimatesButNotTypedMinimums()
    {
        Offer(2026, 9, 10, 500m, new DateOnly(2027, 1, 10), "Laptop");
        StoredStatement(2026, 11).SetMinimumPayment(7.50m);
        _paypal.SetMinimumPayment(MinimumPaymentRule.Create(3m, 5m));

        var picture = PictureOn(2026, 12, 1);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 10).MinimumPayment.Should().Be(15m);
            StatementOf(picture, 2026, 10).MinimumPaymentSource.Should().Be(MinimumPaymentSource.Estimated);
            StatementOf(picture, 2026, 11).MinimumPayment.Should().Be(7.50m);
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-21")]
    public void PreTrackingStatement_TakesNoMoney()
    {
        Charge(2026, 9, 20, 60m);
        var linked = Transfer.CreateStatementPayment(new DateOnly(2026, 10, 10), _barclays, _paypal, 60m, new DateOnly(2026, 10, 10));
        _transfers.Add(linked);
        StoredStatement(2026, 10).MarkPaidBy(linked.Id);
        Charge(2026, 10, 20, 52.93m);
        var payment = Payment(2026, 11, 17, 52.93m);

        var picture = PictureOn(2026, 11, 20);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 10).Should().BeEquivalentTo(new
            {
                ClosedBeforeTracking = true,
                AmountPaid = 60m,
                StandardBalance = (decimal?)null,
                Status = CardStatementStatus.Paid
            });
            LinesOf(picture, payment).Should().Equal(new CardPaymentLine(CardPaymentLineKind.Statement, 52.93m, 2026, 11));
            StatementOf(picture, 2026, 11).Status.Should().Be(CardStatementStatus.Paid);
            TotalOwedIn(picture).Should().Be(0m);
            CardPaymentOrder.RecordedPaymentsOn(_paypal, _transfers, _statements).Should().Equal(payment);
        }
    }

    [Fact]
    public void SettledStatement_KeepsItsSettledStatus()
    {
        Charge(2026, 9, 20, 60m);
        StoredStatement(2026, 10).SettleWithoutPayment(new DateOnly(2026, 10, 8), new DateOnly(2026, 10, 8));

        var october = StatementOf(PictureOn(2026, 11, 20), 2026, 10);

        using (new AssertionScope())
        {
            october.Status.Should().Be(CardStatementStatus.Settled);
            october.AmountPaid.Should().Be(0m);
        }
    }

    [Fact]
    public void PaymentAfterTheDueDate_CountsTowardsTheOldestStatementStillShort()
    {
        Charge(2026, 10, 20, 52.93m);
        Charge(2026, 11, 20, 30m);
        Payment(2026, 12, 3, 52.93m);
        Payment(2026, 12, 10, 30m);

        var picture = PictureOn(2026, 12, 11);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 11).Status.Should().Be(CardStatementStatus.PaidLate);
            StatementOf(picture, 2026, 12).AmountPaid.Should().Be(30m);
            StatementOf(picture, 2026, 12).Status.Should().Be(CardStatementStatus.Paid);
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-10")]
    public void MissedStatement_LaterPaymentCoversWhatItWasShort_BecomesPaidLateAndNextStatementMovesOn()
    {
        Charge(2026, 10, 20, 100m);
        Charge(2026, 11, 20, 50m);
        Payment(2026, 11, 20, 70m);
        Payment(2026, 12, 10, 30m);

        var picture = PictureOn(2026, 12, 11);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 11).Should().BeEquivalentTo(new
            {
                AmountPaid = 100m,
                RemainingRequired = 0m,
                Status = CardStatementStatus.PaidLate
            });
            StatementOf(picture, 2026, 12).Should().BeEquivalentTo(new
            {
                AmountPaid = 0m,
                RemainingRequired = 50m,
                Status = CardStatementStatus.Unpaid
            });
            picture.NextToPay.Should().Be(StatementOf(picture, 2026, 12));
        }
    }

    [Theory]
    [InlineData(50, 100, CardStatementStatus.PaidLate, 20, CardStatementStatus.Unpaid)]
    [InlineData(80, 100, CardStatementStatus.PaidLate, 50, CardStatementStatus.Paid)]
    [InlineData(20, 90, CardStatementStatus.Overdue, 0, CardStatementStatus.Unpaid)]
    public void MissedStatement_TakesALaterPaymentFirst_AndOnlyTheRestCountsTowardsTheCurrentOne(
        decimal payment, decimal missedPaid, CardStatementStatus missedStatus, decimal currentPaid, CardStatementStatus currentStatus)
    {
        Charge(2026, 10, 20, 100m);
        Charge(2026, 11, 20, 50m);
        Payment(2026, 11, 20, 70m);
        Payment(2026, 12, 10, payment);

        var picture = PictureOn(2026, 12, 11);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 11).AmountPaid.Should().Be(missedPaid);
            StatementOf(picture, 2026, 11).Status.Should().Be(missedStatus);
            StatementOf(picture, 2026, 12).AmountPaid.Should().Be(currentPaid);
            StatementOf(picture, 2026, 12).Status.Should().Be(currentStatus);
        }
    }

    [Fact]
    public void MissedMinimum_IsCoveredBeforeTheCurrentStatement()
    {
        Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
        Charge(2026, 11, 20, 14.90m);
        Payment(2026, 12, 15, 14.90m);

        var picture = PictureOn(2026, 12, 15);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 11).Status.Should().Be(CardStatementStatus.PaidLate);
            StatementOf(picture, 2026, 11).AmountPaid.Should().Be(5m);
            StatementOf(picture, 2026, 12).AmountPaid.Should().Be(9.90m);
            StatementOf(picture, 2026, 12).RemainingRequired.Should().Be(5m);
        }
    }

    [Fact]
    public void SeveralMissedStatements_AreCoveredOldestFirst()
    {
        Charge(2026, 9, 20, 20m);
        Charge(2026, 10, 20, 52.93m);
        Payment(2026, 12, 10, 60m);

        var picture = PictureOn(2026, 12, 11);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 10).Status.Should().Be(CardStatementStatus.PaidLate);
            StatementOf(picture, 2026, 11).AmountPaid.Should().Be(40m);
            StatementOf(picture, 2026, 11).Status.Should().Be(CardStatementStatus.Overdue);
            (picture.NextToPay!.Year, picture.NextToPay.Month).Should().Be((2026, 11));
        }
    }

    [Fact]
    public void MissedStatement_ClearedByARefund_AsksForNothingMoreAndTakesNoLaterPayment()
    {
        Charge(2026, 10, 20, 52.93m);
        Charge(2026, 11, 10, -52.93m, "Refund");
        Charge(2026, 12, 10, 30m);
        Payment(2027, 1, 10, 30m);

        var beforeTheNextClosing = StatementOf(PictureOn(2026, 12, 5), 2026, 11);
        var picture = PictureOn(2027, 1, 11);

        using (new AssertionScope())
        {
            beforeTheNextClosing.Status.Should().Be(CardStatementStatus.Overdue);
            StatementOf(picture, 2026, 11).RemainingRequired.Should().Be(0m);
            StatementOf(picture, 2026, 11).AmountPaid.Should().Be(0m);
            StatementOf(picture, 2026, 11).Status.Should().Be(CardStatementStatus.PaidLate);
            StatementOf(picture, 2027, 1).Status.Should().Be(CardStatementStatus.Paid);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MissedStatement_WithoutADueDate_IsPaidNotLateOnceCleared(bool clearedByARefund)
    {
        _paypal.SetStatementSchedule(StatementSchedule.Create(5, null));
        Charge(2026, 10, 20, 52.93m);
        if (clearedByARefund)
        {
            Charge(2026, 11, 10, -52.93m, "Refund");
        }
        else
        {
            Payment(2026, 12, 10, 52.93m);
        }

        StatementOf(PictureOn(2026, 12, 11), 2026, 11).Status.Should().Be(CardStatementStatus.Paid);
    }

    [Fact]
    public void MissedMinimumTypedAsZero_AsksForNothingAndLeavesLaterPaymentsToTheirStatements()
    {
        Offer(2026, 9, 10, 102.94m, RobertDyasEnd);
        Payment(2026, 11, 30, 5m);
        var untouched = PictureOn(2026, 12, 1);
        StoredStatement(2026, 10).SetMinimumPayment(0m);
        var typed = PictureOn(2026, 12, 1);

        using (new AssertionScope())
        {
            StatementOf(untouched, 2026, 10).Status.Should().Be(CardStatementStatus.PaidLate);
            StatementOf(untouched, 2026, 11).Status.Should().Be(CardStatementStatus.Overdue);
            StatementOf(typed, 2026, 10).Status.Should().Be(CardStatementStatus.NothingDue);
            StatementOf(typed, 2026, 11).Status.Should().Be(CardStatementStatus.Paid);
        }
    }

    [Fact]
    public void MissedStatement_PartlyClearedByARefund_AsksOnlyForTheRestOfItsMinimumOnce()
    {
        Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
        Charge(2026, 10, 20, 3m);
        Charge(2026, 11, 10, -3m, "Refund");

        var beforePaying = StatementOf(PictureOn(2026, 12, 9), 2026, 11);
        Payment(2026, 12, 10, 2m);
        var afterPaying = StatementOf(PictureOn(2026, 12, 11), 2026, 11);

        using (new AssertionScope())
        {
            beforePaying.RequiredAmount.Should().Be(5m);
            beforePaying.RemainingRequired.Should().Be(2m);
            afterPaying.AmountPaid.Should().Be(2m);
            afterPaying.RemainingRequired.Should().Be(0m);
            afterPaying.Status.Should().Be(CardStatementStatus.PaidLate);
        }
    }

    [Fact]
    public void StatementDueAfterTheNextClosing_IsNotMissedUntilItsDueDate()
    {
        _paypal.SetStatementSchedule(StatementSchedule.Create(5, 40));
        Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
        Charge(2026, 10, 20, 52.93m);
        Charge(2026, 11, 10, -52.93m, "Refund");

        using (new AssertionScope())
        {
            StatementOf(PictureOn(2026, 12, 15), 2026, 11).RemainingRequired.Should().Be(52.93m);
            StatementOf(PictureOn(2026, 12, 16), 2026, 11).RemainingRequired.Should().Be(0m);
        }
    }

    [Fact]
    public void PaymentWhileTwoStatementsAreDue_CoversEachWithItsOwnAmount()
    {
        _paypal.SetStatementSchedule(StatementSchedule.Create(5, 40));
        Charge(2026, 10, 20, 100m);
        Charge(2026, 11, 20, 50m);
        Payment(2026, 12, 14, 150m);

        var picture = PictureOn(2026, 12, 14);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 11).AmountPaid.Should().Be(100m);
            StatementOf(picture, 2026, 11).Status.Should().Be(CardStatementStatus.Paid);
            StatementOf(picture, 2026, 12).AmountPaid.Should().Be(50m);
            StatementOf(picture, 2026, 12).Status.Should().Be(CardStatementStatus.Paid);
        }
    }

    [Theory]
    [InlineData(2026, 12, 11)]
    [InlineData(2026, 12, 31)]
    [InlineData(2027, 1, 6)]
    public void ArrearsPaidInFull_LeaveNoMinimumOnTheNextStatement(int year, int month, int day)
    {
        Charge(2026, 10, 20, 100m);
        Payment(2026, 12, 10, 100m);

        var picture = PictureOn(year, month, day);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 11).Status.Should().Be(CardStatementStatus.PaidLate);
            StatementOf(picture, 2026, 12).Should().BeEquivalentTo(new
            {
                RequiredAmount = 5m,
                AmountPaid = 0m,
                RemainingRequired = 0m,
                Status = CardStatementStatus.Paid
            });
            picture.NextToPay.Should().BeNull();
            TotalOwedIn(picture).Should().Be(0m);
        }
    }

    [Fact]
    public void ArrearsAndNewChargesPaidInFull_LeaveNoPartOfTheMinimum()
    {
        Charge(2026, 10, 20, 30m);
        Charge(2026, 11, 20, 3m);
        Payment(2026, 12, 10, 33m);

        var december = StatementOf(PictureOn(2026, 12, 11), 2026, 12);

        using (new AssertionScope())
        {
            december.AmountPaid.Should().Be(3m);
            december.RemainingRequired.Should().Be(0m);
            december.Status.Should().Be(CardStatementStatus.Paid);
        }
    }

    [Fact]
    public void MissedMinimum_OfferFullyRefunded_AsksForNothing()
    {
        Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
        Charge(2026, 11, 10, -102.94m, "Refund");

        var picture = PictureOn(2026, 12, 11);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 11).RemainingRequired.Should().Be(0m);
            picture.NextToPay.Should().BeNull();
        }
    }

    [Fact]
    public void PaymentAfterTheDueDate_OfAStatementThatAsksForNothing_IsNotShownOnIt()
    {
        Charge(2026, 10, 20, 100m);
        Charge(2026, 12, 20, 20m);
        Payment(2026, 12, 10, 100m);
        Payment(2027, 1, 3, 20m);

        StatementOf(PictureOn(2027, 1, 4), 2026, 12).AmountPaid.Should().Be(0m);
    }

    [Theory]
    [InlineData(2026, 11, 20)]
    [InlineData(2026, 12, 1)]
    public void StatementClearedByPreTrackingCredit_IsPaidOnTheDateTheCreditArrived(int year, int month, int day)
    {
        Charge(2026, 9, 20, 60m);
        var linked = Transfer.CreateStatementPayment(new DateOnly(2026, 11, 10), _barclays, _paypal, 80m, new DateOnly(2026, 11, 10));
        _transfers.Add(linked);
        StoredStatement(2026, 10).MarkPaidBy(linked.Id);
        Charge(2026, 10, 20, 20m);

        StatementOf(PictureOn(year, month, day), 2026, 11).Status.Should().Be(CardStatementStatus.Paid);
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(2, 1)]
    public void PayingExactlyWhatAMissedStatementAsksFor_ClearsIt(decimal first, decimal second)
    {
        Offer(2026, 9, 10, 102m, new DateOnly(2027, 2, 10));
        Charge(2026, 10, 20, 100m);
        Charge(2026, 12, 20, 50m);
        Payment(2026, 10, 10, 99m);
        Payment(2026, 12, 10, 100m);
        var asked = StatementOf(PictureOn(2027, 1, 7), 2026, 12).RemainingRequired;
        Payment(2027, 1, 8, first);
        if (second > 0m)
        {
            Payment(2027, 1, 8, second);
        }

        var picture = PictureOn(2027, 1, 8);

        using (new AssertionScope())
        {
            asked.Should().Be(3m);
            StatementOf(picture, 2026, 12).RemainingRequired.Should().Be(0m);
            StatementOf(picture, 2026, 12).Status.Should().Be(CardStatementStatus.PaidLate);
            (picture.NextToPay!.Year, picture.NextToPay.Month, picture.NextToPay.AmountToPay).Should().Be((2027, 1, 50m));
        }
    }

    [Fact]
    public void PreTrackingCredit_WaitsForTheNextClosing_WhenNoClosedStatementOwes()
    {
        Charge(2026, 10, 20, 10m);
        PreTrackingPayment(2026, 11, new DateOnly(2026, 11, 20), 60m);
        Offer(2026, 11, 10, 200m, RobertDyasEnd);
        Charge(2026, 11, 20, 60m);

        StatementOf(PictureOn(2026, 12, 6), 2026, 12).RequiredAmount.Should().Be(10m);
    }

    [Fact]
    public void PreTrackingCredit_RefundedToTheBank_LeavesTheOfferOwed()
    {
        Offer(2026, 10, 1, 200m, RobertDyasEnd);
        PreTrackingPayment(2026, 10, new DateOnly(2026, 10, 20), 50m);
        StoredStatement(2026, 11).SettleWithoutPayment(new DateOnly(2026, 11, 8), new DateOnly(2026, 11, 8));
        var refundDate = new DateOnly(2026, 10, 25);
        _transfers.Add(Transfer.CreateCreditRefund(refundDate, _paypal, _barclays, 50m, null, refundDate));

        TotalOwedIn(PictureOn(2026, 11, 20)).Should().Be(200m);
    }

    [Fact]
    [Trait("AC", "P74-F04-balance-breakdown-01")]
    public void PreTrackingCredit_IsUsedByLaterShortStatementsFirst()
    {
        Charge(2026, 6, 1, 50m);
        PreTrackingPayment(2026, 6, new DateOnly(2026, 6, 20), 70m);
        Charge(2026, 6, 20, 60m);
        PreTrackingPayment(2026, 7, new DateOnly(2026, 7, 20), 40m);
        Charge(2026, 10, 20, 52.93m);

        var picture = PictureOn(2026, 11, 20);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 11).RequiredAmount.Should().Be(52.93m);
            StatementOf(picture, 2026, 11).RemainingRequired.Should().Be(52.93m);
            StatementOf(picture, 2026, 11).StandardOwed.Should().Be(52.93m);
            picture.Credit.Should().Be(0m);
            picture.EarlierStatementsOwed.Should().Be(0m);
            TotalOwedIn(picture).Should().Be(52.93m);
        }
    }

    [Theory]
    [Trait("AC", "P74-F04-balance-breakdown-01")]
    [InlineData(50, 0, 10)]
    [InlineData(75, 15, 0)]
    public void PreTrackingCredit_OnlyWhatLaterShortStatementsLeave_PaysTrackedOnes(decimal junePaid, decimal creditUsed, decimal earlierOwed)
    {
        Charge(2026, 6, 1, 50m);
        PreTrackingPayment(2026, 6, new DateOnly(2026, 6, 20), junePaid);
        Charge(2026, 6, 20, 60m);
        PreTrackingPayment(2026, 7, new DateOnly(2026, 7, 20), 50m);
        Charge(2026, 10, 20, 52.93m);

        var picture = PictureOn(2026, 11, 20);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 11).StandardOwed.Should().Be(52.93m - creditUsed);
            picture.EarlierStatementsOwed.Should().Be(earlierOwed);
            TotalOwedIn(picture).Should().Be(CardChargeFilter.TotalOwed(_paypal, [.. _expenses, .. _transfers]));
        }
    }

    [Fact]
    [Trait("AC", "P74-F04-balance-breakdown-01")]
    public void CreditOfAStatementNeverMarkedPaid_IsUsedByLaterShortPreTrackingStatementsFirst()
    {
        Charge(2026, 6, 1, -30m, "Refund");
        Charge(2026, 6, 20, 50m);
        PreTrackingPayment(2026, 7, new DateOnly(2026, 7, 20), 20m);
        Charge(2026, 10, 20, 52.93m);

        var picture = PictureOn(2026, 11, 20);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 11).StandardOwed.Should().Be(52.93m);
            picture.EarlierStatementsOwed.Should().Be(0m);
            picture.Credit.Should().Be(0m);
        }
    }

    [Fact]
    [Trait("AC", "P74-F04-balance-breakdown-01")]
    public void EarlierStatementsOwed_PaidShortWithNoCredit()
    {
        Charge(2026, 9, 20, 60m);
        PreTrackingPayment(2026, 10, new DateOnly(2026, 10, 10), 45m);

        var picture = PictureOn(2026, 11, 20);

        using (new AssertionScope())
        {
            picture.EarlierStatementsOwed.Should().Be(15m);
            StatementOf(picture, 2026, 10).StandardOwed.Should().Be(0m);
            TotalOwedIn(picture).Should().Be(15m);
        }
    }

    [Theory]
    [Trait("AC", "P74-F04-balance-breakdown-01")]
    [InlineData(0, 20)]
    [InlineData(-20, 0)]
    public void EarlierStatementsOwed_CreditRefundOnAPreTrackingStatement(decimal merchantRefund, decimal earlierOwed)
    {
        Charge(2026, 6, 10, 10m);
        if (merchantRefund != 0m)
        {
            Charge(2026, 6, 12, merchantRefund, "Refund");
        }

        var refundDate = new DateOnly(2026, 6, 15);
        _transfers.Add(Transfer.CreateCreditRefund(refundDate, _paypal, _barclays, 20m, null, refundDate));
        PreTrackingPayment(2026, 7, new DateOnly(2026, 7, 20), 10m);
        Charge(2026, 10, 20, 52.93m);

        var picture = PictureOn(2026, 11, 20);

        using (new AssertionScope())
        {
            picture.EarlierStatementsOwed.Should().Be(earlierOwed);
            StatementOf(picture, 2026, 11).StandardOwed.Should().Be(52.93m);
            TotalOwedIn(picture).Should().Be(CardChargeFilter.TotalOwed(_paypal, [.. _expenses, .. _transfers]));
        }
    }

    [Theory]
    [Trait("AC", "P74-F03-part-payments-23")]
    [InlineData(10, 10, 0)]
    [InlineData(15, 15, 0)]
    [InlineData(20, 15, 5)]
    public void LeftOverMoney_PaysEarlierStatementsBeforeCredit_AfterEverythingElse(decimal leftOver, decimal toEarlier, decimal credit)
    {
        EarlierStatementPaidFifteenShort();
        Charge(2026, 10, 20, 52.93m);
        var robertDyas = Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
        Charge(2026, 11, 10, 40m);
        var payment = Payment(2026, 11, 17, 195.87m + leftOver);

        var picture = PictureOn(2026, 11, 20);

        using (new AssertionScope())
        {
            List<CardPaymentLine> expectedLines =
            [
                new(CardPaymentLineKind.Statement, 52.93m, 2026, 11),
                new(CardPaymentLineKind.Offer, 102.94m, Offer: robertDyas, OfferOwedAfter: 0m),
                new(CardPaymentLineKind.NewPurchases, 40m, 2026, 12),
                new(CardPaymentLineKind.EarlierStatements, toEarlier)
            ];
            if (credit > 0m)
            {
                expectedLines.Add(new(CardPaymentLineKind.Credit, credit));
            }

            LinesOf(picture, payment).Should().Equal(expectedLines);
            picture.EarlierStatementsOwed.Should().Be(15m - toEarlier);
            picture.Credit.Should().Be(credit);
            TotalOwedIn(picture).Should().Be(CardChargeFilter.TotalOwed(_paypal, [.. _expenses, .. _transfers]));
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-23")]
    public void LeftOverMoney_PaysEarlierStatementsBeforeCredit_AcrossSeveralStatements()
    {
        Charge(2026, 8, 20, 60m);
        PreTrackingPayment(2026, 9, new DateOnly(2026, 9, 10), 45m);
        Charge(2026, 9, 20, 30m);
        PreTrackingPayment(2026, 10, new DateOnly(2026, 10, 10), 10m);
        var payment = Payment(2026, 11, 17, 20m);

        var picture = PictureOn(2026, 11, 20);

        using (new AssertionScope())
        {
            LinesOf(picture, payment).Should().Equal(new CardPaymentLine(CardPaymentLineKind.EarlierStatements, 20m));
            picture.EarlierStatementsOwed.Should().Be(15m);
        }
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-23")]
    public void LeftOverMoney_PaysEarlierStatementsBeforeCredit_SoTheNextStatementAsksForItsWholeBalance()
    {
        EarlierStatementPaidFifteenShort();
        Payment(2026, 11, 17, 15m);
        Charge(2026, 11, 20, 50m);

        StatementOf(PictureOn(2026, 12, 6), 2026, 12).RequiredAmount.Should().Be(50m);
    }

    [Fact]
    [Trait("AC", "P74-F03-part-payments-23")]
    public void LeftOverMoney_PaysEarlierStatementsBeforeCredit_WhenItComesFromARefundAfterThePayment()
    {
        EarlierStatementPaidFifteenShort();
        Charge(2026, 10, 20, 50m);
        Payment(2026, 10, 25, 50m);
        Charge(2026, 10, 28, -20m, "Refund");

        var picture = PictureOn(2026, 11, 20);

        using (new AssertionScope())
        {
            picture.EarlierStatementsOwed.Should().Be(0m);
            picture.Credit.Should().Be(5m);
        }
    }

    [Fact]
    public void LeftOverMoney_IsCredit_UntilTheEarlierStatementWasPaidShort()
    {
        var payment = Payment(2026, 10, 2, 20m);
        EarlierStatementPaidFifteenShort();

        var onThePaymentDate = PictureOn(2026, 10, 2);
        var afterwards = PictureOn(2026, 10, 10);

        using (new AssertionScope())
        {
            LinesOf(onThePaymentDate, payment).Should().Equal(new CardPaymentLine(CardPaymentLineKind.Credit, 20m));
            onThePaymentDate.Credit.Should().Be(20m);
            afterwards.EarlierStatementsOwed.Should().Be(0m);
            afterwards.Credit.Should().Be(5m);
        }
    }

    [Fact]
    public void StatementLeftShortByArrears_StaysShortUntilItIsPaid()
    {
        Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
        Charge(2026, 11, 20, 14.90m);
        Payment(2026, 12, 15, 14.90m);
        var missed = StatementOf(PictureOn(2027, 1, 6), 2026, 12);
        Payment(2027, 1, 7, 5m);
        var paid = StatementOf(PictureOn(2027, 1, 7), 2026, 12);

        using (new AssertionScope())
        {
            missed.RemainingRequired.Should().Be(5m);
            missed.Status.Should().Be(CardStatementStatus.Overdue);
            paid.AmountPaid.Should().Be(14.90m);
            paid.Status.Should().Be(CardStatementStatus.PaidLate);
        }
    }

    [Fact]
    public void Offers_ShowEndingSoonAndEndedUnpaid()
    {
        var endingSoon = Offer(2026, 9, 10, 120m, new DateOnly(2027, 1, 10), "Ending soon");
        var ended = Offer(2026, 9, 11, 130m, new DateOnly(2026, 12, 10), "Ended");
        var open = Offer(2026, 9, 12, 140m, new DateOnly(2027, 1, 11), "Open");

        var offers = PictureOn(2026, 12, 11).Offers;

        offers.Select(offer => (offer.Charge, offer.Status)).Should().Equal(
            (ended, CardOfferStatus.EndedUnpaid), (endingSoon, CardOfferStatus.EndingSoon), (open, CardOfferStatus.Open));
    }

    [Fact]
    public void CreditRefundToABank_UsesCreditFirstThenAddsToTheStatement()
    {
        Charge(2026, 10, 20, 50m);
        Payment(2026, 10, 25, 80m);
        var refundDate = new DateOnly(2026, 10, 28);
        _transfers.Add(Transfer.CreateCreditRefund(refundDate, _paypal, _barclays, 40m, null, refundDate));

        var picture = PictureOn(2026, 11, 20);

        using (new AssertionScope())
        {
            picture.Credit.Should().Be(0m);
            StatementOf(picture, 2026, 11).StandardBalance.Should().Be(10m);
            TotalOwedIn(picture).Should().Be(10m);
        }
    }

    [Fact]
    public void PayPalDecember2026_WithoutRefundApplications()
    {
        var robertDyas = Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
        Charge(2026, 11, 8, 19.76m);
        Charge(2026, 11, 14, 18.27m);
        Charge(2026, 11, 22, 14.90m);
        Charge(2026, 11, 28, 1.36m);
        Charge(2026, 12, 3, 58.95m);
        Payment(2026, 11, 30, 5m);

        var picture = PictureOn(2026, 12, 11);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 11).Should().BeEquivalentTo(new
            {
                StandardBalance = 0m,
                StatementBalance = 102.94m,
                MinimumPayment = 5m,
                RequiredAmount = 5m,
                AmountPaid = 5m,
                RemainingRequired = 0m,
                Status = CardStatementStatus.Paid
            });
            picture.Offers.Single().Should().BeEquivalentTo(
                new { Charge = robertDyas, AmountOwed = 97.94m, Status = CardOfferStatus.Open });
            StatementOf(picture, 2026, 12).Should().BeEquivalentTo(new
            {
                ClosingDate = new DateOnly(2026, 12, 5),
                DueDate = new ResolvedDueDate(new DateOnly(2026, 12, 30), CardDueDateSource.Calculated),
                StandardBalance = 113.24m,
                StatementBalance = 211.18m,
                MinimumPayment = 5m,
                MinimumPaymentSource = MinimumPaymentSource.Estimated,
                RequiredAmount = 113.24m,
                AmountPaid = 0m,
                RemainingRequired = 113.24m,
                Status = CardStatementStatus.Unpaid
            });
            StatementOf(picture, 2027, 1).Status.Should().Be(CardStatementStatus.Open);
            TotalOwedIn(picture).Should().Be(211.18m);
        }
    }

    [Fact]
    public void TotalOwed_EqualsTheBalance()
    {
        Charge(2026, 9, 20, 60m);
        var linked = Transfer.CreateStatementPayment(new DateOnly(2026, 10, 10), _barclays, _paypal, 60m, new DateOnly(2026, 10, 10));
        _transfers.Add(linked);
        StoredStatement(2026, 10).MarkPaidBy(linked.Id);
        Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
        Charge(2026, 10, 20, 52.93m);
        Charge(2026, 11, 10, -12.50m, "Refund");
        Charge(2026, 11, 20, 33.10m);
        Charge(2026, 12, 8, 7.45m);
        Payment(2026, 11, 17, 78.01m);
        Payment(2026, 12, 2, 40m);

        var picture = PictureOn(2026, 12, 11);

        using (new AssertionScope())
        {
            TotalOwedIn(picture).Should().Be(65.91m);
            TotalOwedIn(picture).Should().Be(CardChargeFilter.TotalOwed(_paypal, [.. _expenses, .. _transfers]));
        }
    }

    [Fact]
    public void For_CardWithoutRecords_HasNoStatements()
    {
        var picture = PictureOn(2026, 12, 11);

        using (new AssertionScope())
        {
            picture.Statements.Should().BeEmpty();
            TotalOwedIn(picture).Should().Be(0m);
        }
    }

    private Expense DecidedRefund(int year, int month, int day, decimal amount, params RefundTarget[] targets)
    {
        var refund = Charge(year, month, day, -amount, "Refund");
        refund.DecideRefund(targets);
        return refund;
    }

    private static CardOfferFigures OfferOf(CardPaymentPicture picture, Expense charge) =>
        picture.Offers.Single(offer => offer.Charge == charge);

    private void ShouldAddUpTo(decimal totalOwed, CardPaymentPicture picture)
    {
        TotalOwedIn(picture).Should().Be(totalOwed);
        CardChargeFilter.TotalOwed(_paypal, [.. _expenses, .. _transfers]).Should().Be(totalOwed);
    }

    private Expense OneHundredOnTheNovemberStatementAndAnOffer()
    {
        Charge(2026, 10, 20, 100m);
        return Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
    }

    [Theory]
    [Trait("AC", "P74-F05-refund-applications-09")]
    [InlineData(30, 70)]
    [InlineData(95, 5)]
    [InlineData(98, 5)]
    [InlineData(100, 5)]
    public void RefundOnAClosedStatement_LowersWhatItAsks_NeverBelowItsMinimum(decimal refund, decimal asked)
    {
        OneHundredOnTheNovemberStatementAndAnOffer();
        DecidedRefund(2026, 11, 10, refund, RefundTarget.ForStatement(2026, 11, refund));

        var onTime = StatementOf(PictureOn(2026, 11, 20), 2026, 11);
        var missed = StatementOf(PictureOn(2026, 12, 11), 2026, 11);

        using (new AssertionScope())
        {
            onTime.Should().BeEquivalentTo(new
            {
                RequiredAmount = 100m, AmountPaid = 0m, MinimumStillToPay = 5m, RemainingRequired = asked, StandardOwed = 100m - refund
            });
            missed.Should().BeEquivalentTo(new
            {
                RequiredAmount = 100m, AmountPaid = 0m, MinimumStillToPay = 5m, RemainingRequired = asked, Status = CardStatementStatus.Overdue
            });
        }
    }

    [Theory]
    [Trait("AC", "P74-F05-refund-applications-09")]
    [InlineData(20, 30, 50)]
    [InlineData(4, 96, 1)]
    [InlineData(5, 95, 0)]
    public void RefundOnAClosedStatement_LowersWhatItAsks_AfterAPayment(decimal payment, decimal refund, decimal asked)
    {
        OneHundredOnTheNovemberStatementAndAnOffer();
        Payment(2026, 11, 8, payment);
        DecidedRefund(2026, 11, 10, refund, RefundTarget.ForStatement(2026, 11, refund));

        var november = StatementOf(PictureOn(2026, 11, 20), 2026, 11);

        using (new AssertionScope())
        {
            november.AmountPaid.Should().Be(payment);
            november.RemainingRequired.Should().Be(asked);
        }
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-09")]
    public void RefundOnAClosedStatement_LowersWhatItAsks_OnlyWhenAppliedToIt()
    {
        var robertDyas = OneHundredOnTheNovemberStatementAndAnOffer();
        DecidedRefund(2026, 11, 10, 30m, RefundTarget.ForOffer(robertDyas.Id, 30m));
        DecidedRefund(2026, 11, 11, 40m);

        StatementOf(PictureOn(2026, 11, 20), 2026, 11).RemainingRequired.Should().Be(100m);
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-09")]
    public void RefundOnAMissedStatement_IsCountedOnceWithTheCreditAppliedToIt()
    {
        OneHundredOnTheNovemberStatementAndAnOffer();
        DecidedRefund(2026, 11, 10, 30m, RefundTarget.ForStatement(2026, 11, 30m));
        Charge(2026, 11, 12, -20m, "Undecided refund");

        var november = StatementOf(PictureOn(2026, 12, 11), 2026, 11);

        using (new AssertionScope())
        {
            november.StandardOwed.Should().Be(50m);
            november.RemainingRequired.Should().Be(50m);
        }
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-14")]
    public void RefundThatCoversAClosedStatement_LeavesItPaidWithNothingToPay()
    {
        Charge(2026, 10, 20, 60m);
        DecidedRefund(2026, 11, 10, 60m, RefundTarget.ForStatement(2026, 11, 60m));

        var picture = PictureOn(2026, 11, 20);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 11).Should().BeEquivalentTo(
                new { RemainingRequired = 0m, AmountPaid = 0m, Status = CardStatementStatus.Paid });
            picture.NextToPay.Should().BeNull();
            ShouldAddUpTo(0m, picture);
        }
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-04")]
    public void UndecidedRefund_WorksAsBefore()
    {
        Charge(2026, 11, 20, 50m);
        var robertDyas = Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
        var refund = Charge(2026, 11, 25, -20m, "Refund");

        var picture = PictureOn(2026, 12, 11);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 12).RequiredAmount.Should().Be(30m);
            OfferOf(picture, robertDyas).AmountOwed.Should().Be(102.94m);
            picture.Refunds.Should().Equal(new CardRefundFigures(refund, 0m));
            picture.Refunds.Single().Status.Should().Be(CardRefundStatus.NotDecided);
            ShouldAddUpTo(132.94m, picture);
        }
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-04")]
    public void RefundChoiceRemoved_GivesTheFiguresFromBeforeIt()
    {
        var robertDyas = OneHundredOnTheNovemberStatementAndAnOffer();
        var refund = Charge(2026, 11, 10, -30m, "Refund");
        var totalBefore = TotalOwedIn(PictureOn(2026, 12, 11));
        refund.DecideRefund([RefundTarget.ForOffer(robertDyas.Id, 10m)]);
        var totalDecided = TotalOwedIn(PictureOn(2026, 12, 11));

        refund.ClearRefundChoice();

        using (new AssertionScope())
        {
            totalBefore.Should().Be(172.94m);
            totalDecided.Should().Be(192.94m);
            ShouldAddUpTo(172.94m, PictureOn(2026, 12, 11));
            OfferOf(PictureOn(2026, 12, 11), robertDyas).AmountOwed.Should().Be(102.94m);
        }
    }

    [Fact]
    public void DecidedRefund_ReducesOnlyItsTargets_OnItsDate()
    {
        Charge(2026, 10, 20, 52.93m);
        var backmarket = Offer(2026, 10, 12, 108.20m, new DateOnly(2027, 1, 10), "Backmarket");
        var robertDyas = Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
        Charge(2026, 11, 8, 40m);
        var refund = DecidedRefund(2026, 11, 10, 60m, RefundTarget.ForOffer(robertDyas.Id, 25m), RefundTarget.ForStatement(2026, 12, 15m));

        var dayBefore = PictureOn(2026, 11, 9);
        var picture = PictureOn(2026, 11, 10);

        using (new AssertionScope())
        {
            OfferOf(dayBefore, robertDyas).AmountOwed.Should().Be(102.94m);
            StatementOf(dayBefore, 2026, 12).StandardBalance.Should().Be(40m);
            OfferOf(picture, robertDyas).AmountOwed.Should().Be(77.94m);
            StatementOf(picture, 2026, 12).StandardBalance.Should().Be(25m);
            OfferOf(picture, backmarket).AmountOwed.Should().Be(108.20m);
            StatementOf(picture, 2026, 11).RemainingRequired.Should().Be(52.93m);
            picture.Payments.Should().BeEmpty();
            picture.Refunds.Single().Should().Be(new CardRefundFigures(refund, 0m));
            picture.Refunds.Single().NotApplied.Should().Be(20m);
            picture.Refunds.Single().Status.Should().Be(CardRefundStatus.PartlyApplied);
            ShouldAddUpTo(264.07m, picture);
        }
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-05")]
    public void RefundLeftNotApplied_RaisesTheTotalOwedByItsWholeAmount()
    {
        Charge(2026, 11, 8, 40m);
        var refund = Charge(2026, 11, 10, -25m, "Refund");
        var totalBefore = TotalOwedIn(PictureOn(2026, 11, 20));

        refund.DecideRefund([]);

        var picture = PictureOn(2026, 11, 20);
        using (new AssertionScope())
        {
            totalBefore.Should().Be(15m);
            picture.Refunds.Single().Should().Be(new CardRefundFigures(refund, 0m));
            picture.Refunds.Single().NotApplied.Should().Be(25m);
            picture.Refunds.Single().Status.Should().Be(CardRefundStatus.NotApplied);
            ShouldAddUpTo(40m, picture);
        }
    }

    [Theory]
    [InlineData(2026, 11, 10)]
    [InlineData(2026, 12, 1)]
    public void RefundToCardCredit_WhileAStatementOwes_PaysItOnTheRefundDate(int year, int month, int day)
    {
        Charge(2026, 10, 20, 30m);
        DecidedRefund(2026, 11, 10, 30m, RefundTarget.ForCardCredit(30m));

        StatementOf(PictureOn(year, month, day), 2026, 11).Status.Should().Be(CardStatementStatus.Paid);
    }

    [Theory]
    [Trait("AC", "P74-F05-refund-applications-09")]
    [InlineData(11, 10, 11, 20, 0, 30, 70)]
    [InlineData(11, 10, 11, 20, 0, 100, 5)]
    [InlineData(11, 10, 11, 20, 20, 30, 50)]
    [InlineData(11, 10, 11, 20, 5, 95, 0)]
    [InlineData(11, 10, 12, 11, 0, 30, 70)]
    [InlineData(11, 10, 12, 11, 0, 100, 5)]
    [InlineData(12, 8, 12, 11, 0, 30, 70)]
    [InlineData(12, 8, 12, 11, 0, 100, 5)]
    public void RefundToCardCredit_PayingAClosedStatement_AsksForTheSameAsARefundAppliedToIt(
        int refundMonth, int refundDay, int month, int day, decimal payment, decimal refund, decimal asked)
    {
        OneHundredOnTheNovemberStatementAndAnOffer();
        if (payment > 0m)
        {
            Payment(2026, 11, 8, payment);
        }

        var decided = DecidedRefund(2026, refundMonth, refundDay, refund, RefundTarget.ForStatement(2026, 11, refund));
        var appliedToIt = PictureOn(2026, month, day);
        decided.DecideRefund([RefundTarget.ForCardCredit(refund)]);

        var sentToCredit = PictureOn(2026, month, day);

        using (new AssertionScope())
        {
            StatementOf(sentToCredit, 2026, 11).Should().BeEquivalentTo(new
            {
                RequiredAmount = 100m, AmountPaid = payment, RemainingRequired = asked, StandardOwed = 100m - payment - refund
            });
            sentToCredit.Statements.Should().Equal(appliedToIt.Statements);
            sentToCredit.Credit.Should().Be(0m);
            ShouldAddUpTo(202.94m - payment - refund, sentToCredit);
        }
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-09")]
    public void ExcessRefund_PayingAClosedStatement_LowersWhatItAsks()
    {
        OneHundredOnTheNovemberStatementAndAnOffer();
        var refund = DecidedRefund(2026, 11, 10, 30m, RefundTarget.ForOffer(Guid.NewGuid(), 30m));

        var picture = PictureOn(2026, 11, 20);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 11).RemainingRequired.Should().Be(70m);
            picture.Refunds.Single().Should().Be(new CardRefundFigures(refund, 30m));
            ShouldAddUpTo(172.94m, picture);
        }
    }

    [Fact]
    public void RefundToCardCredit_AfterOtherCreditThatWasWaiting_CountsOnlyItsOwnMoney()
    {
        Payment(2026, 10, 8, 40m);
        OneHundredOnTheNovemberStatementAndAnOffer();
        DecidedRefund(2026, 11, 10, 30m, RefundTarget.ForCardCredit(30m));

        var picture = PictureOn(2026, 11, 20);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 11).Should().BeEquivalentTo(new { RequiredAmount = 60m, RemainingRequired = 30m });
            ShouldAddUpTo(132.94m, picture);
        }
    }

    [Fact]
    public void RefundsOnTheSameDay_ReachTheirTargetsBeforeAnyOfThemBecomesCredit()
    {
        Charge(2026, 10, 20, 60m);
        for (var i = 0; i < 10; i++)
        {
            DecidedRefund(2026, 11, 10, 5m, RefundTarget.ForCardCredit(5m));
        }

        DecidedRefund(2026, 11, 10, 60m, RefundTarget.ForStatement(2026, 11, 60m));

        var picture = PictureOn(2026, 11, 10);

        using (new AssertionScope())
        {
            picture.Refunds.Should().OnlyContain(figures => figures.Excess == 0m);
            picture.Credit.Should().Be(50m);
        }
    }

    [Fact]
    public void RefundToCardCredit_PaysTheStatementThatClosesNext()
    {
        var refund = DecidedRefund(2026, 11, 10, 30m, RefundTarget.ForCardCredit(30m));
        Charge(2026, 11, 20, 50m);

        var onTheDate = PictureOn(2026, 11, 10);
        var closed = PictureOn(2026, 12, 11);

        using (new AssertionScope())
        {
            onTheDate.Credit.Should().Be(30m);
            onTheDate.Refunds.Single().Should().Be(new CardRefundFigures(refund, 0m));
            onTheDate.Refunds.Single().Status.Should().Be(CardRefundStatus.Applied);
            StatementOf(closed, 2026, 12).RequiredAmount.Should().Be(20m);
            closed.Credit.Should().Be(0m);
            ShouldAddUpTo(20m, closed);
        }
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-10")]
    public void ExcessRefund_BecomesCredit()
    {
        var robertDyas = Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
        var refund = DecidedRefund(2026, 11, 10, 102.94m, RefundTarget.ForOffer(robertDyas.Id, 102.94m));
        var statusBefore = PictureOn(2026, 11, 20).Refunds.Single().Status;
        Payment(2026, 11, 8, 50m);

        var picture = PictureOn(2026, 11, 20);

        using (new AssertionScope())
        {
            statusBefore.Should().Be(CardRefundStatus.Applied);
            OfferOf(picture, robertDyas).Status.Should().Be(CardOfferStatus.PaidOff);
            picture.Credit.Should().Be(50m);
            picture.Refunds.Single().Should().Be(new CardRefundFigures(refund, 50m));
            picture.Refunds.Single().Status.Should().Be(CardRefundStatus.Check);
            ShouldAddUpTo(-50m, picture);
        }
    }

    [Theory]
    [InlineData("purchase left out")]
    [InlineData("purchase dated later")]
    [InlineData("statement without records")]
    [InlineData("statement closed before tracking")]
    public void RefundWhoseTargetOwesNothing_BecomesCreditAndDoesNotFail(string scenario)
    {
        Charge(2026, 9, 20, 60m);
        PreTrackingPayment(2026, 10, new DateOnly(2026, 10, 10), 60m);
        var target = scenario switch
        {
            "purchase left out" => RefundTarget.ForOffer(Guid.NewGuid(), 30m),
            "purchase dated later" => RefundTarget.ForOffer(Offer(2026, 11, 11, 99m, RobertDyasEnd).Id, 30m),
            "statement without records" => RefundTarget.ForStatement(2026, 1, 30m),
            _ => RefundTarget.ForStatement(2026, 10, 30m)
        };
        DecidedRefund(2026, 11, 10, 30m, target);

        var picture = PictureOn(2026, 11, 10);

        using (new AssertionScope())
        {
            picture.Credit.Should().Be(30m);
            picture.Refunds.Single().Status.Should().Be(CardRefundStatus.Check);
            picture.Refunds.Single().Excess.Should().Be(30m);
        }
    }

    [Fact]
    public void RefundAndPaymentOnTheSameDay_TheRefundIsAppliedFirst()
    {
        var robertDyas = Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
        var payment = Payment(2026, 11, 10, 10m);
        DecidedRefund(2026, 11, 10, 100m, RefundTarget.ForOffer(robertDyas.Id, 100m));

        var picture = PictureOn(2026, 11, 10);

        using (new AssertionScope())
        {
            picture.Refunds.Single().Excess.Should().Be(0m);
            LinesOf(picture, payment).Should().Equal(
                new CardPaymentLine(CardPaymentLineKind.Offer, 2.94m, Offer: robertDyas, OfferOwedAfter: 0m),
                new CardPaymentLine(CardPaymentLineKind.Credit, 7.06m));
        }
    }

    [Fact]
    public void SeveralRefundsOnTheSameDay_AreAppliedInTheOrderOfTheirIds()
    {
        Charge(2026, 10, 20, 60m);
        Expense[] refunds =
        [
            DecidedRefund(2026, 11, 10, 40m, RefundTarget.ForStatement(2026, 11, 40m)),
            DecidedRefund(2026, 11, 10, 40m, RefundTarget.ForStatement(2026, 11, 40m))
        ];
        var first = refunds.MinBy(refund => refund.Id)!;

        var picture = PictureOn(2026, 11, 10);

        using (new AssertionScope())
        {
            picture.Refunds.Select(figures => figures.Excess).Should().Equal(0m, 20m);
            picture.Refunds[0].Refund.Should().BeSameAs(first);
            picture.Credit.Should().Be(20m);
            ShouldAddUpTo(-20m, picture);
        }
    }

    [Fact]
    public void RefundOnAStatementClosedBeforeTracking_HasNoFigures()
    {
        Charge(2026, 9, 20, -60m, "Refund");
        PreTrackingPayment(2026, 10, new DateOnly(2026, 10, 10), 45m);

        PictureOn(2026, 11, 20).Refunds.Should().BeEmpty();
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-15")]
    public void PayPalDecember2026_WithRefundApplications()
    {
        var backmarket = Offer(2026, 10, 12, 108.20m, new DateOnly(2027, 1, 10), "Backmarket");
        var robertDyas = Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
        Charge(2026, 11, 8, 19.76m);
        Charge(2026, 11, 8, 18.27m);
        Charge(2026, 11, 18, 14.90m);
        Charge(2026, 11, 24, 1.36m);
        Charge(2026, 11, 25, 58.95m);
        var wayfair = Offer(2026, 11, 27, 192.99m, new DateOnly(2027, 3, 27), "Wayfair");
        DecidedRefund(2026, 12, 4, 192.99m, RefundTarget.ForOffer(wayfair.Id, 192.99m));
        DecidedRefund(2026, 11, 8, 18.27m, RefundTarget.ForOffer(backmarket.Id, 18.27m));
        DecidedRefund(2026, 11, 9, 11.92m, RefundTarget.ForOffer(backmarket.Id, 11.92m));
        Payment(2026, 11, 17, 78.01m);
        Payment(2026, 11, 30, 5m);

        var picture = PictureOn(2026, 12, 11);

        using (new AssertionScope())
        {
            OfferOf(picture, backmarket).Status.Should().Be(CardOfferStatus.PaidOff);
            OfferOf(picture, wayfair).Status.Should().Be(CardOfferStatus.PaidOff);
            OfferOf(picture, robertDyas).AmountOwed.Should().Be(97.94m);
            StatementOf(picture, 2026, 11).Should().BeEquivalentTo(
                new { RequiredAmount = 5m, AmountPaid = 83.01m, Status = CardStatementStatus.Paid });
            StatementOf(picture, 2026, 12).Should().BeEquivalentTo(new
            {
                StandardBalance = 113.24m,
                StatementBalance = 211.18m,
                MinimumPayment = 5m,
                MinimumPaymentSource = MinimumPaymentSource.Estimated,
                RequiredAmount = 113.24m,
                DueDate = new ResolvedDueDate(new DateOnly(2026, 12, 30), CardDueDateSource.Calculated)
            });
            ShouldAddUpTo(211.18m, picture);
        }
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-03")]
    public void RefundLeftNotApplied_LeavesExistingCreditWhereItWas()
    {
        Payment(2026, 11, 8, 60m);
        var offer = Offer(2026, 11, 10, 102.94m, new DateOnly(2027, 3, 10));
        Charge(2026, 11, 12, 80m);
        var withoutTheRefund = PictureOn(2026, 12, 11);
        DecidedRefund(2026, 11, 20, 25m);

        var picture = PictureOn(2026, 12, 11);

        using (new AssertionScope())
        {
            StatementOf(picture, 2026, 12).RequiredAmount.Should().Be(20m);
            OfferOf(picture, offer).AmountOwed.Should().Be(102.94m);
            picture.Statements.Should().Equal(withoutTheRefund.Statements);
            picture.Offers.Should().Equal(withoutTheRefund.Offers);
            picture.Credit.Should().Be(withoutTheRefund.Credit);
            ShouldAddUpTo(122.94m, picture);
        }
    }

    private Expense PotWithdrawalCharge(int year, int month, int day, decimal value)
    {
        var charge = Expense.Create(new DateOnly(year, month, day), "Dentist", value, _extras, null, _paypal, operationId: Guid.NewGuid());
        _expenses.Add(charge);
        return charge;
    }

    private static IReadOnlyList<Expense> CoveredBy(CardPaymentPicture picture, Transfer payment) =>
        picture.Payments.Single(allocation => allocation.Payment == payment).CoveredWithdrawals;

    private Expense NovemberStatementWithAPotWithdrawal()
    {
        Charge(2026, 10, 20, 82.40m);
        return PotWithdrawalCharge(2026, 10, 25, 30.84m);
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-02")]
    public void CoveredWithdrawals_StatementPaidInFull_AreOnThatPaymentEvenWithAnOpenOffer()
    {
        Offer(2026, 10, 10, 102.94m, RobertDyasEnd);
        var withdrawal = NovemberStatementWithAPotWithdrawal();
        PotWithdrawalCharge(2026, 11, 10, 12m);
        var payment = Payment(2026, 11, 17, 113.24m);

        CoveredBy(PictureOn(2026, 11, 20), payment).Should().Equal(withdrawal);
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-04")]
    public void CoveredWithdrawals_StatementPaidInTwoPayments_AreOnTheOneThatCompletesIt()
    {
        var withdrawal = NovemberStatementWithAPotWithdrawal();
        var partial = Payment(2026, 11, 17, 50m);
        var completing = Payment(2026, 11, 20, 63.24m);
        var later = Payment(2026, 11, 22, 10m);

        var picture = PictureOn(2026, 11, 25);

        using (new AssertionScope())
        {
            CoveredBy(picture, partial).Should().BeEmpty();
            CoveredBy(picture, completing).Should().Equal(withdrawal);
            CoveredBy(picture, later).Should().BeEmpty();
        }
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-06")]
    public void CoveredWithdrawals_PaidBeforeClosing_StayCoveredAfterALaterPurchase()
    {
        var withdrawal = NovemberStatementWithAPotWithdrawal();
        var payment = Payment(2026, 10, 28, 113.24m);
        Charge(2026, 11, 2, 20m);

        using (new AssertionScope())
        {
            CoveredBy(PictureOn(2026, 11, 3), payment).Should().Equal(withdrawal);
            CoveredBy(PictureOn(2026, 11, 20), payment).Should().Equal(withdrawal);
        }
    }

    [Fact]
    public void CoveredWithdrawals_DatedAfterThePayment_WaitForTheNextOne()
    {
        Charge(2026, 10, 20, 82.40m);
        var early = Payment(2026, 10, 24, 82.40m);
        var withdrawal = PotWithdrawalCharge(2026, 10, 25, 30.84m);
        var next = Payment(2026, 10, 25, 30.84m);

        var picture = PictureOn(2026, 10, 30);

        using (new AssertionScope())
        {
            CoveredBy(picture, early).Should().BeEmpty();
            CoveredBy(picture, next).Should().Equal(withdrawal);
        }
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-07")]
    public void CoveredWithdrawals_StatementCompletedByARefund_WaitForTheNextPayment()
    {
        var withdrawal = NovemberStatementWithAPotWithdrawal();
        var before = Payment(2026, 11, 8, 50m);
        DecidedRefund(2026, 11, 10, 63.24m, RefundTarget.ForStatement(2026, 11, 63.24m));
        var next = Payment(2026, 12, 1, 5m);

        var picture = PictureOn(2026, 12, 2);

        using (new AssertionScope())
        {
            CoveredBy(picture, before).Should().BeEmpty();
            CoveredBy(picture, next).Should().Equal(withdrawal);
        }
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-07")]
    public void CoveredWithdrawals_StatementCompletedByCardCredit_WaitForTheNextPayment()
    {
        var overpaid = Payment(2026, 10, 10, 200m);
        var withdrawal = NovemberStatementWithAPotWithdrawal();
        var next = Payment(2026, 11, 17, 5m);

        var picture = PictureOn(2026, 11, 20);

        using (new AssertionScope())
        {
            CoveredBy(picture, overpaid).Should().BeEmpty();
            CoveredBy(picture, next).Should().Equal(withdrawal);
        }
    }

    [Fact]
    public void CoveredWithdrawals_StatementClosedBeforeTracking_AreOnNoPayment()
    {
        NovemberStatementWithAPotWithdrawal();
        PreTrackingPayment(2026, 11, new DateOnly(2026, 11, 10), 113.24m);
        Payment(2026, 11, 17, 50m);

        PictureOn(2026, 11, 20).Payments.Should().ContainSingle().Which.CoveredWithdrawals.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CoveredWithdrawals_FollowRefundApplications(bool appliedToTheStatement)
    {
        var withdrawal = NovemberStatementWithAPotWithdrawal();
        DecidedRefund(2026, 11, 10, 63.24m, appliedToTheStatement ? [RefundTarget.ForStatement(2026, 11, 63.24m)] : []);
        var payment = Payment(2026, 11, 17, 50m);

        CoveredBy(PictureOn(2026, 11, 20), payment).Should().Equal(appliedToTheStatement ? [withdrawal] : []);
    }
}
