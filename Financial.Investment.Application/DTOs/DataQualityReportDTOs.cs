using System.Text.Json.Serialization;
using Financial.Investment.Application.Enums;

namespace Financial.Investment.Application.DTOs;

public sealed record SalesExceedPurchasesFinding(
    string BrokerName, string PortfolioName, string AssetName,
    DateTime OffendingSaleDate, decimal QuantityHeld, decimal Shortfall);

public sealed record UnpricedOpenHoldingFinding(string BrokerName, string PortfolioName, string AssetName);

public sealed record OpenHoldingMissingCostBasisFinding(string BrokerName, string PortfolioName, string AssetName);

public sealed record StaleValuationFinding(
    string BrokerName, string PortfolioName, string AssetName, DateOnly PriceAsOfDate, bool IsTrackedByBalance);

public sealed record UnresolvedTaxClassificationFinding(
    string BrokerName, string PortfolioName, string AssetName, string TaxYear);

public sealed record UnclassifiedHoldingFinding(
    string BrokerName, string PortfolioName, string AssetName,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] InvestmentScope Scope);

public sealed record HistoricHoldingStillOpenFinding(
    string BrokerName, string PortfolioName, string AssetName, decimal Quantity, decimal CostOfUnitsHeld);

public sealed class DataQualityReportDTO
{
    public IReadOnlyList<SalesExceedPurchasesFinding> SalesExceedPurchases { get; init; } = [];
    public IReadOnlyList<UnpricedOpenHoldingFinding> UnpricedOpenHoldings { get; init; } = [];
    public IReadOnlyList<OpenHoldingMissingCostBasisFinding> OpenHoldingsMissingCostBasis { get; init; } = [];
    public IReadOnlyList<StaleValuationFinding> StaleValuations { get; init; } = [];
    public IReadOnlyList<UnresolvedTaxClassificationFinding> UnresolvedTaxClassifications { get; init; } = [];
    public IReadOnlyList<UnclassifiedHoldingFinding> UnclassifiedHoldings { get; init; } = [];
    public IReadOnlyList<HistoricHoldingStillOpenFinding> HistoricHoldingsStillOpen { get; init; } = [];
    public IReadOnlyList<UnclassifiedHoldingFinding> UnclassifiedAndUnpricedOpenHoldings { get; init; } = [];
}
