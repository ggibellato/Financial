using System;
using System.Collections.Generic;
using System.Linq;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;

namespace Financial.CashFlow.Domain.Entities;

public class Account
{
    public const int MaxNameLength = 60;
    public const int MaxOtherParticipantLength = 60;
    public const string SelfParticipantName = "You";
    public const decimal RequiredActiveSplitTotal = 100m;
    public const string MissingSavingsTermsMessage = "Enter how this savings account pays interest and its rate.";
    public const string RoundUpDestinationMessage = "Round-ups can only go to an active round-up-only savings account.";
    public const string CashbackDestinationMessage = "Cashback can only go to an active savings account that isn't round-up only.";
    public const string StatementScheduleOnCardsOnlyMessage = "Only credit cards have a statement closing day.";
    public const string ZeroPercentOffersOnCardsOnlyMessage = "Only credit cards can track 0% offers.";
    public const string PendingChargesOnCardsOnlyMessage = "Only credit cards can track pending charges.";
    public const string MinimumPaymentOnTrackedCardsOnlyMessage = "Only a card that tracks part payments has a minimum payment rule.";
    private const string SetupLockedMessage = "Template and currency can't change once the account has transactions or is linked.";

    private IReadOnlySet<Capability>? _capabilitiesOverride;
    private IReadOnlyList<Pot> _pots = [];
    private IReadOnlyList<Currency> _currencies = [];
    private CashbackSetting? _cashback;
    private MoneyDestination? _roundUpDestination;
    private MoneyDestination? _cashbackDestination;

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public AccountTemplate Template { get; private set; }
    public Currency Currency { get; private set; }
    public IReadOnlyList<Currency> Currencies => Has(Capability.MultiCurrency) ? _currencies : [Currency];
    public string? OtherParticipant { get; private set; }
    public bool IsActive { get; private set; }
    public OpeningBalance? OpeningBalance { get; private set; }
    public RoundUpSetting? RoundUp { get; private set; }
    public CashbackSetting? Cashback => Has(Capability.SupportsCashback) ? _cashback ?? CashbackSetting.Off : null;
    public SavingsTerms? Savings { get; private set; }
    public IReadOnlyList<Pot>? Pots => Has(Capability.HasPots) ? _pots : null;
    public Category? Category { get; private set; }
    public StatementSchedule? StatementSchedule { get; private set; }
    public ZeroPercentOfferRule? ZeroPercentOffers { get; private set; }
    public bool TracksZeroPercentOffers => ZeroPercentOffers is not null;
    public bool TracksPartPayments => TracksZeroPercentOffers;
    public MinimumPaymentRule? MinimumPayment { get; private set; }
    public bool TracksPendingCharges { get; private set; }
    public bool RoundsUp => RoundUp?.Enabled == true;
    public bool EarnsCashback => Cashback?.Enabled == true;
    public MoneyDestination? RoundUpDestination => Has(Capability.SupportsRoundUp) ? _roundUpDestination ?? MoneyDestination.None : null;
    public MoneyDestination? CashbackDestination => Has(Capability.SupportsCashback) ? _cashbackDestination ?? MoneyDestination.None : null;
    public bool ReceivesOnlyRoundUps => Savings?.RoundUpOnly == true;
    public bool CanReceiveRoundUps => IsActive && Has(Capability.EarnsInterest) && ReceivesOnlyRoundUps;
    public bool CanReceiveCashback => IsActive && Has(Capability.EarnsInterest) && !ReceivesOnlyRoundUps;
    public string TemplateName => Template.ToString();
    public bool JoinsDefaultGroup => AccountTemplates.JoinsDefaultGroup(Template);
    public bool CanPay => Has(Capability.HasCategories) && !Has(Capability.HasStatements);
    public bool BalanceIsOwed => Has(Capability.HasStatements);
    public bool CanBeAssetSource => Has(Capability.HasOpeningBalance) || Has(Capability.HasPots);

    private Account() { }

    public static Account Create(string name, AccountTemplate template, Currency currency, SavingsTerms? savings = null)
    {
        EnsureCurrencyIsAllowed(template, currency);
        var account = Build(name, template, currency, capabilitiesOverride: null);
        account.AssignSavings(savings);
        return account;
    }

