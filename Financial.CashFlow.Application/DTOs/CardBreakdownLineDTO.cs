namespace Financial.CashFlow.Application.DTOs;

public sealed class CardBreakdownLineDTO
{
    public required string Kind { get; init; }
    public required decimal Amount { get; init; }
    public int? Year { get; init; }
    public int? Month { get; init; }
    public DateOnly? DueDate { get; init; }
    public Guid? ExpenseId { get; init; }
    public string? Description { get; init; }
    public DateOnly? PurchaseDate { get; init; }
    public DateOnly? OfferEndDate { get; init; }
    public int? DaysLeft { get; init; }
}
