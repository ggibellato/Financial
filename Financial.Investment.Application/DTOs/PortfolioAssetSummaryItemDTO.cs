using System.Text.Json.Serialization;
using Financial.Investment.Domain.Entities;
using Financial.Investment.Domain.Rules;

namespace Financial.Investment.Application.DTOs;

public sealed class PortfolioAssetSummaryItemDTO
{
    public string AssetName { get; init; } = string.Empty;
    public string Ticker { get; init; } = string.Empty;
    public string Exchange { get; init; } = string.Empty;
    public IReadOnlyList<string> Currencies { get; init; } = [];
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public GlobalAssetClass Class { get; init; } = GlobalAssetClass.Unknown;
    public string? Segment { get; init; }
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public PickSource? PickSource { get; init; }
    public DateTime? FirstInvestmentDate { get; init; }
    public decimal? CurrentQuantity { get; init; }
    public decimal? AveragePrice { get; init; }
    public decimal? AverageSellPrice { get; init; }
    public decimal TotalBought { get; init; }
    public decimal TotalSold { get; init; }
    public decimal TotalInvested { get; init; }
    public decimal RealisedGainLoss { get; init; }
    public decimal RealisedGainLossSharesOnly { get; init; }
    public decimal? PortfolioWeight { get; init; }
    public decimal? InvestedWeight { get; init; }
    public decimal? MarketValue { get; init; }
    public decimal CostOfUnitsHeld { get; init; }
    public decimal? UnrealisedGain { get; init; }
    public decimal? ResultPercent { get; init; }
    public decimal? ResultWithCreditsPercent { get; init; }
    public DateOnly? PriceAsOfDate { get; init; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public MarketStatus MarketStatus { get; init; }

    public bool IsTrackedByBalance { get; init; }

    public decimal? PriceOnlyReturn { get; init; }
    public decimal? TotalReturn { get; init; }
    public decimal? TotalReturnNetOfTax { get; init; }
    public decimal TotalCredits { get; init; }
    public decimal LastMonthCredits { get; init; }
    public string? LastCreditMonth { get; init; }
    public decimal? LastMonthCreditsPercent { get; init; }
    public int? CreditFrequencyPerYear { get; init; }
    public decimal? EstimatedAnnualCredits { get; init; }
    public decimal? EstimatedAnnualPercent { get; init; }
    public decimal CurrentMonthCredits { get; init; }
    public decimal? CreditsPercentOfInvested { get; init; }
    public decimal? MonthlyYieldPercent { get; init; }
    public decimal? AprPercent { get; init; }
    public decimal? LastCreditPercentOfMarketValue { get; init; }
}
