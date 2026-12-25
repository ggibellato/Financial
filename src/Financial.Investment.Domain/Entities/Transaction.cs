using System;
using Financial.Investment.Domain.Rules;
using Financial.Shared.Abstractions.Currencies;
using Financial.Shared.Abstractions.Money;

namespace Financial.Investment.Domain.Entities;

public class Transaction
{
    public enum TransactionType { Buy, Sell, Fee, Redemption, TransferIn, TransferOut, CapitalCall, ReturnOfCapital, Deposit, Withdrawal }

    public const decimal MaxAmount = 1_000_000_000m;
    public const string AmountRequiredMessage = "Enter an amount greater than 0.";
    public const string AmountDecimalsMessage = "Amounts can have up to 2 decimals.";
    public const string AmountTooLargeMessage = "Enter an amount of 1,000,000,000 or less.";
    public const string FutureDateMessage = "Date must not be in the future.";
    public const string WithheldNotBelowAmountMessage = "IR withheld must be less than the amount.";
    public const string BalanceBeforeBelowAmountMessage = "Balance before withdrawal must be at least the amount withdrawn.";
    public const string DepositWithheldMessage = "A deposit has no IR withheld.";
    public const string WithdrawalFeesMessage = "A withdrawal has no fees.";
    public const string AmountOnShareTypeMessage = "Only deposits and withdrawals have an amount.";
    public const string BalanceBeforeOnOtherTypeMessage = "Only a withdrawal has a balance before it.";

    public Guid Id { get; private set; }
    public DateTime Date { get; private set; }
    public TransactionType Type { get; private set; }
    public decimal Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal Fees { get; private set; }
    public decimal Withheld { get; private set; }
    public Currency Currency { get; private set; }
    public FxRateSnapshot? FxRateSnapshot { get; private set; }
    public decimal? Amount { get; private set; }
    public decimal? BalanceBefore { get; private set; }

    public bool IsOnOrBefore(DateOnly date) => DateOnly.FromDateTime(Date) <= date;

    /// <summary>
    /// The cash this transaction actually moves, keyed on its declared <see cref="CashEffect"/>
    /// rather than on <see cref="Type"/> directly: an outflow costs the gross amount plus fees and
    /// withheld tax; an inflow yields the gross amount minus fees and withheld tax; a type with no
    /// cash effect of its own (e.g. a Transfer) still moves cash equal to its fee, if any - the fee
    /// is independent of the type's own declared effect (see <see cref="TransactionTypeEffects"/>).
    /// </summary>
    public decimal NetCash => TransactionTypeEffects.For(Type).Cash switch
    {
        CashEffect.Out => -(GrossAmount + Fees + Withheld),
        CashEffect.In => GrossAmount - Fees - Withheld,
        _ => -Fees
    };

    private decimal GrossAmount => Amount ?? UnitPrice * Quantity;

    public decimal BalanceFlow => TransactionTypeEffects.For(Type).Cash switch
    {
        CashEffect.Out => GrossAmount,
        CashEffect.In => -GrossAmount,
        _ => 0m
    };

    private Transaction() { }

    /// <summary>
    /// Fees/Withheld are floored at zero here rather than at any one call site, because a negative
    /// value is never valid on a Transaction: it would invert <see cref="NetCash"/> and carry the
    /// error into Realised Gain/Loss and the XIRR series. A caller holding a figure that might be
    /// negative - an importer recovering it from a recorded total - should report the anomaly
    /// before constructing, because from here on it is gone.
    /// <para>
    /// Deserialization does not come through here: it uses the parameterless constructor and
    /// property setters, so stored history is loaded as written rather than silently repaired.
    /// </para>
    /// </summary>
    private Transaction(Guid id, DateTime date, TransactionType type, decimal quantity, decimal unitPrice, decimal fees, decimal withheld, Currency currency, FxRateSnapshot? fxRateSnapshot, decimal? amount = null, decimal? balanceBefore = null)
    {
        var effect = TransactionTypeEffects.For(type);
        ValidateQuantity(quantity, effect.Quantity);
        ValidateUnitPrice(unitPrice, effect.Quantity);

        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        Date = date;
        Type = type;
        Quantity = quantity;
        UnitPrice = unitPrice;
        Fees = fees < 0 ? 0 : fees;
        Withheld = withheld < 0 ? 0 : withheld;
        Currency = currency;
        FxRateSnapshot = fxRateSnapshot;
        ValidateAmount(type, effect.CarriesAmount, amount, balanceBefore, Fees, Withheld);
        Amount = amount;
        BalanceBefore = balanceBefore;
    }

