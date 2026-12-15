using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Domain.Tests.Rules;

[Trait("Category", "Unit")]
public class CardDueDateTests
{
    private readonly Account _amex = TestAccounts.CreditCard("BA Amex");
    private readonly Account _visa = TestAccounts.CreditCard("Platinum Visa 8003");
    private readonly Category _groceries = Category.Create("Mercado");

    private static CardStatement Statement(Account card, int year, int month, DateOnly? dueDate = null)
    {
        var statement = CardStatement.Create(card, year, month);
        statement.SetDueDate(dueDate);
        return statement;
    }

    private static CardStatementLedgerMonth LedgerMonth(CardStatementLedgerStatus status, int month = 10) =>
        new(2026, month, null, 0m, 0m, 0m, 0m, null, status);

    private static DateOnly? DueDateOf(Account card, IEnumerable<CardStatement> statements) =>
        CardDueDate.For(card, [], statements, [], new DateOnly(2026, 12, 12))?.DueDate;

    private static Account CardWithSchedule(int closingDay, int? dueDays)
    {
        var card = TestAccounts.CreditCard("Paypal Credit");
        card.SetStatementSchedule(StatementSchedule.Create(closingDay, dueDays));
        return card;
    }

    private Expense Charge(Account card, DateOnly date) =>
        Expense.Create(date, "Charge", 40m, _groceries, null, card);

    [Fact]
    public void For_SeveralDatedStatements_ReturnsTheLatestByYearThenMonth()
    {
        var statements = new[]
        {
            Statement(_amex, 2026, 11, new DateOnly(2026, 11, 18)),
            Statement(_amex, 2027, 1, new DateOnly(2027, 1, 18)),
            Statement(_amex, 2026, 12, new DateOnly(2026, 12, 18))
        };

        DueDateOf(_amex, statements).Should().Be(new DateOnly(2027, 1, 18));
    }

    [Fact]
    public void For_LaterStatementWithoutADate_IsSkipped()
    {
        var statements = new[]
        {
            Statement(_amex, 2026, 11, new DateOnly(2026, 11, 18)),
            Statement(_amex, 2026, 12)
        };

        DueDateOf(_amex, statements).Should().Be(new DateOnly(2026, 11, 18));
    }

    [Fact]
    public void FirstOpenStatementMonth_IsTheMonthAfterTheLatestDatedStatement()
    {
        var statements = new[]
        {
            Statement(_amex, 2026, 11, new DateOnly(2026, 11, 18)),
            Statement(_amex, 2026, 12, new DateOnly(2026, 12, 18)),
            Statement(_amex, 2027, 1)
        };

        CardDueDate.FirstOpenStatementMonth(_amex, statements).Should().Be(new DateOnly(2027, 1, 1));
    }

    [Fact]
    public void FirstOpenStatementMonth_AfterADecemberStatement_IsJanuaryOfTheNextYear()
    {
        var statements = new[] { Statement(_amex, 2026, 12, new DateOnly(2026, 12, 31)) };

        CardDueDate.FirstOpenStatementMonth(_amex, statements).Should().Be(new DateOnly(2027, 1, 1));
    }

    [Fact]
    public void FirstOpenStatementMonth_SkipsLaterClosedStatementsWithoutADueDate()
    {
        var settledNovember = Statement(_amex, 2026, 11);
        settledNovember.SettleWithoutPayment(new DateOnly(2026, 11, 20), new DateOnly(2026, 12, 1));
        var statements = new[] { Statement(_amex, 2026, 10, new DateOnly(2026, 10, 18)), settledNovember };

        CardDueDate.FirstOpenStatementMonth(_amex, statements).Should().Be(new DateOnly(2026, 12, 1));
    }

    [Fact]
    public void FirstOpenStatementMonth_NoDatedStatementForTheCard_IsNull()
    {
        var statements = new[]
        {
            Statement(_amex, 2026, 11),
            Statement(_visa, 2026, 11, new DateOnly(2026, 11, 5))
        };

        CardDueDate.FirstOpenStatementMonth(_amex, statements).Should().BeNull();
    }

