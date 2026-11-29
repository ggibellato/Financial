namespace Financial.Investment.Application.DTOs;

public class WithdrawalPreviewRequestDTO
{
    public required string BrokerName { get; set; }
    public required string PortfolioName { get; set; }
    public required string AssetName { get; set; }
    public string? Scope { get; set; }
    public Guid? Id { get; set; }
    public DateTime Date { get; set; }
    public decimal? Amount { get; set; }
    public decimal? Withheld { get; set; }
    public decimal? BalanceBefore { get; set; }
}

public class WithdrawalPreviewDTO
{
    public decimal? BalanceOnDate { get; set; }
    public DateOnly? BalanceEntryDate { get; set; }
    public decimal? CostRemoved { get; set; }
    public decimal? RealisedGain { get; set; }
    public decimal? RealisedGainNet { get; set; }
}
