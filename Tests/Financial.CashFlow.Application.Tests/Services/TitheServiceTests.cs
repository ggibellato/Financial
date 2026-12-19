using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Models;
using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.Shared.Abstractions.Currencies;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.Extensions.Logging.Abstractions;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class TitheServiceTests
{
    private static readonly Microsoft.Extensions.Logging.ILogger<TitheService> Logger = NullLogger<TitheService>.Instance;
    private static readonly Account Barclays = TestAccounts.Bank("Barclays", roundUpEnabled: false);
    private static readonly Account Trading212 = TestAccounts.Bank("Trading212", roundUpEnabled: true);
    private static readonly Account Chase = TestAccounts.Bank("Chase", roundUpEnabled: true);
    private static readonly Category Dizimo = Category.Create("Dizimo", isTithe: true);
    private static readonly Category Mercado = Category.Create("Mercado");
    private static readonly Account BaAmex = TestAccounts.CreditCard("BaAmex");

    private static IncomeSource Source(string name) => IncomeSource.Create(name, IncomeGroup.NonReportable);

    private readonly StubCashFlowRepository _repository;
    private readonly StubInvestmentIncomeReader _investmentIncome;
    private readonly RecordingTelemetryTracer _tracer;
    private readonly TitheService _sut;

    public TitheServiceTests()
    {
        _repository = new StubCashFlowRepository();
        _investmentIncome = new StubInvestmentIncomeReader();
        _tracer = new RecordingTelemetryTracer();
        _sut = CreateService();
    }

    private TitheService CreateService(StubCashFlowRepository? repository = null) =>
        new(repository ?? _repository, _investmentIncome, TestClock.At(), _tracer, Logger);

    private TitheService CreateServiceIgnoringInvestmentIncomeThrough(int year, int month)
    {
        _repository.TitheInvestmentIncomeIgnoredThrough = new DateOnly(year, month, 1);
        return CreateService();
    }

    private void AddInvestmentIncome(int year, int month, int day, decimal netAmount, Currency currency = Currency.GBP) =>
        _investmentIncome.Incomes.Add(new InvestmentIncome(new DateOnly(year, month, day), netAmount, currency));

    [Fact]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-04")]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-13")]
    public async Task GetTitheSummaryAsync_AddsCountedInvestmentIncomeToTheIncomeBase()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(2027, 1, 1), Source("Gleison"), null, 3000m, Barclays));
        AddInvestmentIncome(2027, 1, 10, 15m);
        AddInvestmentIncome(2027, 1, 20, 5.02m);

        var result = await CreateServiceIgnoringInvestmentIncomeThrough(2026, 12).GetTitheSummaryAsync(2027, 1);

        using (new AssertionScope())
        {
            result.Income.Should().Be(3000m);
            result.InvestmentIncome.Should().Be(20.02m);
            result.IncomeBase.Should().Be(3020.02m);
            result.CalculatedTithe.Should().Be(302.002m);
        }
    }

    [Theory]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-06")]
    [InlineData(Currency.BRL)]
    [InlineData(Currency.USD)]
    public async Task GetTitheSummaryAsync_IgnoresInvestmentIncomeNotInGbp(Currency currency)
    {
        AddInvestmentIncome(2027, 1, 10, 100m, currency);

        var result = await CreateServiceIgnoringInvestmentIncomeThrough(2026, 12).GetTitheSummaryAsync(2027, 1);

        result.InvestmentIncome.Should().Be(0m);
    }

    [Fact]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-07")]
    public async Task GetTitheSummaryAsync_MonthBeforeTheStartMonth_IsUnchanged()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 12, 1), Source("Gleison"), null, 3000m, Barclays));
        AddInvestmentIncome(2026, 12, 31, 50m);

        var result = await CreateServiceIgnoringInvestmentIncomeThrough(2026, 12).GetTitheSummaryAsync(2026, 12);

        using (new AssertionScope())
        {
            result.InvestmentIncome.Should().Be(0m);
            result.IncomeBase.Should().Be(3000m);
            _investmentIncome.Calls.Should().BeEmpty();
        }
    }

    [Fact]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-08")]
    public async Task GetTitheSummaryAsync_WithNothingIgnored_CountsInvestmentIncomeOfEveryMonth()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 3, 1), Source("Gleison"), null, 3000m, Barclays));
        AddInvestmentIncome(2026, 3, 10, 15m);

        var result = await _sut.GetTitheSummaryAsync(2026, 3);

        using (new AssertionScope())
        {
            result.InvestmentIncome.Should().Be(15m);
            result.IncomeBase.Should().Be(3015m);
        }
    }

    [Fact]
    public async Task GetTitheSummaryAsync_IgnoringTheLastSupportedMonth_ReadsNoInvestmentIncome()
    {
        AddInvestmentIncome(9999, 12, 31, 10m);

        var result = await CreateServiceIgnoringInvestmentIncomeThrough(9999, 12).GetTitheSummaryAsync(9999, 12);

        using (new AssertionScope())
        {
            result.InvestmentIncome.Should().Be(0m);
            _investmentIncome.Calls.Should().BeEmpty();
        }
    }

    [Fact]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-11")]
    public async Task GetTitheSummaryAsync_NegativeInvestmentIncome_LowersTheMonth()
    {
        AddInvestmentIncome(2027, 1, 10, 15m);
        AddInvestmentIncome(2027, 1, 12, -4m);

        var result = await CreateServiceIgnoringInvestmentIncomeThrough(2026, 12).GetTitheSummaryAsync(2027, 1);

        result.InvestmentIncome.Should().Be(11m);
    }

    [Fact]
    [Trait("AC", "P77-F01-uk-investment-income-in-the-tithe-base-12")]
    public async Task GetTitheSummaryAsync_CarryInAndBalanceAfterTheStartMonth_UseTheNewIncomeBase()
    {
        _repository.TitheCarryForwardEffectiveFrom = new DateOnly(2026, 12, 1);
        AddInvestmentIncome(2027, 1, 10, 100m);

        var service = CreateServiceIgnoringInvestmentIncomeThrough(2026, 12);
        var january = await service.GetTitheSummaryAsync(2027, 1);
        var february = await service.GetTitheSummaryAsync(2027, 2);

        using (new AssertionScope())
        {
            january.TitheBalance.Should().Be(10m);
            february.CarryForward!.Amount.Should().Be(10m);
            february.TitheBalance.Should().Be(10m);
        }
    }

    [Fact]
    public async Task GetTitheSummaryAsync_ForTheLastSupportedMonth_ReadsInvestmentIncomeToItsLastDay()
    {
        AddInvestmentIncome(9999, 12, 31, 10m);

        var result = await CreateServiceIgnoringInvestmentIncomeThrough(2026, 12).GetTitheSummaryAsync(9999, 12);

        using (new AssertionScope())
        {
            result.InvestmentIncome.Should().Be(10m);
            _investmentIncome.Calls.Should().ContainSingle().Which.To.Should().Be(new DateOnly(9999, 12, 31));
        }
    }

    [Fact]
    public async Task GetTitheYearAsync_ReadsInvestmentIncomeOnceFromTheStartMonthToTheEndOfTheYear()
    {
        _repository.TitheCarryForwardEffectiveFrom = new DateOnly(2026, 8, 1);
        AddInvestmentIncome(2027, 3, 10, 30m);

        var months = await CreateServiceIgnoringInvestmentIncomeThrough(2026, 12).GetTitheYearAsync(2027);

        using (new AssertionScope())
        {
            _investmentIncome.Calls.Should().Equal((new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31)));
            months.Single(m => m.Month == 3).Summary.InvestmentIncome.Should().Be(30m);
        }
    }

    [Fact]
    public async Task GetTitheSummaryAsync_CalculatesTenPercentOfMonthlyNetIncomeAcrossSources()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 7, 1), Source("Gleison"), 3200m, 2450m, Barclays));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 7, 8), Source("Ariana"), null, 400m, Chase));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 7, 15), Source("DividendoJuros"), null, 150m, Trading212));

        var result = await _sut.GetTitheSummaryAsync(2026, 7);

        result.CalculatedTithe.Should().Be(300m);
    }

    [Fact]
    public async Task GetTitheSummaryAsync_SubtractsDizimoExpensesFromCalculatedTithe()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 7, 1), Source("Gleison"), null, 3000m, Barclays));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 7, 10), "Tithe payment", 200m, Dizimo, Barclays, null));

        var result = await _sut.GetTitheSummaryAsync(2026, 7);

        result.CalculatedTithe.Should().Be(300m);
        result.TitheBalance.Should().Be(100m);
        result.CarryForward.Should().BeNull();
    }

    [Fact]
    public async Task GetTitheSummaryAsync_DizimoExceedingCalculatedTithe_ReturnsNegativeBalanceWithoutError()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 7, 1), Source("Gleison"), null, 1000m, Barclays));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 7, 10), "Tithe payment", 200m, Dizimo, Barclays, null));

        var result = await _sut.GetTitheSummaryAsync(2026, 7);

        result.CalculatedTithe.Should().Be(100m);
        result.TitheBalance.Should().Be(-100m);
    }

    [Fact]
    public async Task GetTitheSummaryAsync_NonDizimoExpenses_AreIgnored()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 7, 1), Source("Gleison"), null, 1000m, Barclays));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 7, 5), "Groceries", 50m, Mercado, Barclays, null));

        var result = await _sut.GetTitheSummaryAsync(2026, 7);

        result.TitheBalance.Should().Be(100m);
    }

    [Fact]
    public async Task GetTitheSummaryAsync_ExcludesIncomeAndExpensesOutsideSelectedMonth()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 7, 1), Source("Gleison"), null, 1000m, Barclays));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 8, 1), Source("Gleison"), null, 5000m, Barclays));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 7, 5), "July tithe", 50m, Dizimo, Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 8, 5), "August tithe", 500m, Dizimo, Barclays, null));

        var result = await _sut.GetTitheSummaryAsync(2026, 7);

        result.CalculatedTithe.Should().Be(100m);
        result.TitheBalance.Should().Be(50m);
    }

    [Fact]
    public async Task GetTitheSummaryAsync_CardChargePaidInTheFollowingMonth_CountsTowardTheStatementMonth()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 7, 1), Source("Gleison"), null, 3000m, Barclays));
        var charge = Expense.Create(new DateOnly(2026, 7, 20), "Tithe by card", 200m, Dizimo, null, BaAmex);
        charge.Settle(Barclays, new DateOnly(2026, 8, 3));
        _repository.Expenses.Add(charge);
        _repository.SetTitheCarryForwardEffectiveFrom(new DateOnly(2026, 9, 1));

        var july = await _sut.GetTitheSummaryAsync(2026, 7);
        var august = await _sut.GetTitheSummaryAsync(2026, 8);

        july.TitheBalance.Should().Be(100m);
        august.TitheBalance.Should().Be(0m);
    }

    [Fact]
    public async Task GetTitheSummaryAsync_ExpenseOnASubLevelOfDizimo_CountsAsTithe()
    {
        var offer = Category.Create("Offer", parent: Dizimo);
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 7, 1), Source("Gleison"), null, 3000m, Barclays));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 7, 10), "Church offer", 200m, offer, Barclays, null));

        var result = await _sut.GetTitheSummaryAsync(2026, 7);

        result.TitheBalance.Should().Be(100m);
    }

    [Fact]
    public async Task GetTitheSummaryAsync_DizimoExpenseWithCountsAsTitheFalse_ExcludedFromDizimoTotal()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 7, 1), Source("Gleison"), null, 3000m, Barclays));
        _repository.Expenses.Add(Expense.Create(
            new DateOnly(2026, 7, 10), "Charitable offer", 200m, Dizimo, Barclays, null, countsAsTithe: false));

        var result = await _sut.GetTitheSummaryAsync(2026, 7);

        result.CalculatedTithe.Should().Be(300m);
        result.TitheBalance.Should().Be(300m);
    }

    [Fact]
    public async Task GetTitheSummaryAsync_BankLessIncomeAndOfferExpenseTogether_ReflectsBothInSameMonth()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 7, 1), Source("Gleison"), null, 1000m, Barclays));
        _repository.Incomes.Add(Income.Create(
            new DateOnly(2026, 7, 15), Source("DividendoJuros"), null, 420m, null, "Chip ISA dividend"));
        _repository.Expenses.Add(Expense.Create(
            new DateOnly(2026, 7, 20), "Charitable offer", 30m, Dizimo, Barclays, null, countsAsTithe: false));

        var result = await _sut.GetTitheSummaryAsync(2026, 7);

        result.CalculatedTithe.Should().Be(142m);
        result.TitheBalance.Should().Be(142m);
    }

    private static DateOnly ThisMonth => new(TestClock.Today.Year, TestClock.Today.Month, 1);
    private static DateOnly NextMonth => ThisMonth.AddMonths(1);
    private static DateOnly MonthAfterNext => ThisMonth.AddMonths(2);

    [Fact]
    public async Task GetTitheSummaryAsync_LaunchMonth_NeverOffersCarryForwardRegardlessOfHistoricalData()
    {
        var lastMonth = ThisMonth.AddMonths(-1);
        _repository.Incomes.Add(Income.Create(new DateOnly(lastMonth.Year, lastMonth.Month, 1), Source("Gleison"), null, 1000m, Barclays));

        var result = await _sut.GetTitheSummaryAsync(ThisMonth.Year, ThisMonth.Month);

        result.CarryForward.Should().BeNull();
    }

    [Fact]
    public async Task GetTitheSummaryAsync_NextMonth_CarriesInThisMonthsPositiveBalanceByDefault()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(ThisMonth.Year, ThisMonth.Month, 1), Source("Gleison"), null, 1000m, Barclays));

        // Establishes the effective-from anchor at "this month" first, matching how a real user
        // reaches "next month" only after the app has already been used this month.
        await _sut.GetTitheSummaryAsync(ThisMonth.Year, ThisMonth.Month);

        var result = await _sut.GetTitheSummaryAsync(NextMonth.Year, NextMonth.Month);

        result.CarryForward.Should().NotBeNull();
        result.CarryForward!.Amount.Should().Be(100m);
        result.CarryForward.Included.Should().BeTrue();
        result.CarryForward.FromYear.Should().Be(ThisMonth.Year);
        result.CarryForward.FromMonth.Should().Be(ThisMonth.Month);
        result.TitheBalance.Should().Be(100m);
    }

    [Fact]
    public async Task GetTitheSummaryAsync_PredecessorZeroBalance_NoCarryForwardOffered()
    {
        await _sut.GetTitheSummaryAsync(ThisMonth.Year, ThisMonth.Month);

        var result = await _sut.GetTitheSummaryAsync(NextMonth.Year, NextMonth.Month);

        result.CarryForward.Should().BeNull();
    }

    [Fact]
    public async Task GetTitheSummaryAsync_PredecessorOverpaid_NoCarryForwardOffered()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(ThisMonth.Year, ThisMonth.Month, 1), Source("Gleison"), null, 1000m, Barclays));
        _repository.Expenses.Add(Expense.Create(new DateOnly(ThisMonth.Year, ThisMonth.Month, 15), "Extra tithe", 500m, Dizimo, Barclays, null));
        await _sut.GetTitheSummaryAsync(ThisMonth.Year, ThisMonth.Month);

        var result = await _sut.GetTitheSummaryAsync(NextMonth.Year, NextMonth.Month);

        result.CarryForward.Should().BeNull();
    }

    [Fact]
    public async Task GetTitheSummaryAsync_CalculatedTithe_NeverIncludesCarriedAmount()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(ThisMonth.Year, ThisMonth.Month, 1), Source("Gleison"), null, 1000m, Barclays));
        await _sut.GetTitheSummaryAsync(ThisMonth.Year, ThisMonth.Month);
        _repository.Incomes.Add(Income.Create(new DateOnly(NextMonth.Year, NextMonth.Month, 1), Source("Gleison"), null, 2000m, Barclays));

        var result = await _sut.GetTitheSummaryAsync(NextMonth.Year, NextMonth.Month);

        result.CalculatedTithe.Should().Be(200m);
        result.TitheBalance.Should().Be(300m);
    }

    [Fact]
    public async Task UpdateCarryForwardInclusionAsync_SetIncludedFalse_RemovesFromBalance()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(ThisMonth.Year, ThisMonth.Month, 1), Source("Gleison"), null, 1000m, Barclays));
        await _sut.GetTitheSummaryAsync(ThisMonth.Year, ThisMonth.Month);
        await _sut.GetTitheSummaryAsync(NextMonth.Year, NextMonth.Month);

        var result = await _sut.UpdateCarryForwardInclusionAsync(NextMonth.Year, NextMonth.Month, false);

        result.CarryForward!.Included.Should().BeFalse();
        result.TitheBalance.Should().Be(0m);
        _tracer.ShouldHaveSucceededSpan("CashFlow.TitheService.UpdateCarryForwardInclusionAsync");
    }

    [Fact]
    public async Task UpdateCarryForwardInclusionAsync_ReIncludeAfterExclude_RestoresCarriedAmount()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(ThisMonth.Year, ThisMonth.Month, 1), Source("Gleison"), null, 1000m, Barclays));
        await _sut.GetTitheSummaryAsync(ThisMonth.Year, ThisMonth.Month);
        await _sut.GetTitheSummaryAsync(NextMonth.Year, NextMonth.Month);
        await _sut.UpdateCarryForwardInclusionAsync(NextMonth.Year, NextMonth.Month, false);

        var result = await _sut.UpdateCarryForwardInclusionAsync(NextMonth.Year, NextMonth.Month, true);

        result.CarryForward!.Amount.Should().Be(100m);
        result.TitheBalance.Should().Be(100m);
    }

    [Fact]
    public async Task GetTitheSummaryAsync_EditingSourceMonthAfterLaterMonthWasViewed_UpdatesLaterCarry()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(ThisMonth.Year, ThisMonth.Month, 1), Source("Gleison"), null, 1000m, Barclays));
        await _sut.GetTitheSummaryAsync(ThisMonth.Year, ThisMonth.Month);
        await _sut.GetTitheSummaryAsync(NextMonth.Year, NextMonth.Month);

        _repository.Incomes.Add(Income.Create(new DateOnly(ThisMonth.Year, ThisMonth.Month, 2), Source("Gleison"), null, 9000m, Barclays));

        var result = await _sut.GetTitheSummaryAsync(NextMonth.Year, NextMonth.Month);

        result.CarryForward!.Amount.Should().Be(1000m);
    }

    [Fact]
    public async Task GetTitheSummaryAsync_SourceMonthPaidAfterLaterMonthWasViewed_DropsCarry()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(ThisMonth.Year, ThisMonth.Month, 1), Source("Gleison"), null, 1000m, Barclays));
        await _sut.GetTitheSummaryAsync(ThisMonth.Year, ThisMonth.Month);
        (await _sut.GetTitheSummaryAsync(NextMonth.Year, NextMonth.Month)).CarryForward.Should().NotBeNull();

        _repository.Expenses.Add(Expense.Create(new DateOnly(ThisMonth.Year, ThisMonth.Month, 15), "Tithe", 105m, Dizimo, Barclays, null));

        var result = await _sut.GetTitheSummaryAsync(NextMonth.Year, NextMonth.Month);

        result.CarryForward.Should().BeNull();
        result.TitheBalance.Should().Be(0m);
    }

    [Fact]
    public async Task GetTitheSummaryAsync_ExcludedCarryStaysExcludedWhenAmountChanges()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(ThisMonth.Year, ThisMonth.Month, 1), Source("Gleison"), null, 1000m, Barclays));
        await _sut.GetTitheSummaryAsync(ThisMonth.Year, ThisMonth.Month);
        await _sut.GetTitheSummaryAsync(NextMonth.Year, NextMonth.Month);
        await _sut.UpdateCarryForwardInclusionAsync(NextMonth.Year, NextMonth.Month, false);

        _repository.Incomes.Add(Income.Create(new DateOnly(ThisMonth.Year, ThisMonth.Month, 2), Source("Gleison"), null, 1000m, Barclays));

        var result = await _sut.GetTitheSummaryAsync(NextMonth.Year, NextMonth.Month);

        result.CarryForward!.Amount.Should().Be(200m);
        result.CarryForward.Included.Should().BeFalse();
    }

    [Fact]
    public async Task GetTitheSummaryAsync_DeclinedCarryForward_NeverReoffersToALaterMonth()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(ThisMonth.Year, ThisMonth.Month, 1), Source("Gleison"), null, 1000m, Barclays));
        await _sut.GetTitheSummaryAsync(ThisMonth.Year, ThisMonth.Month);
        await _sut.GetTitheSummaryAsync(NextMonth.Year, NextMonth.Month);
        await _sut.UpdateCarryForwardInclusionAsync(NextMonth.Year, NextMonth.Month, false);

        var result = await _sut.GetTitheSummaryAsync(MonthAfterNext.Year, MonthAfterNext.Month);

        result.CarryForward.Should().BeNull();
    }

    [Fact]
    public async Task GetTitheSummaryAsync_CascadingUnresolvedChain_WalksBackCorrectly()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(ThisMonth.Year, ThisMonth.Month, 1), Source("Gleison"), null, 1000m, Barclays));
        _repository.Incomes.Add(Income.Create(new DateOnly(NextMonth.Year, NextMonth.Month, 1), Source("Gleison"), null, 500m, Barclays));
        await _sut.GetTitheSummaryAsync(ThisMonth.Year, ThisMonth.Month);

        // Jump straight to the month after next without ever resolving "next month" directly.
        var result = await _sut.GetTitheSummaryAsync(MonthAfterNext.Year, MonthAfterNext.Month);

        // "next month": base 50 + carried 100 from "this month" = 150, all unpaid and included by default.
        result.CarryForward!.Amount.Should().Be(150m);
        result.TitheBalance.Should().Be(150m);
    }

    [Fact]
    public async Task UpdateCarryForwardInclusionAsync_WhenSaveFails_PropagatesException()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(ThisMonth.Year, ThisMonth.Month, 1), Source("Gleison"), null, 1000m, Barclays));
        await _sut.GetTitheSummaryAsync(ThisMonth.Year, ThisMonth.Month);
        await _sut.GetTitheSummaryAsync(NextMonth.Year, NextMonth.Month);
        _repository.ThrowOnNextSave = true;

        var act = async () => await _sut.UpdateCarryForwardInclusionAsync(NextMonth.Year, NextMonth.Month, false);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task UpdateCarryForwardInclusionAsync_NoRecordForMonth_ThrowsArgumentException()
    {
        var act = async () => await _sut.UpdateCarryForwardInclusionAsync(ThisMonth.Year, ThisMonth.Month, false);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public async Task UpdateCarryForwardInclusionAsync_MonthOutOfRange_ThrowsAndFailsTheSpan(int month)
    {
        var act = async () => await _sut.UpdateCarryForwardInclusionAsync(2026, month, false);

        await act.Should().ThrowExactlyAsync<ArgumentException>().WithParameterName("month");
        _tracer.ShouldHaveFailedSpan<ArgumentException>("CashFlow.TitheService.UpdateCarryForwardInclusionAsync");
        _repository.GetTitheCarryForwardEffectiveFrom().Should().BeNull();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(12)]
    public async Task UpdateCarryForwardInclusionAsync_FirstAndLastMonthOfTheYear_AreAccepted(int month)
    {
        var previous = new DateOnly(2026, month, 1).AddMonths(-1);
        _repository.SetTitheCarryForwardEffectiveFrom(previous);
        _repository.Incomes.Add(Income.Create(previous, Source("Gleison"), null, 1000m, Barclays));

        var result = await _sut.UpdateCarryForwardInclusionAsync(2026, month, false);

        result.CarryForward!.Included.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateCarryForwardInclusionAsync_LeavesTheDecisionOfAnotherMonthOfTheSameYearAlone()
    {
        _repository.SetTitheCarryForwardEffectiveFrom(new DateOnly(2026, 3, 1));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 3, 1), Source("Gleison"), null, 1000m, Barclays));
        _repository.AddTitheCarryForward(TitheCarryForward.Create(2026, 7, false));

        await _sut.UpdateCarryForwardInclusionAsync(2026, 4, true);

        _repository.GetTitheCarryForwards().Should().Contain(d => d.Year == 2026 && d.Month == 7 && !d.Included)
            .And.Contain(d => d.Year == 2026 && d.Month == 4 && d.Included);
    }

    [Fact]
    [Trait("AC", "P61-F03-tithe-tab-and-history-01")]
    public async Task GetTitheSummary_ReturnsIncomeBaseAndTithePaid()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 7, 1), Source("Gleison"), null, 3000m, Barclays));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 7, 9), Source("Ariana"), null, 500m, Chase));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 8, 1), Source("Gleison"), null, 9000m, Barclays));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 7, 10), "Tithe payment", 200m, Dizimo, Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 7, 11), "Offer", 40m, Dizimo, Barclays, null, countsAsTithe: false));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 7, 12), "Groceries", 70m, Mercado, Barclays, null));

        var result = await _sut.GetTitheSummaryAsync(2026, 7);

        result.IncomeBase.Should().Be(3500m);
        result.CalculatedTithe.Should().Be(350m);
        result.TithePaid.Should().Be(200m);
        result.TitheBalance.Should().Be(150m);
        _tracer.ShouldHaveSucceededSpan("CashFlow.TitheService.GetTitheSummaryAsync");
    }

    [Fact]
    public async Task GetTitheSummary_FirstCall_SavesThisMonthAsTheCarryForwardStartOnce()
    {
        await _sut.GetTitheSummaryAsync(2026, 7);
        await _sut.GetTitheSummaryAsync(2026, 8);

        _repository.GetTitheCarryForwardEffectiveFrom().Should().Be(ThisMonth);
        _repository.SaveChangesCallCount.Should().Be(1);
    }

    [Fact]
    public async Task GetTitheSummary_TwoTithePaymentsInAMonth_AreAddedTogether()
    {
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 7, 5), "Tithe", 30m, Dizimo, Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 7, 20), "Tithe", 50m, Dizimo, Barclays, null));

        var result = await _sut.GetTitheSummaryAsync(2026, 7);

        result.TithePaid.Should().Be(80m);
    }

    [Fact]
    public async Task GetTitheSummary_EmptyMonth_ReturnsZeros()
    {
        var result = await _sut.GetTitheSummaryAsync(2026, 7);

        using (new AssertionScope())
        {
            result.IncomeBase.Should().Be(0m);
            result.CalculatedTithe.Should().Be(0m);
            result.TithePaid.Should().Be(0m);
            result.TitheBalance.Should().Be(0m);
            result.CarryForward.Should().BeNull();
        }
    }

    [Fact]
    public async Task GetTitheSummary_BanklessIncome_InIncomeBase()
    {
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 7, 1), Source("Gleison"), null, 1000m, Barclays));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 7, 15), Source("DividendoJuros"), null, 420m, null, "Chip ISA dividend"));

        var result = await _sut.GetTitheSummaryAsync(2026, 7);

        result.IncomeBase.Should().Be(1420m);
        result.CalculatedTithe.Should().Be(142m);
    }

    [Fact]
    [Trait("AC", "P61-F03-tithe-tab-and-history-04")]
    public async Task GetTitheYear_TwelveMonths_EachEqualsTheMonthSummary()
    {
        _repository.SetTitheCarryForwardEffectiveFrom(new DateOnly(2026, 3, 1));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 2, 1), Source("Gleison"), null, 2000m, Barclays));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 3, 1), Source("Gleison"), null, 1000m, Barclays));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 4, 2), Source("DividendoJuros"), null, 500m, null, "Dividend"));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 6, 1), Source("Gleison"), null, 3000m, Barclays));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 4, 10), "Tithe", 20m, Dizimo, Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 6, 10), "Tithe", 500m, Dizimo, Barclays, null));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 9, 10), "Tithe", 50m, Dizimo, Barclays, null));
        _repository.AddTitheCarryForward(TitheCarryForward.Create(2026, 5, false));

        var year = await _sut.GetTitheYearAsync(2026);

        year.Select(m => (m.Year, m.Month)).Should().Equal(Enumerable.Range(1, 12).Select(m => (2026, m)));
        foreach (var item in year)
        {
            var month = await _sut.GetTitheSummaryAsync(2026, item.Month);
            item.Summary.Should().BeEquivalentTo(month, $"month {item.Month} must equal the month route");
        }
    }

    [Fact]
    [Trait("AC", "P61-F03-tithe-tab-and-history-04")]
    public async Task GetTitheYear_CarryChainsAcrossMonths()
    {
        _repository.SetTitheCarryForwardEffectiveFrom(new DateOnly(2026, 3, 1));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 2, 1), Source("Gleison"), null, 2000m, Barclays));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 3, 1), Source("Gleison"), null, 1000m, Barclays));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 4, 1), Source("Gleison"), null, 500m, Barclays));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2026, 4, 10), "Tithe", 20m, Dizimo, Barclays, null));

        var year = await _sut.GetTitheYearAsync(2026);

        year[1].Summary.CarryForward.Should().BeNull();
        year[1].Summary.TitheBalance.Should().Be(200m);
        year[2].Summary.CarryForward.Should().BeNull("the anchor month never carries in");
        year[2].Summary.TitheBalance.Should().Be(100m);
        year[3].Summary.CarryForward!.Amount.Should().Be(100m);
        year[3].Summary.CarryForward!.FromMonth.Should().Be(3);
        year[3].Summary.TitheBalance.Should().Be(130m);
        year[4].Summary.CarryForward!.Amount.Should().Be(130m);
        year[4].Summary.TitheBalance.Should().Be(130m);
        year[11].Summary.TitheBalance.Should().Be(130m);
    }

    [Fact]
    public async Task GetTitheYear_JanuaryCarriesInThePreviousDecember()
    {
        _repository.SetTitheCarryForwardEffectiveFrom(new DateOnly(2025, 12, 1));
        _repository.Incomes.Add(Income.Create(new DateOnly(2025, 12, 1), Source("Gleison"), null, 1000m, Barclays));

        var year = await _sut.GetTitheYearAsync(2026);

        year[0].Summary.CarryForward!.FromYear.Should().Be(2025);
        year[0].Summary.CarryForward!.FromMonth.Should().Be(12);
        year[0].Summary.TitheBalance.Should().Be(100m);
        _tracer.ShouldHaveSucceededSpan("CashFlow.TitheService.GetTitheYearAsync");
    }

    [Fact]
    public async Task GetTitheSummary_LastSupportedMonth_CarriesTheBalanceAllTheWayWithoutOverflowing()
    {
        _repository.SetTitheCarryForwardEffectiveFrom(new DateOnly(2026, 3, 1));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 3, 1), Source("Gleison"), null, 1000m, Barclays));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2500, 6, 10), "Tithe", 30m, Dizimo, Barclays, null));

        var result = await _sut.GetTitheSummaryAsync(9999, 12);

        result.CarryForward!.Amount.Should().Be(70m);
        result.CarryForward.FromYear.Should().Be(9999);
        result.CarryForward.FromMonth.Should().Be(11);
        result.TitheBalance.Should().Be(70m);
    }

    [Fact]
    public async Task GetTitheYear_FarFutureYear_EachMonthEqualsTheMonthSummary()
    {
        _repository.SetTitheCarryForwardEffectiveFrom(new DateOnly(2026, 3, 1));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 3, 1), Source("Gleison"), null, 1000m, Barclays));
        _repository.Expenses.Add(Expense.Create(new DateOnly(2500, 6, 10), "Tithe", 30m, Dizimo, Barclays, null));
        _repository.AddTitheCarryForward(TitheCarryForward.Create(2500, 9, false));

        var year = await _sut.GetTitheYearAsync(2500);

        year[4].Summary.TitheBalance.Should().Be(100m);
        year[5].Summary.TitheBalance.Should().Be(70m);
        year[8].Summary.TitheBalance.Should().Be(0m);
        year[9].Summary.CarryForward.Should().BeNull();
        foreach (var item in year)
        {
            var month = await _sut.GetTitheSummaryAsync(2500, item.Month);
            item.Summary.Should().BeEquivalentTo(month, $"month {item.Month} must equal the month route");
        }
    }

    [Fact]
    public async Task GetTitheSummary_AnchorMidMonth_TreatsTheWholeMonthAsTheAnchor()
    {
        _repository.SetTitheCarryForwardEffectiveFrom(new DateOnly(2026, 3, 15));
        _repository.Incomes.Add(Income.Create(new DateOnly(2026, 3, 1), Source("Gleison"), null, 1000m, Barclays));

        var march = await _sut.GetTitheSummaryAsync(2026, 3);
        var april = await _sut.GetTitheSummaryAsync(2026, 4);

        march.CarryForward.Should().BeNull();
        april.CarryForward!.Amount.Should().Be(100m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10000)]
    public async Task GetTitheYear_InvalidYear_ThrowsAndFailsTheSpan(int year)
    {
        var act = async () => await _sut.GetTitheYearAsync(year);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
        _tracer.ShouldHaveFailedSpan<ArgumentOutOfRangeException>("CashFlow.TitheService.GetTitheYearAsync");
        _repository.GetTitheCarryForwardEffectiveFrom().Should().BeNull();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(9999)]
    public async Task GetTitheYear_FirstAndLastSupportedYear_ReturnsTwelveMonths(int year)
    {
        _repository.SetTitheCarryForwardEffectiveFrom(new DateOnly(year, 1, 1));

        var months = await _sut.GetTitheYearAsync(year);

        months.Should().HaveCount(12);
    }

    [Fact]
    public async Task GetTitheSummaryAsync_WhenRepositoryThrowsUnexpectedly_RecordsFailedSpanAndRethrows()
    {
        _repository.ThrowOnNextRead = new InvalidOperationException("simulated failure");

        var act = async () => await _sut.GetTitheSummaryAsync(2026, 9);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.TitheService.GetTitheSummaryAsync");
    }

    [Fact]
    public void GetSettings_ReturnsTheStoredIgnoredThroughMonth()
    {
        _repository.TitheInvestmentIncomeIgnoredThrough = new DateOnly(2026, 12, 1);

        _sut.GetSettings().InvestmentIncomeIgnoredThrough.Should().Be(new DateOnly(2026, 12, 1));
        _tracer.ShouldHaveSucceededSpan("CashFlow.TitheService.GetSettings");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateSettingsAsync_StoresTheMonthOrClearsIt(bool hasMonth)
    {
        _repository.TitheInvestmentIncomeIgnoredThrough = new DateOnly(2025, 6, 1);
        DateOnly? month = hasMonth ? new DateOnly(2026, 12, 1) : null;

        var result = await _sut.UpdateSettingsAsync(new TitheSettingsDTO { InvestmentIncomeIgnoredThrough = month });

        using (new AssertionScope())
        {
            result.InvestmentIncomeIgnoredThrough.Should().Be(month);
            _repository.TitheInvestmentIncomeIgnoredThrough.Should().Be(month);
            _repository.SaveChangesCallCount.Should().Be(1);
        }
    }

    [Fact]
    public async Task UpdateSettingsAsync_WhenTheSaveFails_RecordsAFailedSpan()
    {
        _repository.ThrowOnNextSave = true;

        var act = () => _sut.UpdateSettingsAsync(new TitheSettingsDTO { InvestmentIncomeIgnoredThrough = new DateOnly(2026, 12, 1) });

        await act.Should().ThrowAsync<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.TitheService.UpdateSettingsAsync");
    }
}
