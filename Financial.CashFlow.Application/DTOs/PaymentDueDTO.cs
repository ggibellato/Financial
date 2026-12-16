namespace Financial.CashFlow.Application.DTOs;

public sealed class PaymentDueDTO
{
    public required string Type { get; init; }
    public required string Name { get; init; }
    public required DateOnly DueDate { get; init; }
    public required int DaysRemaining { get; init; }
    public decimal? Amount { get; init; }
    public string? Currency { get; init; }
    public string? OfferDescription { get; init; }
    public required int OffersEndingSoon { get; init; }
}