    internal static Account CreateWithCapabilities(
        string name, Currency currency, IReadOnlySet<Capability> capabilities, bool isActive = true, AccountTemplate template = AccountTemplate.Bank)
    {
        ArgumentNullException.ThrowIfNull(capabilities);
        var account = Build(name, template, currency, capabilities);
        account.IsActive = isActive;
        return account;
    }

    public bool Has(Capability capability) =>
        (_capabilitiesOverride ?? AccountTemplates.CapabilitiesOf(Template)).Contains(capability)
        && !(capability == Capability.CanReceiveTransfers && ReceivesOnlyRoundUps);

    public bool AcceptsIncomeFrom(IncomeGroup group) => !ReceivesOnlyRoundUps || group == IncomeGroup.DividendoJuros;

    public bool BalanceStartsAfter(DateOnly date) => OpeningBalance?.StartDate > date;

    public bool AcceptsPayment(PaymentDirection direction) =>
        Has(Capability.HasExternalPayments) && (direction == PaymentDirection.Out || !ReceivesOnlyRoundUps);

    public bool IsSetUpAs(AccountTemplate template, IEnumerable<Currency> currencies) =>
        Template == template && currencies.SequenceEqual(Currencies);

    public void Update(string name)
    {
        Name = ValidName(name);
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
    }

    public void EnsureSetupCanChange(AccountTemplate template, IReadOnlyList<Currency> currencies, bool hasRecords)
    {
        if (hasRecords && !IsSetUpAs(template, currencies))
        {
            throw new ArgumentException(SetupLockedMessage);
        }
    }

    public void ChangeSetup(AccountTemplate template, IReadOnlyList<Currency> currencies, bool hasRecords, SavingsTerms? savings = null)
    {
        if (IsSetUpAs(template, currencies))
        {
            AssignSavings(savings);
            return;
        }

        if (hasRecords)
        {
            throw new ArgumentException(SetupLockedMessage);
        }

        EnsureSavingsTermsFit(template, savings);
        ChangeTemplate(template, currencies[0]);
        ApplyCurrencies(currencies);
        Savings = savings;
    }

    public void ApplyCurrencies(IReadOnlyList<Currency> currencies)
    {
        if (Has(Capability.MultiCurrency))
        {
            SetCurrencies(currencies);
        }
    }

    private void ChangeTemplate(AccountTemplate template, Currency currency)
    {
        EnsureCurrencyIsAllowed(template, currency);
        Template = template;
        Currency = currency;
        _capabilitiesOverride = null;
        ApplyCapabilityDefaults();
    }

    public void SetCurrencies(IEnumerable<Currency> currencies)
    {
        ArgumentNullException.ThrowIfNull(currencies);

        EnsureMultiCurrency(Has, Name);
        var ordered = ChosenCurrencies(currencies);

        foreach (var currency in ordered)
        {
            EnsureCurrencyIsAllowed(Template, currency);
        }

        _currencies = ordered;
        Currency = ordered[0];
    }

    public void SetOtherParticipant(string otherParticipant)
    {
        EnsureHasParticipants(Has, Name);

        var trimmed = ValidText(
            otherParticipant,
            MaxOtherParticipantLength,
            "Enter the other participant's name.",
            $"The other participant's name must be {MaxOtherParticipantLength} characters or fewer.");

        if (string.Equals(trimmed, SelfParticipantName, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"The other participant can't be called {SelfParticipantName}.");
        }

        OtherParticipant = trimmed;
    }

    public void SetOpeningBalance(decimal amount, DateOnly startDate)
    {
        if (!Has(Capability.HasOpeningBalance))
        {
            throw new ArgumentException($"{Name} has no opening balance.");
        }

        OpeningBalance = OpeningBalance.Create(amount, startDate);
    }

    public void SetRoundUp(bool enabled)
    {
        EnsureSupportsRoundUp(Has, Name);

        RoundUp = new RoundUpSetting(enabled);
    }

    public void SetCashback(CashbackSetting cashback)
    {
        ArgumentNullException.ThrowIfNull(cashback);
        EnsureSupportsCashback(Has, Name);
        _cashback = cashback;
    }

    public DateOnly StatementMonthOf(DateOnly date) =>
        StatementSchedule?.StatementMonthOf(date) ?? new DateOnly(date.Year, date.Month, 1);

