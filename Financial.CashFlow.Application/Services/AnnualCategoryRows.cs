using System;
using System.Collections.Generic;
using System.Linq;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;

namespace Financial.CashFlow.Application.Services;

internal sealed record CategoryAnnualRow(Category Category, MonthlySeries Total, MonthlySeries Direct);

internal sealed class AnnualCategoryRows
{
    public const int AverageDecimalPlaces = 2;

    private readonly IReadOnlyList<Dictionary<Guid, CategoryTotal>> _totalsByMonth;

    private AnnualCategoryRows(IReadOnlyList<Dictionary<Guid, CategoryTotal>> totalsByMonth) => _totalsByMonth = totalsByMonth;

    public static AnnualCategoryRows Of(IEnumerable<Expense> expensesOfYear)
    {
        var expensesByMonth = expensesOfYear.ToLookup(e => e.ReportingDate.Month);
        return new AnnualCategoryRows(Enumerable.Range(1, MonthlySeries.MonthsInYear)
            .Select(month => CategoryRollUp.For(expensesByMonth[month]).ToDictionary(total => total.Category.Id))
            .ToList());
    }

    public static IReadOnlyList<Category> Listed(IEnumerable<Category> categories, IReadOnlyCollection<AnnualCategoryRows> years) =>
        CategoryTreeOrder.Of(categories.Where(category => category.IsTopLevel || years.Any(year => year.Has(category)))).ToList();

    public static Category? InvestmentCategory(IEnumerable<Category> categories) =>
        categories.FirstOrDefault(category => category.IsTopLevel && category.IsInvestment);

    public static decimal Average(MonthlySeries series, int year, DateTimeOffset now) =>
        WithoutCurrentAndLaterMonths(series, year, now)
            .Average(AnnualAverageMonthsCalculator.NumberOfMonthsForAverage(now, year), AverageDecimalPlaces);

    public CategoryAnnualRow RowOf(Category category) =>
        new(category, SeriesOf(category, total => total.Total), SeriesOf(category, total => total.Direct));

    private bool Has(Category category) => _totalsByMonth.Any(totals => totals.ContainsKey(category.Id));

    private MonthlySeries SeriesOf(Category category, Func<CategoryTotal, decimal> amount) =>
        MonthlySeries.FromMonths(month => _totalsByMonth[month - 1].TryGetValue(category.Id, out var total) ? amount(total) : 0m);

    private static MonthlySeries WithoutCurrentAndLaterMonths(MonthlySeries series, int year, DateTimeOffset now) =>
        MonthlySeries.FromMonths(month => (year, month).CompareTo((now.Year, now.Month)) < 0 ? series[month - 1] : 0m);
}
