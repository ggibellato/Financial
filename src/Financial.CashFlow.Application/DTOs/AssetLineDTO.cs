namespace Financial.CashFlow.Application.DTOs;

public sealed class AssetLineDTO
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public required string Section { get; init; }
    public required string Currency { get; init; }
    public string? Note { get; init; }
    public required bool IsActive { get; init; }
    public Guid? SourceAccountId { get; init; }
    public AssetLineSourceBrokerDTO? SourceBroker { get; init; }
    public required bool HasValues { get; init; }
}
