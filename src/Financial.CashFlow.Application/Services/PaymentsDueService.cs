using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.Shared.Abstractions.Observability;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

public sealed class PaymentsDueService : IPaymentsDueService
{
    private const string EntityType = "PaymentDue";
    private const string MensaisType = "Mensais";
    private const string CreditCardType = "CreditCard";
    private const string CreditCardOfferType = "CreditCardOffer";
    private const int NotificationWindowDays = 5;

    private readonly ICashFlowRepository _repository;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<PaymentsDueService> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly TimeZoneInfo _timeZone;

    public PaymentsDueService(
        ICashFlowRepository repository,
        ITelemetryTracer tracer,
        ILogger<PaymentsDueService> logger,
        TimeProvider timeProvider,
        TimeZoneInfo? timeZone = null)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _timeZone = timeZone ?? TimeZoneInfo.Local;
    }

    public IReadOnlyList<PaymentDueDTO> GetPaymentsDue()
    {
        using var span = StartSpan("GetPaymentsDue");
        try
        {
            var today = GetToday();

            var payments = GetMensaisPaymentsDue(today)
                .Concat(GetCreditCardPaymentsDue(today))
                .OrderBy(p => p.DueDate)
                .ThenBy(p => TypeSortOrder(p.Type))
                .ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetPaymentsDue");
            return payments;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            _logger.LogError("{Operation} returned an empty list after {ErrorType}", "GetPaymentsDue", ex.GetType().Name);
            return Array.Empty<PaymentDueDTO>();
        }
    }

    private DateOnly GetToday()
    {
        var localNow = TimeZoneInfo.ConvertTime(_timeProvider.GetUtcNow(), _timeZone);
        return DateOnly.FromDateTime(localNow.DateTime);
    }

    private List<PaymentDueDTO> GetMensaisPaymentsDue(DateOnly today)
    {
        try
        {
            return _repository.GetRecurringBills()
                .Where(bill => bill.Status == BillStatus.Unset)
                .Select(bill => TryBuildMensaisPayment(bill, today))
                .Where(payment => payment is not null)
                .Select(payment => payment!)
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError("{Operation} skipped recurring bills after {ErrorType}", "GetPaymentsDue", ex.GetType().Name);
            return [];
        }
    }

    private List<PaymentDueDTO> GetCreditCardPaymentsDue(DateOnly today)
    {
        try
        {
            var records = CardRecords.Read(_repository);

            return _repository.GetCreditCardAccounts()
                .SelectMany(card => card.TracksPartPayments
                    ? BuildTrackedCardPayments(card, records, today)
                    : BuildUntrackedCardPayments(card, records, today))
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError("{Operation} skipped credit cards after {ErrorType}", "GetPaymentsDue", ex.GetType().Name);
            return [];
        }
    }

    private static IEnumerable<PaymentDueDTO> BuildUntrackedCardPayments(Account card, CardRecords records, DateOnly today)
    {
        var (expenses, statements, transfers) = records;
        if (CardDueDate.For(card, expenses, statements, transfers, today) is not { } entry
            || TryBuildPayment(CreditCardType, card.Name, entry.DueDate, today) is not { } payment)
        {
            return [];
        }

        var statementMonth = entry.StatementMonth;
        return CardStatementLedger.MonthOf(card, expenses, statements, transfers, statementMonth.Year, statementMonth.Month) is { IsUnpaid: true }
            ? [payment]
            : [];
    }

    private IEnumerable<PaymentDueDTO> BuildTrackedCardPayments(Account card, CardRecords records, DateOnly today)
    {
        var picture = CardPaymentOrder.For(card, records.Expenses, records.Statements, records.Transfers, today);
        var totalOwed = CardChargeFilter.TotalOwed(card, AccountTransactionReader.Read(_repository));
        var warnings = CardWarnings.For(picture, totalOwed, today);

        var offersEndingSoon = warnings.Count(warning => warning.Kind == CardWarningKind.EndingSoon);
        var shown = warnings.Where(warning => IsShownInBanner(warning, today)).ToList();
        var rowCountingOffers = shown
            .Where(warning => warning.Kind is CardWarningKind.MinimumAtRisk or CardWarningKind.DueSoon)
            .MinBy(warning => warning.Date)
            ?? shown.FirstOrDefault(warning => warning.Kind == CardWarningKind.Overdue);

        return shown.Select(warning => BuildTrackedCardPayment(card, warning, warning == rowCountingOffers ? offersEndingSoon : 0, today));
    }

    private static bool IsShownInBanner(CardWarning warning, DateOnly today) =>
        warning.Kind is CardWarningKind.Overdue or CardWarningKind.EndedUnpaid || IsInNotificationWindow(warning.Date, today);

    private static PaymentDueDTO BuildTrackedCardPayment(Account card, CardWarning warning, int offersEndingSoon, DateOnly today) => new()
    {
        Type = warning.Offer is null ? CreditCardType : CreditCardOfferType,
        Name = card.Name,
        DueDate = warning.Date,
        DaysRemaining = DaysUntil(warning.Date, today),
        Amount = warning is { Kind: CardWarningKind.MinimumAtRisk, Statement: { } statement } ? statement.AmountToPay : warning.Amount,
        Currency = card.Currency.ToString(),
        OfferDescription = warning.Offer?.Charge.Description,
        OffersEndingSoon = offersEndingSoon
    };

    private static PaymentDueDTO? TryBuildMensaisPayment(RecurringBill bill, DateOnly today)
    {
        if (bill.DueDay < RecurringBill.MinDueDay || bill.DueDay > RecurringBill.MaxDueDay)
        {
            return null;
        }

        var daysInMonth = DateTime.DaysInMonth(today.Year, today.Month);
        var dueDate = new DateOnly(today.Year, today.Month, Math.Min(bill.DueDay, daysInMonth));

        return TryBuildPayment(MensaisType, bill.Description, dueDate, today);
    }

    private static PaymentDueDTO? TryBuildPayment(string type, string name, DateOnly dueDate, DateOnly today)
    {
        if (!IsInNotificationWindow(dueDate, today))
        {
            return null;
        }

        return new PaymentDueDTO
        {
            Type = type,
            Name = name,
            DueDate = dueDate,
            DaysRemaining = DaysUntil(dueDate, today),
            OffersEndingSoon = 0
        };
    }

    private static int DaysUntil(DateOnly date, DateOnly today) => date.DayNumber - today.DayNumber;

    private static bool IsInNotificationWindow(DateOnly date, DateOnly today) =>
        DaysUntil(date, today) is >= 0 and <= NotificationWindowDays;

    private static int TypeSortOrder(string type) => type == MensaisType ? 0 : 1;

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("CashFlow", nameof(PaymentsDueService), operationName, EntityType);
    }
}
