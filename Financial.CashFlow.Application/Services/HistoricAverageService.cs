using System;
using System.Collections.Generic;
using System.Linq;
using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Observability;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

public sealed class HistoricAverageService : IHistoricAverageService
{
    public const int AverageDecimalPlaces = 2;
    private const string EntityType = "AnnualSummary";

    private readonly ICashFlowRepository _repository;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<HistoricAverageService> _logger;

    public HistoricAverageService(ICashFlowRepository repository, ITelemetryTracer tracer, ILogger<HistoricAverageService> logger, TimeProvider timeProvider)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public IReadOnlyList<CategoryAnnualAverageDTO> GetHistoricSummaryAverageFromYear(int year)
    {
        using var span = StartSpan("GetHistoricSummaryAverageFromYear");
        try
        {
            var incomeAverages = GetHistoricIncomeAverageFromYear(year);
            var categoryAverages = GetHistoricCategoriesAverageFromYear(year, incomeAverages);
            AddIncomeToFinalResult(incomeAverages, categoryAverages);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetHistoricSummaryAverageFromYear");
            return [.. categoryAverages];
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
        return _tracer.StartServiceSpan("CashFlow", nameof(HistoricAverageService), operationName, EntityType);
    }

    /// <summary>
    /// Inserts the 4 income-derived rows (Salary, Salary after taxes, Tax difference,
    /// Dividendo/Juros) into every year already present from expense data, defaulting to 0 when
    /// that year has no matching income average - mirroring how every listed category row is
    /// zero-filled in a year with no expenses for it, rather than omitting the row entirely.
    /// A year with income but no expense/category data at all (so it isn't in
    /// <paramref name="categoryAverages"/> yet) still gets its own row, added separately below.
    /// </summary>
    private static void AddIncomeToFinalResult(IList<IncomeAnnualAverageDTO> incomeAverages,
        IList<CategoryAnnualAverageDTO> categoryAverages)
    {
        foreach (var yearAverage in categoryAverages)
        {
            var incomeAverage = incomeAverages.FirstOrDefault(i => i.Year == yearAverage.Year);
            InsertIncomeRows(yearAverage, incomeAverage);
        }

        foreach (var incomeAverage in incomeAverages)
        {
            if (categoryAverages.Any(c => c.Year == incomeAverage.Year))
            {
                continue;
            }

            var yearAverage = new CategoryAnnualAverageDTO
            {
                Year = incomeAverage.Year,
                AnnualAverages = new List<CategoryAverageDTO>()
            };
            InsertIncomeRows(yearAverage, incomeAverage);
            categoryAverages.Add(yearAverage);
        }
    }

    private static void InsertIncomeRows(CategoryAnnualAverageDTO yearAverage, IncomeAnnualAverageDTO? incomeAverage)
    {
        var salary = incomeAverage?.SalaryAverage ?? 0m;
        var salaryAfterTaxes = incomeAverage?.SalaryAfterTaxesAverage ?? 0m;

        yearAverage.AnnualAverages.Insert(0, new CategoryAverageDTO { Category = "Salary", Value = salary });
        yearAverage.AnnualAverages.Insert(1, new CategoryAverageDTO { Category = "Salary after taxes", Value = salaryAfterTaxes });
        yearAverage.AnnualAverages.Insert(2, new CategoryAverageDTO { Category = "Tax difference", Value = salary - salaryAfterTaxes });
        yearAverage.AnnualAverages.Insert(3, new CategoryAverageDTO
        {
            Category = "Dividendo/Juros",
            Value = incomeAverage?.DividendoJurosAverage ?? 0m
        });
    }

    private IList<IncomeAnnualAverageDTO> GetHistoricIncomeAverageFromYear(int year)
    {
        Dictionary<int, List<IncomeGroupValueDTO>> averageIncome = GetAnnualAverageIncomeByGroupIncome(year);
        Dictionary<int, IncomeAnnualAverageDTO> result = BuildAnnualIncomeAverages(averageIncome);
        return result.Values.OrderByDescending(a => a.Year).ToList();
    }

    private static Dictionary<int, IncomeAnnualAverageDTO> BuildAnnualIncomeAverages(Dictionary<int, List<IncomeGroupValueDTO>> averageIncomeByYear)
    {
        var result = new Dictionary<int, IncomeAnnualAverageDTO>();
        foreach (var incomeYear in averageIncomeByYear)
        {
            var (salary, salaryAfterTaxes, dividendoJuros) = CalculateAnnualIncomeDetails(incomeYear);
            result.Add(incomeYear.Key, new IncomeAnnualAverageDTO
            {
                Year = incomeYear.Key,
                SalaryAverage = salary,
                SalaryAfterTaxesAverage = salaryAfterTaxes,
                TaxDifferenceAverage = salary - salaryAfterTaxes,
                DividendoJurosAverage = dividendoJuros
            });
        }
        return result;
    }

    private static (decimal salary, decimal salaryAfterTaxes, decimal dividendoJuros)
        CalculateAnnualIncomeDetails(KeyValuePair<int, List<IncomeGroupValueDTO>> incomeYear)
    {
        var salary = 0m;
        var salaryAfterTaxes = 0m;
        var dividendoJuros = 0m;
        foreach (var incomeAverage in incomeYear.Value)
        {
            if (incomeAverage.IncomeGroup == IncomeGroup.Salary)
            {
                salary += incomeAverage.GrossAverageValue ?? 0m;
                salaryAfterTaxes += incomeAverage.NetAverageValue;
            }
            else if (incomeAverage.IncomeGroup == IncomeGroup.DividendoJuros)
            {
                dividendoJuros += incomeAverage.NetAverageValue;
            }
        }
        return (salary, salaryAfterTaxes, dividendoJuros);
    }

    private Dictionary<int, List<IncomeGroupValueDTO>> GetAnnualAverageIncomeByGroupIncome(int year)
    {
        var now = _timeProvider.GetUtcNow();
        var groupLookup = IncomeGroupLookupBuilder.Build(_repository.GetIncomeSources());
        IncomeGroup Group(Income income) => groupLookup.GetValueOrDefault(income.IncomeSource.Name, IncomeGroup.NonReportable);

        var incomes = _repository.GetIncomes()
            .Where(e => e.Date.Year <= year && e.Date < new DateOnly(now.Year, now.Month, 1))
            .ToList();

        var sumsByYearMonthGroup = incomes
            .GroupBy(e => (e.Date.Year, e.Date.Month, Group: Group(e)))
            .ToDictionary(g => g.Key, g => (Gross: g.Sum(e => e.GrossValue ?? 0m), Net: g.Sum(e => e.NetValue)));

        var groupsByYear = incomes
            .GroupBy(e => e.Date.Year)
            .ToDictionary(g => g.Key, g => g.Select(Group).Distinct().ToList());

        return groupsByYear.ToDictionary(
            yearGroup => yearGroup.Key,
            yearGroup =>
            {
                var monthsElapsed = AnnualAverageMonthsCalculator.NumberOfMonthsForAverage(now, yearGroup.Key);

                return yearGroup.Value.Select(group =>
                {
                    var grossSeries = MonthlySeries.FromMonths(month => sumsByYearMonthGroup.GetValueOrDefault((yearGroup.Key, month, group)).Gross);
                    var netSeries = MonthlySeries.FromMonths(month => sumsByYearMonthGroup.GetValueOrDefault((yearGroup.Key, month, group)).Net);

                    return new IncomeGroupValueDTO
                    {
                        IncomeGroup = group,
                        GrossAverageValue = grossSeries.Average(monthsElapsed, AverageDecimalPlaces),
                        NetAverageValue = netSeries.Average(monthsElapsed, AverageDecimalPlaces)
                    };
                }).ToList();
            });
    }

    private IList<CategoryAnnualAverageDTO> GetHistoricCategoriesAverageFromYear(int year, IList<IncomeAnnualAverageDTO> incomeAverages)
    {
        var now = _timeProvider.GetUtcNow();
        var rowsByYear = _repository.GetExpenses()
            .Where(e => e.ReportingDate.Year <= year && e.ReportingDate < new DateOnly(now.Year, now.Month, 1))
            .GroupBy(e => e.ReportingDate.Year)
            .OrderByDescending(yearExpenses => yearExpenses.Key)
            .ToDictionary(yearExpenses => yearExpenses.Key, AnnualCategoryRows.Of);

        var categories = _repository.GetCategories();
        var listed = AnnualCategoryRows.Listed(categories, rowsByYear.Values);
        var investmentCategoryId = AnnualCategoryRows.InvestmentCategory(categories)?.Id;

        return [.. rowsByYear.Select(yearRows =>
        {
            var averages = listed.Select(category => ToAverage(yearRows.Value.RowOf(category), yearRows.Key, now)).ToList();
            var salaryAfterTaxes = incomeAverages.FirstOrDefault(i => i.Year == yearRows.Key)?.SalaryAfterTaxesAverage ?? 0m;
            AddCategoryTotals(averages, salaryAfterTaxes, investmentCategoryId);
            return new CategoryAnnualAverageDTO { Year = yearRows.Key, AnnualAverages = averages };
        })];
    }

    private static CategoryAverageDTO ToAverage(CategoryAnnualRow row, int year, DateTimeOffset now) => new()
    {
        Category = row.Category.Name,
        Value = AnnualCategoryRows.Average(row.Total, year, now),
        CategoryId = row.Category.Id,
        ParentId = row.Category.Parent?.Id,
        Path = row.Category.Path,
        DirectValue = AnnualCategoryRows.Average(row.Direct, year, now)
    };

    private static void AddCategoryTotals(List<CategoryAverageDTO> averages, decimal salaryAfterTaxes, Guid? investmentCategoryId)
    {
        var totalCategory = averages.Where(c => c.ParentId is null).Sum(c => c.Value);
        var investmentCategory = averages.FirstOrDefault(c => c.CategoryId == investmentCategoryId)?.Value ?? 0m;

        averages.Add(new CategoryAverageDTO
        {
            Category = "Resultado (R-D-Inv)",
            Value = AnnualResultCalculator.ComputeResultado(salaryAfterTaxes, totalCategory, investmentCategory)
        });
        averages.Add(new CategoryAverageDTO { Category = "Total despesas", Value = totalCategory });
    }
}
