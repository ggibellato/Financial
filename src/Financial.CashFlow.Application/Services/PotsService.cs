using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Exceptions;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Validation;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Rules;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Time;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

public sealed class PotsService : IPotsService
{
    private const string EntityType = "PotOperation";
    private const string AccountEntityType = "Account";

    private const string LockedChangeMessage = "Unmark the statement paid to change this.";
    private const string LockedDeleteMessage = "Unmark the statement paid before deleting this withdrawal.";

    private readonly ICashFlowRepository _repository;
    private readonly ICreditCardCalendarSyncService _calendarSync;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<PotsService> _logger;

    public PotsService(
        ICashFlowRepository repository,
        ICreditCardCalendarSyncService calendarSync,
        TimeProvider timeProvider,
        ITelemetryTracer tracer,
        ILogger<PotsService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _calendarSync = calendarSync ?? throw new ArgumentNullException(nameof(calendarSync));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<PotOperationDTO> DepositAsync(Guid potsAccountId, PotDepositRequestDTO request)
    {
        using var span = StartSpan("Deposit");
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var operation = BuildDeposit(potsAccountId, request, Guid.NewGuid());
            await SaveAsync(operation).ConfigureAwait(false);

            span.SetAttribute(TelemetryAttributeKeys.EntityId, operation.OperationId.ToString());
            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "Deposit");
            return ToDto(operation);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<PotOperationDTO> UpdateDepositAsync(Guid potsAccountId, Guid operationId, PotDepositRequestDTO request)
    {
        using var span = StartSpan("UpdateDeposit");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, operationId.ToString());
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var existing = FindOperationOfKind(operationId, PotOperationKind.Deposit, potsAccountId);
            EnsureNotAnIncomeDeposit(existing);
            var operation = BuildDeposit(potsAccountId, request, operationId);
            await SaveAsync(operation, existing).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "UpdateDeposit");
            return ToDto(operation);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<PotOperationDTO> WithdrawAsync(Guid potsAccountId, PotWithdrawalRequestDTO request)
    {
        using var span = StartSpan("Withdraw");
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var operationId = Guid.NewGuid();
            await SaveAsync(BuildWithdrawal(potsAccountId, request, operationId, _repository.GetPotTransactions())).ConfigureAwait(false);
            var operation = FindOperation(operationId);

            span.SetAttribute(TelemetryAttributeKeys.EntityId, operation.OperationId.ToString());
            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "Withdraw");
            return ToDto(operation);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<PotOperationDTO> UpdateWithdrawalAsync(Guid potsAccountId, Guid operationId, PotWithdrawalRequestDTO request)
    {
        using var span = StartSpan("UpdateWithdrawal");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, operationId.ToString());
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var existing = FindOperationOfKind(operationId, PotOperationKind.Withdrawal, potsAccountId);
            var operation = LockOf(existing) is { } lockedBy
                ? await RelabelLockedAsync(existing, request, lockedBy).ConfigureAwait(false)
                : await RebuildWithdrawalAsync(existing, request).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "UpdateWithdrawal");
            return ToDto(operation);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public PotOperationDTO GetOperation(Guid operationId)
    {
        using var span = StartSpan("GetOperation");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, operationId.ToString());
        try
        {
            var result = ToDto(FindOperation(operationId));

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetOperation");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task DeleteOperationAsync(Guid operationId)
    {
        using var span = StartSpan("DeleteOperation");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, operationId.ToString());
        try
        {
            var operation = FindOperation(operationId);
            EnsureNotAnIncomeDeposit(operation);
            if (LockOf(operation) is { } lockedBy)
            {
                throw new ArgumentException(MessageFor(lockedBy, LockedDeleteMessage));
            }

            await SaveCardChangesAsync([operation.CreditCard], () =>
            {
                RemoveRecords(operation);
                return true;
            }).ConfigureAwait(false);
            NotifyStatementsChanged([operation]);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "DeleteOperation");
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task ReplacePotsAsync(Guid potsAccountId, PotsUpdateDTO request)
    {
        using var span = StartSpan("ReplacePots", AccountEntityType);
        span.SetAttribute(TelemetryAttributeKeys.EntityId, potsAccountId.ToString());
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var potsAccount = FindPotsAccount(_repository.GetAccounts(), potsAccountId);
            var changes = request.Pots
                .Select(pot => new PotChange(pot.Id, pot.Name, pot.SplitPercentage, pot.IsActive))
                .ToList();
            if (Account.FindDuplicatePotName(changes) is string duplicate)
            {
                throw new DuplicateNameException(Account.DuplicatePotNameMessage(duplicate));
            }

            potsAccount.EnsureCanReplacePots(changes);

            await _repository.ApplyAndSaveAsync(() =>
            {
                potsAccount.ReplacePots(changes);
                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "ReplacePots");
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public PotsSummaryDTO GetPots(Guid potsAccountId, int year, int month)
    {
        using var span = StartSpan("GetPots", AccountEntityType);
        span.SetAttribute(TelemetryAttributeKeys.EntityId, potsAccountId.ToString());
        try
        {
            var endOfMonth = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
            var potsAccount = FindPotsAccount(_repository.GetAccounts(), potsAccountId);
            var transactions = _repository.GetPotTransactions().ToList();
            var pots = potsAccount.Pots!
                .OrderByDescending(pot => pot.IsActive)
                .ThenBy(pot => pot.Name, StringComparer.OrdinalIgnoreCase)
                .Select(pot => new PotBalanceDTO
                {
                    Id = pot.Id,
                    Name = pot.Name,
                    SplitPercentage = pot.SplitPercentage,
                    IsActive = pot.IsActive,
                    Balance = AccountBalanceRule.PotBalance(pot, endOfMonth, transactions)
                })
                .ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetPots");
            return new PotsSummaryDTO
            {
                PotsAccountId = potsAccount.Id,
                Currency = potsAccount.Currency.ToString(),
                Total = pots.Sum(pot => pot.Balance),
                Pots = pots
            };
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private PotOperation BuildWithdrawal(
        Guid potsAccountId,
        PotWithdrawalRequestDTO request,
        Guid operationId,
        IEnumerable<PotTransaction> balanceTransactions,
        Guid? currentCategoryId = null)
    {
        EnsureDescription(request.Description);

        var accounts = _repository.GetAccounts().ToList();
        var potsAccount = FindPotsAccount(accounts, potsAccountId);
        var pot = potsAccount.FindPot(request.PotId);
        var payment = PotWithdrawalValidator.ResolvePayment(
            request, accounts, _repository.GetCreditCardAccounts(), _repository.GetCategories(), _repository.GetCardStatements(), currentCategoryId);
        var operation = PotWithdrawal.Build(
            potsAccount,
            pot,
            request.Amount,
            request.Date,
            request.Description,
            payment.Bank,
            payment.Category,
            operationId,
            _timeProvider.GetLocalToday(),
            payment.Card,
            request.RoundUpAmount);
        PotWithdrawalValidator.EnsureWithinBalance(pot, request.Amount, request.Confirmed, balanceTransactions);

        return operation;
    }

    private async Task<PotOperation> RebuildWithdrawalAsync(PotOperation existing, PotWithdrawalRequestDTO request)
    {
        var otherTransactions = _repository.GetPotTransactions().Where(transaction => transaction.OperationId != existing.OperationId);
        var operation = BuildWithdrawal(existing.PotsAccount.Id, request, existing.OperationId, otherTransactions, existing.Category?.Id);
        await SaveAsync(operation, existing).ConfigureAwait(false);
        return FindOperation(existing.OperationId);
    }

    private async Task<PotOperation> RelabelLockedAsync(PotOperation existing, PotWithdrawalRequestDTO request, PotOperationLock lockedBy)
    {
        var changesLockedFields = existing.ChangesLockedFields(
            request.PotId,
            request.Amount,
            request.Date,
            request.BankId,
            request.CreditCardId,
            PotWithdrawalValidator.RequestedStatementMonth(request),
            request.IsPending);
        if (changesLockedFields)
        {
            throw new ArgumentException(MessageFor(lockedBy, LockedChangeMessage));
        }

        PotWithdrawal.EnsureRoundUpOnlyWithBank(existing.Bank, request.RoundUpAmount);

        EnsureDescription(request.Description);
        var category = PotWithdrawalValidator.ResolveCategory(
                request.CategoryId, request.Description, _repository.GetAccounts(), _repository.GetCategories(), existing.Category?.Id)
            ?? throw new ArgumentException(PotWithdrawal.CardWithoutCategoryMessage);

        await SaveCardChangesAsync([existing.CreditCard], () =>
        {
            existing.Relabel(request.Description, category);
            return true;
        }).ConfigureAwait(false);
        return existing;
    }

    private PotOperationLock? LockOf(PotOperation operation)
    {
        var records = CardRecords.Read(_repository);
        return operation.LockOn(
            records.Statements, records.HasPaymentCovering(operation.CreditCard, operation.OperationId, _timeProvider.GetLocalToday()));
    }

    private static string MessageFor(PotOperationLock lockedBy, string paidStatementMessage) =>
        lockedBy == PotOperationLock.CardPayment ? PotOperation.PaidByCardPaymentMessage : paidStatementMessage;

    private Task SaveCardChangesAsync(IEnumerable<Account?> cards, Func<bool> change) =>
        CardInvestmentWithdrawals.SaveAsync(_repository, cards, _timeProvider.GetLocalToday(), change);

    private void NotifyStatementsChanged(IEnumerable<PotOperation> operations)
    {
        var statements = operations
            .SelectMany(operation => operation.Expenses)
            .Where(expense => expense is { CreditCard: not null, InvoiceDate: not null })
            .Select(charge => (CardId: charge.CreditCard!.Id, StatementMonth: charge.InvoiceDate!.Value))
            .Distinct();
        foreach (var (cardId, statementMonth) in statements)
        {
            _calendarSync.TriggerSyncIfInvoiceSynced(cardId, statementMonth);
        }
    }

    private PotOperation BuildDeposit(Guid potsAccountId, PotDepositRequestDTO request, Guid operationId)
    {
        EnsureDescription(request.Description);

        var accounts = _repository.GetAccounts().ToList();
        var potsAccount = FindPotsAccount(accounts, potsAccountId);
        var pot = request.PotId is Guid potId ? potsAccount.FindPot(potId) : null;
        var fundingLines = request.FundingLines
            .Select(line => new PotFundingLine(CashFlowReferenceResolver.ResolvePaymentSource(accounts, line.BankId), line.Amount))
            .ToList();

        return PotDeposit.Build(potsAccount, request.Amount, request.Date, request.Description, pot, fundingLines, operationId, _timeProvider.GetLocalToday());
    }

    private static void EnsureDescription(string description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            throw new ArgumentException("Description is required.");
        }
    }

    private static Account FindPotsAccount(IEnumerable<Account> accounts, Guid potsAccountId) =>
        accounts.FirstOrThrow(account => account.Id == potsAccountId && account.Pots is not null, "Pots account", potsAccountId);

    private static void EnsureNotAnIncomeDeposit(PotOperation operation)
    {
        if (operation.IncomeId is not null)
        {
            throw new LinkedOperationConflictException("This deposit belongs to an income; edit the income.");
        }
    }

    private PotOperation FindOperationOfKind(Guid operationId, PotOperationKind kind, Guid potsAccountId)
    {
        var operation = FindOperation(operationId);
        return operation.Kind == kind && operation.PotsAccount.Id == potsAccountId
            ? operation
            : throw new KeyNotFoundException($"{kind} '{operationId}' was not found.");
    }

    private PotOperation FindOperation(Guid operationId) =>
        PotOperation.Read(operationId, _repository.GetPotTransactions(), _repository.GetExpenses(), _repository.GetAccounts())
            ?? throw new KeyNotFoundException($"Operation '{operationId}' was not found.");

    private async Task SaveAsync(PotOperation operation, PotOperation? replaced = null)
    {
        await SaveCardChangesAsync([replaced?.CreditCard, operation.CreditCard], () =>
        {
            if (replaced is not null)
            {
                RemoveRecords(replaced);
            }

            AddRecords(operation);
            return true;
        }).ConfigureAwait(false);

        NotifyStatementsChanged(replaced is null ? [operation] : [replaced, operation]);
    }

    private void AddRecords(PotOperation operation)
    {
        foreach (var transaction in operation.Transactions)
        {
            _repository.AddPotTransaction(transaction);
        }

        foreach (var expense in operation.Expenses)
        {
            _repository.AddExpense(expense);
            CardStatementCreation.EnsureFor(_repository, expense);
        }
    }

    private void RemoveRecords(PotOperation operation)
    {
        foreach (var transaction in operation.Transactions)
        {
            _repository.DeletePotTransaction(transaction.Id);
        }

        foreach (var expense in operation.Expenses)
        {
            _repository.DeleteExpense(expense.Id);
        }
    }

    private ITelemetrySpan StartSpan(string operationName, string entityType = EntityType)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("CashFlow", nameof(PotsService), operationName, entityType);
    }

    private PotOperationDTO ToDto(PotOperation operation) => new()
    {
        OperationId = operation.OperationId,
        Kind = operation.Kind.ToString(),
        PotsAccountId = operation.PotsAccount.Id,
        Date = operation.Date,
        Description = operation.Description,
        Amount = operation.Amount,
        Into = operation.Into?.ToString(),
        PotId = operation.Pot?.Id,
        FundingLines = operation.FundingLines
            .Select(line => new FundingLineDTO { BankId = line.Bank.Id, Amount = line.Amount })
            .ToList(),
        BankId = operation.Bank?.Id,
        CategoryId = operation.Category?.Id,
        IncomeId = operation.IncomeId,
        CreditCardId = operation.CreditCard?.Id,
        StatementYear = operation.StatementMonth?.Year,
        StatementMonth = operation.StatementMonth?.Month,
        IsPending = operation.IsPending,
        IsPaid = LockOf(operation) is not null,
        RoundUpAmount = operation.RoundUpAmount
    };
}
