using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class AccountGroupSummaryServiceTests
{
    private static readonly DateOnly StartDate = new(2026, 1, 1);

    private readonly StubCashFlowRepository _repository;
    private readonly RecordingTelemetryTracer _tracer;
    private readonly RecordingLogger<AccountGroupSummaryService> _logger;
    private readonly AccountGroupSummaryService _sut;
    private readonly Account _barclays = TestAccounts.Bank("Barclays");
    private readonly Account _chase = TestAccounts.Bank("Chase", roundUpEnabled: true);
    private readonly Account _itau = TestAccounts.Bank("Itaú", roundUpEnabled: true, currency: Currency.BRL);
    private readonly Category _groceries = Category.Create("Mercado");
    private readonly Category _home = Category.Create("Casa");
    private readonly Account _amex = TestAccounts.CreditCard("Amex");
    private readonly IncomeSource _salary = IncomeSource.Create("Salary", IncomeGroup.Salary);
    private readonly IncomeSource _dividends = IncomeSource.Create("Dividends", IncomeGroup.NonReportable);

    public AccountGroupSummaryServiceTests()
    {
        _barclays.SetOpeningBalance(1000m, StartDate);
        _chase.SetOpeningBalance(200m, StartDate);
        _itau.SetOpeningBalance(500m, StartDate);
        _repository = new StubCashFlowRepository();
        _repository.Accounts.AddRange([_itau, _chase, _barclays]);
        _tracer = new RecordingTelemetryTracer();
        _logger = new RecordingLogger<AccountGroupSummaryService>();
        _sut = new AccountGroupSummaryService(
            _repository, TestClock.At(new DateTimeOffset(2026, 11, 15, 12, 0, 0, TimeSpan.Zero)), _tracer, _logger);
    }

    [Fact]
    public void GetDefaultGroupSummary_Members_AreListedByNameWithTheirMonthEndBalance()
    {
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 9, 10), "Shop", 50m, _groceries, _barclays, creditCard: null));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 10, 2), _salary, null, 300m, _barclays));

        var summary = _sut.GetDefaultGroupSummary(2026, 9);

        using (new AssertionScope())
        {
            summary.Year.Should().Be(2026);
            summary.Month.Should().Be(9);
            summary.Members.Select(member => member.Name).Should().Equal("Barclays", "Chase", "Itaú");
            summary.Members[0].AccountId.Should().Be(_barclays.Id);
            summary.Members[0].TemplateName.Should().Be("Bank");
            summary.Members[0].Currency.Should().Be("GBP");
            summary.Members[0].Balance.Should().Be(950m);
            summary.Members[0].Statement.Should().BeNull();
            summary.Members[0].BalanceIsOwed.Should().BeFalse();
            summary.Members[0].IsActive.Should().BeTrue();
            summary.Members[0].TotalOwed.Should().BeNull();
            summary.Members[2].Currency.Should().Be("BRL");
            _tracer.ShouldHaveSucceededSpan("CashFlow.AccountGroupSummaryService.GetDefaultGroupSummary");
        }
    }

    [Fact]
    public void GetDefaultGroupSummary_RoundUps_SumTheMemberExpensesListedInTheMonth()
    {
        AddExpenseWithRoundUp(new DateOnly(2026, 9, 3), 2.30m, 0.70m, _chase);
        AddExpenseWithRoundUp(new DateOnly(2026, 9, 28), 4.80m, 0.20m, _chase);
        AddExpenseWithRoundUp(new DateOnly(2026, 10, 1), 1.50m, 0.50m, _chase);
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 9, 5), "No round-up", 3m, _groceries, _chase, creditCard: null));

        var summary = _sut.GetDefaultGroupSummary(2026, 9);

        using (new AssertionScope())
        {
            summary.Members.Single(member => member.Name == "Chase").RoundUpTotal.Should().Be(0.90m);
            summary.Members.Single(member => member.Name == "Barclays").RoundUpTotal.Should().BeNull();
        }
    }

    [Fact]
    public void GetDefaultGroupSummary_MemberWithoutRoundUpCapability_HasNullRoundUp()
    {
        var minimal = Account.CreateWithCapabilities("Basic", Currency.GBP, new HashSet<Capability> { Capability.HasOpeningBalance });
        _repository.Accounts.Add(minimal);

        var summary = _sut.GetDefaultGroupSummary(2026, 9);

        summary.Members.Single(member => member.Name == "Basic").RoundUpTotal.Should().BeNull();
    }

    [Fact]
    public void GetDefaultGroupSummary_MixedCurrencies_TotalsPerCurrencyInFirstAppearanceOrder()
    {
        AddExpenseWithRoundUp(new DateOnly(2026, 9, 3), 2.30m, 0.70m, _chase);
        AddExpenseWithRoundUp(new DateOnly(2026, 9, 4), 9.75m, 0.25m, _itau);

        var summary = _sut.GetDefaultGroupSummary(2026, 9);

        using (new AssertionScope())
        {
            summary.Totals.Select(total => total.Currency).Should().Equal("GBP", "BRL");
            summary.Totals[0].Balance.Should().Be(1197.00m);
            summary.Totals[0].RoundUpTotal.Should().Be(0.70m);
            summary.Totals[1].Balance.Should().Be(490.00m);
            summary.Totals[1].RoundUpTotal.Should().Be(0.25m);
        }
    }

    [Fact]
    public void GetDefaultGroupSummary_TwoRoundUpMembersInACurrency_AddUpInItsTotal()
    {
        var monzo = TestAccounts.Bank("Monzo", roundUpEnabled: true);
        _repository.Accounts.Add(monzo);
        AddExpenseWithRoundUp(new DateOnly(2026, 9, 3), 2.30m, 0.70m, _chase);
        AddExpenseWithRoundUp(new DateOnly(2026, 9, 4), 4.90m, 0.10m, monzo);

        var summary = _sut.GetDefaultGroupSummary(2026, 9);

        summary.Totals.Single(total => total.Currency == "GBP").RoundUpTotal.Should().Be(0.80m);
    }

    [Fact]
    public void GetDefaultGroupSummary_CategoryTotalsSum_UsesEveryExpenseReportedInTheMonth()
    {
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 9, 10), "Shop", 50m, _groceries, _barclays, creditCard: null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 9, 11), "Rent", 700m, _home, _chase, creditCard: null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 8, 25), "Charge", 30m, _groceries, null, _amex, invoiceDate: new DateOnly(2026, 9, 1)));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 10, 1), "Later", 99m, _groceries, _barclays, creditCard: null));

        _sut.GetDefaultGroupSummary(2026, 9).CategoryTotalsSum.Should().Be(780m);
    }

    [Fact]
    public void GetDefaultGroupSummary_Incomes_GroupBySourceInFirstIncomeOrder()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 9, 25), _dividends, null, 12.34m, _barclays));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 9, 1), _salary, 2500m, 2000m, _barclays));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 9, 15), _salary, null, 100m, _chase));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 9, 20), _salary, 400m, 300m, _chase));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 8, 31), _salary, 900m, 800m, _chase));

        var summary = _sut.GetDefaultGroupSummary(2026, 9);

        using (new AssertionScope())
        {
            summary.IncomeTotals.Select(income => income.Name).Should().Equal("Dividends", "Salary");
            summary.IncomeTotals[0].IncomeSourceId.Should().Be(_dividends.Id);
            summary.IncomeTotals[0].NetValue.Should().Be(12.34m);
            summary.IncomeTotals[0].GrossValue.Should().BeNull();
            summary.IncomeTotals[1].IncomeSourceId.Should().Be(_salary.Id);
            summary.IncomeTotals[1].NetValue.Should().Be(2400m);
            summary.IncomeTotals[1].GrossValue.Should().Be(2900m);
            summary.TotalIncoming.Should().Be(2412.34m);
        }
    }

    [Fact]
    public void GetDefaultGroupSummary_MonthWithNoRecords_ReturnsMembersAndEmptyFigures()
    {
        var summary = _sut.GetDefaultGroupSummary(2026, 9);

        using (new AssertionScope())
        {
            summary.Members.Should().HaveCount(3);
            summary.CategoryTotalsSum.Should().Be(0m);
            summary.IncomeTotals.Should().BeEmpty();
            summary.TotalIncoming.Should().Be(0m);
        }
    }

    [Fact]
    public void GetDefaultGroupSummary_NoAccounts_ReturnsNoMembersAndNoTotals()
    {
        _repository.Accounts.Clear();

        var summary = _sut.GetDefaultGroupSummary(2026, 9);

        using (new AssertionScope())
        {
            summary.Members.Should().BeEmpty();
            summary.Totals.Should().BeEmpty();
        }
    }

    [Fact]
    public void GetDefaultGroupSummary_InvalidMonth_ThrowsArgumentOutOfRange()
    {
        var act = () => _sut.GetDefaultGroupSummary(2026, 13);

        act.Should().Throw<ArgumentOutOfRangeException>();
        _tracer.ShouldHaveFailedSpan<ArgumentOutOfRangeException>("CashFlow.AccountGroupSummaryService.GetDefaultGroupSummary");
        _logger.Entries.Should().NotContain(entry => entry.Exception != null || entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public void GetDefaultGroupSummary_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnNextRead = new InvalidOperationException("simulated failure");

        var act = () => _sut.GetDefaultGroupSummary(2026, 9);

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.AccountGroupSummaryService.GetDefaultGroupSummary");
        _logger.Entries.Should().NotContain(entry => entry.Exception != null || entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public void GetTemplateGroups_PotsGroup_ListsThePotsAccountsByNameWithTheirMonthEndBalanceAndTotal()
    {
        var reserva = TestAccounts.Pots("Reserva");
        var flights = Pot.Create("Flights", 100m);
        reserva.AddPot(flights);
        var holidays = TestAccounts.Pots("holidays");
        _repository.Accounts.AddRange([reserva, holidays]);
        _repository.PotTransactions.Add(PotTransaction.Create(flights, 120m, new DateOnly(2026, 9, 5), "Saved"));
        _repository.PotTransactions.Add(PotTransaction.Create(flights, 30m, new DateOnly(2026, 10, 1), "Saved later"));

        var pots = _sut.GetTemplateGroups(2026, 9).Single(group => group.TemplateName == "Pots");

        using (new AssertionScope())
        {
            pots.Members.Select(member => member.Name).Should().Equal("holidays", "Reserva");
            var reservaMember = pots.Members[1];
            reservaMember.AccountId.Should().Be(reserva.Id);
            reservaMember.TemplateName.Should().Be("Pots");
            reservaMember.Currency.Should().Be("GBP");
            reservaMember.IsActive.Should().BeTrue();
            reservaMember.Balance.Should().Be(120m);
            reservaMember.RoundUpTotal.Should().BeNull();
            reservaMember.Statement.Should().BeNull();
            reservaMember.BalanceIsOwed.Should().BeFalse();
            reservaMember.TotalOwed.Should().BeNull();
            reservaMember.NextStatement.Should().BeNull();
            pots.Members[0].Balance.Should().Be(0m);
            pots.Totals.Select(total => (total.Currency, total.Total)).Should().Equal(("GBP", 120m));
        }
    }


    private void AddExpenseWithRoundUp(DateOnly date, decimal value, decimal roundUp, Account account)
    {
        var expense = Expense.Create(date, "Coffee", value, _groceries, account, creditCard: null);
        expense.SetRoundUpAmount(roundUp);
        _repository.Expenses.Add(expense);
    }

    [Fact]
    public void GetDefaultGroupSummary_CardMember_CarriesItsUnpaidStatementOutstandingAndOwedBalance()
    {
        _repository.Accounts.Add(_amex);
        AddCharge(new DateOnly(2026, 8, 28), 12m, new DateOnly(2026, 9, 1));
        AddCharge(new DateOnly(2026, 9, 3), 30m, new DateOnly(2026, 9, 1));
        AddCharge(new DateOnly(2026, 9, 20), 45m, new DateOnly(2026, 10, 1));
        AddCharge(new DateOnly(2026, 9, 5), 100m, new DateOnly(2026, 9, 1)).Settle(_barclays, new DateOnly(2026, 9, 25));
        _repository.CardStatements.Add(CardStatement.Create(_amex, 2026, 9));

        var amex = _sut.GetDefaultGroupSummary(2026, 9).Members.Single(member => member.Name == "Amex");

        using (new AssertionScope())
        {
            amex.TemplateName.Should().Be("CreditCard");
            amex.Balance.Should().Be(-87m);
            amex.BalanceIsOwed.Should().BeTrue();
            amex.RoundUpTotal.Should().BeNull();
            amex.Statement!.OutstandingTotal.Should().Be(42m);
            amex.Statement.IsPaid.Should().BeFalse();
            amex.TotalOwed.Should().Be(87m);
            amex.NextStatement.Should().BeEquivalentTo(new AccountNextStatementDTO { Year = 2026, Month = 9, OutstandingTotal = 42m, PotLinkedTotal = 0m });
        }
    }

    [Fact]
    public void GetDefaultGroupSummary_CardMemberWithCreditFromAnEarlierMonth_StatementIsTheAmountToPay()
    {
        _repository.Accounts.Add(_amex);
        AddCharge(new DateOnly(2026, 8, 8), -35m, new DateOnly(2026, 8, 1));
        AddCharge(new DateOnly(2026, 9, 3), 50m, new DateOnly(2026, 9, 1));

        var summary = _sut.GetDefaultGroupSummary(2026, 9);
        var amex = summary.Members.Single(member => member.Name == "Amex");

        using (new AssertionScope())
        {
            amex.Statement.Should().BeEquivalentTo(new { OutstandingTotal = 15m, IsPaid = false });
            summary.Totals.Single(total => total.Currency == "GBP").CardOutstandingTotal.Should().Be(15m);
        }
    }

    [Fact]
    public void GetDefaultGroupSummary_CardMemberWithRefundLargerThanTheCharges_HasNothingOutstanding()
    {
        _repository.Accounts.Add(_amex);
        AddCharge(new DateOnly(2026, 9, 3), 25m, new DateOnly(2026, 9, 1));
        AddCharge(new DateOnly(2026, 9, 8), -60m, new DateOnly(2026, 9, 1));

        var amex = _sut.GetDefaultGroupSummary(2026, 9).Members.Single(member => member.Name == "Amex");

        using (new AssertionScope())
        {
            amex.Statement.Should().BeEquivalentTo(new { OutstandingTotal = 0m, IsPaid = false });
            amex.TotalOwed.Should().Be(-35m);
            amex.NextStatement.Should().BeNull();
        }
    }

    [Fact]
    public void GetTemplateGroups_NextStatement_SkipsNothingDueMonthsAndUsesTheCarriedCredit()
    {
        _repository.Accounts.Add(_amex);
        AddCharge(new DateOnly(2026, 8, 8), -35m, new DateOnly(2026, 8, 1));
        AddCharge(new DateOnly(2026, 9, 3), 20m, new DateOnly(2026, 9, 1));
        AddCharge(new DateOnly(2026, 10, 3), 40m, new DateOnly(2026, 10, 1));

        var amex = _sut.GetTemplateGroups(2026, 8).SelectMany(group => group.Members).Single(member => member.Name == "Amex");

        amex.NextStatement.Should().BeEquivalentTo(new AccountNextStatementDTO { Year = 2026, Month = 10, OutstandingTotal = 25m, PotLinkedTotal = 0m });
    }

    [Fact]
    public void GetTemplateGroups_Month_GroupsAccountsAlphabeticallyByTemplateWithMembersByName()
    {
        var reserva = TestAccounts.Pots("Reserva");
        var holidays = TestAccounts.Pots("holidays");
        var mae = TestAccounts.Settlement("Mãe", [Currency.BRL], "Mãe");
        var chaseSave = TestAccounts.Savings("Chase Save");
        _repository.Accounts.AddRange([mae, reserva, _amex, chaseSave, holidays]);

        var groups = _sut.GetTemplateGroups(2026, 9);

        using (new AssertionScope())
        {
            groups.Select(group => group.TemplateName).Should().Equal("Bank", "CreditCard", "Pots", "Savings", "Settlement");
            groups[0].Members.Select(member => member.Name).Should().Equal("Barclays", "Chase", "Itaú");
            groups[1].Members.Select(member => member.Name).Should().Equal("Amex");
            groups[2].Members.Select(member => member.Name).Should().Equal("holidays", "Reserva");
            _tracer.ShouldHaveSucceededSpan("CashFlow.AccountGroupSummaryService.GetTemplateGroups");
        }
    }

    [Theory]
    [InlineData(8, null)]
    [InlineData(9, 4.5)]
    [InlineData(10, 4.5)]
    [InlineData(11, 3.75)]
    public void GetTemplateGroups_SavingsMember_CarriesTheRateInForceAtMonthEnd(int month, double? expectedPercent)
    {
        var terms = SavingsTerms.Create(
            InterestFrequency.Daily,
            null,
            isTaxFree: false,
            [InterestRate.Create(4.5m, new DateOnly(2026, 9, 30)), InterestRate.Create(3.75m, new DateOnly(2026, 11, 1))]);
        _repository.Accounts.Add(TestAccounts.Savings("Chase Save", terms));

        var groups = _sut.GetTemplateGroups(2026, month);

        using (new AssertionScope())
        {
            groups.Single(group => group.TemplateName == "Savings").Members.Single().AnnualRatePercent
                .Should().Be((decimal?)expectedPercent);
            groups.Single(group => group.TemplateName == "Bank").Members.Should().OnlyContain(member => member.AnnualRatePercent == null);
        }
    }

    [Fact]
    public void GetTemplateGroups_Members_CarryActiveFlagMonthEndBalanceAndCardTotalOwed()
    {
        var closed = TestAccounts.Bank("Closed", isActive: false);
        closed.SetOpeningBalance(25m, StartDate);
        _repository.Accounts.AddRange([closed, _amex]);
        AddCharge(new DateOnly(2026, 9, 3), 30m, new DateOnly(2026, 9, 1));
        AddCharge(new DateOnly(2026, 11, 3), 50m, new DateOnly(2026, 11, 1));
        _repository.CardStatements.Add(CardStatement.Create(_amex, 2026, 9));

        var groups = _sut.GetTemplateGroups(2026, 9);

        using (new AssertionScope())
        {
            var closedMember = groups[0].Members.Single(member => member.Name == "Closed");
            closedMember.IsActive.Should().BeFalse();
            closedMember.Balance.Should().Be(25m);
            closedMember.TotalOwed.Should().BeNull();
            closedMember.NextStatement.Should().BeNull();
            var amex = groups[1].Members.Single();
            amex.IsActive.Should().BeTrue();
            amex.Balance.Should().Be(-30m);
            amex.BalanceIsOwed.Should().BeTrue();
            amex.TotalOwed.Should().Be(80m);
            amex.Statement!.OutstandingTotal.Should().Be(30m);
            amex.NextStatement.Should().BeEquivalentTo(new AccountNextStatementDTO { Year = 2026, Month = 9, OutstandingTotal = 30m, PotLinkedTotal = 0m });
        }
    }

    [Fact]
    public void GetTemplateGroups_CardWithEverythingPaid_HasNoNextStatementInAnyMonth()
    {
        _repository.Accounts.Add(_amex);
        AddCharge(new DateOnly(2026, 9, 3), 30m, new DateOnly(2026, 9, 1));
        var statement = CardStatement.Create(_amex, 2026, 9);
        statement.MarkLegacyPaid();
        _repository.CardStatements.Add(statement);

        using (new AssertionScope())
        {
            _sut.GetTemplateGroups(2026, 9)[1].Members.Single().NextStatement.Should().BeNull();
            _sut.GetTemplateGroups(2026, 12)[1].Members.Single().NextStatement.Should().BeNull();
        }
    }

    [Fact]
    public void GetTemplateGroups_Totals_ArePerCurrencyInFirstMemberOrderAndACardGroupTotalsWhatIsOwed()
    {
        _repository.Accounts.Add(_amex);
        AddCharge(new DateOnly(2026, 9, 3), 30m, new DateOnly(2026, 9, 1));
        AddCharge(new DateOnly(2026, 11, 3), 50m, new DateOnly(2026, 11, 1));

        var groups = _sut.GetTemplateGroups(2026, 9);

        using (new AssertionScope())
        {
            groups[0].Totals.Select(total => (total.Currency, total.Total)).Should().Equal(("GBP", 1200m), ("BRL", 500m));
            groups[1].Totals.Select(total => (total.Currency, total.Total)).Should().Equal(("GBP", 80m));
            groups[0].Totals.Should().OnlyContain(total => total.OpenStatementTotal == null);
            groups[1].Totals.Single().OpenStatementTotal.Should().Be(30m);
        }
    }

    [Fact]
    public void GetTemplateGroups_CardsWithPotWithdrawals_ShowThePotLinkedPartOfTheNextStatementAndOfWhatIsOwed()
    {
        var visa = TestAccounts.CreditCard("Visa");
        var reserva = TestAccounts.Pots("Reserva", category: Category.Create("Reserva"));
        reserva.AddPot(Pot.Create("Viagem", 100m));
        _repository.Accounts.AddRange([_amex, visa, reserva]);
        AddCardPotWithdrawal(reserva, _amex, 120m, new DateOnly(2026, 9, 1));
        AddCardPotWithdrawal(reserva, _amex, 40m, new DateOnly(2026, 10, 1));
        AddCardPotWithdrawal(reserva, visa, 25m, new DateOnly(2026, 10, 1));
        AddCharge(new DateOnly(2026, 9, 3), 30m, new DateOnly(2026, 9, 1));

        var groups = _sut.GetTemplateGroups(2026, 9);
        var cards = groups.Single(group => group.TemplateName == "CreditCard");
        var amex = cards.Members.Single(member => member.Name == "Amex");

        using (new AssertionScope())
        {
            amex.NextStatement.Should().BeEquivalentTo(
                new AccountNextStatementDTO { Year = 2026, Month = 9, OutstandingTotal = 150m, PotLinkedTotal = 120m });
            amex.PotLinkedOwed.Should().Be(160m);
            cards.Members.Single(member => member.Name == "Visa").PotLinkedOwed.Should().Be(25m);
            cards.Totals.Single().NextStatementPotLinkedTotal.Should().Be(145m);
            cards.Totals.Single().PotLinkedOwedTotal.Should().Be(185m);
            groups.Where(group => group.TemplateName != "CreditCard").SelectMany(group => group.Members)
                .Should().OnlyContain(member => member.PotLinkedOwed == null);
            groups.Where(group => group.TemplateName == "Bank").SelectMany(group => group.Totals)
                .Should().OnlyContain(total => total.NextStatementPotLinkedTotal == null && total.PotLinkedOwedTotal == null);
        }
    }

    [Fact]
    public void GetTemplateGroups_Totals_SumCashbackPerCurrencyOnlyWhereAMemberEarnsIt()
    {
        var monzo = TestAccounts.Bank("Monzo", cashbackRatePercent: 2m);
        _repository.Accounts.Add(monzo);
        var expense = Expense.Create(new DateOnly(2026, 9, 10), "Shop", 50m, _groceries, monzo, creditCard: null);
        expense.SetCashbackAmount(1.5m);
        _repository.Expenses.Add(expense);

        var banks = _sut.GetTemplateGroups(2026, 9).Single(group => group.TemplateName == "Bank");

        banks.Totals.Select(total => (total.Currency, total.CashbackTotal)).Should().Equal(("GBP", (decimal?)1.5m), ("BRL", null));
    }

    [Fact]
    public void GetTemplateGroups_Totals_LeaveAPaidStatementOutOfTheMonthsOpenStatementTotal()
    {
        _repository.Accounts.Add(_amex);
        AddCharge(new DateOnly(2026, 9, 3), 30m, new DateOnly(2026, 9, 1));
        var statement = CardStatement.Create(_amex, 2026, 9);
        statement.MarkLegacyPaid();
        _repository.CardStatements.Add(statement);

        var cards = _sut.GetTemplateGroups(2026, 9).Single(group => group.TemplateName == "CreditCard");

        cards.Totals.Single().OpenStatementTotal.Should().Be(0m);
    }

    [Fact]
    public void GetTemplateGroups_SettlementGroup_MembersCarryMonthEndBalancePerCurrencyAndOtherParticipantWithNoTotals()
    {
        var mae = TestAccounts.Settlement("Mãe", [Currency.BRL, Currency.GBP], "Mãe");
        var samuel = TestAccounts.Settlement("Samuel", [Currency.GBP], "Samuel");
        _repository.Accounts.AddRange([mae, samuel]);
        _repository.SettlementTransactions.AddRange(
        [
            SettlementTransaction.Create(mae, new DateOnly(2026, 9, 2), "Paid by you", null, SettlementPayer.You, Currency.BRL, 300m, 45.5m, TestClock.Today),
            SettlementTransaction.Create(mae, new DateOnly(2026, 9, 3), "Paid by Mãe", null, SettlementPayer.Other, Currency.BRL, 100m, null, TestClock.Today),
            SettlementTransaction.Create(mae, new DateOnly(2026, 10, 1), "Next month", null, SettlementPayer.You, Currency.GBP, 10m, 65m, TestClock.Today)
        ]);

        var settlement = _sut.GetTemplateGroups(2026, 9).Single(group => group.TemplateName == "Settlement");

        using (new AssertionScope())
        {
            settlement.Members.Select(member => member.Name).Should().Equal("Mãe", "Samuel");
            settlement.Members[0].Currency.Should().Be("BRL");
            settlement.Members[0].Balance.Should().Be(200m);
            settlement.Members[0].CurrencyBalances.Select(balance => (balance.Currency, balance.Balance)).Should().Equal(("BRL", 200m), ("GBP", 45.5m));
            settlement.Members[0].OtherParticipant.Should().Be("Mãe");
            settlement.Members[1].CurrencyBalances.Select(balance => (balance.Currency, balance.Balance)).Should().Equal(("GBP", 0m));
            settlement.Members[1].OtherParticipant.Should().Be("Samuel");
            settlement.Totals.Should().BeEmpty();
        }
    }

    [Fact]
    public void GetTemplateGroups_NonSettlementMembers_HaveTheirMainCurrencyBalanceAndNoOtherParticipant()
    {
        _repository.Accounts.Add(_amex);
        AddCharge(new DateOnly(2026, 9, 3), 30m, new DateOnly(2026, 9, 1));

        var members = _sut.GetTemplateGroups(2026, 9).SelectMany(group => group.Members).ToList();

        using (new AssertionScope())
        {
            members.Should().AllSatisfy(member =>
            {
                member.CurrencyBalances.Select(balance => (balance.Currency, balance.Balance)).Should().Equal((member.Currency, member.Balance));
                member.OtherParticipant.Should().BeNull();
            });
            members.Single(member => member.Name == "Amex").CurrencyBalances.Single().Balance.Should().Be(-30m);
        }
    }

    [Fact]
    public void GetTemplateGroups_NoAccounts_ReturnsNoGroups()
    {
        _repository.Accounts.Clear();

        _sut.GetTemplateGroups(2026, 9).Should().BeEmpty();
    }

    [Fact]
    public void GetTemplateGroups_InvalidMonth_ThrowsArgumentOutOfRange()
    {
        var act = () => _sut.GetTemplateGroups(2026, 13);

        act.Should().Throw<ArgumentOutOfRangeException>();
        _tracer.ShouldHaveFailedSpan<ArgumentOutOfRangeException>("CashFlow.AccountGroupSummaryService.GetTemplateGroups");
    }

    [Fact]
    public void GetTemplateGroups_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnNextRead = new InvalidOperationException("simulated failure");

        var act = () => _sut.GetTemplateGroups(2026, 9);

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.AccountGroupSummaryService.GetTemplateGroups");
    }

    [Fact]
    public void GetDefaultGroupSummary_CardMemberWithPaidStatement_HasNothingOutstandingEvenWithUnsettledCharges()
    {
        _repository.Accounts.Add(_amex);
        AddCharge(new DateOnly(2026, 9, 3), 30m, new DateOnly(2026, 9, 1));
        var statement = CardStatement.Create(_amex, 2026, 9);
        statement.MarkLegacyPaid();
        _repository.CardStatements.Add(statement);

        var amex = _sut.GetDefaultGroupSummary(2026, 9).Members.Single(member => member.Name == "Amex");

        amex.Statement.Should().BeEquivalentTo(new { OutstandingTotal = 0m, IsPaid = true });
    }

    [Fact]
    public void GetDefaultGroupSummary_CardMemberWithoutStatementThisMonth_IsUnpaidWithNothingOutstanding()
    {
        _repository.Accounts.Add(_amex);
        var augustStatement = CardStatement.Create(_amex, 2026, 8);
        augustStatement.MarkLegacyPaid();
        _repository.CardStatements.Add(augustStatement);

        var amex = _sut.GetDefaultGroupSummary(2026, 9).Members.Single(member => member.Name == "Amex");

        amex.Statement.Should().BeEquivalentTo(new { OutstandingTotal = 0m, IsPaid = false });
    }

    [Fact]
    public void GetDefaultGroupSummary_CardMembers_StayOutOfTheBankTotalAndSumIntoTheCardTotal()
    {
        var visa = TestAccounts.CreditCard("Visa");
        _repository.Accounts.AddRange([_amex, visa]);
        AddCharge(new DateOnly(2026, 9, 3), 30m, new DateOnly(2026, 9, 1));
        _repository.Expenses.Add(Expense.Create(
            new DateOnly(2026, 9, 4), "Shop", 15.50m, _groceries, null, visa, invoiceDate: new DateOnly(2026, 9, 1)));

        var summary = _sut.GetDefaultGroupSummary(2026, 9);

        using (new AssertionScope())
        {
            summary.Totals.Select(total => (total.Currency, total.Balance, total.CardOutstandingTotal)).Should().Equal(
                ("GBP", 1200m, 45.50m),
                ("BRL", 500m, 0m));
        }
    }

    [Theory]
    [InlineData(10, 0, true)]
    [InlineData(11, 5, false)]
    [InlineData(12, 20, false)]
    [InlineData(9, 0, false)]
    public void GetTemplateGroups_TrackedCard_MonthStatementAndFooterFollowThePaymentOrder(int month, int amount, bool isPaid)
    {
        AddTrackedPaypal();

        var cards = _sut.GetTemplateGroups(2026, month).Single(group => group.TemplateName == "CreditCard");

        using (new AssertionScope())
        {
            cards.Members.Single().Statement.Should().BeEquivalentTo(new { OutstandingTotal = (decimal)amount, IsPaid = isPaid });
            cards.Totals.Single().OpenStatementTotal.Should().Be(amount);
        }
    }

    [Fact]
    public void GetTemplateGroups_TrackedCard_NextStatementIsTheOldestStillShort_ThenTheOpenOne_ThenNone()
    {
        var paypal = AddTrackedPaypal();

        var stillShort = NextStatementOf(paypal);
        Pay(paypal, new DateOnly(2026, 11, 10), 5m);
        var open = NextStatementOf(paypal);
        Pay(paypal, new DateOnly(2026, 11, 12), 500m);
        var none = NextStatementOf(paypal);

        using (new AssertionScope())
        {
            stillShort.Should().BeEquivalentTo(new AccountNextStatementDTO { Year = 2026, Month = 11, OutstandingTotal = 5m, PotLinkedTotal = 0m });
            open.Should().BeEquivalentTo(new AccountNextStatementDTO { Year = 2026, Month = 12, OutstandingTotal = 20m, PotLinkedTotal = 0m });
            none.Should().BeNull();
        }
    }

    [Fact]
    public void GetTemplateGroups_TrackedCardStatementPaidBeforeTracking_IsPaidAndNotNext()
    {
        var paypal = AddTrackedPaypal();
        var september = CardStatement.Create(paypal, 2026, 9);
        september.MarkLegacyPaid();
        _repository.CardStatements.Add(september);
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 9, 3), "Taxi", 40m, _groceries, null, paypal));

        var member = _sut.GetTemplateGroups(2026, 9).SelectMany(group => group.Members).Single(candidate => candidate.AccountId == paypal.Id);

        using (new AssertionScope())
        {
            member.Statement.Should().BeEquivalentTo(new { OutstandingTotal = 0m, IsPaid = true });
            member.NextStatement!.Month.Should().Be(11);
        }
    }

    private AccountNextStatementDTO? NextStatementOf(Account card) =>
        _sut.GetTemplateGroups(2026, 11).SelectMany(group => group.Members).Single(member => member.AccountId == card.Id).NextStatement;

    private void Pay(Account card, DateOnly date, decimal amount) =>
        _repository.Transfers.Add(Transfer.CreateCardPayment(date, _barclays, card, amount, null, new DateOnly(2026, 11, 15)));

    private Account AddTrackedPaypal() => TestAccounts.SeedTrackedPaypal(_repository, _barclays, _groceries);

    private void AddCardPotWithdrawal(Account potsAccount, Account card, decimal amount, DateOnly statementMonth)
    {
        var operation = PotWithdrawal.Build(
            potsAccount, potsAccount.Pots![0], amount, new DateOnly(2026, 8, 10), "Flights", bank: null, _home, Guid.NewGuid(),
            new DateOnly(2026, 9, 1), new PotWithdrawalCard(card, statementMonth, IsPending: false));
        _repository.PotTransactions.AddRange(operation.Transactions);
        _repository.Expenses.AddRange(operation.Expenses);
    }

    private Expense AddCharge(DateOnly date, decimal value, DateOnly invoiceDate)
    {
        var charge = Expense.Create(date, "Charge", value, _groceries, null, _amex, invoiceDate: invoiceDate);
        _repository.Expenses.Add(charge);
        return charge;
    }
}
