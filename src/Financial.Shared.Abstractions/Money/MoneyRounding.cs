using System;

namespace Financial.Shared.Abstractions.Money;

public static class MoneyRounding
{
    public static decimal ToCents(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
