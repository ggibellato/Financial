namespace Financial.Investment.Application.DTOs;

public class TransactionUpdateDTO
{
    public required string BrokerName { get; set; }
    public required string PortfolioName { get; set; }
    public required string AssetName { get; set; }
    public string? Scope { get; set; }
    public Guid Id { get; set; }
    public DateTime Date { get; set; }
    public required string Type { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Fees { get; set; }
    public decimal Withheld { get; set; }
    public decimal? Amount { get; set; }
    public decimal? BalanceBefore { get; set; }
}
