namespace Financial.CashFlow.Application.DTOs;

public sealed class RefundApplicationUpdateDTO
{
    public required IReadOnlyList<RefundTargetUpdateDTO> Targets { get; init; }
}

public sealed class RefundTargetUpdateDTO
{
    public required string Kind { get; init; }
    public int? Year { get; init; }
    public int? Month { get; init; }
    public Guid? ChargeId { get; init; }
    public required decimal Amount { get; init; }
}
