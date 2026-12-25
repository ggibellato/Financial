using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class CardRefundServiceTests
{
    private const string GetSpan = "CashFlow.CardRefundService.GetRefundApplication";
    private const string ApplySpan = "CashFlow.CardRefundService.ApplyRefund";
    private const string RemoveSpan = "CashFlow.CardRefundService.RemoveRefundChoice";
    private const string NotApplicableMessage = "Only a refund on a card that tracks part payments can be applied.";
    private const string TargetNotAllowedMessage = "This refund can't be applied there.";

    private static readonly DateOnly Today = new(2026, 12, 15);
    private static readonly DateOnly RefundDate = new(2026, 12, 8);

    private readonly StubCashFlowRepository _repository = new();
    private readonly FakeCreditCardCalendarSyncService _calendarSync = new();
    private readonly RecordingTelemetryTracer _tracer = new();
    private readonly RecordingLogger<CardRefundService> _logger = new();
    private readonly Account _barclays = TestAccounts.Bank("Barclays");
    private readonly Account _paypal = TestAccounts.TrackedPaypal();
    private readonly Category _extras = Category.Create("Extras");
    private readonly Expense _robertDyas;
    private readonly Expense _refund;
    private readonly CardRefundService _sut;

    public CardRefundServiceTests()
    {
        _repository.Accounts.AddRange([_barclays, _paypal]);
        _robertDyas = AddExpense(_paypal, new DateOnly(2026, 10, 4), 102.94m, "Robert Dyas");
        _robertDyas.SetOfferEndDate(new DateOnly(2027, 2, 5));
        AddExpense(_paypal, new DateOnly(2026, 12, 2), 60m, "Tesco");
        AddExpense(_paypal, new DateOnly(2026, 12, 7), 10m, "Boots");
        _refund = AddExpense(_paypal, RefundDate, -80m, "SHEIN refund");
        _sut = new(
            _repository,
            _calendarSync,
            TestClock.At(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero)),
            _tracer,
            _logger);
    }

    private Expense AddExpense(Account card, DateOnly date, decimal value, string description)
    {
        var expense = Expense.Create(date, description, value, _extras, null, card);
        _repository.Expenses.Add(expense);
        return expense;
    }

    private static RefundTargetUpdateDTO Statement(int year, int? month, decimal amount) =>
        new() { Kind = "Statement", Year = year, Month = month, Amount = amount };

    private static RefundTargetUpdateDTO DecemberStatement(decimal amount) => Statement(2026, 12, amount);

    private static RefundTargetUpdateDTO JanuaryPurchases(decimal amount) =>
        new() { Kind = "NewPurchases", Year = 2027, Month = 1, Amount = amount };

    private static RefundTargetUpdateDTO Offer(Guid chargeId, decimal amount) => new() { Kind = "Offer", ChargeId = chargeId, Amount = amount };

    private static RefundTargetUpdateDTO Credit(decimal amount) => new() { Kind = "Credit", Amount = amount };

    private Task<RefundApplicationDTO> ApplyAsync(params RefundTargetUpdateDTO[] targets) =>
        _sut.ApplyAsync(_refund.Id, new RefundApplicationUpdateDTO { Targets = targets });

    [Fact]
    public void Get_NotDecided_ListsEveryTargetWithItsSuggestion()
    {
        var application = _sut.GetApplication(_refund.Id);

        using (new AssertionScope())
        {
            application.Should().BeEquivalentTo(
                new RefundApplicationDTO
                {
                    ExpenseId = _refund.Id,
                    Currency = "GBP",
                    RefundAmount = 80m,
                    Status = "NotDecided",
                    NotApplied = 0m,
                    Targets =
                    [
                        new() { Kind = "Statement", Year = 2026, Month = 12, Owed = 60m, SuggestedAmount = 60m },
                        new()
                        {
                            Kind = "Offer", ChargeId = _robertDyas.Id, Description = "Robert Dyas", OfferEndDate = new DateOnly(2027, 2, 5),
                            Owed = 102.94m, SuggestedAmount = 20m
                        },
                        new() { Kind = "NewPurchases", Year = 2027, Month = 1, Owed = 10m, SuggestedAmount = 0m },
                        new() { Kind = "Credit", SuggestedAmount = 0m }
                    ]
                },
                options => options.WithStrictOrdering());
            _tracer.ShouldHaveSucceededSpan(GetSpan).Attributes[TelemetryAttributeKeys.EntityId].Should().Be(_refund.Id.ToString());
        }
    }

    [Fact]
    public async Task Get_ChosenTargetsThatOweNothingAnyMore_AreStillListedBeforeCardCredit()
    {
        await ApplyAsync(DecemberStatement(55m), Offer(_robertDyas.Id, 15m), JanuaryPurchases(10m));
        _repository.Transfers.Add(Transfer.CreateCardPayment(new DateOnly(2026, 12, 7), _barclays, _paypal, 200m, null, Today));

        var application = _sut.GetApplication(_refund.Id);

        using (new AssertionScope())
        {
            application.Status.Should().Be("Check");
            application.Targets.Should().BeEquivalentTo(
                new RefundApplicationTargetDTO[]
                {
                    new() { Kind = "Statement", Year = 2026, Month = 12, Owed = 0m, SuggestedAmount = 0m, AppliedAmount = 55m },
                    new()
                    {
                        Kind = "Offer", ChargeId = _robertDyas.Id, Description = "Robert Dyas", OfferEndDate = new DateOnly(2027, 2, 5),
                        Owed = 0m, SuggestedAmount = 0m, AppliedAmount = 15m
                    },
                    new() { Kind = "NewPurchases", Year = 2027, Month = 1, Owed = 0m, SuggestedAmount = 0m, AppliedAmount = 10m },
                    new() { Kind = "Credit", SuggestedAmount = 80m }
                },
                options => options.WithStrictOrdering());
        }
    }

    [Fact]
    public async Task Get_CardWithNoClosingDay_AMonthIsNewPurchasesUntilItEnds()
    {
        _paypal.SetStatementSchedule(null);
        AddExpense(_paypal, new DateOnly(2026, 11, 3), 5m, "Argos");
        await ApplyAsync(Statement(2026, 11, 5m), DecemberStatement(10m));
        _repository.Transfers.Add(Transfer.CreateCardPayment(new DateOnly(2026, 12, 7), _barclays, _paypal, 200m, null, Today));

        _sut.GetApplication(_refund.Id).Targets.Where(target => target.AppliedAmount is not null).Select(target => (target.Kind, target.Month))
            .Should().Equal(("Statement", 11), ("NewPurchases", 12));
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-03")]
    public async Task Apply_EditedAmounts_StoresThemSavesOnceAndSyncsTheCard()
    {
        var application = await ApplyAsync(DecemberStatement(45m), Offer(_robertDyas.Id, 15m), Credit(8.50m));

        using (new AssertionScope())
        {
            _refund.RefundTargets.Should().Equal(
                RefundTarget.ForStatement(2026, 12, 45m), RefundTarget.ForOffer(_robertDyas.Id, 15m), RefundTarget.ForCardCredit(8.50m));
            application.Should().BeEquivalentTo(new { Status = "PartlyApplied", NotApplied = 11.50m });
            application.Targets.Select(target => (target.Kind, target.SuggestedAmount, target.AppliedAmount)).Should().Equal(
                ("Statement", 60m, 45m), ("Offer", 20m, 15m), ("NewPurchases", 0m, null), ("Credit", 0m, 8.50m));
            _repository.SaveChangesCallCount.Should().Be(1);
            _calendarSync.TriggeredCreditCardIds.Should().Equal(_paypal.Id);
            _tracer.ShouldHaveSucceededSpan(ApplySpan).Attributes[TelemetryAttributeKeys.EntityId].Should().Be(_refund.Id.ToString());
        }
    }

    [Fact]
    public async Task Apply_AgainWithFewerTargets_ReplacesTheEarlierChoice()
    {
        await ApplyAsync(DecemberStatement(60m), Offer(_robertDyas.Id, 20m));

        var application = await ApplyAsync(Offer(_robertDyas.Id, 80m));

        using (new AssertionScope())
        {
            _refund.RefundTargets.Should().Equal(RefundTarget.ForOffer(_robertDyas.Id, 80m));
            application.Should().BeEquivalentTo(new { Status = "Applied", NotApplied = 0m });
        }
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-03")]
    public async Task LeaveNotApplied_StoresAnEmptyChoice()
    {
        var application = await ApplyAsync();

        using (new AssertionScope())
        {
            _refund.RefundTargets.Should().BeEmpty();
            application.Should().BeEquivalentTo(new { Status = "NotApplied", NotApplied = 80m });
            application.Targets.Should().OnlyContain(target => target.AppliedAmount == null);
            _calendarSync.TriggeredCreditCardIds.Should().Equal(_paypal.Id);
        }
    }

    [Theory]
    [Trait("AC", "P74-F05-refund-applications-06")]
    [InlineData("more than the refund", "You can apply at most £80.00 of this refund.")]
    [InlineData("more than the statement owes", "December statement only owes £60.00.")]
    [InlineData("zero", "Enter an amount greater than 0, or untick the row.")]
    [InlineData("three decimals", "Enter an amount greater than 0, or untick the row.")]
    [InlineData("a purchase that isn't on the card", TargetNotAllowedMessage)]
    [InlineData("a statement that owes nothing", TargetNotAllowedMessage)]
    [InlineData("the same target twice", TargetNotAllowedMessage)]
    [InlineData("an unknown kind", TargetNotAllowedMessage)]
    [InlineData("a statement without its month", TargetNotAllowedMessage)]
    [InlineData("a purchase without its id", TargetNotAllowedMessage)]
    [InlineData("an empty entry", TargetNotAllowedMessage)]
    [InlineData("a month that doesn't exist", "The statement month is not a valid month.")]
    public async Task Apply_Rejects_AndKeepsTheEarlierChoice(string choice, string message)
    {
        _refund.DecideRefund([RefundTarget.ForCardCredit(10m)]);

        var act = () => ApplyAsync(choice switch
        {
            "more than the refund" => [DecemberStatement(60m), Credit(20.01m)],
            "more than the statement owes" => [DecemberStatement(60.01m)],
            "zero" => [DecemberStatement(0m)],
            "three decimals" => [Credit(5.005m)],
            "a purchase that isn't on the card" => [Offer(Guid.NewGuid(), 5m)],
            "a statement that owes nothing" => [Statement(2026, 11, 5m)],
            "the same target twice" => [DecemberStatement(5m), DecemberStatement(6m)],
            "an unknown kind" => [new() { Kind = "Elsewhere", Amount = 5m }],
            "a statement without its month" => [Statement(2026, null, 5m)],
            "a purchase without its id" => [new() { Kind = "Offer", Amount = 5m }],
            "an empty entry" => [null!],
            "a month that doesn't exist" => [Statement(2026, 13, 5m)],
            _ => throw new ArgumentOutOfRangeException(nameof(choice))
        });

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(message);
        using (new AssertionScope())
        {
            _refund.RefundTargets.Should().Equal(RefundTarget.ForCardCredit(10m));
            ShouldHaveRefused<ArgumentException>(ApplySpan);
        }
    }

    [Fact]
    public async Task Apply_OnAnInactiveCard_IsRefused_ButItsChoiceCanBeRemoved()
    {
        await ApplyAsync(Credit(10m));
        _paypal.SetActive(false);

        var act = () => ApplyAsync(Credit(20m));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Credit card 'Paypal Credit' is inactive and cannot be used for new entries.");
        (await _sut.RemoveChoiceAsync(_refund.Id)).Status.Should().Be("NotDecided");
    }

    [Fact]
    public async Task Apply_SaveFails_DoesNotSyncTheCalendar()
    {
        _repository.ThrowOnNextSave = true;

        var act = () => ApplyAsync(Credit(10m));

        await act.Should().ThrowAsync<InvalidOperationException>();
        using (new AssertionScope())
        {
            _calendarSync.TriggeredCreditCardIds.Should().BeEmpty();
            _tracer.ShouldHaveFailedSpan<InvalidOperationException>(ApplySpan);
        }
    }

    [Fact]
    [Trait("AC", "P74-F05-refund-applications-07")]
    public async Task Remove_MakesTheRefundNotDecidedAgain()
    {
        var before = _sut.GetApplication(_refund.Id);
        await ApplyAsync(DecemberStatement(60m));

        var application = await _sut.RemoveChoiceAsync(_refund.Id);

        using (new AssertionScope())
        {
            _refund.RefundTargets.Should().BeNull();
            application.Should().BeEquivalentTo(before);
            _repository.SaveChangesCallCount.Should().Be(2);
            _calendarSync.TriggeredCreditCardIds.Should().Equal(_paypal.Id, _paypal.Id);
            _tracer.ShouldHaveSucceededSpan(RemoveSpan).Attributes[TelemetryAttributeKeys.EntityId].Should().Be(_refund.Id.ToString());
        }
    }

    [Fact]
    public async Task Remove_WithNoChoice_WritesNothing()
    {
        var application = await _sut.RemoveChoiceAsync(_refund.Id);

        using (new AssertionScope())
        {
            application.Status.Should().Be("NotDecided");
            _repository.SaveChangesCallCount.Should().Be(0);
            _calendarSync.TriggeredCreditCardIds.Should().BeEmpty();
        }
    }

    [Theory]
    [Trait("AC", "P74-F05-refund-applications-08")]
    [InlineData(GetSpan)]
    [InlineData(ApplySpan)]
    [InlineData(RemoveSpan)]
    public async Task Get_OnAnUntrackedCard_IsRefused(string spanName)
    {
        var amex = TestAccounts.CreditCard("Amex");
        _repository.Accounts.Add(amex);
        var refund = AddExpense(amex, RefundDate, -80m, "Refund");

        var act = () => CallAsync(spanName, refund.Id);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(NotApplicableMessage);
        ShouldHaveRefused<ArgumentException>(spanName);
    }

    [Theory]
    [InlineData(GetSpan)]
    [InlineData(ApplySpan)]
    [InlineData(RemoveSpan)]
    public async Task ARefundOnAStatementClosedBeforeTracking_IsRefused(string spanName)
    {
        var october = CardStatement.Create(_paypal, 2026, 10);
        october.MarkPaidBy(Guid.NewGuid());
        _repository.CardStatements.Add(october);
        var refund = AddExpense(_paypal, new DateOnly(2026, 10, 2), -5m, "Refund");

        var act = () => CallAsync(spanName, refund.Id);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage(NotApplicableMessage);
        ShouldHaveRefused<ArgumentException>(spanName);
    }

    [Theory]
    [InlineData(GetSpan)]
    [InlineData(ApplySpan)]
    [InlineData(RemoveSpan)]
    public async Task AnUnknownExpense_IsNotFound(string spanName)
    {
        var act = () => CallAsync(spanName, Guid.NewGuid());

        await act.Should().ThrowAsync<KeyNotFoundException>().WithMessage("Expense '*' was not found.");
        ShouldHaveRefused<KeyNotFoundException>(spanName);
    }

    private Task<RefundApplicationDTO> CallAsync(string spanName, Guid expenseId) => spanName switch
    {
        GetSpan => Task.FromResult(_sut.GetApplication(expenseId)),
        ApplySpan => _sut.ApplyAsync(expenseId, new RefundApplicationUpdateDTO { Targets = [] }),
        _ => _sut.RemoveChoiceAsync(expenseId)
    };

    private void ShouldHaveRefused<TException>(string spanName) where TException : Exception
    {
        _repository.SaveChangesCallCount.Should().Be(0);
        _calendarSync.TriggeredCreditCardIds.Should().BeEmpty();
        _tracer.ShouldHaveFailedSpan<TException>(spanName);
        _logger.Entries.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Level = LogLevel.Information, Exception = (Exception?)null });
    }

    [Fact]
    [Trait("AC", "P74-F06-pot-withdrawals-07")]
    public async Task RefundChoice_SyncsThePotWithdrawals_OfTheStatementItCompletes()
    {
        TestPotWithdrawals.SeedOnCard(_repository, _paypal, 20m, new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 1));

        await ApplyAsync(DecemberStatement(80m));
        var recordedByTheRefund = TestPotWithdrawals.RecordedIn(_repository);
        var paymentDate = new DateOnly(2026, 12, 10);
        _repository.Transfers.Add(Transfer.CreateCardPayment(paymentDate, _barclays, _paypal, 5m, null, Today));
        await ApplyAsync(DecemberStatement(80m));
        var recordedWithTheNextPayment = TestPotWithdrawals.RecordedIn(_repository);
        await _sut.RemoveChoiceAsync(_refund.Id);

        using (new AssertionScope())
        {
            recordedByTheRefund.Should().BeEmpty();
            recordedWithTheNextPayment.Select(entry => (entry.Value, entry.PaymentSourceAccount, entry.Date)).Should().Equal((-20m, _barclays, paymentDate));
            TestPotWithdrawals.RecordedIn(_repository).Should().BeEmpty();
        }
    }
}
