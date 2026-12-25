namespace Financial.CashFlow.Application.DTOs;

public sealed class CardWarningDTO
{
    public required string Kind { get; init; }
    public required DateOnly Date { get; init; }
    public required decimal Amount { get; init; }
    public int? Year { get; init; }
    public int? Month { get; init; }
    public string? Description { get; init; }
    public required bool MinimumMissed { get; init; }
    public required bool HasOpenOffer { get; init; }
}
