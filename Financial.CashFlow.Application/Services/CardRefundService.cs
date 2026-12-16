using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Validation;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Time;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

public sealed class CardRefundService : ICardRefundService
{
    private const string EntityType = "Expense";
    private const string GetOperation = "GetRefundApplication";
    private const string ApplyOperation = "ApplyRefund";
    private const string RemoveOperation = "RemoveRefundChoice";

    private readonly ICashFlowRepository _repository;
    private readonly ICreditCardCalendarSyncService _calendarSync;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<CardRefundService> _logger;

    public CardRefundService(
        ICashFlowRepository repository,
        ICreditCardCalendarSyncService calendarSync,
        TimeProvider timeProvider,
        ITelemetryTracer tracer,
        ILogger<CardRefundService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _calendarSync = calendarSync ?? throw new ArgumentNullException(nameof(calendarSync));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public RefundApplicationDTO GetApplication(Guid expenseId)
    {
        using var span = StartSpan(GetOperation, expenseId);
        try
        {
            var (refund, records, suggestion) = ReadRefund(expenseId);
            var result = ToDto(refund, records, suggestion);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", GetOperation);
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<RefundApplicationDTO> ApplyAsync(Guid expenseId, RefundApplicationUpdateDTO request)
    {
        using var span = StartSpan(ApplyOperation, expenseId);
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var (refund, records, suggestion) = ReadRefund(expenseId);
            ActiveAccountRule.EnsureUsable(null, refund.CreditCard);
            var targets = request.Targets.Select(ToRefundTarget).ToList();
            suggestion.EnsureAllows(targets);

            await _repository.ApplyAndSaveAsync(() =>
            {
                refund.DecideRefund(targets);
                return true;
            }).ConfigureAwait(false);

            _calendarSync.TriggerSync(refund.CreditCard!.Id);
            var result = ToDto(refund, records, suggestion);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", ApplyOperation);
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<RefundApplicationDTO> RemoveChoiceAsync(Guid expenseId)
    {
        using var span = StartSpan(RemoveOperation, expenseId);
        try
        {
            var (refund, records, suggestion) = ReadRefund(expenseId);

            var changed = await _repository.ApplyAndSaveAsync(() =>
            {
                var hadChoice = refund.HasDecidedRefund;
                refund.ClearRefundChoice();
                return hadChoice;
            }).ConfigureAwait(false);

            if (changed)
            {
                _calendarSync.TriggerSync(refund.CreditCard!.Id);
            }

            var result = ToDto(refund, records, suggestion);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", RemoveOperation);
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private ITelemetrySpan StartSpan(string operationName, Guid expenseId)
    {
        _logger.LogInformation("{Operation} started", operationName);
        var span = _tracer.StartServiceSpan("CashFlow", nameof(CardRefundService), operationName, EntityType);
        span.SetAttribute(TelemetryAttributeKeys.EntityId, expenseId.ToString());
        return span;
    }

    private (Expense Refund, CardRecords Records, CardRefundSuggestion Suggestion) ReadRefund(Guid expenseId)
    {
        var records = CardRecords.Read(_repository);
        var refund = records.Expenses.FirstOrThrow(expense => expense.Id == expenseId, EntityType, expenseId);
        return (refund, records, CardRefundSuggestion.For(refund, records.Expenses, records.Statements, records.Transfers));
    }

    private static RefundTarget ToRefundTarget(RefundTargetUpdateDTO target) => target switch
    {
        { Kind: nameof(CardRefundTargetKind.Offer), ChargeId: { } chargeId } => RefundTarget.ForOffer(chargeId, target.Amount),
        { Kind: nameof(CardRefundTargetKind.Statement) or nameof(CardRefundTargetKind.NewPurchases), Year: { } year, Month: { } month } =>
            ToStatementTarget(StatementMonthParser.Parse(year, month), target.Amount),
        { Kind: nameof(CardRefundTargetKind.Credit) } => RefundTarget.ForCardCredit(target.Amount),
        _ => throw new ArgumentException(Expense.RefundTargetNotAllowedMessage)
    };

    private static RefundTarget ToStatementTarget(DateOnly month, decimal amount) => RefundTarget.ForStatement(month.Year, month.Month, amount);

    private RefundApplicationDTO ToDto(Expense refund, CardRecords records, CardRefundSuggestion suggestion)
    {
        var card = refund.CreditCard!;
        var figures = CardPaymentOrder
            .For(card, records.Expenses, records.Statements, records.Transfers, _timeProvider.GetLocalToday())
            .Refunds
            .Single(candidate => candidate.Refund.Id == refund.Id);
        return new()
        {
            ExpenseId = refund.Id,
            Currency = card.Currency.ToString(),
            RefundAmount = -refund.Value,
            Status = figures.Status.ToString(),
            NotApplied = figures.NotApplied,
            Targets = TargetsOf(refund, records, suggestion)
        };
    }

    private static List<RefundApplicationTargetDTO> TargetsOf(Expense refund, CardRecords records, CardRefundSuggestion suggestion)
    {
        var owing = suggestion.Targets.Where(target => target.Kind != CardRefundTargetKind.Credit);
        var credit = suggestion.Targets.Where(target => target.Kind == CardRefundTargetKind.Credit);
        var chosenOwingNothing = (refund.RefundTargets ?? []).Where(chosen => !suggestion.Targets.Any(target => target.IsFor(chosen)));
        return
        [
            .. owing.Select(target => ToDto(target, refund)),
            .. chosenOwingNothing.Select(chosen => ToDto(chosen, refund, records)),
            .. credit.Select(target => ToDto(target, refund))
        ];
    }

    private static RefundApplicationTargetDTO ToDto(SuggestedRefundTarget target, Expense refund) => new()
    {
        Kind = target.Kind.ToString(),
        Year = target.StatementMonth?.Year,
        Month = target.StatementMonth?.Month,
        ChargeId = target.Offer?.Id,
        Description = target.Offer?.Description,
        OfferEndDate = target.Offer?.OfferEndDate,
        Owed = target.Owed,
        SuggestedAmount = target.Suggested,
        AppliedAmount = refund.RefundTargets?.FirstOrDefault(target.IsFor)?.Amount
    };

    private static RefundApplicationTargetDTO ToDto(RefundTarget chosenOwingNothing, Expense refund, CardRecords records)
    {
        var purchase = records.Expenses.FirstOrDefault(expense => expense.Id == chosenOwingNothing.ChargeId);
        return new()
        {
            Kind = KindOf(chosenOwingNothing, refund).ToString(),
            Year = chosenOwingNothing.StatementMonth?.Year,
            Month = chosenOwingNothing.StatementMonth?.Month,
            ChargeId = chosenOwingNothing.ChargeId,
            Description = purchase?.Description,
            OfferEndDate = purchase?.OfferEndDate,
            Owed = 0m,
            SuggestedAmount = 0m,
            AppliedAmount = chosenOwingNothing.Amount
        };
    }

    private static CardRefundTargetKind KindOf(RefundTarget chosen, Expense refund)
    {
        if (chosen.StatementMonth is not { } month)
        {
            return CardRefundTargetKind.Offer;
        }

        var openMonth = refund.CreditCard!.StatementSchedule?.StatementMonthOf(refund.Date) ?? new DateOnly(refund.Date.Year, refund.Date.Month, 1);
        return month < openMonth ? CardRefundTargetKind.Statement : CardRefundTargetKind.NewPurchases;
    }
}
