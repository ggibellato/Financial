using Financial.Investment.Application.DTOs;
using Financial.Investment.Application.Enums;
using Financial.Investment.Application.Interfaces;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;

namespace Financial.Investment.Application.Services;

internal static class PortfolioAssetSummaryBuilder
{
    internal static IReadOnlyList<PortfolioAssetSummaryItemDTO> Build(
        IEnumerable<Asset> assets,
        DateTime today,
        InvestmentScope scope,
        IHoldingValuationService holdingValuationService) =>
        BuildWithSources(assets, today, scope, holdingValuationService).Select(b => b.Item).ToList();

    internal static IReadOnlyList<(Asset Source, PortfolioAssetSummaryItemDTO Item)> BuildWithSources(
        IEnumerable<Asset> assets,
        DateTime today,
        InvestmentScope scope,
        IHoldingValuationService holdingValuationService)
    {
        var computed = assets
            .Select(a => (Source: a, Data: ComputeAssetData(a, today, scope, holdingValuationService)))
            .ToList();
        var portfolioWeightBasis = computed
            .Where(c => c.Data.WeightBasis.HasValue)
            .Sum(c => c.Data.WeightBasis!.Value);
        var portfolioInvested = computed.Sum(c => c.Data.TotalInvested);

        return computed
            .OrderBy(c => c.Data.AssetName, StringComparer.CurrentCultureIgnoreCase)
            .Select(c => (c.Source, ToDTO(
                c.Data,
                CalculateWeight(c.Data.WeightBasis, portfolioWeightBasis),
                CalculateWeight(c.Data.TotalInvested, portfolioInvested))))
            .ToList();
    }

    private static AssetComputedData ComputeAssetData(
        Asset asset, DateTime today, InvestmentScope scope, IHoldingValuationService holdingValuationService)
    {
        var totals = AssetTotals.For(asset);
        var valuation = holdingValuationService.GetValuation(asset, scope);
        var bases = AssetAmountBases.For(scope, totals, valuation.MarketValue);
        var realisedGainLoss = asset.RealisedGainLoss;
        var realisedGainLossSharesOnly = asset.RealisedGainLossSharesOnly;
        var averageSellPrice = asset.AverageSellPrice;

        var firstInvestmentDate = asset.Transactions
            .Where(t => t.Type is Transaction.TransactionType.Buy or Transaction.TransactionType.Deposit)
            .Select(t => (DateTime?)t.Date)
            .DefaultIfEmpty(null)
            .Min();

        var creditsAnalysis = CreditsAnalysisCalculator.Calculate(asset.Credits, bases.IncomeYieldBasis, today);
        var holdingYield = HoldingYieldCalculator.Calculate(
            bases.InvestedAmount, totals.TotalCredits, firstInvestmentDate,
            creditsAnalysis.LastMonthCredits, valuation.MarketValue, today);
        var result = scope == InvestmentScope.Historic
            ? PositionResultCalculator.ForClosedPosition(realisedGainLoss, totals.TotalCredits, totals.TotalBought)
            : PositionResultCalculator.ForOpenPosition(valuation.UnrealisedGain, valuation.CostOfUnitsHeld, totals.TotalCredits);

        return new AssetComputedData(
            asset.Name, asset.Ticker, asset.Exchange, TransactionCurrencies([asset]), asset.Class, asset.Segment, asset.PickSource,
            firstInvestmentDate, UnitFigure(asset, asset.Quantity), UnitFigure(asset, asset.AveragePrice), averageSellPrice,
            totals.TotalBought, totals.TotalSold, bases.InvestedAmount, realisedGainLoss, realisedGainLossSharesOnly, bases.WeightBasis,
            totals.TotalCredits, valuation, result,
            creditsAnalysis.LastMonthCredits, creditsAnalysis.LastCreditMonth,
            creditsAnalysis.LastMonthCreditsPercent, creditsAnalysis.CreditFrequencyPerYear,
            creditsAnalysis.EstimatedAnnualCredits, creditsAnalysis.EstimatedAnnualPercent,
            creditsAnalysis.CurrentMonthCredits, holdingYield, asset.IsTrackedByBalance);
    }

