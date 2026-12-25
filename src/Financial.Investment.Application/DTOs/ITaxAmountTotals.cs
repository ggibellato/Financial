namespace Financial.Investment.Application.DTOs;

internal interface ITaxAmountTotals
{
    decimal? TotalProceeds { get; set; }
    decimal? TotalCostBasis { get; set; }
    decimal? TotalGainLoss { get; set; }
    decimal? TotalGrossAmount { get; set; }
    decimal? TotalWithheldAmount { get; set; }
    decimal? TotalNetAmount { get; set; }
}
