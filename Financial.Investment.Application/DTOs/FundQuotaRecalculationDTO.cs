namespace Financial.Investment.Application.DTOs;

public class FundQuotaRecalculationDTO
{
    public required string BrokerName { get; set; }
    public required string PortfolioName { get; set; }
    public required string AssetName { get; set; }
    public List<FundQuotaPurchaseDTO> Purchases { get; set; } = [];
    public bool ReplaceManualPrices { get; set; }
}

public class FundQuotaPurchaseDTO
{
    public Guid TransactionId { get; set; }
    public DateOnly QuotaDate { get; set; }
}
