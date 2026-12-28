using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Financial.CashFlow.Domain.Enums;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.CashFlow.Domain.Rules;

public static class AssetSections
{
    private sealed record Definition(AssetSection Section, string DisplayName, ReadOnlyCollection<Currency> Currencies, bool IsTotalled);

    private static readonly Definition[] Definitions =
    [
        new(AssetSection.Brazil, "Brazil", Array.AsReadOnly([Currency.BRL]), IsTotalled: true),
        new(AssetSection.UnitedKingdom, "United Kingdom", Array.AsReadOnly([Currency.GBP]), IsTotalled: true),
        new(AssetSection.LifeInsurance, "Life insurance", Array.AsReadOnly([Currency.BRL, Currency.GBP]), IsTotalled: false)
    ];

    private static readonly FrozenDictionary<AssetSection, Definition> BySection =
        Definitions.ToFrozenDictionary(definition => definition.Section);

    public static IReadOnlyList<AssetSection> Totalled { get; } =
        Array.AsReadOnly(Definitions.Where(definition => definition.IsTotalled).Select(definition => definition.Section).ToArray());

    public static string DisplayName(AssetSection section) => DefinitionOf(section).DisplayName;

    public static IReadOnlyList<Currency> AllowedCurrencies(AssetSection section) => DefinitionOf(section).Currencies;

    private static Definition DefinitionOf(AssetSection section) =>
        BySection.TryGetValue(section, out var definition)
            ? definition
            : throw new ArgumentException($"Asset section '{section}' is not defined.");
}