    public void SetStatementSchedule(StatementSchedule? schedule)
    {
        if (schedule is not null)
        {
            EnsureHasStatements(StatementScheduleOnCardsOnlyMessage);
        }

        StatementSchedule = schedule;
    }

    public void SetZeroPercentOffers(ZeroPercentOfferRule? rule)
    {
        if (rule is not null)
        {
            EnsureHasStatements(ZeroPercentOffersOnCardsOnlyMessage);
        }

        ZeroPercentOffers = rule;
        if (rule is null)
        {
            MinimumPayment = null;
        }
    }

    public void SetMinimumPayment(MinimumPaymentRule? rule)
    {
        if (rule is not null && !TracksPartPayments)
        {
            throw new ArgumentException(MinimumPaymentOnTrackedCardsOnlyMessage);
        }

        MinimumPayment = rule;
    }

    public void SetTracksPendingCharges(bool tracks)
    {
        if (tracks)
        {
            EnsureHasStatements(PendingChargesOnCardsOnlyMessage);
        }

        TracksPendingCharges = tracks;
    }

    public void SetRoundUpDestination(MoneyDestination destination, Account? target = null)
    {
        ArgumentNullException.ThrowIfNull(destination);
        EnsureSupportsRoundUp(Has, Name);
        EnsureRoundUpDestinationFits(destination, target);
        _roundUpDestination = destination;
    }

    public void SetCashbackDestination(MoneyDestination destination, Account? target = null)
    {
        ArgumentNullException.ThrowIfNull(destination);
        EnsureSupportsCashback(Has, Name);
        EnsureCashbackDestinationFits(destination, target);
        _cashbackDestination = destination;
    }

    public void EnsureCanSwitchToRoundUpOnly(SavingsTerms? requested, IEnumerable<IAccountTransaction> records)
    {
        ArgumentNullException.ThrowIfNull(records);

        if (requested?.RoundUpOnly != true || ReceivesOnlyRoundUps)
        {
            return;
        }

        if (records.Any(IsMoneyInOtherThanRoundUpsOrInterest))
        {
            throw new ArgumentException($"{Name} already has money in that isn't a round-up or interest.");
        }
    }

    private bool IsMoneyInOtherThanRoundUpsOrInterest(IAccountTransaction record) => record switch
    {
        Transfer transfer => transfer.DestinationAccount.Id == Id,
        Income income => income.Account?.Id == Id && !income.IsInterest,
        ExternalPayment payment => payment.PaysInto(this),
        _ => false
    };

    public static void EnsureRoundUpDestinationFits(MoneyDestination destination, Account? target) =>
        EnsureDestinationFits(destination, target, candidate => candidate.CanReceiveRoundUps, RoundUpDestinationMessage);

    public static void EnsureCashbackDestinationFits(MoneyDestination destination, Account? target) =>
        EnsureDestinationFits(destination, target, candidate => candidate.CanReceiveCashback, CashbackDestinationMessage);

    private static void EnsureDestinationFits(
        MoneyDestination destination, Account? target, Func<Account, bool> canReceive, string message)
    {
        if (destination.Kind == MoneyDestinationKind.Account
            && (target is null || !destination.IsAccount(target.Id) || !canReceive(target)))
        {
            throw new ArgumentException(message);
        }
    }

    public void SetSavings(SavingsTerms savings)
    {
        ArgumentNullException.ThrowIfNull(savings);
        AssignSavings(savings);
    }

    private void AssignSavings(SavingsTerms? savings)
    {
        EnsureSavingsTermsFit(Template, savings);
        Savings = savings;
    }

