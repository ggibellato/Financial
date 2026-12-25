namespace Financial.Investment.Application.DTOs;

public class TransactionDTO
{
    public Guid Id { get; set; }

    public DateTime Date { get; set; }

    public required string Type { get; set; }

    public decimal Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal Fees { get; set; }

    public decimal Withheld { get; set; }

    public decimal NetCash { get; set; }

    public string Currency { get; set; } = string.Empty;

    public FxRateSnapshotDTO? FxRateSnapshot { get; set; }

    public decimal? Amount { get; set; }

    public decimal? BalanceBefore { get; set; }

    public decimal? RealisedGain { get; set; }
}
