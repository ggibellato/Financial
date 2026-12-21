using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Exceptions;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Validation;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Time;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

public sealed class ExpenseService : IExpenseService
{
    private const string EntityType = "Expense";
    private const string PaidStatementMessage = "This charge's statement is paid; unmark it first.";
    private const string PendingOnPaidStatementMessage = "A charge on a paid statement can't be pending.";
    private const string RefundAppliedToOfferMessage = "A refund is applied to this offer. Change the refund first.";
    private const string StatementPaidStatus = "CreditCardStatementPaid";

    private readonly ICashFlowRepository _repository;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<ExpenseService> _logger;
    private readonly ICreditCardCalendarSyncService _calendarSync;

    public ExpenseService(ICashFlowRepository repository, TimeProvider timeProvider, ITelemetryTracer tracer, ILogger<ExpenseService> logger, ICreditCardCalendarSyncService calendarSync)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _calendarSync = calendarSync ?? throw new ArgumentNullException(nameof(calendarSync));
    }

    public async Task<ExpenseDTO> AddExpenseAsync(ExpenseCreateDTO request)
    {
        using var span = StartSpan("AddExpense");
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var (category, paymentSource, creditCard) = ValidateFields(
                request.Description, request.CategoryId, request.PaymentSourceBankId, request.CreditCardId);
            EnsureRefundIsNotFutureDated(request.Value, creditCard, request.Date);

            var expense = Expense.Create(request.Date, request.Description, request.Value, category, paymentSource, creditCard, request.InvoiceDate, request.CountsAsTithe);
            expense.SetRoundUpAmount(request.RoundUpAmount);
            expense.SetCashbackAmount(request.CashbackAmount);
            expense.SetOfferEndDate(request.OfferEndDate);
            expense.SetPending(request.IsPending);
            if (CardChargeFilter.IsOnPaidStatement(expense, _repository.GetCardStatements()))
            {
                throw new ArgumentException(PaidStatementMessage);
            }
            await SaveCardChangesAsync([expense.CreditCard], () =>
            {
                _repository.AddExpense(expense);
                CardStatementCreation.EnsureFor(_repository, expense);
                return true;
            }).ConfigureAwait(false);

            NotifyInvoiceChanged(expense.CreditCard?.Id, expense.InvoiceDate);

            span.SetAttribute(TelemetryAttributeKeys.EntityId, expense.Id.ToString());
            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "AddExpense");
            return ToDto(expense, _repository.GetCardStatements());
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<ExpenseDTO> UpdateExpenseAsync(Guid id, ExpenseUpdateDTO request)
    {
        using var span = StartSpan("UpdateExpense");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var expense = FindExpenseOrThrow(id);
            LinkedOperationConflictException.ThrowIfLinked(expense.OperationId, "expense");

            var (category, paymentSource, creditCard) = ValidateFields(
                request.Description, request.CategoryId, request.PaymentSourceBankId, request.CreditCardId, expense.Category.Id);
            EnsurePaidStatementLocksHold(expense, request, paymentSource, creditCard);
            EnsureRefundIsNotFutureDated(request.Value, creditCard, request.Date);
            EnsureRefundedOfferStays(expense, request, creditCard);
            EnsureOfferKeepsItsPaidAmount(expense, request);
            EnsureNotMadePendingOnPaidStatement(expense, request);
            var previousCard = expense.CreditCard;
            var previousInvoiceDate = expense.InvoiceDate;

            await SaveCardChangesAsync([previousCard, creditCard], () =>
            {
                ApplyOfferEndDateBeforeDetails(expense, request.OfferEndDate);
                if (!request.IsPending)
                {
                    expense.SetPending(false);
                }

                expense.UpdateDetails(request.Date, request.Description, request.Value, category, paymentSource, creditCard, request.CountsAsTithe);
                expense.SetOfferEndDate(request.OfferEndDate);
                expense.SetPending(request.IsPending);
                expense.SetRoundUpAmount(request.RoundUpAmount);
                expense.SetCashbackAmount(request.CashbackAmount);

                if (request.InvoiceDate is not null && request.InvoiceDate != expense.InvoiceDate)
                {
                    expense.SetInvoiceDate(request.InvoiceDate.Value);
                }

                CardStatementCreation.EnsureFor(_repository, expense);
                return true;
            }).ConfigureAwait(false);

            NotifyInvoiceChanged(previousCard?.Id, previousInvoiceDate);
            if (previousCard?.Id != expense.CreditCard?.Id || previousInvoiceDate != expense.InvoiceDate)
            {
                NotifyInvoiceChanged(expense.CreditCard?.Id, expense.InvoiceDate);
            }

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "UpdateExpense");
            return ToDto(expense, _repository.GetCardStatements());
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task DeleteExpenseAsync(Guid id)
    {
        using var span = StartSpan("DeleteExpense");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            var expense = FindExpenseOrThrow(id);
            LinkedOperationConflictException.ThrowIfLinked(expense.OperationId, "expense");
            if (CardChargeFilter.IsOnPaidStatement(expense, _repository.GetCardStatements()))
            {
                throw new ArgumentException(PaidStatementMessage);
            }

            if (HasRefundApplied(expense))
            {
                throw new ArgumentException(RefundAppliedToOfferMessage);
            }

            var cardId = expense.CreditCard?.Id;
            var invoiceDate = expense.InvoiceDate;

            await SaveCardChangesAsync([expense.CreditCard], () =>
            {
                _repository.DeleteExpense(id);
                return true;
            }).ConfigureAwait(false);

            NotifyInvoiceChanged(cardId, invoiceDate);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "DeleteExpense");
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<ExpenseDTO> MoveToStatementAsync(Guid id, MoveChargeToStatementDTO request)
    {
        using var span = StartSpan("MoveToStatement");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var expense = FindExpenseOrThrow(id);
            var target = StatementMonthParser.Parse(request.Year, request.Month);
            EnsureStatementsOpenForMove(expense, target);
            var previousInvoiceDate = expense.InvoiceDate;

            await SaveCardChangesAsync([expense.CreditCard], () =>
            {
                expense.MoveToStatement(target);
                CardStatementCreation.EnsureFor(_repository, expense);
                return true;
            }).ConfigureAwait(false);

            NotifyInvoiceChanged(expense.CreditCard!.Id, previousInvoiceDate);
            NotifyInvoiceChanged(expense.CreditCard.Id, expense.InvoiceDate);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "MoveToStatement");
            return ToDto(expense, _repository.GetCardStatements());
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<ExpenseDTO> ConfirmExpenseAsync(Guid id)
    {
        using var span = StartSpan("ConfirmExpense");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            var expense = FindExpenseOrThrow(id);
            await _repository.ApplyAndSaveAsync(() =>
            {
                expense.Confirm();
                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "ConfirmExpense");
            return ToDto(expense, _repository.GetCardStatements());
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public IReadOnlyList<CategoryTotalDTO> GetCategoryTotalsByMonth(int year, int month)
    {
        using var span = StartSpan("GetCategoryTotalsByMonth");
        try
        {
            var monthExpenses = _repository.GetExpenses()
                .Where(e => e.ReportingDate.Year == year && e.ReportingDate.Month == month);
            var result = CategoryRollUp.For(monthExpenses)
                .Select(total => new CategoryTotalDTO
                {
                    CategoryId = total.Category.Id,
                    ParentId = total.Category.Parent?.Id,
                    Category = total.Category.Name,
                    Path = total.Category.Path,
                    DirectValue = total.Direct,
                    TotalValue = total.Total
                })
                .ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetCategoryTotalsByMonth");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private Task SaveCardChangesAsync(IEnumerable<Account?> cards, Func<bool> change) =>
        CardInvestmentWithdrawals.SaveAsync(_repository, cards, _timeProvider.GetLocalToday(), change);

    private void NotifyInvoiceChanged(Guid? creditCardId, DateOnly? invoiceDate)
    {
        if (creditCardId is not null && invoiceDate is not null)
        {
            _calendarSync.TriggerSyncIfInvoiceSynced(creditCardId.Value, invoiceDate.Value);
        }
    }

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("CashFlow", nameof(ExpenseService), operationName, EntityType);
    }

    private Expense FindExpenseOrThrow(Guid id) =>
        _repository.GetExpenses().FirstOrThrow(e => e.Id == id, "Expense", id);

    private void EnsureRefundIsNotFutureDated(decimal value, Account? creditCard, DateOnly date)
    {
        if (creditCard is not null && value < 0)
        {
            TransactionDateRule.EnsureNotInFuture(date, _timeProvider.GetLocalToday());
        }
    }

    private bool HasRefundApplied(Expense charge) =>
        _repository.GetExpenses().Any(expense => expense.IsRefundAppliedTo(charge.Id));

    private void EnsureRefundedOfferStays(Expense charge, ExpenseUpdateDTO request, Account? creditCard)
    {
        if ((request.OfferEndDate is null || creditCard?.Id != charge.CreditCard?.Id) && HasRefundApplied(charge))
        {
            throw new ArgumentException(RefundAppliedToOfferMessage);
        }
    }

    private void EnsureOfferKeepsItsPaidAmount(Expense charge, ExpenseUpdateDTO request)
    {
        if (charge is not { HasZeroPercentOffer: true, CreditCard: { TracksPartPayments: true } card }
            || request.OfferEndDate is null
            || request.Value >= charge.Value)
        {
            return;
        }

        var paid = CardPaymentOrder.For(
                card, _repository.GetExpenses(), _repository.GetCardStatements(), _repository.GetTransfers(), _timeProvider.GetLocalToday())
            .PaidTowardsOffer(charge.Id);
        if (request.Value < paid)
        {
            throw new ArgumentException(HasRefundApplied(charge)
                ? RefundAppliedToOfferMessage
                : FormattableString.Invariant($"£{paid:F2} has already been paid towards this offer, so the amount can't be lower."));
        }
    }

    private void EnsureNotMadePendingOnPaidStatement(Expense charge, ExpenseUpdateDTO request)
    {
        if (request.IsPending && !charge.IsPending && CardChargeFilter.IsOnPaidStatement(charge, _repository.GetCardStatements()))
        {
            throw new ArgumentException(PendingOnPaidStatementMessage);
        }
    }

    private static void ApplyOfferEndDateBeforeDetails(Expense expense, DateOnly? requestedEndDate)
    {
        if (requestedEndDate is null)
        {
            expense.SetOfferEndDate(null);
        }
        else if (expense.HasZeroPercentOffer && requestedEndDate > expense.Date)
        {
            expense.SetOfferEndDate(requestedEndDate);
        }
    }

    private void EnsurePaidStatementLocksHold(Expense expense, ExpenseUpdateDTO request, Account? paymentSource, Account? creditCard)
    {
        var statements = _repository.GetCardStatements().ToList();
        var targetInvoiceDate = expense.InvoiceDateAfterUpdate(request.Date, creditCard, request.InvoiceDate);
        if (CardChargeFilter.IsOnPaidStatement(expense, statements)
            && ChangesPaidStatement(expense, request, paymentSource, creditCard, targetInvoiceDate))
        {
            throw new ArgumentException(PaidStatementMessage);
        }

        var movesStatement = creditCard?.Id != expense.CreditCard?.Id || targetInvoiceDate != expense.InvoiceDate;
        if (movesStatement
            && creditCard is not null
            && targetInvoiceDate is { } target
            && CardChargeFilter.IsStatementPaid(statements, creditCard, target.Year, target.Month))
        {
            throw new ArgumentException(PaidStatementMessage);
        }
    }

    private static bool ChangesPaidStatement(
        Expense expense, ExpenseUpdateDTO request, Account? paymentSource, Account? creditCard, DateOnly? targetInvoiceDate)
    {
        var hasOffer = expense.HasZeroPercentOffer;
        var (lockedDate, lockedValue) = hasOffer ? (expense.Date, expense.Value) : (request.Date, request.Value);
        return hasOffer != request.OfferEndDate.HasValue
            || expense.ChangesLockedFields(lockedDate, lockedValue, paymentSource, creditCard, request.InvoiceDate, request.RoundUpAmount)
            || (hasOffer && targetInvoiceDate != expense.InvoiceDate);
    }

    private void EnsureStatementsOpenForMove(Expense expense, DateOnly target)
    {
        if (expense.CreditCard is not { } card)
        {
            return;
        }

        var statements = _repository.GetCardStatements().ToList();
        if (CardChargeFilter.IsOnPaidStatement(expense, statements))
        {
            throw new ArgumentException(PaidStatementMessage);
        }

        if (IsPaidByCardPayment(expense, statements))
        {
            throw new ArgumentException(PotOperation.PaidByCardPaymentMessage);
        }

        if (CardChargeFilter.IsStatementPaid(statements, card, target.Year, target.Month))
        {
            throw new ArgumentException(Expense.LaterUnpaidStatementMessage);
        }
    }

    private bool IsPaidByCardPayment(Expense expense, IReadOnlyCollection<CardStatement> statements) =>
        expense.OperationId is { } operationId
        && PotOperation.Read(operationId, _repository.GetPotTransactions(), _repository.GetExpenses(), _repository.GetAccounts())
            ?.LockOn(statements) == PotOperationLock.CardPayment;

    private (Category Category, Account? PaymentSourceAccount, Account? CreditCard) ValidateFields(
        string description, Guid categoryId, Guid? paymentSourceBankId, Guid? creditCardId, Guid? currentCategoryId = null)
    {
        DescriptionValidator.EnsureWithinLimit(description);

        var category = CashFlowReferenceResolver.ResolveActiveCategory(_repository.GetCategories(), categoryId, currentCategoryId);

        var parsedPaymentSourceBank = paymentSourceBankId is { } bankId
            ? CashFlowReferenceResolver.ResolvePaymentSource(_repository.GetAccounts(), bankId)
            : null;

        Account? parsedCreditCard = null;
        if (creditCardId is not null)
        {
            if (!EntityIdResolver.TryResolve(creditCardId, _repository.GetCreditCardAccounts(), c => c.Id, out var creditCard))
            {
                throw new ArgumentException($"Credit card '{creditCardId}' is not recognized.");
            }

            parsedCreditCard = creditCard;
        }

        return (category, parsedPaymentSourceBank, parsedCreditCard);
    }

    private static string PaymentStatusOf(Expense expense, IEnumerable<CardStatement> statements) =>
        CardChargeFilter.IsPaidThroughStatement(expense, statements) ? StatementPaidStatus : expense.PaymentStatus.ToString();

    internal static ExpenseDTO ToDto(Expense expense, IEnumerable<CardStatement> statements) => new()
    {
        Id = expense.Id,
        Date = expense.Date,
        Description = expense.Description,
        Value = expense.Value,
        CategoryId = expense.Category.Id,
        CategoryName = expense.Category.Name,
        PaymentSourceBankId = expense.PaymentSourceAccount?.Id,
        PaymentSourceBankName = expense.PaymentSourceAccount?.Name,
        CreditCardId = expense.CreditCard?.Id,
        CreditCardName = expense.CreditCard?.Name,
        ChargeDate = expense.ChargeDate,
        InvoiceDate = expense.InvoiceDate,
        PaymentStatus = PaymentStatusOf(expense, statements),
        RoundUpAmount = expense.RoundUpAmount,
        SuggestedRoundUpAmount = expense.SuggestedRoundUpAmount,
        CashbackAmount = expense.CashbackAmount,
        SuggestedCashbackAmount = expense.SuggestedCashbackAmount,
        CountsAsTithe = expense.CountsAsTithe,
        OfferEndDate = expense.OfferEndDate,
        IsPending = expense.IsPending
    };
}
