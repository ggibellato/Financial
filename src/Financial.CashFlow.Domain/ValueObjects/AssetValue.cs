using System;
using Financial.CashFlow.Domain.Entities;
using Financial.Shared.Abstractions.Money;

namespace Financial.CashFlow.Domain.ValueObjects;

public sealed record AssetValue
{
    public AssetLine Line { get; private init; } = null!;
    public decimal Value { get; private init; }

    private AssetValue() { }

    public static AssetValue Create(AssetLine line, decimal value)
    {
        ArgumentNullException.ThrowIfNull(line);

        return MoneyRounding.ToCents(value) == value
            ? new() { Line = line, Value = value }
            : throw new ArgumentException("Enter an amount with at most 2 decimal places.");
    }
}
