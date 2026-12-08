using System.Text.Json.Serialization;
using Financial.Investment.Application.Enums;

namespace Financial.Investment.Application.DTOs;

public class TaxWorkbookAssetDTO : ITaxAmountTotals
{
    public required string AssetName { get; set; }
    public required string Ticker { get; set; }
    public required string BrokerName { get; set; }
    public required string PortfolioName { get; set; }
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public required InvestmentScope Scope { get; set; }
    public required bool IsFii { get; set; }
    public decimal? TotalProceeds { get; set; }
    public decimal? TotalCostBasis { get; set; }
    public decimal? TotalGainLoss { get; set; }
    public decimal? TotalGrossAmount { get; set; }
    public decimal? TotalWithheldAmount { get; set; }
    public decimal? TotalNetAmount { get; set; }
    public required IReadOnlyList<TaxWorkbookEntryDTO> Entries { get; set; }
}
