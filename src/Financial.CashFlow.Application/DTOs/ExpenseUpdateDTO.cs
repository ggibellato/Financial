namespace Financial.CashFlow.Application.DTOs;

/// <summary>
/// Request to update an existing expense's details. The identifier comes from the route.
/// </summary>
public sealed class ExpenseUpdateDTO
{
    public required DateOnly Date { get; init; }

    /// <summary>Free-text description, up to 200 characters.</summary>
    public required string Description { get; init; }

    /// <summary>Amount in GBP. Negative values represent a Reserva return or transfer out.</summary>
    public required decimal Value { get; init; }

    public required Guid CategoryId { get; init; }

    /// <summary>Payment source bank identifier. Omit when charging to a credit card.</summary>
    public Guid? PaymentSourceBankId { get; init; }

    /// <summary>Optional credit card identifier. Omit when paying directly from a bank.</summary>
    public Guid? CreditCardId { get; init; }

    /// <summary>Invoice-period override for a credit card expense. Rejected if changed while the expense is already settled.</summary>
    public DateOnly? InvoiceDate { get; init; }

    /// <summary>Round-up amount. Full-replace: whatever is sent (including null) becomes the new stored value.</summary>
    public decimal? RoundUpAmount { get; init; }

    public decimal? CashbackAmount { get; init; }

    /// <summary>Whether this expense counts toward the tithe-paid total. Only meaningful for a tithe-flagged category. Defaults to true.</summary>
    public bool CountsAsTithe { get; init; } = true;

    public DateOnly? OfferEndDate { get; init; }

    public bool IsPending { get; init; }
}
