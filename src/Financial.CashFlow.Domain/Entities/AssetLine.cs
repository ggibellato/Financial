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
        line.Update(name, section, currency, note, isActive);
        return line;
    }

    internal void Update(string name, AssetSection section, Currency currency, string? note, bool isActive)
    {
        var validName = ValidName(name);
        var validNote = ValidNote(note);
        EnsureCurrencyIsAllowed(section, currency);

        Name = validName;
        Section = section;
        Currency = currency;
        Note = validNote;
        IsActive = isActive;
    }

    private static string ValidName(string? name)
    {
        var trimmed = name?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new ArgumentException("Name is required.");
        }

        return trimmed.Length <= MaxNameLength
            ? trimmed
            : throw new ArgumentException($"Name can have at most {MaxNameLength} characters.");
    }

    private static string? ValidNote(string? note)
    {
        var trimmed = note?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length <= MaxNoteLength
            ? trimmed
            : throw new ArgumentException($"Note can have at most {MaxNoteLength} characters.");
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