    public void AddPot(Pot pot)
    {
        ArgumentNullException.ThrowIfNull(pot);
        EnsureHasPots();

        if (_pots.Any(existing => string.Equals(existing.Name, pot.Name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException(DuplicatePotNameMessage(pot.Name));
        }

        _pots = [.. _pots, pot];
    }

    public void ReplacePots(IReadOnlyList<PotChange> changes)
    {
        EnsureCanReplacePots(changes);

        foreach (var pot in _pots)
        {
            var change = changes.Single(candidate => candidate.Id == pot.Id);
            pot.Update(change.Name, change.SplitPercentage, change.IsActive);
        }

        _pots =
        [
            .. _pots,
            .. changes.Where(change => change.Id is null).Select(change => Pot.Create(change.Name, change.SplitPercentage, change.IsActive))
        ];
    }

    public void EnsureCanReplacePots(IReadOnlyList<PotChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        EnsureHasPots();

        foreach (var id in changes.Select(change => change.Id).OfType<Guid>())
        {
            EnsureOwnsPot(id);
        }

        if (_pots.Any(pot => changes.Count(change => change.Id == pot.Id) != 1))
        {
            throw new ArgumentException("Every pot must be in the list; pots can't be deleted.");
        }

        foreach (var change in changes)
        {
            Pot.Validate(change.Name, change.SplitPercentage);
        }

        if (FindDuplicatePotName(changes) is string duplicate)
        {
            throw new ArgumentException(DuplicatePotNameMessage(duplicate));
        }

        EnsureActiveSplitTotal(changes.Where(change => change.IsActive).Sum(change => change.SplitPercentage));
    }

    public static string DuplicatePotNameMessage(string name) => $"A pot named \"{name}\" already exists.";

    public static void EnsureMultiCurrency(Func<Capability, bool> has, string accountName)
    {
        if (!has(Capability.MultiCurrency))
        {
            throw new ArgumentException($"{accountName} has one currency.");
        }
    }

    public static IReadOnlyList<Currency> ChosenCurrencies(IEnumerable<Currency> currencies)
    {
        var ordered = currencies.Distinct().Order().ToList();
        return ordered.Count > 0 ? ordered.AsReadOnly() : throw new ArgumentException("Choose at least one currency.");
    }

    public static void EnsureHasParticipants(Func<Capability, bool> has, string accountName)
    {
        if (!has(Capability.HasParticipants))
        {
            throw new ArgumentException($"{accountName} has no participants.");
        }
    }

    public static void EnsureSupportsRoundUp(Func<Capability, bool> has, string accountName)
    {
        if (!has(Capability.SupportsRoundUp))
        {
            throw new ArgumentException($"{accountName} does not support round-up.");
        }
    }

    public void EnsureStillReceivesRoutedMoney(IEnumerable<Account> accounts, bool staysActive, bool staysSavings, bool staysRoundUpOnly)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        var (roundUps, cashback) = ReceivesRoutedMoney(staysActive, staysSavings, staysRoundUpOnly);
        foreach (var bank in accounts)
        {
            if (!roundUps && bank.RoundUpDestination?.IsAccount(Id) == true)
            {
                throw new ArgumentException($"{Name} receives {bank.Name}'s round-ups.");
            }

            if (!cashback && bank.CashbackDestination?.IsAccount(Id) == true)
            {
                throw new ArgumentException($"{Name} receives {bank.Name}'s cashback.");
            }
        }
    }

    private static (bool RoundUps, bool Cashback) ReceivesRoutedMoney(bool isActive, bool earnsInterest, bool roundUpOnly) =>
        (isActive && earnsInterest && roundUpOnly, isActive && earnsInterest && !roundUpOnly);

    public static void EnsureSupportsCashback(Func<Capability, bool> has, string accountName)
    {
        if (!has(Capability.SupportsCashback))
        {
            throw new ArgumentException($"{accountName} does not support cashback.");
        }
    }

    public static void EnsureHasCategorySetting(Func<Capability, bool> has, string accountName)
    {
        if (!has(Capability.HasPots))
        {
            throw new ArgumentException($"{accountName} has no category setting.");
        }
    }

    public static string? FindDuplicatePotName(IEnumerable<PotChange> changes) =>
        changes
            .Where(change => !string.IsNullOrWhiteSpace(change.Name))
            .GroupBy(change => change.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(sameName => sameName.Count() > 1)
            ?.Key;

    internal static void EnsureActiveSplitTotal(decimal activeSplitTotal)
    {
        if (activeSplitTotal != RequiredActiveSplitTotal)
        {
            throw new ArgumentException(
                FormattableString.Invariant($"Active pots must total {RequiredActiveSplitTotal:0}% (now {activeSplitTotal:0.####}%)."));
        }
    }

    public void SetCategory(Category category)
    {
        ArgumentNullException.ThrowIfNull(category);

        EnsureHasCategorySetting(Has, Name);

        Category = category;
    }

    public bool OwnsPot(Guid potId) => _pots.Any(pot => pot.Id == potId);

    public Pot FindPot(Guid potId) =>
        _pots.FirstOrDefault(pot => pot.Id == potId) ?? throw new ArgumentException($"That pot isn't in {Name}.");

    public void EnsureOwnsPot(Guid potId) => FindPot(potId);

    public void EnsureCanPay()
    {
        if (Has(Capability.HasStatements))
        {
            throw new ArgumentException($"{Name} is a card account and can't pay.");
        }

        if (!Has(Capability.HasCategories))
        {
            throw new ArgumentException($"Account '{Name}' cannot be a payment source.");
        }
    }

    public void EnsureCanPayBills()
    {
        EnsureCanPay();
        if (!Has(Capability.CanPayBills))
        {
            throw new ArgumentException(PaysExpensesOnlyMessage(Name));
        }
    }

    public static string PaysExpensesOnlyMessage(string name) => $"{name} can only pay expenses; choose a bank.";

    private void EnsureHasStatements(string message)
    {
        if (!Has(Capability.HasStatements))
        {
            throw new ArgumentException(message);
        }
    }

    private void EnsureHasPots()
    {
        if (!Has(Capability.HasPots))
        {
            throw new ArgumentException($"{Name} has no pots.");
        }
    }

    private static Account Build(string name, AccountTemplate template, Currency currency, IReadOnlySet<Capability>? capabilitiesOverride)
    {
        var account = new Account
        {
            Id = Guid.NewGuid(),
            Name = ValidName(name),
            Template = template,
            Currency = currency,
            IsActive = true,
            _capabilitiesOverride = capabilitiesOverride
        };

        account.ApplyCapabilityDefaults();
        return account;
    }

    private void ApplyCapabilityDefaults()
    {
        OpeningBalance = Has(Capability.HasOpeningBalance) ? OpeningBalance ?? OpeningBalance.Create(0m, default) : null;
        RoundUp = Has(Capability.SupportsRoundUp) ? RoundUp ?? new RoundUpSetting(false) : null;
        Savings = Has(Capability.EarnsInterest) ? Savings : null;
        _cashback = Has(Capability.SupportsCashback) ? _cashback : null;
        _roundUpDestination = Has(Capability.SupportsRoundUp) ? _roundUpDestination : null;
        _cashbackDestination = Has(Capability.SupportsCashback) ? _cashbackDestination : null;
        _currencies = Has(Capability.MultiCurrency) ? [Currency] : [];
        OtherParticipant = Has(Capability.HasParticipants) ? OtherParticipant : null;
        StatementSchedule = Has(Capability.HasStatements) ? StatementSchedule : null;
        ZeroPercentOffers = Has(Capability.HasStatements) ? ZeroPercentOffers : null;
        MinimumPayment = TracksPartPayments ? MinimumPayment : null;
        TracksPendingCharges = Has(Capability.HasStatements) && TracksPendingCharges;
        if (!Has(Capability.HasPots))
        {
            _pots = [];
            Category = null;
        }
    }

    private static string ValidName(string name) =>
        ValidText(name, MaxNameLength, "Account name is required.", $"Account name must be {MaxNameLength} characters or fewer.");

    private static string ValidText(string? text, int maxLength, string requiredMessage, string tooLongMessage)
    {
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new ArgumentException(requiredMessage);
        }

        if (trimmed.Length > maxLength)
        {
            throw new ArgumentException(tooLongMessage);
        }

        return trimmed;
    }

    private static void EnsureSavingsTermsFit(AccountTemplate template, SavingsTerms? savings)
    {
        var earnsInterest = AccountTemplates.CapabilitiesOf(template).Contains(Capability.EarnsInterest);
        if (earnsInterest && savings is null)
        {
            throw new ArgumentException(MissingSavingsTermsMessage);
        }

        if (!earnsInterest && savings is not null)
        {
            throw new ArgumentException($"{template} accounts don't earn interest.");
        }
    }

    private static void EnsureCurrencyIsAllowed(AccountTemplate template, Currency currency)
    {
        var allowed = AccountTemplates.AllowedCurrencies(template);
        if (!allowed.Contains(currency))
        {
            throw new ArgumentException($"{template} accounts must be {string.Join(" or ", allowed)}.");
        }
    }
}
