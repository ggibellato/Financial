using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using FluentAssertions;
using FluentAssertions.Execution;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class AccountTransactionSearchTests
{
    private const string SpanName = "CashFlow.AccountQueryService.SearchAccountTransactions";
    private static readonly DateOnly FirstDay = new(2026, 1, 1);

    private readonly StubCashFlowRepository _repository;
    private readonly RecordingTelemetryTracer _tracer;
    private readonly AccountQueryService _sut;
    private readonly Account _barclays = TestAccounts.Bank("Barclays");
    private readonly Account _amex = TestAccounts.CreditCard("Amex");
    private readonly Category _groceries = Category.Create("Mercado");
    private readonly Category _home = Category.Create("Casa");
    private readonly IncomeSource _salary = IncomeSource.Create("Salary", IncomeGroup.Salary);

    public AccountTransactionSearchTests()
    {
        _repository = new StubCashFlowRepository();
        _repository.Accounts.AddRange([_barclays, _amex]);
        _tracer = new RecordingTelemetryTracer();
        _sut = new AccountQueryService(_repository, TestClock.At(TestClock.MidOctober), _tracer, new RecordingLogger<AccountQueryService>());
    }

    [Fact]
    public void SearchTransactions_MoreThanOnePage_ListsEveryRowOnceNewestFirst()
    {
        AddExpensesOnSharedDates(120);

        var pages = AllPages(new AccountTransactionSearchDTO());

        using (new AssertionScope())
        {
            pages.Select(page => page.Transactions.Count).Should().Equal(50, 50, 20);
            pages.Should().OnlyContain(page => page.TotalCount == 120 && page.MatchingCount == 120);
            var rows = pages.SelectMany(page => page.Transactions).ToList();
            rows.Select(row => row.Id).Should().BeEquivalentTo(_repository.Expenses.Select(expense => expense.Id));
            rows.Select(row => row.Date).Should().BeInDescendingOrder();
        }
    }

    [Fact]
    public void SearchTransactions_ExactlyOnePage_HasNoNextPage()
    {
        AddExpensesOnSharedDates(50);

        var page = Search(new AccountTransactionSearchDTO());

        using (new AssertionScope())
        {
            page.Transactions.Should().HaveCount(50);
            page.NextCursor.Should().BeNull();
            _tracer.ShouldHaveSucceededSpan(SpanName).Attributes[TelemetryAttributeKeys.EntityId].Should().Be(_barclays.Id.ToString());
        }
    }

    [Fact]
    public void SearchTransactions_RowAddedOrRemovedBetweenPages_NeitherSkipsNorRepeatsTheOthers()
    {
        AddExpensesOnSharedDates(80);
        var first = Search(new AccountTransactionSearchDTO());
        _repository.Expenses.RemoveAll(expense => expense.Id == first.Transactions[0].Id);
        _repository.Expenses.RemoveAll(expense => expense.Id == first.Transactions[^1].Id);
        AddExpense("Newest", new DateOnly(2026, 9, 1), _groceries);

        var second = Search(new AccountTransactionSearchDTO { Cursor = first.NextCursor });

        using (new AssertionScope())
        {
            second.Transactions.Should().HaveCount(30);
            second.Transactions.Select(row => row.Id).Should().NotIntersectWith(first.Transactions.Select(row => row.Id));
            second.Transactions.Should().NotContain(row => row.Description == "Newest");
        }
    }

    [Fact]
    public void SearchTransactions_RoundUpAndCashbackOfOneExpenseAcrossAPageEnd_AreBothListed()
    {
        var bank = TestAccounts.Bank("Chase", roundUpEnabled: true, cashbackRatePercent: 1m);
        var saver = TestAccounts.Savings("Saver");
        bank.SetCashbackDestination(MoneyDestination.ToAccount(saver.Id), saver);
        saver.SetSavings(SavingsTerms.Create(InterestFrequency.Monthly, 5, isTaxFree: false, [InterestRate.Create(4.5m, FirstDay)], roundUpOnly: true));
        bank.SetRoundUpDestination(MoneyDestination.ToAccount(saver.Id), saver);
        _repository.Accounts.AddRange([bank, saver]);
        var expense = Expense.Create(FirstDay, "Tesco", 9.40m, _groceries, bank, creditCard: null);
        expense.SetRoundUpAmount(0.60m);
        expense.SetCashbackAmount(0.09m);
        _repository.Expenses.Add(expense);
        for (var day = 1; day <= 49; day++)
            _repository.BalanceAdjustments.Add(BalanceAdjustment.Create(FirstDay.AddDays(day), saver, 0m, 1m, null));

        var first = Search(saver, new AccountTransactionSearchDTO());
        var second = Search(saver, new AccountTransactionSearchDTO { Cursor = first.NextCursor });

        using (new AssertionScope())
        {
            first.Transactions[^1].Kind.Should().Be("Cashback");
            second.Transactions.Should().ContainSingle().Which.Kind.Should().Be("RoundUp");
        }
    }

    [Fact]
    public void SearchTransactions_CategoryFilter_CoversRowsBeyondTheFirstPageAndPagesTheMatches()
    {
        AddExpensesOnSharedDates(60);
        AddExpense("Paint", new DateOnly(2025, 3, 1), _home);

        var page = Search(new AccountTransactionSearchDTO { CategoryPaths = ["Casa"] });

        using (new AssertionScope())
        {
            page.Transactions.Should().ContainSingle().Which.Description.Should().Be("Paint");
            page.NextCursor.Should().BeNull();
            page.MatchingCount.Should().Be(1);
            page.TotalCount.Should().Be(61);
        }
    }

    [Fact]
    public void SearchTransactions_TypeFilter_TellsInterestFromOtherIncome()
    {
        var saver = TestAccounts.Savings("Saver");
        _repository.Accounts.Add(saver);
        _repository.Incomes.Add(Income.Create(FirstDay, IncomeSource.Create("Interest", IncomeGroup.DividendoJuros), null, 3m, saver, "January interest"));
        _repository.Incomes.Add(Income.Create(FirstDay, _salary, null, 100m, saver, "Gift"));

        using (new AssertionScope())
        {
            Descriptions(saver, new AccountTransactionSearchDTO { Types = ["Interest"] }).Should().Equal("January interest");
            Descriptions(saver, new AccountTransactionSearchDTO { Types = ["Income"] }).Should().Equal("Gift");
        }
    }

    [Fact]
    public void SearchTransactions_NothingTicked_ListsNoRows()
    {
        AddExpense("Tesco", FirstDay, _groceries);

        using (new AssertionScope())
        {
            Descriptions(_barclays, new AccountTransactionSearchDTO { Types = [] }).Should().BeEmpty();
            Descriptions(_barclays, new AccountTransactionSearchDTO { CategoryPaths = [] }).Should().BeEmpty();
        }
    }

    [Theory]
    [InlineData("  TESCO ", "Tesco Extra")]
    [InlineData("   ", "Tesco Extra", "Paint")]
    public void SearchTransactions_DescriptionFilter_MatchesAnyPartIgnoringCaseAndSpacesAround(string description, params string[] expected)
    {
        AddExpense("Tesco Extra", FirstDay, _groceries);
        AddExpense("Paint", FirstDay, _home);
        _repository.BalanceAdjustments.Add(BalanceAdjustment.Create(FirstDay, _barclays, 0m, 1m, null));

        Descriptions(_barclays, new AccountTransactionSearchDTO { Description = description }).Where(text => text is not null).Should().BeEquivalentTo(expected);
    }

    [Fact]
    public void SearchTransactions_IncomeDepositWithoutDescription_IsFoundByTheTextShownForIt()
    {
        var pots = TestAccounts.Pots("Holiday pots");
        var pot = Pot.Create("Trips", 100m);
        pots.AddPot(pot);
        _repository.Accounts.Add(pots);
        _repository.PotTransactions.Add(PotTransaction.Create(pot, 90m, FirstDay, "", operationId: Guid.NewGuid()));

        Search(pots, new AccountTransactionSearchDTO { Description = "from an income" }).Transactions.Should().ContainSingle();
    }

    [Fact]
    public void SearchTransactions_AvailableFilterValues_CoverTheWholeAccountWhateverTheFilter()
    {
        AddExpense("Tesco", FirstDay, _groceries);
        AddExpense("Paint", FirstDay, _home);
        _repository.Incomes.Add(Income.Create(FirstDay, _salary, null, 300m, _barclays, "Pay"));

        var page = Search(new AccountTransactionSearchDTO { Description = "Tesco" });

        using (new AssertionScope())
        {
            page.AvailableTypes.Should().Equal("Expense", "Income");
            page.AvailableCategoryPaths.Should().Equal("Casa", "Mercado");
        }
    }

    [Fact]
    public void SearchTransactions_Card_ListsTheChargesOfEveryStatement()
    {
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 9, 3), "Taxi", 12m, _groceries, null, _amex));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 10, 3), "Fuel", 30m, _groceries, null, _amex));

        Descriptions(_amex, new AccountTransactionSearchDTO()).Should().Equal("Fuel", "Taxi");
    }

    [Theory]
    [InlineData("")]
    [InlineData("2026-10-01")]
    [InlineData("01/10/2026_8f3b1c1a-2e3a-4b1a-9a7f-100000000001_Expense")]
    [InlineData("2026-10-01_nobody_Expense")]
    public void SearchTransactions_MalformedCursor_ThrowsArgumentExceptionAndFailsTheSpan(string cursor)
    {
        var act = () => Search(new AccountTransactionSearchDTO { Cursor = cursor });

        act.Should().Throw<ArgumentException>();
        _tracer.ShouldHaveFailedSpan<ArgumentException>(SpanName);
    }

    [Fact]
    public void SearchTransactions_UnknownAccount_ThrowsKeyNotFoundAndFailsTheSpan()
    {
        var act = () => _sut.SearchTransactions(Guid.NewGuid(), new AccountTransactionSearchDTO());

        act.Should().Throw<KeyNotFoundException>();
        _tracer.ShouldHaveFailedSpan<KeyNotFoundException>(SpanName);
    }

    private AccountTransactionPageDTO Search(AccountTransactionSearchDTO search) => Search(_barclays, search);

    private AccountTransactionPageDTO Search(Account account, AccountTransactionSearchDTO search) => _sut.SearchTransactions(account.Id, search);

    private IEnumerable<string?> Descriptions(Account account, AccountTransactionSearchDTO search) =>
        Search(account, search).Transactions.Select(row => row.Description);

    private List<AccountTransactionPageDTO> AllPages(AccountTransactionSearchDTO search)
    {
        var pages = new List<AccountTransactionPageDTO> { Search(search) };
        while (pages[^1].NextCursor is { } cursor)
            pages.Add(Search(new AccountTransactionSearchDTO { Cursor = cursor }));
        return pages;
    }

    private void AddExpense(string description, DateOnly date, Category category) =>
        _repository.Expenses.Add(Expense.Create(date, description, 5m, category, _barclays, creditCard: null));

    private void AddExpensesOnSharedDates(int count)
    {
        for (var index = 0; index < count; index++)
            AddExpense($"Shop {index}", FirstDay.AddDays(index / 7), _groceries);
    }
}
