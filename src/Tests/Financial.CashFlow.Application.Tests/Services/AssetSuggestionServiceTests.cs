using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Models;
using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using System.Globalization;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class AssetSuggestionServiceTests
{
    private const string Operation = "CashFlow.AssetSuggestionService.GetSuggestions";
    private static readonly DateOnly RecordDate = new(2027, 1, 1);

    private readonly StubCashFlowRepository _repository;
    private readonly StubBrokerHoldingsReader _brokerHoldingsReader;
    private readonly RecordingTelemetryTracer _tracer;
    private readonly RecordingLogger<AssetSuggestionService> _logger;
    private readonly AssetSuggestionService _sut;

    public AssetSuggestionServiceTests()
    {
        _repository = new StubCashFlowRepository();
        _brokerHoldingsReader = new StubBrokerHoldingsReader();
        _tracer = new RecordingTelemetryTracer();
        _logger = new RecordingLogger<AssetSuggestionService>();
        _sut = new AssetSuggestionService(_repository, _brokerHoldingsReader, _tracer, _logger);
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

    [Fact]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-02")]
    public void GetSuggestions_BrokerLine_GivesTheValueOfItsPortfoliosOnTheDate()
    {
        _brokerHoldingsReader.AddBroker("XPI", Currency.BRL, "FII", "Acoes");
        _brokerHoldingsReader.Holdings = new BrokerHoldings(12345.675m, new DateOnly(2026, 12, 25), [], 2, 2);
        var line = AddBrokerLine("XPI", "FII", "Acoes");

        var result = _sut.GetSuggestions(RecordDate);

        using (new AssertionScope())
        {
            result.Suggestions.Should().BeEquivalentTo(
                [new AssetSuggestionDTO { AssetLineId = line.Id, SuggestedValue = 12345.68m, SourceDescription = "XPI holdings on 1 Jan 2027" }]);
            result.NotSuggested.Should().BeEmpty();
            var call = _brokerHoldingsReader.HoldingsCalls.Should().ContainSingle().Subject;
            (call.BrokerName, call.Currency, call.Date).Should().Be(("XPI", Currency.BRL, RecordDate));
            call.PortfolioNames.Should().Equal("FII", "Acoes");
        }
    }

    [Theory]
    [InlineData(2, 2, "2026-12-24", "XPI holdings on 1 Jan 2027, oldest price 24 Dec 2026")]
    [InlineData(4, 5, "2026-12-25", "XPI holdings (4 of 5 portfolios) on 1 Jan 2027")]
    [InlineData(4, 5, "2026-12-17", "XPI holdings (4 of 5 portfolios) on 1 Jan 2027, oldest price 17 Dec 2026")]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-07")]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-09")]
    public void GetSuggestions_BrokerLine_SaysWhatWasLeftOutAndHowOldThePricesAre(int chosen, int held, string oldestPrice, string description)
    {
        _brokerHoldingsReader.AddBroker("XPI", Currency.BRL, "FII");
        _brokerHoldingsReader.Holdings = new BrokerHoldings(10m, DateOnly.Parse(oldestPrice, CultureInfo.InvariantCulture), [], chosen, held);
        AddBrokerLine("XPI", "FII");

        _sut.GetSuggestions(RecordDate).Suggestions.Should().ContainSingle().Which.SourceDescription.Should().Be(description);
    }

    [Theory]
    [InlineData("Old broker", "FII", "Old broker no longer exists.")]
    [InlineData("Trading 212", "ETF", "Trading 212 isn't in BRL.")]
    [InlineData("XPI", "Renda Fixa", "XPI's portfolio Renda Fixa no longer exists.")]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-06")]
    public void GetSuggestions_BrokerLineWithoutItsSource_GivesTheReason(string broker, string portfolio, string reason)
    {
        _brokerHoldingsReader.AddBroker("XPI", Currency.BRL, "FII");
        _brokerHoldingsReader.AddBroker("Trading 212", Currency.GBP, "ETF");
        var line = AddBrokerLine(broker, portfolio);

        var result = _sut.GetSuggestions(RecordDate);

        result.Suggestions.Should().BeEmpty();
        result.NotSuggested.Should().BeEquivalentTo([new AssetSuggestionSkippedDTO { AssetLineId = line.Id, Reason = reason }]);
        _brokerHoldingsReader.HoldingsCalls.Should().BeEmpty();
    }

    [Theory]
    [InlineData(new string[0], 0, "XPI held nothing on 1 Jan 2027.")]
    [InlineData(new string[0], 2, "XPI's chosen portfolios held nothing on 1 Jan 2027.")]
    [InlineData(new[] { "KLBN4" }, 1, "no price for KLBN4 on or before 1 Jan 2027.")]
    [InlineData(new[] { "KLBN4", "TASA4" }, 1, "no price for KLBN4 and 1 other on or before 1 Jan 2027.")]
    [InlineData(new[] { "KLBN4", "TASA4", "TAEE3" }, 1, "no price for KLBN4 and 2 others on or before 1 Jan 2027.")]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-03")]
    [Trait("AC", "P78-F05-suggested-values-from-investment-brokers-08")]
    public void GetSuggestions_BrokerLineWithoutAValue_GivesTheReason(string[] withoutPrice, int portfoliosHeld, string reason)
    {
        _brokerHoldingsReader.AddBroker("XPI", Currency.BRL, "FII");
        _brokerHoldingsReader.Holdings = new BrokerHoldings(null, null, withoutPrice, withoutPrice.Length > 0 ? 1 : 0, portfoliosHeld);
        AddBrokerLine("XPI", "FII");

        var result = _sut.GetSuggestions(RecordDate);

        result.Suggestions.Should().BeEmpty();
        result.NotSuggested.Should().ContainSingle().Which.Reason.Should().Be(reason);
    }

    private AssetLine AddBrokerLine(string broker, params string[] portfolios)
    {
        var line = AssetLine.Create("XP", AssetSection.Brazil, Currency.BRL, sourceBroker: BrokerPortfolios.Create(broker, portfolios));
        _repository.AddAssetLine(line);
        return line;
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
