using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.Shared.Abstractions.Currencies;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class AssetSuggestionServiceTests
{
    private const string Operation = "CashFlow.AssetSuggestionService.GetSuggestions";
    private static readonly DateOnly RecordDate = new(2027, 1, 1);

    private readonly StubCashFlowRepository _repository;
    private readonly RecordingTelemetryTracer _tracer;
    private readonly RecordingLogger<AssetSuggestionService> _logger;
    private readonly AssetSuggestionService _sut;

    public AssetSuggestionServiceTests()
    {
        _repository = new StubCashFlowRepository();
        _tracer = new RecordingTelemetryTracer();
        _logger = new RecordingLogger<AssetSuggestionService>();
        _sut = new AssetSuggestionService(_repository, _tracer, _logger);
    }

    [Fact]
    [Trait("AC", "P78-F04-suggested-values-from-cashflow-accounts-02")]
    public void GetSuggestions_BankAndSavings_GiveTheBalanceAtTheEndOfTheDate()
    {
        var chase = AddAccount(TestAccounts.Bank("Chase"));
        chase.SetOpeningBalance(1000m, new DateOnly(2026, 1, 1));
        Adjust(chase, RecordDate, 234.56m);
        Adjust(chase, RecordDate.AddDays(1), 5000m);
        var rainyDay = AddAccount(TestAccounts.Savings("Rainy day"));
        Adjust(rainyDay, RecordDate.AddDays(-1), 80m);
        var chip = AddLine("Chip", chase);
        var savings = AddLine("Savings", rainyDay);

        var result = _sut.GetSuggestions(RecordDate);

        using (new AssertionScope())
        {
            result.Suggestions.Should().BeEquivalentTo(
            [
                new AssetSuggestionDTO { AssetLineId = chip.Id, SuggestedValue = 1234.56m, SourceDescription = "Chase balance on 1 Jan 2027" },
                new AssetSuggestionDTO { AssetLineId = savings.Id, SuggestedValue = 80m, SourceDescription = "Rainy day balance on 1 Jan 2027" }
            ]);
            result.NotSuggested.Should().BeEmpty();
            _tracer.ShouldHaveSucceededSpan(Operation);
        }
    }

    [Fact]
    [Trait("AC", "P78-F04-suggested-values-from-cashflow-accounts-02")]
    public void GetSuggestions_PotsAccount_GivesTheSumOfItsPotsOnTheDate()
    {
        var reserva = AddAccount(TestAccounts.Pots("Reserva"));
        var holidays = Pot.Create("Holidays", 100m);
        reserva.AddPot(holidays);
        _repository.PotTransactions.Add(PotTransaction.Create(holidays, 300m, RecordDate, "Deposit"));
        _repository.PotTransactions.Add(PotTransaction.Create(holidays, 50m, RecordDate.AddDays(1), "Deposit"));
        AddLine("Reserve", reserva);

        _sut.GetSuggestions(RecordDate).Suggestions.Should().ContainSingle().Which.SuggestedValue.Should().Be(300m);
    }

    [Fact]
    [Trait("AC", "P78-F04-suggested-values-from-cashflow-accounts-07")]
    public void GetSuggestions_BeforeTheBalanceStartDate_GivesTheReasonInstead()
    {
        var chase = AddAccount(TestAccounts.Bank("Chase"));
        chase.SetOpeningBalance(1000m, new DateOnly(2026, 11, 5));
        var chip = AddLine("Chip", chase);

        var dayBefore = _sut.GetSuggestions(new DateOnly(2026, 11, 4));
        var onTheDay = _sut.GetSuggestions(new DateOnly(2026, 11, 5));

        using (new AssertionScope())
        {
            dayBefore.Suggestions.Should().BeEmpty();
            dayBefore.NotSuggested.Should().BeEquivalentTo(
                [new AssetSuggestionSkippedDTO { AssetLineId = chip.Id, Reason = "Chase's balance starts on 5 Nov 2026." }]);
            onTheDay.Suggestions.Should().ContainSingle().Which.SuggestedValue.Should().Be(1000m);
            onTheDay.NotSuggested.Should().BeEmpty();
        }
    }

    [Fact]
    public void GetSuggestions_UnlinkedLine_IsInNeitherList()
    {
        AddLine("Flat", null);

        var result = _sut.GetSuggestions(RecordDate);

        result.Suggestions.Should().BeEmpty();
        result.NotSuggested.Should().BeEmpty();
    }

    [Fact]
    public void GetSuggestions_BalanceWithMoreThanTwoDecimals_IsRoundedToWhatARecordAccepts()
    {
        var chase = AddAccount(TestAccounts.Bank("Chase"));
        Adjust(chase, RecordDate, 10.126m);
        AddLine("Chip", chase);

        _sut.GetSuggestions(RecordDate).Suggestions.Should().ContainSingle().Which.SuggestedValue.Should().Be(10.13m);
    }

    [Fact]
    public void GetSuggestions_WhenTheReadFails_RecordsTheFailedSpan()
    {
        _repository.ThrowOnNextRead = new InvalidOperationException("Simulated read failure.");

        var act = () => _sut.GetSuggestions(RecordDate);

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>(Operation);
    }

    private Account AddAccount(Account account)
    {
        _repository.Accounts.Add(account);
        return account;
    }

    private AssetLine AddLine(string name, Account? account)
    {
        var line = AssetLine.Create(name, AssetSection.UnitedKingdom, Currency.GBP, sourceAccount: account);
        _repository.AddAssetLine(line);
        return line;
    }

    private void Adjust(Account account, DateOnly date, decimal delta) =>
        _repository.BalanceAdjustments.Add(BalanceAdjustment.Create(date, account, targetBalance: 0m, delta, note: null));
}
