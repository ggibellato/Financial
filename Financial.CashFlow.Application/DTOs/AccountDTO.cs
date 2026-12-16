namespace Financial.CashFlow.Application.DTOs;

public sealed class AccountDTO
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public required string TemplateName { get; init; }
    public required string Currency { get; init; }
    public required IReadOnlyList<string> Currencies { get; init; }
    public string? OtherParticipant { get; init; }
    public required bool IsActive { get; init; }
    public required bool HasRecords { get; init; }
    public decimal? OpeningBalance { get; init; }
    public DateOnly? BalanceStartDate { get; init; }
    public bool? RoundUpEnabled { get; init; }
    public bool? CashbackEnabled { get; init; }
    public decimal? CashbackRatePercent { get; init; }
    public MoneyDestinationDTO? RoundUpDestination { get; init; }
    public MoneyDestinationDTO? CashbackDestination { get; init; }
    public Guid? CategoryId { get; init; }
    public SavingsTermsDTO? Savings { get; init; }
    public int? StatementClosingDay { get; init; }
    public int? PaymentDueDays { get; init; }
    public required bool TracksZeroPercentOffers { get; init; }
    public decimal? ZeroPercentOfferMinimumPurchase { get; init; }
    public int? ZeroPercentOfferMonths { get; init; }
    public decimal? MinimumPaymentPercentage { get; init; }
    public decimal? LowestMinimumPayment { get; init; }
    public required bool TracksPendingCharges { get; init; }
    public required bool HasPendingCharges { get; init; }
    public required bool HasZeroPercentOfferCharges { get; init; }
    public required bool HasRecordedCardPayments { get; init; }
    public decimal? ZeroPercentOffersOwed { get; init; }
    public DateOnly? DueDate { get; init; }
    public string? ReplacesPage { get; init; }
    public required IReadOnlyList<string> Capabilities { get; init; }
}
