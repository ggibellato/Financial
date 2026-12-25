using System;
using Financial.Shared.Abstractions.Money;

namespace Financial.CashFlow.Domain.ValueObjects;

public sealed record RefundTarget
{
    public const string AmountMessage = "Enter an amount greater than 0, or untick the row.";

    public Guid? ChargeId { get; private init; }
    public DateOnly? StatementMonth { get; private init; }
    public decimal Amount { get; private init; }

    public bool IsCardCredit => ChargeId is null && StatementMonth is null;

    private RefundTarget() { }

    public static RefundTarget ForOffer(Guid chargeId, decimal amount) => new() { ChargeId = chargeId, Amount = Checked(amount) };

    public static RefundTarget ForStatement(int year, int month, decimal amount) =>
        new() { StatementMonth = new DateOnly(year, month, 1), Amount = Checked(amount) };

    public static RefundTarget ForCardCredit(decimal amount) => new() { Amount = Checked(amount) };

    private static decimal Checked(decimal amount) =>
        amount > 0m && MoneyRounding.ToCents(amount) == amount ? amount : throw new ArgumentException(AmountMessage);
}