    [Fact]
    public void For_OtherCardsDatedStatement_IsIgnored()
    {
        var statements = new[]
        {
            Statement(_visa, 2026, 12, new DateOnly(2026, 12, 5)),
            Statement(_amex, 2026, 11, new DateOnly(2026, 11, 18))
        };

        DueDateOf(_amex, statements).Should().Be(new DateOnly(2026, 11, 18));
    }

    [Fact]
    public void For_NoStatementWithADate_ReturnsNull()
    {
        var statements = new[] { Statement(_amex, 2026, 11), Statement(_visa, 2026, 11, new DateOnly(2026, 11, 5)) };

        DueDateOf(_amex, statements).Should().BeNull();
    }

    [Fact]
    public void SetOn_DateInTheStatementsMonth_SetsItClearsTheCardsLaterDatesAndLeavesEarlierOnes()
    {
        var september = Statement(_amex, 2026, 9, new DateOnly(2026, 9, 18));
        var october = Statement(_amex, 2026, 10, new DateOnly(2026, 10, 18));
        var november = Statement(_amex, 2026, 11, new DateOnly(2026, 11, 18));
        var otherCard = Statement(_visa, 2026, 11, new DateOnly(2026, 11, 5));

        CardDueDate.SetOn(_amex, [september, october, november, otherCard], october, new DateOnly(2026, 10, 25));

        new[] { september.DueDate, october.DueDate, november.DueDate, otherCard.DueDate }.Should().Equal(
            new DateOnly(2026, 9, 18), new DateOnly(2026, 10, 25), null, new DateOnly(2026, 11, 5));
    }

    [Fact]
    public void SetOn_LaterStatementIsPaid_ClearsItsDateToo()
    {
        var october = Statement(_amex, 2026, 10);
        var november = Statement(_amex, 2026, 11, new DateOnly(2026, 11, 18));
        november.MarkPaidBy(Guid.NewGuid());

        CardDueDate.SetOn(_amex, [october, november], october, new DateOnly(2026, 10, 25));

        november.DueDate.Should().BeNull();
    }

    [Theory]
    [InlineData(2026, 11, 1)]
    [InlineData(2026, 9, 30)]
    [InlineData(2025, 10, 25)]
    public void SetOn_DateOutsideTheStatementsMonth_IsRefusedAndChangesNothing(int year, int month, int day)
    {
        var october = Statement(_amex, 2026, 10, new DateOnly(2026, 10, 18));
        var november = Statement(_amex, 2026, 11, new DateOnly(2026, 11, 18));

        var act = () => CardDueDate.SetOn(_amex, [october, november], october, new DateOnly(year, month, day));

        act.Should().Throw<ArgumentException>().WithMessage("The due date must be in October 2026.");
        new[] { october.DueDate, november.DueDate }.Should().Equal(new DateOnly(2026, 10, 18), new DateOnly(2026, 11, 18));
    }

    [Theory]
    [InlineData(CardStatementLedgerStatus.Unpaid)]
    [InlineData(CardStatementLedgerStatus.NothingDue)]
    public void EnsureDueDateAllowed_RowThatIsNotPaid_IsAccepted(CardStatementLedgerStatus status)
    {
        var act = () => CardDueDate.EnsureDueDateAllowed(_amex, LedgerMonth(status), new DateOnly(2026, 10, 25));

        act.Should().NotThrow();
    }

    [Fact]
    public void EnsureDueDateAllowed_PaidRow_IsRefused()
    {
        var act = () => CardDueDate.EnsureDueDateAllowed(_amex, LedgerMonth(CardStatementLedgerStatus.Paid), null);

        act.Should().Throw<ArgumentException>().WithMessage("The October 2026 statement is paid, so its due date can't change.");
    }

    [Fact]
    public void EnsureDueDateAllowed_DateOutsideTheMonth_IsRefused()
    {
        var act = () => CardDueDate.EnsureDueDateAllowed(_amex, LedgerMonth(CardStatementLedgerStatus.Unpaid), new DateOnly(2026, 11, 1));

        act.Should().Throw<ArgumentException>().WithMessage("The due date must be in October 2026.");
    }

