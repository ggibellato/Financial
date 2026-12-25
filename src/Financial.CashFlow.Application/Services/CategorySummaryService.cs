using System;
using System.Linq;
using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Observability;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

public sealed class CategorySummaryService : ICategorySummaryService
{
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
            decimal AverageOf(MonthlySeries series) => AnnualCategoryRows.Average(series, year, now);

            var categories = _repository.GetCategories();
            var yearRows = AnnualCategoryRows.Of(_repository.GetExpenses().Where(e => e.ReportingDate.Year == year));
            var categoryRows = AnnualCategoryRows.Listed(categories, [yearRows]).Select(yearRows.RowOf).ToList();
            var categoryTotals = categoryRows.Select(row => ToDto(row, AverageOf)).ToList();

            var incomeSummary = _incomeSummaryService.GetIncomeSummaryForYear(year);
            var (salaryAfterTaxesSeries, _) = _incomeSummaryService.GetSalaryAfterTaxesSeriesForYear(year);

            var totalDespesasSeries = categoryRows
                .Where(row => row.Category.IsTopLevel)
                .Aggregate(MonthlySeries.Zero(), (total, row) => total.Add(row.Total));

            var investimentoCategory = AnnualCategoryRows.InvestmentCategory(categories);
            var investimento = categoryRows.SingleOrDefault(row => row.Category.Id == investimentoCategory?.Id)?.Total ?? MonthlySeries.Zero();

            var resultadoSeries = AnnualResultCalculator.ComputeResultado(salaryAfterTaxesSeries, totalDespesasSeries, investimento);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetCategoryTotalsAnnualForYear");
            return new CategoryTotalsAnnualDTO
            {
                CategoryTotals = categoryTotals,
                IncomeSummary = incomeSummary,
                TotalDespesasMonthly = totalDespesasSeries.ToArray(),
                TotalDespesasAnnualTotal = totalDespesasSeries.Sum(),
                TotalDespesasAverage = AverageOf(totalDespesasSeries),
                ResultadoMonthly = resultadoSeries.ToArray(),
                ResultadoAnnualTotal = resultadoSeries.Sum(),
                ResultadoAverage = AverageOf(resultadoSeries)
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

    private static CategoryAnnualTotalDTO ToDto(CategoryAnnualRow row, Func<MonthlySeries, decimal> averageOf) => new()
    {
        CategoryId = row.Category.Id,
        ParentId = row.Category.Parent?.Id,
        Category = row.Category.Name,
        Path = row.Category.Path,
        MonthlyTotals = row.Total.ToArray(),
        AnnualTotal = row.Total.Sum(),
        Average = averageOf(row.Total),
        Direct = new AnnualFiguresDTO
        {
            MonthlyTotals = row.Direct.ToArray(),
            AnnualTotal = row.Direct.Sum(),
            Average = averageOf(row.Direct)
        }
    };
}
