using System;
using System.Linq;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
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

    private AssetLine() { }

    public static AssetLine Create(string name, AssetSection section, Currency currency, string? note = null, bool isActive = true)
    {
        var line = new AssetLine { Id = Guid.NewGuid() };
        line.Update(name, section, currency, note, isActive, hasValues: false);
        return line;
    }

    internal void Update(string name, AssetSection section, Currency currency, string? note, bool isActive, bool hasValues)
    {
        EnsureSectionAndCurrencyCanChange(section, currency, hasValues);
        var validName = TrimmedWithin(name, MaxNameLength, "Name") ?? throw new ArgumentException("Name is required.");
        var validNote = TrimmedWithin(note, MaxNoteLength, "Note");
        EnsureCurrencyIsAllowed(section, currency);

        Name = validName;
        Section = section;
        Currency = currency;
        Note = validNote;
        IsActive = isActive;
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
