using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Exceptions;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Validation;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Currencies;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Time;
using Financial.Shared.Abstractions.Validation;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

public sealed class AccountAdminService : IAccountAdminService
{
    private const string EntityType = "Account";
    private const string DisplayName = "An account";
    private const string TrackingOffWithOffersMessage = "This card has 0% offers or part payments. Remove them before turning tracking off.";
    private const string TrackingOffWithDecidedRefundsMessage =
        "This card has refunds you've applied or left not applied. Remove those choices before turning tracking off.";
    private const string PendingOffWithPendingChargesMessage = "Confirm this card's pending charges before turning pending charges off.";
    private const string TrackingOnWithPotWithdrawalsMessage =
        "This card has pot withdrawals on unpaid statements. Pay or settle those statements, or change the withdrawals to a bank or another card, before turning tracking on.";

    private readonly ICashFlowRepository _repository;
    private readonly ICreditCardCalendarSyncService _calendarSyncTrigger;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<AccountAdminService> _logger;

    public AccountAdminService(
        ICashFlowRepository repository,
        ICreditCardCalendarSyncService calendarSyncTrigger,
        TimeProvider timeProvider,
        ITelemetryTracer tracer,
        ILogger<AccountAdminService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _calendarSyncTrigger = calendarSyncTrigger ?? throw new ArgumentNullException(nameof(calendarSyncTrigger));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public IReadOnlyList<AccountTemplateDTO> GetTemplates()
    {
        using var span = StartSpan("GetAccountTemplates");
        try
        {
            var result = AccountTemplates.Available.Select(ToTemplateDto).ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetAccountTemplates");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<AccountDTO> CreateAsync(AccountCreateDTO request)
    {
        using var span = StartSpan("CreateAccount");
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var currency = CurrencyParser.Parse(request.Currency);
            var account = Account.Create(request.Name, ParseTemplate(request.TemplateName), currency, SavingsTermsMapper.ToDomain(request.Savings));
            _repository.GetAccounts().EnsureAccountNameIsUnique(account.Name, null, DisplayName);
            var currencies = RequestedCurrencies(account.Has, account.Name, currency, request.Currencies);
            EnsureOtherParticipantFits(account.Has, account.Name, request.OtherParticipant);
            EnsureCapabilityFieldsArePresent(account.Has, request.OpeningBalance, request.BalanceStartDate, request.RoundUpEnabled);
            var cashback = RequestedCashback(account.Has, account.Name, request.CashbackEnabled, request.CashbackRatePercent);
            var destinations = RequestedDestinations(account.Has, account.Name, request.RoundUpDestination, request.CashbackDestination);
            var category = ResolveCategory(account.Has, account.Name, request.CategoryId, currentCategory: null);
            var statementSchedule = RequestedStatementSchedule(account.Has, request.StatementClosingDay, request.PaymentDueDays);
            var zeroPercentOffers = RequestedZeroPercentOffers(
                account.Has, request.TracksZeroPercentOffers, request.ZeroPercentOfferMinimumPurchase, request.ZeroPercentOfferMonths);
            var minimumPayment = RequestedMinimumPayment(zeroPercentOffers, request.MinimumPaymentPercentage, request.LowestMinimumPayment);
            var tracksPendingCharges = RequestedTracksPendingCharges(account.Has, request.TracksPendingCharges);
            account.ApplyCurrencies(currencies);
            ApplyOtherParticipant(account, request.OtherParticipant);
            ApplyCapabilityFields(account, request.OpeningBalance, request.BalanceStartDate, request.RoundUpEnabled);
            ApplyCashback(account, cashback);
            ApplyDestinations(account, destinations);
            ApplyCategory(account, category);
            account.SetStatementSchedule(statementSchedule);
            account.SetZeroPercentOffers(zeroPercentOffers);
            account.SetMinimumPayment(minimumPayment);
            account.SetTracksPendingCharges(tracksPendingCharges);

            await _repository.ApplyAndSaveAsync(() =>
            {
                _repository.AddAccount(account);
                return true;
            }).ConfigureAwait(false);

            TriggerCalendarSyncIfCard(account, wasCard: false);

            span.SetAttribute(TelemetryAttributeKeys.EntityId, account.Id.ToString());
            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "CreateAccount");
            return AccountQueryService.ToAccountDto(
                account, hasRecords: false, hasZeroPercentOfferCharges: false, hasPendingCharges: false, CardPaymentFactsOf(account), _repository.GetAccounts());
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<AccountDTO> UpdateAsync(Guid id, AccountUpdateDTO request)
    {
        using var span = StartSpan("UpdateAccount");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var account = FindAccountOrThrow(id);
            var template = ParseTemplate(request.TemplateName);
            var currency = CurrencyParser.Parse(request.Currency);
            var hasRecords = AccountReferenceReader.IsReferenced(_repository, id);
            var savings = SavingsTermsMapper.ToDomain(request.Savings);
            var trimmedName = request.Name.Trim();
            Func<Capability, bool> templateHas = AccountTemplates.CapabilitiesOf(template).Contains;
            var currencies = RequestedCurrencies(templateHas, trimmedName, currency, request.Currencies);
            var changesSetup = !account.IsSetUpAs(template, currencies);
            var wasCard = account.Has(Capability.HasStatements);
            account.EnsureSetupCanChange(template, currencies, hasRecords);

            _repository.GetAccounts().EnsureAccountNameIsUnique(request.Name, id, DisplayName);
            var targetHas = changesSetup ? templateHas : account.Has;
            EnsureOtherParticipantFits(targetHas, trimmedName, request.OtherParticipant);
            EnsureTemplateFieldsAreValid(trimmedName, template, currencies, request.OtherParticipant, savings);
            EnsureCapabilityFieldsArePresent(targetHas, request.OpeningBalance, request.BalanceStartDate, request.RoundUpEnabled);
            var cashback = RequestedCashback(targetHas, trimmedName, request.CashbackEnabled, request.CashbackRatePercent);
            var destinations = RequestedDestinations(targetHas, trimmedName, request.RoundUpDestination, request.CashbackDestination);
            account.EnsureCanSwitchToRoundUpOnly(savings, AccountTransactionReader.Read(_repository));
            account.EnsureStillReceivesRoutedMoney(
                _repository.GetAccounts(), request.IsActive, templateHas(Capability.EarnsInterest), savings?.RoundUpOnly == true);
            var category = ResolveCategory(targetHas, request.Name, request.CategoryId, account.Category);
            var statementSchedule = RequestedStatementSchedule(targetHas, request.StatementClosingDay, request.PaymentDueDays);
            var zeroPercentOffers = RequestedZeroPercentOffers(
                targetHas, request.TracksZeroPercentOffers, request.ZeroPercentOfferMinimumPurchase, request.ZeroPercentOfferMonths);
            var minimumPayment = RequestedMinimumPayment(zeroPercentOffers, request.MinimumPaymentPercentage, request.LowestMinimumPayment);
            var tracksPendingCharges = RequestedTracksPendingCharges(targetHas, request.TracksPendingCharges);
            var hasZeroPercentOfferCharges = AccountQueryService.HasZeroPercentOfferCharges(_repository, id);
            if (zeroPercentOffers is null && HasDecidedRefunds(account))
            {
                throw new ArgumentException(TrackingOffWithDecidedRefundsMessage);
            }

            if (zeroPercentOffers is null && (hasZeroPercentOfferCharges || HasRecordedCardPayments(account)))
            {
                throw new ArgumentException(TrackingOffWithOffersMessage);
            }

            var hasPendingCharges = AccountQueryService.HasPendingCharges(_repository, id);
            if (!tracksPendingCharges && hasPendingCharges)
            {
                throw new ArgumentException(PendingOffWithPendingChargesMessage);
            }

            if (zeroPercentOffers is not null && !account.TracksPartPayments && HasUnpaidPotWithdrawals(account))
            {
                throw new ArgumentException(TrackingOnWithPotWithdrawalsMessage);
            }

            await _repository.ApplyAndSaveAsync(() =>
            {
                account.Update(request.Name);
                account.ChangeSetup(template, currencies, hasRecords, savings);
                ApplyOtherParticipant(account, request.OtherParticipant);
                ApplyCapabilityFields(account, request.OpeningBalance, request.BalanceStartDate, request.RoundUpEnabled);
                ApplyCashback(account, cashback);
                ApplyDestinations(account, destinations);
                ApplyCategory(account, category);
                account.SetStatementSchedule(statementSchedule);
                account.SetZeroPercentOffers(zeroPercentOffers);
                account.SetMinimumPayment(minimumPayment);
                account.SetTracksPendingCharges(tracksPendingCharges);
                account.SetActive(request.IsActive);
                return true;
            }).ConfigureAwait(false);

            TriggerCalendarSyncIfCard(account, wasCard);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "UpdateAccount");
            return AccountQueryService.ToAccountDto(
                account,
                hasRecords,
                hasZeroPercentOfferCharges: hasZeroPercentOfferCharges,
                hasPendingCharges: hasPendingCharges,
                CardPaymentFactsOf(account),
                _repository.GetAccounts());
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task DeleteAsync(Guid id)
    {
        using var span = StartSpan("DeleteAccount");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            var account = FindAccountOrThrow(id);
            account.EnsureStillReceivesRoutedMoney(_repository.GetAccounts(), staysActive: false, staysSavings: false, staysRoundUpOnly: false);

            if (AccountReferenceReader.IsReferenced(_repository, id))
            {
                throw new EntityInUseException($"{account.Name} has transactions and cannot be deleted. Deactivate it instead.");
            }

            await _repository.ApplyAndSaveAsync(() =>
            {
                _repository.DeleteAccount(id);
                return true;
            }).ConfigureAwait(false);

            TriggerCalendarSyncIfCard(account, wasCard: false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "DeleteAccount");
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private void EnsureCapabilityFieldsArePresent(
        Func<Capability, bool> has, decimal? openingBalance, DateOnly? balanceStartDate, bool? roundUpEnabled)
    {
        if (has(Capability.HasOpeningBalance))
        {
            if (openingBalance is null)
            {
                throw new ArgumentException("Opening balance is required.");
            }

            if (balanceStartDate is not { } startDate)
            {
                throw new ArgumentException("Balance start date is required.");
            }

            if (startDate > _timeProvider.GetLocalToday())
            {
                throw new ArgumentException("Balance start date can't be in the future.");
            }
        }

        if (has(Capability.SupportsRoundUp) && roundUpEnabled is null)
        {
            throw new ArgumentException("Round-up is required.");
        }
    }

    private static IReadOnlyList<Currency> RequestedCurrencies(
        Func<Capability, bool> has, string accountName, Currency currency, IReadOnlyList<string>? codes)
    {
        if (!has(Capability.MultiCurrency) && (codes is null || codes.Select(CurrencyParser.Parse).Distinct().SequenceEqual([currency])))
        {
            return [currency];
        }

        Account.EnsureMultiCurrency(has, accountName);
        var requested = Account.ChosenCurrencies((codes ?? []).Select(CurrencyParser.Parse));

        return requested.Contains(currency)
            ? requested
            : throw new ArgumentException("Currency must be one of the account's currencies.");
    }

    private static void EnsureOtherParticipantFits(Func<Capability, bool> has, string accountName, string? otherParticipant)
    {
        if (otherParticipant is not null)
        {
            Account.EnsureHasParticipants(has, accountName);
        }
    }

    private static void EnsureTemplateFieldsAreValid(
        string accountName, AccountTemplate template, IReadOnlyList<Currency> currencies, string? otherParticipant, SavingsTerms? savings)
    {
        var preview = Account.Create(accountName, template, currencies[0], savings);
        preview.ApplyCurrencies(currencies);
        ApplyOtherParticipant(preview, otherParticipant);
    }

    private static void ApplyOtherParticipant(Account account, string? otherParticipant)
    {
        if (account.Has(Capability.HasParticipants))
        {
            account.SetOtherParticipant(otherParticipant ?? string.Empty);
        }
    }

    private static void ApplyCapabilityFields(Account account, decimal? openingBalance, DateOnly? balanceStartDate, bool? roundUpEnabled)
    {
        if (openingBalance is not null || balanceStartDate is not null)
        {
            account.SetOpeningBalance(openingBalance.GetValueOrDefault(), balanceStartDate.GetValueOrDefault());
        }

        if (roundUpEnabled is { } enabled)
        {
            account.SetRoundUp(enabled);
        }
    }

    private static CashbackSetting? RequestedCashback(Func<Capability, bool> has, string accountName, bool? enabled, decimal? ratePercent)
    {
        if (enabled is null && ratePercent is null)
        {
            return null;
        }

        Account.EnsureSupportsCashback(has, accountName);
        return CashbackSetting.From(enabled ?? false, ratePercent);
    }

    private (RequestedDestination? RoundUp, RequestedDestination? Cashback) RequestedDestinations(
        Func<Capability, bool> has, string accountName, MoneyDestinationDTO? roundUp, MoneyDestinationDTO? cashback)
    {
        var accounts = _repository.GetAccounts().ToList();
        var requestedRoundUp = MoneyDestinationMapper.ToRequested(roundUp, accounts);
        var requestedCashback = MoneyDestinationMapper.ToRequested(cashback, accounts);

        if (requestedRoundUp is not null)
        {
            Account.EnsureSupportsRoundUp(has, accountName);
            Account.EnsureRoundUpDestinationFits(requestedRoundUp.Destination, requestedRoundUp.Target);
        }

        if (requestedCashback is not null)
        {
            Account.EnsureSupportsCashback(has, accountName);
            Account.EnsureCashbackDestinationFits(requestedCashback.Destination, requestedCashback.Target);
        }

        return (requestedRoundUp, requestedCashback);
    }

    private static StatementSchedule? RequestedStatementSchedule(Func<Capability, bool> has, int? closingDay, int? dueDays)
    {
        if ((closingDay is not null || dueDays is not null) && !has(Capability.HasStatements))
        {
            throw new ArgumentException(Account.StatementScheduleOnCardsOnlyMessage);
        }

        return StatementSchedule.Create(closingDay, dueDays);
    }

    private static ZeroPercentOfferRule? RequestedZeroPercentOffers(
        Func<Capability, bool> has, bool tracks, decimal? minimumPurchase, int? lengthMonths)
    {
        if (!tracks)
        {
            return null;
        }

        if (!has(Capability.HasStatements))
        {
            throw new ArgumentException(Account.ZeroPercentOffersOnCardsOnlyMessage);
        }

        return ZeroPercentOfferRule.Create(
            minimumPurchase ?? throw new ArgumentException(ZeroPercentOfferRule.MinimumPurchaseRangeMessage),
            lengthMonths ?? throw new ArgumentException(ZeroPercentOfferRule.LengthMonthsRangeMessage));
    }

    private static bool RequestedTracksPendingCharges(Func<Capability, bool> has, bool tracks)
    {
        if (tracks && !has(Capability.HasStatements))
        {
            throw new ArgumentException(Account.PendingChargesOnCardsOnlyMessage);
        }

        return tracks;
    }

    private static MinimumPaymentRule? RequestedMinimumPayment(
        ZeroPercentOfferRule? zeroPercentOffers, decimal? percentage, decimal? lowestAmount)
    {
        if (zeroPercentOffers is null || (percentage is null && lowestAmount is null))
        {
            return null;
        }

        if (lowestAmount is not { } lowest)
        {
            throw new ArgumentException(MinimumPaymentRule.AmountRangeMessage);
        }

        return MinimumPaymentRule.Create(percentage, lowest);
    }

    private bool HasRecordedCardPayments(Account account) =>
        CardPaymentOrder.RecordedPaymentsOn(account, _repository.GetTransfers(), _repository.GetCardStatements()).Count > 0;

    private bool HasDecidedRefunds(Account account) =>
        _repository.GetExpenses().Any(expense => expense.HasDecidedRefund && expense.IsUnpaidChargeOn(account));

    private bool HasUnpaidPotWithdrawals(Account account) =>
        CardChargeFilter.PotLinkedOwed(account, _repository.GetExpenses(), _repository.GetCardStatements()) > 0m;

    private CardPaymentFacts CardPaymentFactsOf(Account account) =>
        AccountQueryService.CardPaymentFactsOf(account, CardRecords.Read(_repository), _timeProvider.GetLocalToday());

    private static void ApplyDestinations(Account account, (RequestedDestination? RoundUp, RequestedDestination? Cashback) destinations)
    {
        if (destinations.RoundUp is { } roundUp)
        {
            account.SetRoundUpDestination(roundUp.Destination, roundUp.Target);
        }

        if (destinations.Cashback is { } cashback)
        {
            account.SetCashbackDestination(cashback.Destination, cashback.Target);
        }
    }

    private static void ApplyCashback(Account account, CashbackSetting? cashback)
    {
        if (cashback is not null)
        {
            account.SetCashback(cashback);
        }
    }

    private Category? ResolveCategory(Func<Capability, bool> has, string accountName, Guid? categoryId, Category? currentCategory)
    {
        if (categoryId is null && !has(Capability.HasPots))
        {
            return null;
        }

        Account.EnsureHasCategorySetting(has, accountName);
        if (categoryId is not { } id)
        {
            throw new ArgumentException("Choose the category for this account's bank expenses.");
        }

        return currentCategory?.Id == id
            ? currentCategory
            : _repository.GetCategories().FirstOrDefault(category => category.Id == id && category.Active && !category.IsInvestment)
                ?? throw new ArgumentException($"Category '{id}' is not recognized.");
    }

    private static void ApplyCategory(Account account, Category? category)
    {
        if (category is not null)
        {
            account.SetCategory(category);
        }
    }

    private static AccountTemplate ParseTemplate(string? name) =>
        EnumParser.TryParseEnum<AccountTemplate>(name, out var template) && AccountTemplates.Available.Contains(template)
            ? template
            : throw new ArgumentException($"Unknown account template '{name}'.");

    private static AccountTemplateDTO ToTemplateDto(AccountTemplate template)
    {
        return new AccountTemplateDTO
        {
            Name = template.ToString(),
            Currencies = AccountTemplates.AllowedCurrencies(template).Select(currency => currency.ToString()).ToList(),
            Capabilities = AccountQueryService.CapabilityNames(AccountTemplates.CapabilitiesOf(template).Contains)
        };
    }

    private void TriggerCalendarSyncIfCard(Account account, bool wasCard)
    {
        if (wasCard || account.Has(Capability.HasStatements))
        {
            _calendarSyncTrigger.TriggerSync(account.Id);
        }
    }

    private Account FindAccountOrThrow(Guid id) =>
        _repository.GetAccounts().FirstOrThrow(account => account.Id == id, EntityType, id);

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("CashFlow", nameof(AccountAdminService), operationName, EntityType);
    }
}
