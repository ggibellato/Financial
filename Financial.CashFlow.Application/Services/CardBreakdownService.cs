using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Validation;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Rules;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Time;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

public sealed class CardBreakdownService : ICardBreakdownService
{
    private const string EntityType = "Account";
    private const string GetBreakdownOperation = "GetCardBreakdown";

    private readonly ICashFlowRepository _repository;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<CardBreakdownService> _logger;

    public CardBreakdownService(ICashFlowRepository repository, TimeProvider timeProvider, ITelemetryTracer tracer, ILogger<CardBreakdownService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public CardBreakdownDTO GetBreakdown(Guid accountId)
    {
        _logger.LogInformation("{Operation} started", GetBreakdownOperation);
        using var span = _tracer.StartServiceSpan("CashFlow", nameof(CardBreakdownService), GetBreakdownOperation, EntityType);
        span.SetAttribute(TelemetryAttributeKeys.EntityId, accountId.ToString());
        try
        {
            var card = FindTrackedCardOrThrow(accountId);
            var today = _timeProvider.GetLocalToday();
            var records = CardRecords.Read(_repository);
            var picture = CardPaymentOrder.For(card, records.Expenses, records.Statements, records.Transfers, today);
            var totalOwed = CardChargeFilter.TotalOwed(card, AccountTransactionReader.Read(_repository));
            var breakdown = CardBreakdown.For(picture, totalOwed, today);
            if (!breakdown.AddsUp)
            {
                _logger.LogWarning("{Operation}: the lines of card {CreditCardId} don't add up to its balance", GetBreakdownOperation, card.Id);
            }

            var result = ToDto(card, breakdown, CardWarnings.For(picture, totalOwed, today));

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", GetBreakdownOperation);
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private Account FindTrackedCardOrThrow(Guid accountId)
    {
        var account = _repository.GetAccounts().FirstOrThrow(account => account.Id == accountId, EntityType, accountId);
        return account.TracksPartPayments
            ? account
            : throw new ArgumentException("Only a card that tracks part payments has a breakdown.");
    }

    private static CardBreakdownDTO ToDto(Account card, CardBreakdown breakdown, IReadOnlyList<CardWarning> warnings) => new()
    {
        Currency = card.Currency.ToString(),
        TotalOwed = breakdown.TotalOwed,
        AddsUp = breakdown.AddsUp,
        ToPay = breakdown.ToPay is { } statement ? ToDto(statement) : null,
        Lines = breakdown.Lines.Select(ToDto).ToList(),
        Warnings = warnings.Select(ToDto).ToList()
    };

    private static CardBreakdownToPayDTO ToDto(CardStatementFigures statement) => new()
    {
        Year = statement.Year,
        Month = statement.Month,
        DueDate = statement.DueDate?.Date,
        Amount = statement.AmountToPay,
        MinimumPayment = statement.MinimumPayment ?? 0m
    };

    private static CardBreakdownLineDTO ToDto(CardBreakdownLine line) => new()
    {
        Kind = line.Kind.ToString(),
        Amount = line.Amount,
        Year = line.Statement?.Year ?? line.Offer?.Charge.InvoiceDate?.Year,
        Month = line.Statement?.Month ?? line.Offer?.Charge.InvoiceDate?.Month,
        DueDate = line.Kind == CardBreakdownLineKind.Statement ? line.Statement?.DueDate?.Date : null,
        ExpenseId = line.Offer?.Charge.Id,
        Description = line.Offer?.Charge.Description,
        PurchaseDate = line.Offer?.Charge.Date,
        OfferEndDate = line.Offer?.EndDate,
        DaysLeft = line.DaysLeft
    };

    private static CardWarningDTO ToDto(CardWarning warning) => new()
    {
        Kind = warning.Kind.ToString(),
        Date = warning.Date,
        Amount = warning.Amount,
        Year = warning.Statement?.Year,
        Month = warning.Statement?.Month,
        Description = warning.Offer?.Charge.Description,
        MinimumMissed = warning.MinimumMissed,
        HasOpenOffer = warning.HasOpenOffer
    };
}
