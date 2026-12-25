using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class CardBreakdownServiceTests
{
    private const string SpanName = "CashFlow.CardBreakdownService.GetCardBreakdown";

    private static readonly DateTimeOffset FifteenthOfNovember = new(2026, 11, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly StubCashFlowRepository _repository = new();
    private readonly RecordingTelemetryTracer _tracer = new();
    private readonly RecordingLogger<CardBreakdownService> _logger = new();
    private readonly Account _barclays = TestAccounts.Bank("Barclays");
    private readonly Account _paypal;
    private readonly CardBreakdownService _sut;

    public CardBreakdownServiceTests()
    {
        _paypal = TestAccounts.SeedTrackedPaypal(_repository, _barclays, Category.Create("Extras"));
        _sut = new(_repository, TestClock.At(FifteenthOfNovember), _tracer, _logger);
    }

    private void AddSecondPaidRecordOfOctober()
    {
        var paidOn = new DateOnly(2026, 11, 10);
        var linked = Transfer.CreateStatementPayment(paidOn, _barclays, _paypal, 12.34m, paidOn);
        var duplicate = CardStatement.Create(_paypal, 2026, 10);
        duplicate.MarkPaidBy(linked.Id);
        _repository.Transfers.Add(linked);
        _repository.CardStatements.AddRange([CardStatement.Create(_paypal, 2026, 10), duplicate]);
    }

    [Fact]
    public void GetBreakdown_MapsTheAmountToPayAndEachLine()
    {
        var offer = _repository.Expenses.Single(expense => expense.Description == "Robert Dyas");

        var breakdown = _sut.GetBreakdown(_paypal.Id);

        using (new AssertionScope())
        {
            breakdown.Should().BeEquivalentTo(
                new
                {
                    Currency = "GBP",
                    TotalOwed = 97.86m,
                    AddsUp = true,
                    ToPay = new { Year = 2026, Month = 11, DueDate = new DateOnly(2026, 11, 30), Amount = 5m, MinimumPayment = 5m },
                    Lines = new object[]
                    {
                        new
                        {
                            Kind = "Offer",
                            Amount = 77.86m,
                            Year = 2026,
                            Month = 10,
                            DueDate = (DateOnly?)null,
                            ExpenseId = offer.Id,
                            Description = "Robert Dyas",
                            PurchaseDate = new DateOnly(2026, 10, 4),
                            OfferEndDate = new DateOnly(2027, 2, 4),
                            DaysLeft = 81
                        },
                        new { Kind = "NewPurchases", Amount = 20m, Year = 2026, Month = 12, DueDate = (DateOnly?)null, ExpenseId = (Guid?)null }
                    }
                },
                options => options.WithStrictOrdering());
            breakdown.Warnings.Should().BeEmpty();
            _tracer.ShouldHaveSucceededSpan(SpanName).Attributes[TelemetryAttributeKeys.EntityId].Should().Be(_paypal.Id.ToString());
            _logger.Entries.Should().NotContain(entry => entry.Level >= LogLevel.Warning);
        }
    }

    [Fact]
    public void GetBreakdown_LinesThatDoNotAddUp_AreReturnedAndLoggedWithoutAmounts()
    {
        AddSecondPaidRecordOfOctober();

        var breakdown = _sut.GetBreakdown(_paypal.Id);

        using (new AssertionScope())
        {
            breakdown.AddsUp.Should().BeFalse();
            breakdown.TotalOwed.Should().Be(85.52m);
            breakdown.Lines.Select(line => line.Amount).Should().Equal(77.86m, 20m);
            _logger.Entries.Should().ContainSingle(entry => entry.Level == LogLevel.Warning)
                .Which.Message.Should().Be($"GetCardBreakdown: the lines of card {_paypal.Id} don't add up to its balance");
        }
    }

    [Theory]
    [Trait("AC", "P74-F04-balance-breakdown-14")]
    [InlineData(true)]
    [InlineData(false)]
    public void GetBreakdown_AccountThatDoesNotTrackPartPayments_IsRefused(bool isCard)
    {
        var account = isCard ? TestAccounts.CreditCard("Amex") : _barclays;
        _repository.Accounts.Add(account);

        var act = () => _sut.GetBreakdown(account.Id);

        act.Should().Throw<ArgumentException>().WithMessage("Only a card that tracks part payments has a breakdown.");
        _tracer.ShouldHaveFailedSpan<ArgumentException>(SpanName);
    }

    [Fact]
    public void GetBreakdown_UnknownAccount_IsNotFound()
    {
        var act = () => _sut.GetBreakdown(Guid.NewGuid());

        act.Should().Throw<KeyNotFoundException>();
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>(SpanName);
    }
}
