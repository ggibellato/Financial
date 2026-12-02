using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Financial.CashFlow.Domain.Enums;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.CashFlow.Domain.Rules;

public static class AccountTemplates
{
    private sealed record Definition(
        AccountTemplate Template, FrozenSet<Capability> Capabilities, ReadOnlyCollection<Currency> Currencies, bool JoinsDefaultGroup);

    private static readonly Definition[] Definitions =
    [
        new(
            AccountTemplate.Bank,
            new[]
            {
                Capability.HasOpeningBalance,
                Capability.ReceivesIncome,
                Capability.HasCategories,
                Capability.CanSendTransfers,
                Capability.CanReceiveTransfers,
                Capability.CanReconcile,
                Capability.CanPayBills,
                Capability.SupportsRoundUp,
                Capability.SupportsCashback,
                Capability.HasExternalPayments
            }.ToFrozenSet(),
            Array.AsReadOnly([Currency.GBP]),
            JoinsDefaultGroup: true),
        new(
            AccountTemplate.CreditCard,
            new[]
            {
                Capability.HasStatements,
                Capability.HasCategories,
                Capability.ReceivesPayments
            }.ToFrozenSet(),
            Array.AsReadOnly([Currency.GBP]),
            JoinsDefaultGroup: true),
        new(
            AccountTemplate.Pots,
            new[]
            {
                Capability.HasPots,
                Capability.ReceivesIncomeSplit,
                Capability.CanWithdraw
            }.ToFrozenSet(),
            Array.AsReadOnly([Currency.GBP]),
            JoinsDefaultGroup: false),
        new(
            AccountTemplate.Settlement,
            new[]
            {
                Capability.HasParticipants,
                Capability.MultiCurrency,
                Capability.CanSettle
            }.ToFrozenSet(),
            Array.AsReadOnly([Currency.BRL, Currency.GBP]),
            JoinsDefaultGroup: false),
        new(
            AccountTemplate.Savings,
            new[]
            {
                Capability.HasOpeningBalance,
                Capability.ReceivesIncome,
                Capability.HasCategories,
                Capability.CanSendTransfers,
                Capability.CanReceiveTransfers,
                Capability.CanReconcile,
                Capability.EarnsInterest,
                Capability.HasExternalPayments
            }.ToFrozenSet(),
            Array.AsReadOnly([Currency.GBP]),
            JoinsDefaultGroup: false)
    ];

    private static readonly FrozenDictionary<AccountTemplate, Definition> ByTemplate =
        Definitions.ToFrozenDictionary(definition => definition.Template);

    public static IReadOnlyList<AccountTemplate> Available { get; } = Array.AsReadOnly(Definitions.Select(definition => definition.Template).ToArray());

    public static IReadOnlySet<Capability> CapabilitiesOf(AccountTemplate template) => DefinitionOf(template).Capabilities;

    public static IReadOnlyList<Currency> AllowedCurrencies(AccountTemplate template) => DefinitionOf(template).Currencies;

    public static bool JoinsDefaultGroup(AccountTemplate template) =>
        ByTemplate.TryGetValue(template, out var definition) && definition.JoinsDefaultGroup;

    private static Definition DefinitionOf(AccountTemplate template) =>
        ByTemplate.TryGetValue(template, out var definition)
            ? definition
            : throw new ArgumentException($"Account template '{template}' is not defined.");
}
