namespace Financial.Investment.Application.DTOs;

public class TaxWorkbookAssetDTO
{
    public required string AssetName { get; set; }
    public required string Ticker { get; set; }
    public required string BrokerName { get; set; }
    public required string PortfolioName { get; set; }
    public required int EventCount { get; set; }
    public required IReadOnlyList<string> EventCategories { get; set; }
    public decimal? TotalProceeds { get; set; }
    public decimal? TotalCostBasis { get; set; }
    public decimal? TotalGainLoss { get; set; }
    public decimal? TotalGrossAmount { get; set; }
    public decimal? TotalWithheldAmount { get; set; }
    public decimal? TotalNetAmount { get; set; }
    public required IReadOnlyList<TaxWorkbookEntryDTO> Entries { get; set; }
}
