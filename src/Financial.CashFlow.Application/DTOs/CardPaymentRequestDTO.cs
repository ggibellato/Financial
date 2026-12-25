namespace Financial.CashFlow.Application.DTOs;

public sealed class CardPaymentRequestDTO
{
    public required Guid CardId { get; init; }
    public required Guid BankId { get; init; }
    public required DateOnly Date { get; init; }
    public required decimal Amount { get; init; }
    public string? Note { get; init; }
}
