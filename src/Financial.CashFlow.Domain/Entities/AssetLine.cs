using System;
using System.Linq;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.CashFlow.Domain.Entities;

public class AssetLine
{
    public const int MaxNameLength = 100;
    public const int MaxNoteLength = 500;

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public AssetSection Section { get; private set; }
    public Currency Currency { get; private set; }
    public string? Note { get; private set; }
    public bool IsActive { get; private set; }
    public Account? SourceAccount { get; private set; }
    public BrokerPortfolios? SourceBroker { get; private set; }

    private AssetLine() { }

    public static AssetLine Create(
        string name,
        AssetSection section,
        Currency currency,
        string? note = null,
        bool isActive = true,
        Account? sourceAccount = null,
        BrokerPortfolios? sourceBroker = null)
    {
        var line = new AssetLine { Id = Guid.NewGuid() };
        line.Update(name, section, currency, note, isActive, hasValues: false, sourceAccount, sourceBroker);
        return line;
    }

    internal void Update(
        string name,
        AssetSection section,
        Currency currency,
        string? note,
        bool isActive,
        bool hasValues,
        Account? sourceAccount = null,
        BrokerPortfolios? sourceBroker = null)
    {
        EnsureSectionAndCurrencyCanChange(section, currency, hasValues);
        var validName = TrimmedWithin(name, MaxNameLength, "Name") ?? throw new ArgumentException("Name is required.");
        var validNote = TrimmedWithin(note, MaxNoteLength, "Note");
        EnsureCurrencyIsAllowed(section, currency);
        if (sourceAccount is not null && sourceBroker is not null)
        {
            throw new ArgumentException("A line can have only one source.");
        }

        EnsureSourceFits(currency, sourceAccount);

        Name = validName;
        Section = section;
        Currency = currency;
        Note = validNote;
        IsActive = isActive;
        SourceAccount = sourceAccount;
        SourceBroker = sourceBroker;
    }

    private void EnsureSourceFits(Currency currency, Account? sourceAccount)
    {
        if (sourceAccount is null)
        {
            return;
        }

        if (!sourceAccount.CanBeAssetSource)
        {
            throw new ArgumentException($"{sourceAccount.Name} can't suggest a value.");
        }

        if (!sourceAccount.Currencies.Contains(currency))
        {
            throw new ArgumentException($"{sourceAccount.Name} isn't in {currency}.");
        }

        ActiveAccountRule.EnsureUsable(SourceAccount, sourceAccount);
    }

    private void EnsureSectionAndCurrencyCanChange(AssetSection section, Currency currency, bool hasValues)
    {
        if (hasValues && (section != Section || currency != Currency))
        {
            throw new ArgumentException("The section and currency can't change after a value was saved.");
        }
    }

    private static string? TrimmedWithin(string? text, int maxLength, string fieldName)
    {
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length <= maxLength
            ? trimmed
            : throw new ArgumentException($"{fieldName} can have at most {maxLength} characters.");
    }

    private static void EnsureCurrencyIsAllowed(AssetSection section, Currency currency)
    {
        var allowed = AssetSections.AllowedCurrencies(section);
        if (!allowed.Contains(currency))
        {
            throw new ArgumentException($"A line in {AssetSections.DisplayName(section)} must be in {string.Join(" or ", allowed)}.");
        }
    }
}