    [Fact]
    public void For_WithoutDueDays_ReturnsTheLatestTypedDateWithItsStatementMonth()
    {
        var statements = new[]
        {
            Statement(_amex, 2026, 10, new DateOnly(2026, 10, 18)),
            Statement(_amex, 2026, 11, new DateOnly(2026, 11, 18))
        };

        CardDueDate.For(_amex, [], statements, [], new DateOnly(2026, 12, 12))
            .Should().Be(new CardDueDateEntry(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 18)));
    }

    [Fact]
    public void ResolveFor_TypedDate_WinsOverTheCalculatedOne()
    {
        var card = CardWithSchedule(5, 25);
        var november = Statement(card, 2026, 11, new DateOnly(2026, 11, 29));

        CardDueDate.ResolveFor(card, 2026, 11, november)
            .Should().Be(new ResolvedDueDate(new DateOnly(2026, 11, 29), CardDueDateSource.FromStatement));
    }

    [Fact]
    public void ResolveFor_NoTypedDate_IsTheClosingDatePlusTheDueDays()
    {
        var card = CardWithSchedule(5, 25);

        CardDueDate.ResolveFor(card, 2026, 11, Statement(card, 2026, 11))
            .Should().Be(new ResolvedDueDate(new DateOnly(2026, 11, 30), CardDueDateSource.Calculated));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(5)]
    public void ResolveFor_NoTypedDateAndNoDueDays_IsNull(int? closingDay)
    {
        var card = closingDay is { } day ? CardWithSchedule(day, null) : _amex;

        CardDueDate.ResolveFor(card, 2026, 11, null).Should().BeNull();
    }

    [Fact]
    public void For_WithDueDays_IsTheOldestClosedUnpaidStatementElseTheNextToClose()
    {
        var card = CardWithSchedule(5, 25);
        var expenses = new[] { Charge(card, new DateOnly(2026, 10, 2)), Charge(card, new DateOnly(2026, 11, 3)) };
        var october = Statement(card, 2026, 10);
        october.MarkPaidBy(Guid.NewGuid());
        var november = Statement(card, 2026, 11);
        var today = new DateOnly(2026, 11, 12);

        var whileNovemberIsUnpaid = CardDueDate.For(card, expenses, [october, november], [], today);
        november.MarkPaidBy(Guid.NewGuid());
        var onceNovemberIsPaid = CardDueDate.For(card, expenses, [october, november], [], today);

        whileNovemberIsUnpaid.Should().Be(new CardDueDateEntry(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30)));
        onceNovemberIsPaid.Should().Be(new CardDueDateEntry(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 30)));
    }

    [Fact]
    public void TrackedCard_UsesTheOldestStatementStillShort()
    {
        var card = CardWithSchedule(5, 25);
        card.SetZeroPercentOffers(ZeroPercentOfferRule.Create(99m, 4));
        card.SetMinimumPayment(MinimumPaymentRule.Create(2m, 5m));
        var bank = TestAccounts.Bank("Barclays");
        var expenses = new[] { Charge(card, new DateOnly(2026, 10, 20)) };
        var today = new DateOnly(2026, 12, 12);
        var payment = Transfer.CreateCardPayment(new DateOnly(2026, 11, 17), bank, card, 40m, null, today);

        var whileNovemberIsShort = CardDueDate.For(card, expenses, [], [], today);
        var onceNovemberIsPaid = CardDueDate.For(card, expenses, [], [payment], today);
        var paidAfterTheNextClosing = Transfer.CreateCardPayment(new DateOnly(2026, 12, 10), bank, card, 40m, null, today);
        var onceNovemberIsPaidLate = CardDueDate.For(card, expenses, [], [paidAfterTheNextClosing], today);

        using (new AssertionScope())
        {
            whileNovemberIsShort.Should().Be(new CardDueDateEntry(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30)));
            onceNovemberIsPaid.Should().Be(new CardDueDateEntry(new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 30)));
            onceNovemberIsPaidLate.Should().Be(onceNovemberIsPaid);
        }
    }

    [Fact]
    public void For_WithDueDays_StatementNotYetClosed_IsTheNextToClose()
    {
        var card = CardWithSchedule(20, 25);
        var expenses = new[] { Charge(card, new DateOnly(2026, 11, 3)) };

        CardDueDate.For(card, expenses, [], [], new DateOnly(2026, 11, 12))
            .Should().Be(new CardDueDateEntry(new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 15)));
    }

    [Fact]
    public void For_WithDueDays_TypedDateOfTheChosenStatementWins()
    {
        var card = CardWithSchedule(5, 25);
        var expenses = new[] { Charge(card, new DateOnly(2026, 11, 3)) };
        var november = Statement(card, 2026, 11, new DateOnly(2026, 11, 28));

        CardDueDate.For(card, expenses, [november], [], new DateOnly(2026, 11, 12))
            .Should().Be(new CardDueDateEntry(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 28)));
    }

    [Fact]
    public void DueDateWindow_WithoutAClosingDay_IsTheStatementsMonth()
    {
        CardDueDate.DueDateWindow(_amex, 2026, 2).Should().Be((new DateOnly(2026, 2, 1), new DateOnly(2026, 2, 28)));
    }

    [Fact]
    public void DueDateWindow_WithAClosingDay_IsTheDayAfterClosingToSixtyDaysLater()
    {
        CardDueDate.DueDateWindow(CardWithSchedule(20, null), 2026, 11).Should().Be((new DateOnly(2026, 11, 21), new DateOnly(2027, 1, 19)));
    }

    [Theory]
    [InlineData(2026, 12, 10, true)]
    [InlineData(2026, 11, 21, true)]
    [InlineData(2027, 1, 19, true)]
    [InlineData(2026, 11, 20, false)]
    [InlineData(2027, 1, 20, false)]
    public void EnsureDueDateAllowed_CardWithClosingDay20_AcceptsOnlyTheWindow(int year, int month, int day, bool allowed)
    {
        var act = () => CardDueDate.EnsureDueDateAllowed(
            CardWithSchedule(20, null), LedgerMonth(CardStatementLedgerStatus.Unpaid, month: 11), new DateOnly(year, month, day));

        if (allowed)
            act.Should().NotThrow();
        else
            act.Should().Throw<ArgumentException>().WithMessage("The due date must be between 21 November 2026 and 19 January 2027.");
    }

    [Fact]
    public void SetOn_WithDueDays_SetsOnlyThatStatement()
    {
        var card = CardWithSchedule(5, 25);
        var november = Statement(card, 2026, 11);
        var december = Statement(card, 2026, 12, new DateOnly(2026, 12, 28));

        CardDueDate.SetOn(card, [november, december], november, new DateOnly(2026, 12, 1));

        new[] { november.DueDate, december.DueDate }.Should().Equal(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 28));
    }

    [Fact]
    public void SetOn_WithAClosingDay_RefusesADateOutsideTheWindow()
    {
        var card = CardWithSchedule(5, 25);
        var november = Statement(card, 2026, 11);

        var act = () => CardDueDate.SetOn(card, [november], november, new DateOnly(2026, 11, 5));

        act.Should().Throw<ArgumentException>().WithMessage("The due date must be between 6 November 2026 and 4 January 2027.");
        november.DueDate.Should().BeNull();
    }

    [Fact]
    public void FirstOpenStatementMonth_WithClosingDay_IsTheMonthAfterTheLatestPaidOrSettled()
    {
        var card = CardWithSchedule(5, null);
        var october = Statement(card, 2026, 10);
        october.MarkPaidBy(Guid.NewGuid());
        var november = Statement(card, 2026, 11);
        november.SettleWithoutPayment(new DateOnly(2026, 11, 20), new DateOnly(2026, 12, 1));
        var december = Statement(card, 2026, 12, new DateOnly(2026, 12, 30));

        CardDueDate.FirstOpenStatementMonth(card, [october, november, december]).Should().Be(new DateOnly(2026, 12, 1));
    }

    [Fact]
    public void FirstOpenStatementMonth_WithClosingDayAndNothingPaid_IsNull()
    {
        var card = CardWithSchedule(5, 25);

        CardDueDate.FirstOpenStatementMonth(card, [Statement(card, 2026, 11, new DateOnly(2026, 11, 30))]).Should().BeNull();
    }
}
