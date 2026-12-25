using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Validation;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Time;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

public sealed class StatementMinimumPaymentService : IStatementMinimumPaymentService
{
    private const string EntityType = "CardStatement";
    private const string SetMinimumPaymentOperation = "SetMinimumPayment";

    private readonly ICashFlowRepository _repository;
    private readonly ICreditCardCalendarSyncService _calendarSyncTrigger;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<StatementMinimumPaymentService> _logger;

    public StatementMinimumPaymentService(
        ICashFlowRepository repository,
        ICreditCardCalendarSyncService calendarSyncTrigger,
        TimeProvider timeProvider,
        ITelemetryTracer tracer,
        ILogger<StatementMinimumPaymentService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _calendarSyncTrigger = calendarSyncTrigger ?? throw new ArgumentNullException(nameof(calendarSyncTrigger));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task SetMinimumPaymentAsync(Guid accountId, int year, int month, StatementMinimumPaymentUpdateDTO request)
    {
        _logger.LogInformation("{Operation} started", SetMinimumPaymentOperation);
        using var span = _tracer.StartServiceSpan("CashFlow", nameof(StatementMinimumPaymentService), SetMinimumPaymentOperation, EntityType);
        span.SetAttribute(TelemetryAttributeKeys.EntityId, accountId.ToString());
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var card = FindUsableTrackedCardOrThrow(accountId);
            var statement = FindListedStatementOrThrow(card, year, month);
            if (statement.ClosedBeforeTracking)
            {
                throw new ArgumentException("This statement closed before tracking started.");
            }

            if (request.MinimumPayment is { } amount)
            {
                MinimumPaymentRule.EnsureAmountInRange(amount);
            }

            await _repository.ApplyAndSaveAsync(() => ApplyMinimumPayment(card, statement, request.MinimumPayment)).ConfigureAwait(false);

            _calendarSyncTrigger.TriggerSync(card.Id);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", SetMinimumPaymentOperation);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private Account FindUsableTrackedCardOrThrow(Guid accountId)
    {
        var card = _repository.GetAccounts().FirstOrThrow(account => account.Id == accountId, "Account", accountId);
        CardAccountRule.EnsureIsCard(card);
        ActiveAccountRule.EnsureUsable(null, card);
        return card.TracksPartPayments
            ? card
            : throw new ArgumentException("Only a card that tracks part payments has a minimum payment.");
    }

    private CardStatementFigures FindListedStatementOrThrow(Account card, int year, int month) =>
        CardPaymentOrder
            .For(card, _repository.GetExpenses(), _repository.GetCardStatements(), _repository.GetTransfers(), _timeProvider.GetLocalToday())
            .Statements
            .FirstOrThrow(statement => statement.Year == year && statement.Month == month, "Card statement", $"{year}-{month:00}");

    private bool ApplyMinimumPayment(Account card, CardStatementFigures statement, decimal? minimumPayment)
    {
        if (minimumPayment is null && statement.Statement is null)
        {
            return false;
        }

        CardStatementCreation.EnsureFor(_repository, card, statement.Year, statement.Month).SetMinimumPayment(minimumPayment);
        return true;
    }
}
