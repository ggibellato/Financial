namespace Financial.CashFlow.Application.DTOs;

public sealed class RefundApplicationDTO
{
    public required Guid ExpenseId { get; init; }
    public required string Currency { get; init; }
    public required decimal RefundAmount { get; init; }
    public required string Status { get; init; }
    public required decimal NotApplied { get; init; }
    public required IReadOnlyList<RefundApplicationTargetDTO> Targets { get; init; }
}

public sealed class RefundApplicationTargetDTO
{
    public required string Kind { get; init; }
    public int? Year { get; init; }
    public int? Month { get; init; }
    public Guid? ChargeId { get; init; }
    public string? Description { get; init; }
    public DateOnly? OfferEndDate { get; init; }
    public decimal? Owed { get; init; }
    public required decimal SuggestedAmount { get; init; }
    public decimal? AppliedAmount { get; init; }
}
