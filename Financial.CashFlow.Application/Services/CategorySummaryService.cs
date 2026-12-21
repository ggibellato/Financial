using System;
using System.Collections.Generic;
using System.Linq;
using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Observability;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

public sealed class CategorySummaryService : ICategorySummaryService
{
    public const int AverageDecimalPlaces = 2;
    private const string EntityType = "AnnualSummary";

    private readonly ICashFlowRepository _repository;
    private readonly IIncomeSummaryService _incomeSummaryService;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<CategorySummaryService> _logger;

    public CategorySummaryService(
        ICashFlowRepository repository,
        IIncomeSummaryService incomeSummaryService,
        ITelemetryTracer tracer,
        ILogger<CategorySummaryService> logger,
        TimeProvider timeProvider)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _incomeSummaryService = incomeSummaryService ?? throw new ArgumentNullException(nameof(incomeSummaryService));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public CategoryTotalsAnnualDTO GetCategoryTotalsAnnualForYear(int year)
    {
        using var span = StartSpan("GetCategoryTotalsAnnualForYear");
        try
        {
            var now = _timeProvider.GetUtcNow();
            var monthsElapsed = AnnualAverageMonthsCalculator.NumberOfMonthsForAverage(now, year);
            MonthlySeries ForAverage(MonthlySeries series) => WithoutCurrentAndLaterMonths(series, year, now);

            var categories = _repository.GetCategories();
            var categoryRows = BuildCategoryRowsForYear(year, categories);
            var categoryTotals = categoryRows.Select(row => ToDto(row, monthsElapsed, ForAverage)).ToList();

            var incomeSummary = _incomeSummaryService.GetIncomeSummaryForYear(year);
            var (incomeDisplaySalaryAfterTaxes, incomeForAverageSalaryAfterTaxes) = _incomeSummaryService.GetSalaryAfterTaxesSeriesForYear(year);

            var totalDespesasSeries = categoryRows
                .Where(row => row.Category.IsTopLevel)
                .Aggregate(MonthlySeries.Zero(), (total, row) => total.Add(row.Total));
            var totalDespesasForAverageSeries = ForAverage(totalDespesasSeries);

            var investimentoCategory = categories.First(category => category.IsTopLevel && category.IsInvestment);
            var investimento = categoryRows.Single(row => row.Category.Id == investimentoCategory.Id).Total;

            var resultadoSeries = AnnualResultCalculator.ComputeResultado(incomeDisplaySalaryAfterTaxes, totalDespesasSeries, investimento);
            var resultadoForAverageSeries = AnnualResultCalculator.ComputeResultado(incomeForAverageSalaryAfterTaxes, totalDespesasForAverageSeries, ForAverage(investimento));

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetCategoryTotalsAnnualForYear");
            return new CategoryTotalsAnnualDTO
            {
                CategoryTotals = categoryTotals,
                IncomeSummary = incomeSummary,
                TotalDespesasMonthly = totalDespesasSeries.ToArray(),
                TotalDespesasAnnualTotal = totalDespesasSeries.Sum(),
                TotalDespesasAverage = totalDespesasForAverageSeries.Average(monthsElapsed, AverageDecimalPlaces),
                ResultadoMonthly = resultadoSeries.ToArray(),
                ResultadoAnnualTotal = resultadoSeries.Sum(),
                ResultadoAverage = resultadoForAverageSeries.Average(monthsElapsed, AverageDecimalPlaces)
            };
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("CashFlow", nameof(CategorySummaryService), operationName, EntityType);
    }

    private List<CategoryAnnualRow> BuildCategoryRowsForYear(int year, IEnumerable<Category> categories)
    {
        var expensesByMonth = _repository.GetExpenses().Where(e => e.ReportingDate.Year == year).ToLookup(e => e.ReportingDate.Month);
        var totalsByMonth = Enumerable.Range(1, MonthlySeries.MonthsInYear)
            .Select(month => CategoryRollUp.For(expensesByMonth[month]).ToDictionary(total => total.Category.Id))
            .ToList();

        MonthlySeries SeriesOf(Category category, Func<CategoryTotal, decimal> amount) =>
            MonthlySeries.FromMonths(month => totalsByMonth[month - 1].TryGetValue(category.Id, out var total) ? amount(total) : 0m);

        return CategoryTreeOrder.Of(categories.Where(c => c.IsTopLevel || totalsByMonth.Any(totals => totals.ContainsKey(c.Id))))
            .Select(category => new CategoryAnnualRow(
                category, SeriesOf(category, total => total.Total), SeriesOf(category, total => total.Direct)))
            .ToList();
    }

    private static MonthlySeries WithoutCurrentAndLaterMonths(MonthlySeries series, int year, DateTimeOffset now) =>
        MonthlySeries.FromMonths(month => (year, month).CompareTo((now.Year, now.Month)) < 0 ? series[month - 1] : 0m);

    private static CategoryAnnualTotalDTO ToDto(CategoryAnnualRow row, int monthsElapsed, Func<MonthlySeries, MonthlySeries> forAverage) => new()
    {
        CategoryId = row.Category.Id,
        ParentId = row.Category.Parent?.Id,
        Category = row.Category.Name,
        Path = row.Category.Path,
        MonthlyTotals = row.Total.ToArray(),
        AnnualTotal = row.Total.Sum(),
        Average = forAverage(row.Total).Average(monthsElapsed, AverageDecimalPlaces),
        Direct = new AnnualFiguresDTO
        {
            MonthlyTotals = row.Direct.ToArray(),
            AnnualTotal = row.Direct.Sum(),
            Average = forAverage(row.Direct).Average(monthsElapsed, AverageDecimalPlaces)
        }
    };

    private sealed record CategoryAnnualRow(Category Category, MonthlySeries Total, MonthlySeries Direct);
}