    private static decimal? UnitFigure(Asset asset, decimal figure) => asset.IsTrackedByBalance ? null : figure;

    internal static IReadOnlyList<string> TransactionCurrencies(IEnumerable<Asset> assets) =>
        assets.SelectMany(a => a.Transactions).Select(t => t.Currency.ToString()).Distinct().Order(StringComparer.Ordinal).ToList();

    private static PortfolioAssetSummaryItemDTO ToDTO(AssetComputedData c, decimal? weight, decimal? investedWeight) =>
        new()
        {
            AssetName = c.AssetName,
            Ticker = c.Ticker,
            Exchange = c.Exchange,
            Currencies = c.Currencies,
            Class = c.Class,
            Segment = c.Segment,
            PickSource = c.PickSource,
            FirstInvestmentDate = c.FirstInvestmentDate,
            CurrentQuantity = c.CurrentQuantity,
            AveragePrice = c.AveragePrice,
            AverageSellPrice = c.AverageSellPrice,
            TotalBought = c.TotalBought,
            TotalSold = c.TotalSold,
            TotalInvested = c.TotalInvested,
            RealisedGainLoss = c.RealisedGainLoss,
            RealisedGainLossSharesOnly = c.RealisedGainLossSharesOnly,
            PortfolioWeight = weight,
            InvestedWeight = investedWeight,
            MarketValue = c.Valuation.MarketValue,
            CostOfUnitsHeld = c.Valuation.CostOfUnitsHeld,
            UnrealisedGain = c.Valuation.UnrealisedGain,
            ResultPercent = c.Result.ResultPercent,
            ResultWithCreditsPercent = c.Result.ResultWithCreditsPercent,
            PriceAsOfDate = c.Valuation.PriceAsOfDate,
            MarketStatus = c.Valuation.MarketStatus,
            IsTrackedByBalance = c.IsTrackedByBalance,
            PriceOnlyReturn = c.Valuation.PriceOnlyReturn,
            TotalReturn = c.Valuation.TotalReturn,
            TotalReturnNetOfTax = c.Valuation.TotalReturnNetOfTax,
            TotalCredits = c.TotalCredits,
            LastMonthCredits = c.LastMonthCredits,
            LastCreditMonth = c.LastCreditMonth,
            LastMonthCreditsPercent = c.LastMonthCreditsPercent,
            CreditFrequencyPerYear = c.CreditFrequencyPerYear,
            EstimatedAnnualCredits = c.EstimatedAnnualCredits,
            EstimatedAnnualPercent = c.EstimatedAnnualPercent,
            CurrentMonthCredits = c.CurrentMonthCredits,
            CreditsPercentOfInvested = c.Yield.CreditsPercentOfInvested,
            MonthlyYieldPercent = c.Yield.MonthlyYieldPercent,
            AprPercent = c.Yield.AprPercent,
            LastCreditPercentOfMarketValue = c.Yield.LastCreditPercentOfMarketValue
        };

    private static decimal? CalculateWeight(decimal? weightBasis, decimal portfolioWeightBasis)
    {
        if (weightBasis is null) return null;
        return portfolioWeightBasis == 0m ? 0m : weightBasis.Value / portfolioWeightBasis * 100m;
    }

    private sealed record AssetComputedData(
        string AssetName, string Ticker, string Exchange, IReadOnlyList<string> Currencies, GlobalAssetClass Class, string? Segment, PickSource? PickSource,
        DateTime? FirstInvestmentDate, decimal? CurrentQuantity, decimal? AveragePrice, decimal? AverageSellPrice,
        decimal TotalBought, decimal TotalSold, decimal TotalInvested, decimal RealisedGainLoss, decimal RealisedGainLossSharesOnly, decimal? WeightBasis,
        decimal TotalCredits, HoldingValuation Valuation, PositionResult Result,
        decimal LastMonthCredits, string? LastCreditMonth, decimal? LastMonthCreditsPercent,
        int? CreditFrequencyPerYear, decimal? EstimatedAnnualCredits, decimal? EstimatedAnnualPercent,
        decimal CurrentMonthCredits, HoldingYield Yield, bool IsTrackedByBalance);
}
