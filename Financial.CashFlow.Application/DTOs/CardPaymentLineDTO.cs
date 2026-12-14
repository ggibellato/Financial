namespace Financial.CashFlow.Application.DTOs;

public sealed class CardPaymentLineDTO
{
    public required string Kind { get; init; }
    public int? Year { get; init; }
    public int? Month { get; init; }
    public Guid? ExpenseId { get; init; }
    public string? Description { get; init; }
    public DateOnly? OfferEndDate { get; init; }
    public decimal? OfferOwedAfter { get; init; }
    public required decimal Amount { get; init; }
}
