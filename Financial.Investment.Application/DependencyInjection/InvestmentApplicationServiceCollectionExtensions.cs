using Financial.Investment.Application.Interfaces;
using Financial.Investment.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Financial.Investment.Application.DependencyInjection;

public static class InvestmentApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddFinancialApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IReportingCurrencyProvider, ReportingCurrencySettingService>();
        services.AddSingleton<IHoldingValuationService, HoldingValuationService>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<CreditService>();
        services.AddSingleton<ICreditService>(sp => sp.GetRequiredService<CreditService>());
        services.AddSingleton<ICreditQueryService>(sp => sp.GetRequiredService<CreditService>());
        services.AddSingleton<TransactionService>();
        services.AddSingleton<ITransactionService>(sp => sp.GetRequiredService<TransactionService>());
        services.AddSingleton<ITransactionQueryService>(sp => sp.GetRequiredService<TransactionService>());
        services.AddSingleton<CorporateActionService>();
        services.AddSingleton<ICorporateActionService>(sp => sp.GetRequiredService<CorporateActionService>());
        services.AddSingleton<ICorporateActionQueryService>(sp => sp.GetRequiredService<CorporateActionService>());
        services.AddSingleton<IAssetMoveService, AssetMoveService>();
        services.AddSingleton<IAssetAdminService, AssetAdminService>();
        services.AddSingleton<IPortfolioService, PortfolioService>();
        services.AddSingleton<IBrokerService, BrokerService>();
        services.AddSingleton<IAssetPriceHistoryService, AssetPriceHistoryService>();
        services.AddSingleton<IAssetPriceLookupService, AssetPriceLookupService>();
        services.AddSingleton<IFundQuotaRecalculationService, FundQuotaRecalculationService>();
        services.AddSingleton<IDividendService, DividendService>();
        services.AddSingleton<IBrokerBreakdownService, BrokerBreakdownService>();
        services.AddSingleton<IPortfolioAssetSummaryService, PortfolioAssetSummaryService>();
        services.AddSingleton<ISummaryService, SummaryService>();
        services.AddSingleton<IPortfolioDashboardService, PortfolioDashboardService>();
        services.AddSingleton<IAllocationBreakdownService, AllocationBreakdownService>();
        services.AddSingleton<IUpcomingIncomeService, UpcomingIncomeService>();
        services.AddSingleton<IXirrCalculationService, XirrCalculationService>();
        services.AddSingleton<IDataQualityReportService, DataQualityReportService>();
        services.AddSingleton<ITaxRuleService, TaxRuleService>();
        services.AddSingleton<ITaxWorkbookService, TaxWorkbookService>();

        return services;
    }
}
