using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Application.Tests.TestHelpers;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Logging.Abstractions;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class InvestmentSnapshotServiceTests
{
    private static readonly int CurrentYear = TestClock.Today.Year;
    private static readonly int PastYear = CurrentYear - 5;
    private static readonly Microsoft.Extensions.Logging.ILogger<InvestmentSnapshotService> Logger = NullLogger<InvestmentSnapshotService>.Instance;

    private readonly StubCashFlowRepository _repository;
    private readonly RecordingTelemetryTracer _tracer;
    private readonly InvestmentSnapshotService _sut;

    public InvestmentSnapshotServiceTests()
    {
        _repository = CreateRepository();
        _tracer = new RecordingTelemetryTracer();
        _sut = CreateService();
    }

    private InvestmentSnapshotService CreateService(StubCashFlowRepository? repository = null) =>
        new(repository ?? _repository, TestClock.At(), _tracer, Logger);

    [Fact]
    public void GetSnapshotsForMonth_NothingRecorded_ListsEveryActiveAccountAtZeroAndSavesNothing()
    {
        var result = _sut.GetSnapshotsForMonth(CurrentYear, 7);

        using (new AssertionScope())
        {
            result.Should().HaveCount(11);
            result.Should().OnlyContain(s => s.Value == 0m && s.Year == CurrentYear && s.Month == 7);
            _repository.InvestmentSnapshots.Should().BeEmpty();
            _repository.SaveChangesCallCount.Should().Be(0);
            _tracer.ShouldHaveSucceededSpan("CashFlow.InvestmentSnapshotService.GetSnapshotsForMonth");
        }
    }

    [Fact]
    public void GetSnapshotsForMonth_MarksTheSixLiabilityAccountsCorrectly()
    {
        var result = _sut.GetSnapshotsForMonth(CurrentYear, 7);

        using (new AssertionScope())
        {
            result.Where(s => s.IsLiability).Should().HaveCount(6);
            result.Should().ContainSingle(s => s.AccountName == "PlatinumVisa8003" && s.IsLiability);
            result.Should().ContainSingle(s => s.AccountName == "ReservasPessoais" && s.IsLiability);
            result.Should().ContainSingle(s => s.AccountName == "ChaseSave" && !s.IsLiability);
        }
    }

    [Fact]
    public void GetSnapshotsForMonth_SomeAccountsRecorded_KeepsTheAccountOrder()
    {
        var last = _repository.InvestmentAccounts[^1];
        _repository.InvestmentSnapshots.Add(InvestmentSnapshot.Create(last, CurrentYear, 7, 100m));

        var result = _sut.GetSnapshotsForMonth(CurrentYear, 7);

        using (new AssertionScope())
        {
            result.Select(s => s.AccountId).Should().Equal(_repository.InvestmentAccounts.Select(a => a.Id));
            result[^1].Value.Should().Be(100m);
        }
    }

    [Fact]
    public void GetSnapshotsForMonth_CurrentYear_HidesTheExistingSnapshotOfAnInactiveAccount()
    {
        var inactive = InvestmentAccount.Create("ClosedSaver", isActive: false, isLiability: false);
        _repository.InvestmentAccounts.Add(inactive);
        _repository.InvestmentSnapshots.Add(InvestmentSnapshot.Create(inactive, CurrentYear, 7, 100m));

        var result = _sut.GetSnapshotsForMonth(CurrentYear, 7);

        using (new AssertionScope())
        {
            result.Should().HaveCount(11);
            result.Should().NotContain(s => s.AccountId == inactive.Id);
        }
    }

    [Fact]
    public void GetSnapshotsForMonth_PastYearWithNoExistingData_ReturnsEmptyNotAllAccounts()
    {
        var result = _sut.GetSnapshotsForMonth(PastYear, 7);

        result.Should().BeEmpty();
        _repository.InvestmentSnapshots.Should().BeEmpty();
    }

    [Fact]
    public void GetSnapshotsForMonth_PastYearWithSomeAccountsPresent_ReturnsOnlyThose()
    {
        var chaseSave = _repository.InvestmentAccounts.First(a => a.Name == "ChaseSave");
        _repository.InvestmentSnapshots.Add(InvestmentSnapshot.Create(chaseSave, PastYear, 7, 100m));

        var result = _sut.GetSnapshotsForMonth(PastYear, 7);

        result.Should().ContainSingle().Which.AccountName.Should().Be("ChaseSave");
    }

    [Fact]
    public async Task SaveSnapshotValueAsync_NoSnapshotYet_CreatesOneForThatAccountOnly()
    {
        var chaseSave = _repository.InvestmentAccounts.Single(a => a.Name == "ChaseSave");

        var result = await _sut.SaveSnapshotValueAsync(CurrentYear, 7, chaseSave.Id, new InvestmentSnapshotValueUpdateDTO { Value = 500m });

        using (new AssertionScope())
        {
            result.Value.Should().Be(500m);
            var created = _repository.InvestmentSnapshots.Should().ContainSingle().Subject;
            (created.Account.Id, created.Year, created.Month, created.Value).Should().Be((chaseSave.Id, CurrentYear, 7, 500m));
            _repository.SaveChangesCallCount.Should().Be(1);
            _tracer.ShouldHaveSucceededSpan("CashFlow.InvestmentSnapshotService.SaveSnapshotValue").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(created.Id.ToString());
        }
    }

    [Fact]
    public async Task SaveSnapshotValueAsync_SnapshotExists_UpdatesItAndLeavesOtherMonthsAndAccounts()
    {
        var chaseSave = _repository.InvestmentAccounts.Single(a => a.Name == "ChaseSave");
        var other = _repository.InvestmentAccounts.Single(a => a.Name == "PlatinumVisa8003");
        var july = InvestmentSnapshot.Create(chaseSave, CurrentYear, 7, 1m);
        var august = InvestmentSnapshot.Create(chaseSave, CurrentYear, 8, 2m);
        var julyLastYear = InvestmentSnapshot.Create(chaseSave, CurrentYear - 1, 7, 3m);
        var otherJuly = InvestmentSnapshot.Create(other, CurrentYear, 7, 4m);
        _repository.InvestmentSnapshots.AddRange([otherJuly, julyLastYear, august, july]);

        await _sut.SaveSnapshotValueAsync(CurrentYear, 7, chaseSave.Id, new InvestmentSnapshotValueUpdateDTO { Value = -42.5m });

        using (new AssertionScope())
        {
            _repository.InvestmentSnapshots.Should().HaveCount(4);
            july.Value.Should().Be(-42.5m);
            august.Value.Should().Be(2m);
            julyLastYear.Value.Should().Be(3m);
            otherJuly.Value.Should().Be(4m);
        }
    }

    [Fact]
    public async Task SaveSnapshotValueAsync_UnknownAccount_ThrowsKeyNotFoundException()
    {
        var act = async () => await _sut.SaveSnapshotValueAsync(CurrentYear, 7, Guid.NewGuid(), new InvestmentSnapshotValueUpdateDTO { Value = 10m });

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>("CashFlow.InvestmentSnapshotService.SaveSnapshotValue");
    }

    [Fact]
    public async Task SaveSnapshotValueAsync_AccountNotTrackedThatYear_IsRefusedAndSavesNothing()
    {
        var chaseSave = _repository.InvestmentAccounts.Single(a => a.Name == "ChaseSave");

        var act = async () => await _sut.SaveSnapshotValueAsync(PastYear, 7, chaseSave.Id, new InvestmentSnapshotValueUpdateDTO { Value = 10m });

        await act.Should().ThrowAsync<ArgumentException>().WithMessage($"ChaseSave is not tracked in {PastYear}.");
        _repository.SaveChangesCallCount.Should().Be(0);
        _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.InvestmentSnapshotService.SaveSnapshotValue");
    }

    [Fact]
    public async Task SaveSnapshotValueAsync_InactiveAccountWithASnapshotThatMonth_UpdatesIt()
    {
        var inactive = InvestmentAccount.Create("ClosedSaver", isActive: false, isLiability: false);
        var snapshot = InvestmentSnapshot.Create(inactive, CurrentYear, 7, 100m);
        _repository.InvestmentAccounts.Add(inactive);
        _repository.InvestmentSnapshots.Add(snapshot);

        await _sut.SaveSnapshotValueAsync(CurrentYear, 7, inactive.Id, new InvestmentSnapshotValueUpdateDTO { Value = 0m });

        snapshot.Value.Should().Be(0m);
    }

    private static StubCashFlowRepository CreateRepository()
    {
        var repository = new StubCashFlowRepository();
        SeededInvestmentAccounts.SeedInto(repository);
        return repository;
    }

    #region GetSuggestionsForMonth

    private static (StubCashFlowRepository Repository, InvestmentSnapshotService Service, Account Card, InvestmentAccount CreditCardAccount, InvestmentAccount ReserveAccount, InvestmentAccount NoneAccount) CreateSuggestionsFixture()
    {
        var repository = new StubCashFlowRepository(seedDefaultPots: true, seedDefaultCreditCards: true);
        var card = repository.CardAccounts.First(c => c.Name == "BarclaysPlatinumVisa8003");

        var creditCardAccount = InvestmentAccount.Create(
            "PlatinumVisa8003", isActive: true, isLiability: true, InvestmentAccountSource.CreditCard, card);
        var reserveAccount = InvestmentAccount.Create(
            "ReservasPessoais", isActive: true, isLiability: true, InvestmentAccountSource.PotsAccountTotal, potsAccount: repository.EnsureReserva());
        var noneAccount = InvestmentAccount.Create("ChaseSave", isActive: true, isLiability: false);

        repository.InvestmentAccounts.AddRange([creditCardAccount, reserveAccount, noneAccount]);

        var tracer = new RecordingTelemetryTracer();
        var service = new InvestmentSnapshotService(repository, TestClock.At(), tracer, Logger);

        return (repository, service, card, creditCardAccount, reserveAccount, noneAccount);
    }

    private static Expense AddCharge(
        StubCashFlowRepository repository, DateOnly date, decimal value, Account card, DateOnly? invoiceDate = null)
    {
        var expense = Expense.Create(date, "Charge", value, Category.Create("Mercado"), null, card, invoiceDate);
        repository.Expenses.Add(expense);
        return expense;
    }

    [Fact]
    public void GetSuggestionsForMonth_SourceNone_NeverAppearsInEitherList()
    {
        var (_, service, _, _, _, noneAccount) = CreateSuggestionsFixture();

        var result = service.GetSuggestionsForMonth(2026, 8);

        using (new AssertionScope())
        {
            result.Suggestions.Should().NotContain(s => s.AccountId == noneAccount.Id);
            result.NotUpdated.Should().NotContain(s => s.AccountId == noneAccount.Id);
        }
    }

    [Fact]
    [Trait("AC", "P60-F07-credit-card-template-and-card-migration-07")]
    public void GetSuggestionsForMonth_CreditCard_SuggestsTheTotalOwedAcrossStatementsAtTheEndOfThePriorMonth()
    {
        var (repository, service, card, creditCardAccount, _, _) = CreateSuggestionsFixture();
        AddCharge(repository, new DateOnly(2026, 6, 20), 100m, card, new DateOnly(2026, 7, 1));
        AddCharge(repository, new DateOnly(2026, 7, 12), 42.17m, card, new DateOnly(2026, 8, 1));
        AddCharge(repository, new DateOnly(2026, 7, 31), 7.50m, card, new DateOnly(2026, 9, 1));
        AddCharge(repository, new DateOnly(2026, 8, 1), 900m, card, new DateOnly(2026, 8, 1));

        var result = service.GetSuggestionsForMonth(2026, 8);

        var suggestion = result.Suggestions.Should().ContainSingle(s => s.AccountId == creditCardAccount.Id).Subject;
        using (new AssertionScope())
        {
            suggestion.SuggestedValue.Should().Be(149.67m);
            suggestion.SourceDescription.Should().Be("BarclaysPlatinumVisa8003 total owed — as of Jul 2026");
            result.NotUpdated.Should().NotContain(s => s.AccountId == creditCardAccount.Id);
        }
    }

    [Theory]
    [InlineData(8, 100)]
    [InlineData(9, 40)]
    [Trait("AC", "P60-F07-credit-card-template-and-card-migration-07")]
    public void GetSuggestionsForMonth_CreditCardPayment_LowersTheSuggestionOnlyFromTheMonthAfterIt(int month, decimal expected)
    {
        var (repository, service, card, creditCardAccount, _, _) = CreateSuggestionsFixture();
        AddCharge(repository, new DateOnly(2026, 7, 5), 100m, card, new DateOnly(2026, 7, 1));
        repository.Transfers.Add(Transfer.CreateStatementPayment(
            new DateOnly(2026, 8, 10), TestAccounts.Bank("Barclays", roundUpEnabled: false), card, 60m, new DateOnly(2026, 8, 31)));

        var result = service.GetSuggestionsForMonth(2026, month);

        result.Suggestions.Should().ContainSingle(s => s.AccountId == creditCardAccount.Id)
            .Which.SuggestedValue.Should().Be(expected);
    }

    [Fact]
    public void GetSuggestionsForMonth_CreditCardInCredit_SuggestsANegativeValue()
    {
        var (repository, service, card, creditCardAccount, _, _) = CreateSuggestionsFixture();
        AddCharge(repository, new DateOnly(2026, 7, 5), -35m, card, new DateOnly(2026, 7, 1));

        var result = service.GetSuggestionsForMonth(2026, 8);

        result.Suggestions.Should().ContainSingle(s => s.AccountId == creditCardAccount.Id)
            .Which.SuggestedValue.Should().Be(-35m);
    }

    [Fact]
    public void GetSuggestionsForMonth_CreditCardWithNoChargeByTheEndOfThePriorMonth_AddsToNotUpdatedWithReason()
    {
        var (repository, service, card, creditCardAccount, _, _) = CreateSuggestionsFixture();
        AddCharge(repository, new DateOnly(2026, 8, 1), 100m, card, new DateOnly(2026, 8, 1));

        var result = service.GetSuggestionsForMonth(2026, 8);

        var skipped = result.NotUpdated.Should().ContainSingle(s => s.AccountId == creditCardAccount.Id).Subject;
        skipped.Reason.Should().Be("No charges on this card as of Jul 2026");
        result.Suggestions.Should().NotContain(s => s.AccountId == creditCardAccount.Id);
    }

    [Fact]
    public void GetSuggestionsForMonth_PotsAccountTotal_UsesLastDayOfPriorMonthAndNamesTheAccount()
    {
        var (repository, service, _, _, reserveAccount, _) = CreateSuggestionsFixture();
        var investimento = repository.ReservaPots.First(b => b.Name == "Investimento");
        var houseTreats = repository.ReservaPots.First(b => b.Name == "HouseTreats");
        repository.PotTransactions.Add(PotTransaction.Create(investimento, 100m, new DateOnly(2026, 7, 31), "Contribution"));
        repository.PotTransactions.Add(PotTransaction.Create(houseTreats, 50m, new DateOnly(2026, 7, 15), "Contribution"));
        repository.PotTransactions.Add(PotTransaction.Create(investimento, 30m, new DateOnly(2026, 8, 1), "Too late"));

        var result = service.GetSuggestionsForMonth(2026, 8);

        var suggestion = result.Suggestions.Should().ContainSingle(s => s.AccountId == reserveAccount.Id).Subject;
        using (new AssertionScope())
        {
            suggestion.SuggestedValue.Should().Be(150m);
            suggestion.SourceDescription.Should().Be("Reserva total — as of Jul 2026");
        }
    }

    [Fact]
    [Trait("AC", "P60-F09-pots-template-and-reserva-migration-03")]
    public void GetSuggestionsForMonth_PotsAccountTotal_IsTheNamedAccountsBalanceAndIgnoresASecondPotsAccount()
    {
        var (repository, service, _, _, reserveAccount, _) = CreateSuggestionsFixture();
        var investimento = repository.ReservaPots.First(b => b.Name == "Investimento");
        investimento.Update(investimento.Name, investimento.SplitPercentage, isActive: false);
        var holidays = TestAccounts.Pots("Holidays");
        var flights = Pot.Create("Flights", 100m);
        holidays.AddPot(flights);
        repository.Accounts.Add(holidays);
        repository.PotTransactions.Add(PotTransaction.Create(investimento, 120m, new DateOnly(2026, 7, 10), "Inactive pot still counts"));
        repository.PotTransactions.Add(PotTransaction.Create(flights, 900m, new DateOnly(2026, 7, 10), "Second Pots account"));

        var result = service.GetSuggestionsForMonth(2026, 8);

        result.Suggestions.Should().ContainSingle(s => s.AccountId == reserveAccount.Id)
            .Which.SuggestedValue.Should().Be(120m);
    }

    [Fact]
    public void GetSuggestionsForMonth_PotsAccountTotal_NamesASecondPotsAccountAndUsesItsBalance()
    {
        var repository = new StubCashFlowRepository(seedDefaultPots: true);
        var investimento = repository.ReservaPots.First(b => b.Name == "Investimento");
        var holidays = TestAccounts.Pots("Holidays");
        var flights = Pot.Create("Flights", 100m);
        holidays.AddPot(flights);
        repository.Accounts.Add(holidays);
        repository.PotTransactions.Add(PotTransaction.Create(investimento, 120m, new DateOnly(2026, 7, 10), "Reserva"));
        repository.PotTransactions.Add(PotTransaction.Create(flights, 900m, new DateOnly(2026, 7, 10), "Holidays"));
        var holidaySavings = InvestmentAccount.Create(
            "Holiday savings", isActive: true, isLiability: false, InvestmentAccountSource.PotsAccountTotal, potsAccount: holidays);
        repository.InvestmentAccounts.Add(holidaySavings);

        var result = CreateService(repository).GetSuggestionsForMonth(2026, 8);

        var suggestion = result.Suggestions.Should().ContainSingle(s => s.AccountId == holidaySavings.Id).Subject;
        using (new AssertionScope())
        {
            suggestion.SuggestedValue.Should().Be(900m);
            suggestion.SourceDescription.Should().Be("Holidays total — as of Jul 2026");
        }
    }

    [Fact]
    public void GetSuggestionsForMonth_PotsAccountTotal_NeverAddedToNotUpdated()
    {
        var (_, service, _, _, reserveAccount, _) = CreateSuggestionsFixture();

        var result = service.GetSuggestionsForMonth(2026, 8);

        result.NotUpdated.Should().NotContain(s => s.AccountId == reserveAccount.Id);
        result.Suggestions.Should().ContainSingle(s => s.AccountId == reserveAccount.Id)
            .Which.SuggestedValue.Should().Be(0m);
    }

    [Fact]
    public void GetSuggestionsForMonth_ReportsTheRecordedValueAsCurrentAndSavesNothing()
    {
        var (repository, service, _, _, reserveAccount, _) = CreateSuggestionsFixture();
        repository.InvestmentSnapshots.Add(InvestmentSnapshot.Create(reserveAccount, 2026, 8, 75m));

        var result = service.GetSuggestionsForMonth(2026, 8);

        using (new AssertionScope())
        {
            result.Suggestions.Should().ContainSingle(s => s.AccountId == reserveAccount.Id).Which.CurrentValue.Should().Be(75m);
            repository.InvestmentSnapshots.Should().ContainSingle();
            repository.SaveChangesCallCount.Should().Be(0);
        }
    }

    [Fact]
    public void GetSuggestionsForMonth_UsesSameYearScopingAsSnapshotGrid()
    {
        var (_, service, _, creditCardAccount, _, _) = CreateSuggestionsFixture();
        var pastYear = TestClock.Today.Year - 5;

        var result = service.GetSuggestionsForMonth(pastYear, 8);

        result.Suggestions.Should().NotContain(s => s.AccountId == creditCardAccount.Id);
        result.NotUpdated.Should().NotContain(s => s.AccountId == creditCardAccount.Id);
    }

    [Fact]
    public void GetSuggestionsForMonth_RecordsSuccessfulSpan()
    {
        _sut.GetSuggestionsForMonth(CurrentYear, 7);

        _tracer.ShouldHaveSucceededSpan("CashFlow.InvestmentSnapshotService.GetSuggestionsForMonth");
    }

    #endregion

    [Fact]
    public void GetSnapshotsForMonth_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnNextRead = new InvalidOperationException("simulated failure");

        var act = () => _sut.GetSnapshotsForMonth(2026, 7);

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.InvestmentSnapshotService.GetSnapshotsForMonth");
    }

    [Fact]
    public void GetSuggestionsForMonth_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnNextRead = new InvalidOperationException("simulated failure");

        var act = () => _sut.GetSuggestionsForMonth(2026, 7);

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.InvestmentSnapshotService.GetSuggestionsForMonth");
    }
}
