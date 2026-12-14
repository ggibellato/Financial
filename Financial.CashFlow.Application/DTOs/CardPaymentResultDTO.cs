namespace Financial.CashFlow.Application.DTOs;

public sealed class CardPaymentResultDTO
{
    public required Guid TransferId { get; init; }
    public required decimal Amount { get; init; }
    public required IReadOnlyList<CardPaymentLineDTO> Lines { get; init; }
}
