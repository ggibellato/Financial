using System;
using System.Collections.Generic;
using System.Linq;

namespace Financial.CashFlow.Domain.Rules;

public sealed record AssetFigure(decimal? Amount, decimal? ChangePercent);

public static class AssetFigures
{
    private const int ChangeDecimalPlaces = 1;

    public static IReadOnlyList<AssetFigure> Of(IReadOnlyList<decimal?> amountsNewestFirst) =>
        amountsNewestFirst
            .Select((amount, index) => new AssetFigure(amount, ChangePercent(amount, amountsNewestFirst.ElementAtOrDefault(index + 1))))
            .ToList();

    private static decimal? ChangePercent(decimal? amount, decimal? previous) =>
        previous > 0 ? RoundedPercent(amount / previous - 1) : null;

    private static decimal? RoundedPercent(decimal? fraction) =>
        fraction is { } change ? Math.Round(change * 100, ChangeDecimalPlaces, MidpointRounding.AwayFromZero) : null;
}
