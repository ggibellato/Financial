using System.Collections.Generic;
using System.Linq;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.CashFlow.Domain.Rules;

public sealed record AssetSectionTotal(AssetSection Section, Currency Currency, decimal? Total);

public static class AssetSectionTotals
{
    public static IEnumerable<AssetSectionTotal> Of(IReadOnlyCollection<AssetValue> values) =>
        AssetSections.Totalled.Select(section =>
        {
            var inSection = values.Where(value => value.Line.Section == section).ToList();
            decimal? total = inSection.Count > 0 ? inSection.Sum(value => value.Value) : null;
            return new AssetSectionTotal(section, AssetSections.AllowedCurrencies(section).Single(), total);
        });
}
