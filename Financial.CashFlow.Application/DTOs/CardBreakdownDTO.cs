namespace Financial.CashFlow.Application.DTOs;

public sealed class CardBreakdownDTO
{
    public required string Currency { get; init; }
    public required decimal TotalOwed { get; init; }
    public required bool AddsUp { get; init; }
    public CardBreakdownToPayDTO? ToPay { get; init; }
    public required IReadOnlyList<CardBreakdownLineDTO> Lines { get; init; }
    public required IReadOnlyList<CardWarningDTO> Warnings { get; init; }
}

public sealed class CardBreakdownToPayDTO
{
    public required int Year { get; init; }
    public required int Month { get; init; }
    public DateOnly? DueDate { get; init; }
    public required decimal Amount { get; init; }
    public required decimal MinimumPayment { get; init; }
}
