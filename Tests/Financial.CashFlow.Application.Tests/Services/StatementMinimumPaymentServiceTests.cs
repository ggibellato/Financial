using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class StatementMinimumPaymentServiceTests
{
    private const string SpanName = "CashFlow.StatementMinimumPaymentService.SetMinimumPayment";

    private readonly StubCashFlowRepository _repository = new(seedDefaultBanks: true);
    private readonly FakeCreditCardCalendarSyncService _calendarSync = new();
    private readonly RecordingTelemetryTracer _tracer = new();
    private readonly Category _groceries = Category.Create("Mercado");
    private readonly Account _paypal = TestAccounts.CreditCard("Paypal Credit", zeroPercentOffers: ZeroPercentOfferRule.Create(99m, 4));
    private readonly StatementMinimumPaymentService _sut;

    public StatementMinimumPaymentServiceTests()
    {
        _repository.Accounts.Add(_paypal);
        AddChargeInvoiced(_paypal, 9);
        AddChargeInvoiced(_paypal, 10);
        _sut = new(_repository, _calendarSync, TestClock.At(), _tracer, new RecordingLogger<StatementMinimumPaymentService>());
    }

    private void AddChargeInvoiced(Account card, int month) =>
        _repository.Expenses.Add(Expense.Create(
            new DateOnly(2026, month, 2), "Charge", 30m, _groceries, null, card, invoiceDate: new DateOnly(2026, month, 1)));

    private CardStatement StoredStatement(int month, decimal? minimumPayment = null)
    {
        var statement = CardStatement.Create(_paypal, 2026, month);
        statement.SetMinimumPayment(minimumPayment);
        _repository.CardStatements.Add(statement);
        return statement;
    }

    private Task SetAsync(decimal? minimumPayment, Guid? accountId = null, int month = 9) =>
        _sut.SetMinimumPaymentAsync(accountId ?? _paypal.Id, 2026, month, new StatementMinimumPaymentUpdateDTO { MinimumPayment = minimumPayment });

    private void ShouldHaveRefused<TException>() where TException : Exception
    {
        _repository.SaveChangesCallCount.Should().Be(0);
        _calendarSync.TriggeredCreditCardIds.Should().BeEmpty();
        _tracer.ShouldHaveFailedSpan<TException>(SpanName);
    }

    [Fact]
    public async Task SetMinimumPaymentAsync_StoredStatement_SetsItSavesAndSyncsOnce()
    {
        var september = StoredStatement(9);

        await SetAsync(7.50m);

        using (new AssertionScope())
        {
            september.MinimumPayment.Should().Be(7.50m);
            _repository.SaveChangesCallCount.Should().Be(1);
            _calendarSync.TriggeredCreditCardIds.Should().Equal(_paypal.Id);
            _tracer.ShouldHaveSucceededSpan(SpanName).Attributes[TelemetryAttributeKeys.EntityId].Should().Be(_paypal.Id.ToString());
        }
    }

    [Fact]
    public async Task SetMinimumPaymentAsync_ListedMonthWithoutAStatement_CreatesItWithTheMinimum()
    {
        await SetAsync(0m);

        var created = _repository.CardStatements.Should().ContainSingle().Which;
        (created.Year, created.Month, created.IsPaid, created.MinimumPayment).Should().Be((2026, 9, false, 0m));
    }

    [Fact]
    public async Task SetMinimumPaymentAsync_Clearing_ClearsOnlyThatStatement()
    {
        var september = StoredStatement(9, 7.50m);
        var october = StoredStatement(10, 8m);

        await SetAsync(null);

        using (new AssertionScope())
        {
            september.MinimumPayment.Should().BeNull();
            october.MinimumPayment.Should().Be(8m);
            _repository.SaveChangesCallCount.Should().Be(1);
        }
    }

    [Fact]
    public async Task SetMinimumPaymentAsync_ClearingAMonthWithNoStatement_WritesNothing()
    {
        await SetAsync(null);

        using (new AssertionScope())
        {
            _repository.CardStatements.Should().BeEmpty();
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveSucceededSpan(SpanName);
        }
    }

    [Theory]
    [InlineData("-0.01")]
    [InlineData("10000.01")]
    [InlineData("7.505")]
    public async Task SetMinimumPaymentAsync_OutOfRange_IsRefusedWithoutCreatingTheStatement(string amount)
    {
        var act = () => SetAsync(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture));

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Enter an amount from 0.00 to 10,000.00 with up to 2 decimal places.");
        using (new AssertionScope())
        {
            _repository.CardStatements.Should().BeEmpty();
            ShouldHaveRefused<ArgumentException>();
        }
    }

    [Theory]
    [InlineData(7)]
    [InlineData(null)]
    public async Task SetMinimumPaymentAsync_StatementClosedBeforeTracking_IsRefused(int? amount)
    {
        StoredStatement(9).MarkPaidBy(Guid.NewGuid());

        var act = () => SetAsync(amount);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("This statement closed before tracking started.");
        ShouldHaveRefused<ArgumentException>();
    }

    [Fact]
    public async Task SetMinimumPaymentAsync_UntrackedCard_IsRefused()
    {
        var amex = TestAccounts.CreditCard("BA Amex");
        _repository.Accounts.Add(amex);
        AddChargeInvoiced(amex, 9);

        var act = () => SetAsync(7m, amex.Id);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Only a card that tracks part payments has a minimum payment.");
        ShouldHaveRefused<ArgumentException>();
    }

    [Fact]
    public async Task SetMinimumPaymentAsync_AccountThatIsNotACard_IsRefused()
    {
        var act = () => SetAsync(7m, _repository.Accounts.First(account => account.Name == "Barclays").Id);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Barclays is not a card account.");
        ShouldHaveRefused<ArgumentException>();
    }

    [Fact]
    public async Task SetMinimumPaymentAsync_InactiveCard_IsRefused()
    {
        var inactive = TestAccounts.CreditCard("Old Visa", isActive: false);
        _repository.Accounts.Add(inactive);

        var act = () => SetAsync(7m, inactive.Id);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("Old Visa is inactive.");
        ShouldHaveRefused<ArgumentException>();
    }

    [Fact]
    public async Task SetMinimumPaymentAsync_UnknownAccount_IsRefused()
    {
        var act = () => SetAsync(7m, Guid.NewGuid());

        await act.Should().ThrowAsync<KeyNotFoundException>().WithMessage("Account '*' was not found.");
        ShouldHaveRefused<KeyNotFoundException>();
    }

    [Fact]
    public async Task SetMinimumPaymentAsync_MonthTheStatementsTabDoesNotList_IsRefused()
    {
        var act = () => SetAsync(7m, month: 8);

        await act.Should().ThrowAsync<KeyNotFoundException>().WithMessage("Card statement '2026-08' was not found.");
        ShouldHaveRefused<KeyNotFoundException>();
    }
}
