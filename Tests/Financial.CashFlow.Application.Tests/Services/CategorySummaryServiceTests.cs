using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Application.Tests.TestHelpers;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using Microsoft.Extensions.Time.Testing;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Logging.Abstractions;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class CategorySummaryServiceTests
{
    private static readonly int CurrentYear = TestClock.Today.Year;
    private static readonly Microsoft.Extensions.Logging.ILogger<CategorySummaryService> Logger = NullLogger<CategorySummaryService>.Instance;
    private static readonly Microsoft.Extensions.Logging.ILogger<IncomeSummaryService> IncomeLogger = NullLogger<IncomeSummaryService>.Instance;

    private static readonly Account Barclays = TestAccounts.Bank("Barclays", roundUpEnabled: false);
    private static readonly Account Trading212 = TestAccounts.Bank("Trading212", roundUpEnabled: true);
    private static readonly Account Chase = TestAccounts.Bank("Chase", roundUpEnabled: true);
    private static readonly Account BarclaysPlatinumVisa8003 = TestAccounts.CreditCard("BarclaysPlatinumVisa8003");
    private static readonly Account BaAmex = TestAccounts.CreditCard("BaAmex");

    private static IncomeSource Source(string name) => IncomeSource.Create(name, IncomeGroup.NonReportable);

    private readonly StubCashFlowRepository _repository;
    private readonly RecordingTelemetryTracer _tracer;
    private readonly CategorySummaryService _sut;

    public CategorySummaryServiceTests()
    {
        _repository = CreateRepository();
        _tracer = new RecordingTelemetryTracer();
        _sut = CreateService();
    }

    /// <summary>The internal IIncomeSummaryService collaborator gets its own throwaway tracer, so a
    /// composite call's spans stay attributable to CategorySummaryService alone in _tracer.Spans -
    /// matching what the single pre-split class recorded.</summary>
    private CategorySummaryService CreateService(StubCashFlowRepository? repository = null, TimeProvider? timeProvider = null)
    {
        var repo = repository ?? _repository;
        var clock = timeProvider ?? TestClock.At();
        var incomeSummaryService = new IncomeSummaryService(repo, new RecordingTelemetryTracer(), IncomeLogger, clock);
        return new(repo, incomeSummaryService, _tracer, Logger, clock);
    }

    private static Category CategoryByName(StubCashFlowRepository repository, string name) =>
        repository.Categories.First(c => c.Name == name);

    // Pinned to a fixed mid-year date so "current year" averaging tests don't have to branch on
    // (or silently no-op during) the real wall-clock month - June guarantees 5 completed months.
    private static readonly DateTimeOffset PinnedNow = new(CurrentYear, 6, 15, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly PinnedMonthStart = new(CurrentYear, 6, 1);
    private const int PinnedMonthsElapsed = 5;

    [Fact]
    public void GetCategoryTotalsAnnualForYear_RecordsSuccessfulSpan()
    {
        _sut.GetCategoryTotalsAnnualForYear(2026);

        var span = _tracer.Spans.Should().ContainSingle().Which;
        span.Name.Should().Be("CashFlow.CategorySummaryService.GetCategoryTotalsAnnualForYear");
        span.Attributes[TelemetryAttributeKeys.BoundedContext].Should().Be("CashFlow");
        span.Attributes[TelemetryAttributeKeys.EntityType].Should().Be("AnnualSummary");
        span.Attributes[TelemetryAttributeKeys.OperationResult].Should().Be(TelemetryOperationResults.Success);
    }

    [Fact]
    public void GetCategoryTotalsAnnualForYear_CategoryTotals_AnnualTotalEqualsSumOfMonthlyTotals()
    {
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 1, 5), "Jan", 100m, CategoryByName(_repository, "Mercado"), Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 3, 5), "Mar", 50m, CategoryByName(_repository, "Mercado"), Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 12, 5), "Dec", 25m, CategoryByName(_repository, "Mercado"), Barclays, null));

        var result = _sut.GetCategoryTotalsAnnualForYear(2026).CategoryTotals;

        var mercado = result.Single(c => c.Category == "Mercado");
        mercado.MonthlyTotals[0].Should().Be(100m);
        mercado.MonthlyTotals[2].Should().Be(50m);
        mercado.MonthlyTotals[11].Should().Be(25m);
        mercado.AnnualTotal.Should().Be(mercado.MonthlyTotals.Sum());
        mercado.AnnualTotal.Should().Be(175m);
    }

    [Fact]
    public void GetCategoryTotalsAnnualForYear_CategoryTotals_ExcludesExpensesFromOtherYears()
    {
        _repository.Expenses.Add(Expense.Create(new DateOnly(2025, 1, 5), "Last year", 999m, CategoryByName(_repository, "Mercado"), Barclays, null));

        var result = _sut.GetCategoryTotalsAnnualForYear(2026).CategoryTotals;

        result.Single(c => c.Category == "Mercado").AnnualTotal.Should().Be(0m);
    }

    [Fact]
    public void GetCategoryTotalsAnnualForYear_CategoryTotals_DeactivatedCategory_StillIncludesItsHistoricalTotal()
    {
        var deactivatedCategory = Category.Create("RetiredCategory", isActive: false);
        _repository.Categories.Add(deactivatedCategory);
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 3, 5), "Old category spend", 75m, deactivatedCategory, Barclays, null));

        var result = _sut.GetCategoryTotalsAnnualForYear(2026).CategoryTotals;

        result.Should().ContainSingle(c => c.Category == "RetiredCategory" && c.AnnualTotal == 75m);
    }

    [Fact]
    public void GetCategoryTotalsAnnualForYear_CategoryTotals_UnpaidCardCharge_CountsTowardInvoiceMonthNotChargeMonth()
    {
        _repository.Expenses.Add(Expense.Create(
            new DateOnly(2026, 7, 29), "Cutoff charge", 40m, CategoryByName(_repository, "Mercado"), null,
           BarclaysPlatinumVisa8003, new DateOnly(2026, 8, 1)));

        var result = _sut.GetCategoryTotalsAnnualForYear(2026).CategoryTotals;

        var mercado = result.Single(c => c.Category == "Mercado");
        using (new AssertionScope())
        {
            mercado.MonthlyTotals[6].Should().Be(0m);
            mercado.MonthlyTotals[7].Should().Be(40m);
        }
    }

    [Fact]
    public async Task GetCategoryTotalsAnnualForYear_StatementPaidInTheFollowingMonth_KeepsItsChargesInTheStatementMonth()
    {
        var repository = CreateRepository(seedDefaultBanks: true, seedDefaultCreditCards: true);
        var card = repository.CardAccounts.First(c => c.Name == "BarclaysPlatinumVisa8003");
        repository.Expenses.Add(Expense.Create(new DateOnly(2026, 7, 10), "Groceries", 30m, CategoryByName(repository, "Mercado"), null, card));
        repository.Expenses.Add(Expense.Create(new DateOnly(2026, 7, 20), "Groceries", 20m, CategoryByName(repository, "Mercado"), null, card));
        var cardStatements = new CardStatementService(
            repository, TestClock.At(new DateTimeOffset(2026, 8, 3, 12, 0, 0, TimeSpan.FromHours(1))),
            NullLogger<CardStatementService>.Instance, new RecordingTelemetryTracer());
        var statement = CardStatement.Create(card, 2026, 7);
        repository.CardStatements.Add(statement);
        await cardStatements.MarkStatementPaidAsync(
            statement.Id, new() { PaymentSourceBankId = repository.Accounts.First(a => a.Name == "Trading212").Id });

        var result = CreateService(repository).GetCategoryTotalsAnnualForYear(2026);

        var mercado = result.CategoryTotals.Single(c => c.Category == "Mercado");
        using (new AssertionScope())
        {
            repository.Transfers.Should().ContainSingle().Which.Date.Should().Be(new DateOnly(2026, 8, 3));
            repository.Expenses.Should().OnlyContain(e => e.PaymentStatus == ExpensePaymentStatus.CreditCardCharge);
            mercado.MonthlyTotals[6].Should().Be(50m);
            mercado.MonthlyTotals[7].Should().Be(0m);
            result.TotalDespesasMonthly[6].Should().Be(50m);
            result.TotalDespesasMonthly[7].Should().Be(0m);
        }
    }

    [Fact]
    public void GetCategoryTotalsAnnualForYear_CategoryTotals_MixOfUnpaidSettledAndBank_NoExpenseCountedInMoreThanOneMonth()
    {
        _repository.Expenses.Add(Expense.Create(
            new DateOnly(2026, 7, 29), "Unpaid cutoff", 10m, CategoryByName(_repository, "Mercado"), null,
           BarclaysPlatinumVisa8003, new DateOnly(2026, 8, 1)));
        var settled = Expense.Create(new DateOnly(2026, 7, 12), "Settled", 20m, CategoryByName(_repository, "Mercado"), null, BaAmex);
        settled.Settle(Trading212, new DateOnly(2026, 7, 20));
        _repository.Expenses.Add(settled);
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 7, 15), "Bank", 30m, CategoryByName(_repository, "Mercado"), Chase, null));

        var result = _sut.GetCategoryTotalsAnnualForYear(2026).CategoryTotals;

        var mercado = result.Single(c => c.Category == "Mercado");
        using (new AssertionScope())
        {
            mercado.MonthlyTotals[6].Should().Be(50m);
            mercado.MonthlyTotals[7].Should().Be(10m);
            mercado.AnnualTotal.Should().Be(60m);
        }
    }

    [Fact]
    public void GetCategoryTotalsAnnualForYear_CategoryTotals_DecemberChargeInvoicedInJanuary_CountsTowardFollowingYearNotChargeYear()
    {
        _repository.Expenses.Add(Expense.Create(
            new DateOnly(2025, 12, 30), "Year-end cutoff", 40m, CategoryByName(_repository, "Mercado"), null,
           BarclaysPlatinumVisa8003, new DateOnly(2026, 1, 1)));

        var resultFor2025 = _sut.GetCategoryTotalsAnnualForYear(2025).CategoryTotals;
        var resultFor2026 = _sut.GetCategoryTotalsAnnualForYear(2026).CategoryTotals;

        using (new AssertionScope())
        {
            resultFor2025.Single(c => c.Category == "Mercado").AnnualTotal.Should().Be(0m);
            resultFor2026.Single(c => c.Category == "Mercado").MonthlyTotals[0].Should().Be(40m);
        }
    }

    [Fact]
    public void GetCategoryTotalsAnnualForYear_InvestmentTotalResolvesViaIsInvestmentFlagNotCategoryName()
    {
        // Uses a category named nothing like "Investimento" to prove the Resultado calculation
        // resolves the investment series via the IsInvestment flag, not a hardcoded name lookup.
        // Replaces (rather than adds to) the seeded "Investimento" category, since only one
        // category is ever expected to carry the flag at a time.
        _repository.Categories.RemoveAll(c => c.Name == "Investimento");
        var customInvestmentCategory = Category.Create("MinhasAcoes", isInvestment: true);
        _repository.Categories.Add(customInvestmentCategory);
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 1, 5), "Stock purchase", 40m, customInvestmentCategory, Barclays, null));

        var result = _sut.GetCategoryTotalsAnnualForYear(2026);

        // No income, 40 in total despesas (the investment expense counts toward despesas too),
        // 40 in the investment series itself: Resultado = 0 - 40 + 40 = 0. A name-based lookup
        // would find no expenses under "Investimento" and yield -40 instead.
        result.ResultadoMonthly[0].Should().Be(0m);
    }

    [Fact]
    public void GetCategoryTotalsAnnualForYear_TotalDespesasMonthlyEqualsSumOfAllCategoriesPerMonth()
    {
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 1, 5), "Groceries", 100m, CategoryByName(_repository, "Mercado"), Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 1, 5), "Investing", 30m, CategoryByName(_repository, "Investimento"), Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 2, 5), "Groceries", 50m, CategoryByName(_repository, "Mercado"), Barclays, null));

        var result = _sut.GetCategoryTotalsAnnualForYear(2026);

        using (new AssertionScope())
        {
            result.TotalDespesasMonthly[0].Should().Be(130m);
            result.TotalDespesasMonthly[1].Should().Be(50m);
            result.TotalDespesasMonthly.Skip(2).Should().OnlyContain(v => v == 0m);
        }
    }

    [Fact]
    public void GetCategoryTotalsAnnualForYear_ResultadoMonthlyExcludesDividendoJurosAndIncludesInvestimento()
    {
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 1, 5), "Groceries", 100m, CategoryByName(_repository, "Mercado"), Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 1, 5), "Investing", 30m, CategoryByName(_repository, "Investimento"), Barclays, null));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 1, 5), Source("Gleison"), 1000m, 800m, Barclays));
        // DividendoJuros is seeded deliberately: the corrected formula must exclude it entirely.
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 1, 5), Source("DividendoJuros"), null, 20m, Barclays));

        var result = _sut.GetCategoryTotalsAnnualForYear(2026);

        // Resultado = SalaryAfterTaxes(800) - TotalDespesas(130) + Investimento(30) = 700, not 720.
        result.ResultadoMonthly[0].Should().Be(700m);
    }

    [Fact]
    [Trait("AC", "P75-F06-annual-category-totals-breakdown-01")]
    public void GetCategoryTotalsAnnualForYear_SubLevels_ReturnDirectAndRolledUpFiguresPerCategory()
    {
        var mercado = CategoryByName(_repository, "Mercado");
        var feira = Category.Create("Feira", parent: mercado);
        var fruit = Category.Create("Fruit", parent: feira);
        _repository.Categories.AddRange([fruit, feira]);
        _repository.Expenses.Add(Expense.Create(new DateOnly(2025, 1, 5), "Groceries", 40m, mercado, Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2025, 1, 6), "Market", 50m, feira, Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2025, 3, 6), "Apples", 150m, fruit, Barclays, null));

        var result = _sut.GetCategoryTotalsAnnualForYear(2025).CategoryTotals;

        result.Where(c => c.Path.StartsWith("Mercado")).Should().BeEquivalentTo(
            new CategoryAnnualTotalDTO[]
            {
                new()
                {
                    CategoryId = mercado.Id, ParentId = null, Category = "Mercado", Path = "Mercado",
                    MonthlyTotals = [90m, 0m, 150m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m], AnnualTotal = 240m, Average = 20m,
                    Direct = new() { MonthlyTotals = [40m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m], AnnualTotal = 40m, Average = 3.33m }
                },
                new()
                {
                    CategoryId = feira.Id, ParentId = mercado.Id, Category = "Feira", Path = "Mercado › Feira",
                    MonthlyTotals = [50m, 0m, 150m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m], AnnualTotal = 200m, Average = 16.67m,
                    Direct = new() { MonthlyTotals = [50m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m], AnnualTotal = 50m, Average = 4.17m }
                },
                new()
                {
                    CategoryId = fruit.Id, ParentId = feira.Id, Category = "Fruit", Path = "Mercado › Feira › Fruit",
                    MonthlyTotals = [0m, 0m, 150m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m], AnnualTotal = 150m, Average = 12.5m,
                    Direct = new() { MonthlyTotals = [0m, 0m, 150m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m], AnnualTotal = 150m, Average = 12.5m }
                }
            },
            options => options.WithStrictOrdering());
    }

    [Fact]
    [Trait("AC", "P75-F06-annual-category-totals-breakdown-01")]
    public void GetCategoryTotalsAnnualForYear_SubLevelAverages_LeaveOutTheCurrentAndLaterMonths()
    {
        var service = CreateService(timeProvider: new FakeTimeProvider(PinnedNow));
        var mercado = CategoryByName(_repository, "Mercado");
        var feira = Category.Create("Feira", parent: mercado);
        _repository.Categories.Add(feira);
        _repository.Expenses.Add(Expense.Create(new DateOnly(CurrentYear, 1, 5), "Groceries", 100m, mercado, Barclays, null));
        _repository.Expenses.Add(Expense.Create(PinnedMonthStart.AddDays(-1), "Market", 200m, feira, Barclays, null));
        _repository.Expenses.Add(Expense.Create(PinnedMonthStart, "Market", 9999m, feira, Barclays, null));
        _repository.Expenses.Add(Expense.Create(PinnedMonthStart.AddMonths(1), "Groceries", 9999m, mercado, Barclays, null));

        var result = service.GetCategoryTotalsAnnualForYear(CurrentYear).CategoryTotals;

        using (new AssertionScope())
        {
            result.Single(c => c.Path == "Mercado").Average.Should().Be(60m);
            result.Single(c => c.Path == "Mercado").Direct.Average.Should().Be(20m);
            result.Single(c => c.Path == "Mercado › Feira").Average.Should().Be(40m);
        }
    }

    [Fact]
    [Trait("AC", "P75-F06-annual-category-totals-breakdown-04")]
    public void GetCategoryTotalsAnnualForYear_ExpensesOnSubLevels_KeepTotalDespesasAndResultado()
    {
        var mercado = CategoryByName(_repository, "Mercado");
        var investimento = CategoryByName(_repository, "Investimento");
        var feira = Category.Create("Feira", parent: mercado);
        var funds = Category.Create("Funds", parent: investimento);
        _repository.Categories.AddRange([feira, funds]);
        _repository.Expenses.Add(Expense.Create(new DateOnly(2025, 1, 5), "Groceries", 40m, mercado, Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2025, 1, 6), "Market", 60m, feira, Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2025, 1, 7), "Fund", 30m, funds, Barclays, null));
        _repository.Incomes.Add(Income.Create(new DateOnly(2025, 1, 5), Source("Gleison"), 1000m, 800m, Barclays));

        var result = _sut.GetCategoryTotalsAnnualForYear(2025);

        using (new AssertionScope())
        {
            result.TotalDespesasMonthly[0].Should().Be(130m);
            result.TotalDespesasAnnualTotal.Should().Be(130m);
            result.TotalDespesasAverage.Should().Be(10.83m);
            result.ResultadoMonthly[0].Should().Be(700m);
            result.ResultadoAverage.Should().Be(58.33m);
        }
    }

    [Fact]
    [Trait("AC", "P75-F06-annual-category-totals-breakdown-06")]
    public void GetCategoryTotalsAnnualForYear_SubLevelWithoutExpensesThatYear_IsNotListed()
    {
        var mercado = CategoryByName(_repository, "Mercado");
        var feira = Category.Create("Feira", parent: mercado);
        var fruit = Category.Create("Fruit", parent: feira);
        _repository.Categories.AddRange([feira, fruit, Category.Create("Unused", parent: mercado)]);
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 1, 5), "Apples", 10m, fruit, Barclays, null));

        var used = _sut.GetCategoryTotalsAnnualForYear(2026).CategoryTotals;
        var unused = _sut.GetCategoryTotalsAnnualForYear(2025).CategoryTotals;

        using (new AssertionScope())
        {
            used.Where(c => c.ParentId is not null).Select(c => c.Path).Should().Equal("Mercado › Feira", "Mercado › Feira › Fruit");
            used.Count(c => c.ParentId is null).Should().Be(14);
            unused.Should().HaveCount(14).And.OnlyContain(c => c.ParentId == null);
        }
    }

    [Fact]
    [Trait("AC", "P75-F06-annual-category-totals-breakdown-07")]
    public void GetCategoryTotalsAnnualForYear_ListsCategoriesByNameWithSubLevelsBelowTheirParent()
    {
        var repository = new StubCashFlowRepository();
        var zeta = Category.Create("Zeta", isInvestment: true);
        var bags = Category.Create("Bags", parent: zeta);
        repository.Categories.AddRange([bags, zeta, Category.Create("alpha"), Category.Create("Mercado")]);
        repository.Expenses.Add(Expense.Create(new DateOnly(2026, 1, 5), "Bag", 10m, bags, Barclays, null));

        var result = CreateService(repository).GetCategoryTotalsAnnualForYear(2026).CategoryTotals;

        result.Select(c => c.Path).Should().Equal("alpha", "Mercado", "Zeta", "Zeta › Bags");
    }

    [Fact]
    public void GetCategoryTotalsAnnualForYear_TwoInvestmentCategories_ResultadoUsesTheOneSavedFirst()
    {
        var acoes = Category.Create("Acoes", isInvestment: true);
        _repository.Categories.Add(acoes);
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 1, 5), "Investing", 30m, CategoryByName(_repository, "Investimento"), Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 1, 5), "Shares", 7m, acoes, Barclays, null));

        var result = _sut.GetCategoryTotalsAnnualForYear(2026);

        result.ResultadoMonthly[0].Should().Be(-7m);
    }

    [Fact]
    public void GetCategoryTotalsAnnualForYear_ExpenseOnAnInvestimentoSubLevel_CountsInResultado()
    {
        var funds = Category.Create("Funds", parent: CategoryByName(_repository, "Investimento"));
        _repository.Categories.Insert(0, funds);
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 1, 5), "Groceries", 100m, CategoryByName(_repository, "Mercado"), Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 1, 5), "Fund", 30m, funds, Barclays, null));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 1, 5), Source("Gleison"), 1000m, 800m, Barclays));

        var result = _sut.GetCategoryTotalsAnnualForYear(2026);

        result.ResultadoMonthly[0].Should().Be(700m);
    }

    [Fact]
    public void GetCategoryTotalsAnnualForYear_AnnualTotalsEqualSumOfMonthlyValues()
    {
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 1, 5), "Groceries", 100m, CategoryByName(_repository, "Mercado"), Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 6, 5), "Investing", 30m, CategoryByName(_repository, "Investimento"), Barclays, null));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 3, 5), Source("Gleison"), 1000m, 800m, Barclays));

        var result = _sut.GetCategoryTotalsAnnualForYear(2026);

        result.TotalDespesasAnnualTotal.Should().Be(result.TotalDespesasMonthly.Sum());
        result.ResultadoAnnualTotal.Should().Be(result.ResultadoMonthly.Sum());
    }

    [Fact]
    public void GetCategoryTotalsAnnualForYear_NoRecordedData_ReturnsAllZeroSeries()
    {
        var result = _sut.GetCategoryTotalsAnnualForYear(2026);

        using (new AssertionScope())
        {
            result.CategoryTotals.Should().HaveCount(_repository.Categories.Count)
                .And.OnlyContain(c => c.AnnualTotal == 0m && c.MonthlyTotals.All(v => v == 0m));
            result.IncomeSummary.SalaryAnnualTotal.Should().Be(0m);
            result.TotalDespesasMonthly.Should().OnlyContain(v => v == 0m);
            result.TotalDespesasAnnualTotal.Should().Be(0m);
            result.ResultadoMonthly.Should().OnlyContain(v => v == 0m);
            result.ResultadoAnnualTotal.Should().Be(0m);
        }
    }

    [Fact]
    public void GetCategoryTotalsAnnualForYear_CategoryTotals_AverageDividesByTwelveForAnOrdinaryYear()
    {
        _repository.Expenses.Add(Expense.Create(new DateOnly(2025, 1, 5), "Jan first", 100m, CategoryByName(_repository, "Mercado"), Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2025, 1, 20), "Jan second", 100m, CategoryByName(_repository, "Mercado"), Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2025, 2, 10), "Feb", 400m, CategoryByName(_repository, "Mercado"), Barclays, null));

        var result = _sut.GetCategoryTotalsAnnualForYear(2025).CategoryTotals;

        result.Single(c => c.Category == "Mercado").Average.Should().Be(50m);
    }

    [Fact]
    public void GetCategoryTotalsAnnualForYear_CategoryTotals_AverageForCurrentYearExcludesInProgressMonth()
    {
        var service = CreateService(timeProvider: new FakeTimeProvider(PinnedNow));
        _repository.Expenses.Add(Expense.Create(new DateOnly(CurrentYear, 1, 5), "Completed months", 100m * PinnedMonthsElapsed, CategoryByName(_repository, "Mercado"), Barclays, null));
        _repository.Expenses.Add(Expense.Create(PinnedMonthStart, "In-progress month", 9999m, CategoryByName(_repository, "Mercado"), Barclays, null));

        var result = service.GetCategoryTotalsAnnualForYear(CurrentYear).CategoryTotals;

        // The in-progress current-month entry (9999) must be excluded entirely from the average,
        // not treated as a completed month with a low value.
        result.Single(c => c.Category == "Mercado").Average.Should().Be(100m);
    }

    [Fact]
    public void GetCategoryTotalsAnnualForYear_TotalDespesasAndResultadoAveragesDivideByTwelveForAnOrdinaryYear()
    {
        _repository.Expenses.Add(Expense.Create(new DateOnly(2025, 1, 5), "Groceries", 100m, CategoryByName(_repository, "Mercado"), Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2025, 1, 5), "Investing", 30m, CategoryByName(_repository, "Investimento"), Barclays, null));
        _repository.Incomes.Add(Income.Create(new DateOnly(2025, 1, 5), Source("Gleison"), 1000m, 800m, Barclays));
        _repository.Incomes.Add(Income.Create(new DateOnly(2025, 1, 5), Source("DividendoJuros"), null, 20m, Barclays));

        var result = _sut.GetCategoryTotalsAnnualForYear(2025);

        // Total despesas: (Mercado 100 + Investimento 30) / 12 = 10.83.
        result.TotalDespesasAverage.Should().Be(10.83m);
        // Resultado: the per-month series (SalaryAfterTaxes 800 - TotalDespesas 130 + Investimento 30 = 700
        // in January, zero elsewhere) is averaged as a whole, i.e. 700 / 12 = 58.33.
        result.ResultadoAverage.Should().Be(58.33m);
    }

    [Fact]
    public void GetCategoryTotalsAnnualForYear_TotalDespesasAndResultadoAveragesForCurrentYearExcludeInProgressMonth()
    {
        var service = CreateService(timeProvider: new FakeTimeProvider(PinnedNow));
        _repository.Expenses.Add(Expense.Create(new DateOnly(CurrentYear, 1, 5), "Completed months", 100m * PinnedMonthsElapsed, CategoryByName(_repository, "Mercado"), Barclays, null));
        _repository.Expenses.Add(Expense.Create(PinnedMonthStart, "In-progress month", 9999m, CategoryByName(_repository, "Mercado"), Barclays, null));
        _repository.Incomes.Add(Income.Create(new DateOnly(CurrentYear, 1, 5), Source("Gleison"), 1000m * PinnedMonthsElapsed, 800m * PinnedMonthsElapsed, Barclays));
        _repository.Incomes.Add(Income.Create(PinnedMonthStart, Source("Gleison"), 9999m * PinnedMonthsElapsed, 9999m * PinnedMonthsElapsed, Barclays));

        var result = service.GetCategoryTotalsAnnualForYear(CurrentYear);

        result.TotalDespesasAverage.Should().Be(100m);
        result.ResultadoAverage.Should().Be(700m);
    }

    [Fact]
    public void GetCategoryTotalsAnnualForYear_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnNextRead = new InvalidOperationException("simulated failure");

        Action act = () => _sut.GetCategoryTotalsAnnualForYear(CurrentYear);

        act.Should().Throw<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.CategorySummaryService.GetCategoryTotalsAnnualForYear");
    }

    private static StubCashFlowRepository CreateRepository(bool seedDefaultBanks = false, bool seedDefaultCreditCards = false)
    {
        var repository = new StubCashFlowRepository(
            seedDefaultBanks: seedDefaultBanks, seedDefaultIncomeSources: true,
            seedDefaultCreditCards: seedDefaultCreditCards, seedDefaultCategories: true);
        SeededInvestmentAccounts.SeedInto(repository);
        return repository;
    }
}