    public static Transaction Create(DateTime date, TransactionType type, decimal quantity, decimal unitPrice, decimal fees, decimal withheld = 0m, Currency currency = default, FxRateSnapshot? fxRateSnapshot = null, decimal? amount = null, decimal? balanceBefore = null) =>
        new(Guid.NewGuid(), date, type, quantity, unitPrice, fees, withheld, currency, fxRateSnapshot, amount, balanceBefore);

    public static Transaction CreateWithId(Guid id, DateTime date, TransactionType type, decimal quantity, decimal unitPrice, decimal fees, decimal withheld = 0m, Currency currency = default, FxRateSnapshot? fxRateSnapshot = null, decimal? amount = null, decimal? balanceBefore = null) =>
        new(id, date, type, quantity, unitPrice, fees, withheld, currency, fxRateSnapshot, amount, balanceBefore);

    public static Transaction CreateBalanceFlow(
        Guid id, DateTime date, TransactionType type, decimal amount, decimal fees, decimal withheld, decimal? balanceBefore, Currency currency, FxRateSnapshot? fxRateSnapshot, DateOnly today)
    {
        if (DateOnly.FromDateTime(date) > today)
        {
            throw new ArgumentException(FutureDateMessage);
        }

        return new(id, date, type, 0m, 0m, fees, withheld, currency, fxRateSnapshot, amount, balanceBefore);
    }

    private static void ValidateAmount(TransactionType type, bool carriesAmount, decimal? amount, decimal? balanceBefore, decimal fees, decimal withheld)
    {
        if (!carriesAmount)
        {
            Require(amount is null, AmountOnShareTypeMessage);
            Require(balanceBefore is null, BalanceBeforeOnOtherTypeMessage);
            return;
        }

        Require(amount > 0, AmountRequiredMessage);
        Require(amount <= MaxAmount, AmountTooLargeMessage);
        Require(HasCents(amount!.Value) && HasCents(fees) && HasCents(withheld) && (balanceBefore is null || HasCents(balanceBefore.Value)), AmountDecimalsMessage);

        if (type == TransactionType.Deposit)
        {
            Require(withheld == 0, DepositWithheldMessage);
            Require(balanceBefore is null, BalanceBeforeOnOtherTypeMessage);
            return;
        }

        Require(fees == 0, WithdrawalFeesMessage);
        Require(withheld < amount, WithheldNotBelowAmountMessage);
        Require(balanceBefore >= amount, BalanceBeforeBelowAmountMessage);
    }

    private static bool HasCents(decimal value) => MoneyRounding.ToCents(value) == value;

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new ArgumentException(message);
        }
    }

    private static void ValidateQuantity(decimal quantity, QuantityEffect effect)
    {
        if (effect == QuantityEffect.None)
        {
            if (quantity != 0)
            {
                throw new ArgumentException("Quantity must be zero for a transaction type with no quantity effect.");
            }

            return;
        }

        if (quantity <= 0)
        {
            throw new ArgumentException("Quantity must be greater than zero.");
        }
    }

    private static void ValidateUnitPrice(decimal unitPrice, QuantityEffect effect)
    {
        if (effect == QuantityEffect.None)
        {
            if (unitPrice != 0)
            {
                throw new ArgumentException("Unit price must be zero for a transaction type with no quantity effect.");
            }

            return;
        }

        if (unitPrice <= 0)
        {
            throw new ArgumentException("Unit price must be greater than zero.");
        }
    }
}
