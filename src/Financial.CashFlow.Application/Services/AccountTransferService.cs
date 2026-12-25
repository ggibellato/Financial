using System.Globalization;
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

public sealed class AccountTransferService : IAccountTransferService
{
    private const string EntityType = "Transfer";
    private const string AccountEntityType = "Account";

    private readonly ICashFlowRepository _repository;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<AccountTransferService> _logger;
    private readonly ICreditCardCalendarSyncService _calendarSync;

    public AccountTransferService(
        ICashFlowRepository repository,
        TimeProvider timeProvider,
        ITelemetryTracer tracer,
        ILogger<AccountTransferService> logger,
        ICreditCardCalendarSyncService calendarSync)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _calendarSync = calendarSync ?? throw new ArgumentNullException(nameof(calendarSync));
    }

    public async Task<AccountTransferDTO> AddAsync(AccountTransferCreateDTO request)
    {
        using var span = StartSpan("AddTransfer");
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var (source, destination) = ResolveAccounts(request.SourceAccountId, request.DestinationAccountId);
            var transfer = Transfer.Create(
                request.Date, source, destination, request.Amount, request.DestinationAmount, request.Note, _timeProvider.GetLocalToday());

            await _repository.ApplyAndSaveAsync(() =>
            {
                _repository.AddTransfer(transfer);
                return true;
            }).ConfigureAwait(false);

            span.SetAttribute(TelemetryAttributeKeys.EntityId, transfer.Id.ToString());
            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "AddTransfer");
            return ToDto(transfer);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<AccountTransferDTO> AddCreditRefundAsync(AccountTransferCreateDTO request)
    {
        using var span = StartSpan("AddCreditRefund");
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var (card, bank) = ResolveAccounts(request.SourceAccountId, request.DestinationAccountId);
            var refund = Transfer.CreateCreditRefund(request.Date, card, bank, request.Amount, request.Note, _timeProvider.GetLocalToday());
            if (request.DestinationAmount is not null)
            {
                throw new ArgumentException("A card credit refund has no destination amount.");
            }

            EnsureWithinCredit(refund);
            EnsureWithinCreditOnItsDate(refund);

            await SaveCardChangeAsync(card, () =>
            {
                _repository.AddTransfer(refund);
                CardStatementCreation.EnsureFor(_repository, card, refund.Date.Year, refund.Date.Month);
                return true;
            }).ConfigureAwait(false);

            span.SetAttribute(TelemetryAttributeKeys.EntityId, refund.Id.ToString());
            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "AddCreditRefund");
            return ToDto(refund);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<AccountTransferDTO> UpdateAsync(Guid id, AccountTransferUpdateDTO request)
    {
        using var span = StartSpan("UpdateTransfer");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var transfer = FindEditableTransferOrThrow(id);
            var (source, destination) = ResolveAccounts(request.SourceAccountId, request.DestinationAccountId);

            await _repository.ApplyAndSaveAsync(() =>
            {
                transfer.UpdateDetails(
                    request.Date, source, destination, request.Amount, request.DestinationAmount, request.Note, _timeProvider.GetLocalToday());
                _repository.UpdateTransfer(transfer);
                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "UpdateTransfer");
            return ToDto(transfer);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task DeleteAsync(Guid id)
    {
        using var span = StartSpan("DeleteTransfer");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            FindEditableTransferOrThrow(id);

            await _repository.ApplyAndSaveAsync(() =>
            {
                _repository.DeleteTransfer(id);
                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "DeleteTransfer");
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task DeleteCreditRefundAsync(Guid id)
    {
        using var span = StartSpan("DeleteCreditRefund");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            var transfer = _repository.GetTransfers().FirstOrThrow(t => t.Id == id, EntityType, id);
            if (!transfer.IsCreditRefund)
            {
                throw new ArgumentException("This transfer is not a card credit refund.");
            }

            await SaveCardChangeAsync(transfer.SourceAccount, () =>
            {
                _repository.DeleteTransfer(id);
                return true;
            }).ConfigureAwait(false);

            _calendarSync.TriggerSync(transfer.SourceAccount.Id);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "DeleteCreditRefund");
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<CardPaymentResultDTO> AddCardPaymentAsync(CardPaymentRequestDTO request)
    {
        using var span = StartSpan("AddCardPayment");
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var (bank, card) = ResolveAccounts(request.BankId, request.CardId);
            var payment = Transfer.CreateCardPayment(request.Date, bank, card, request.Amount, request.Note, _timeProvider.GetLocalToday());

            await SaveCardChangeAsync(card, () =>
            {
                _repository.AddTransfer(payment);
                return true;
            }).ConfigureAwait(false);

            _calendarSync.TriggerSync(card.Id);

            span.SetAttribute(TelemetryAttributeKeys.EntityId, payment.Id.ToString());
            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "AddCardPayment");
            return CardPaymentResultOf(payment);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<CardPaymentResultDTO> UpdateCardPaymentAsync(Guid id, CardPaymentRequestDTO request)
    {
        using var span = StartSpan("UpdateCardPayment");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var (bank, card) = ResolveAccounts(request.BankId, request.CardId);
            var payment = RecordedCardPaymentOrThrow(card, id);

            await SaveCardChangeAsync(card, () =>
            {
                payment.UpdateCardPayment(request.Date, bank, request.Amount, request.Note, _timeProvider.GetLocalToday());
                _repository.UpdateTransfer(payment);
                return true;
            }).ConfigureAwait(false);

            _calendarSync.TriggerSync(card.Id);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "UpdateCardPayment");
            return CardPaymentResultOf(payment);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task DeleteCardPaymentAsync(Guid id)
    {
        using var span = StartSpan("DeleteCardPayment");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            var card = _repository.GetTransfers().FirstOrThrow(t => t.Id == id, EntityType, id).DestinationAccount;
            RecordedCardPaymentOrThrow(card, id);

            await SaveCardChangeAsync(card, () =>
            {
                _repository.DeleteTransfer(id);
                return true;
            }).ConfigureAwait(false);

            _calendarSync.TriggerSync(card.Id);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "DeleteCardPayment");
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public IReadOnlyList<TransferAccountOptionDTO> GetDestinations(Guid accountId) =>
        ListCounterparts("GetTransferDestinations", accountId, TransferPairRules.Default.DestinationsFor);

    public IReadOnlyList<TransferAccountOptionDTO> GetSources(Guid accountId) =>
        ListCounterparts("GetTransferSources", accountId, TransferPairRules.Default.SourcesFor);

    public IReadOnlyList<CardCreditDTO> GetCardsInCredit()
    {
        using var span = StartSpan("GetCardsInCredit");
        try
        {
            var records = AccountTransactionReader.Read(_repository);
            var result = _repository.GetCreditCardAccounts()
                .Select(card => new CardCreditDTO
                {
                    AccountId = card.Id,
                    Name = card.Name,
                    Currency = card.Currency.ToString(),
                    IsActive = card.IsActive,
                    Credit = CardChargeFilter.Credit(card, records)
                })
                .Where(card => card.Credit > 0)
                .OrderBy(card => card.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetCardsInCredit");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private IReadOnlyList<TransferAccountOptionDTO> ListCounterparts(
        string operationName, Guid accountId, Func<Account, IEnumerable<Account>, IReadOnlyList<Account>> counterparts)
    {
        using var span = StartSpan(operationName);
        span.SetAttribute(TelemetryAttributeKeys.EntityId, accountId.ToString());
        try
        {
            var accounts = _repository.GetAccounts().ToList();
            var account = accounts.FirstOrThrow(a => a.Id == accountId, AccountEntityType, accountId);
            var result = counterparts(account, accounts).Select(ToOptionDto).ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", operationName);
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("CashFlow", nameof(AccountTransferService), operationName, EntityType);
    }

    private Task SaveCardChangeAsync(Account card, Func<bool> change) =>
        CardInvestmentWithdrawals.SaveAsync(_repository, [card], _timeProvider.GetLocalToday(), change);

    private Transfer FindEditableTransferOrThrow(Guid id)
    {
        var transfer = _repository.GetTransfers().FirstOrThrow(t => t.Id == id, EntityType, id);
        StatementPaymentConflictException.ThrowIfLinkedToCard(transfer);
        return transfer;
    }

    private Transfer RecordedCardPaymentOrThrow(Account card, Guid id) =>
        CardPaymentOrder.RecordedPaymentsOn(card, _repository.GetTransfers(), _repository.GetCardStatements())
            .FirstOrThrow(t => t.Id == id, EntityType, id);

    private CardPaymentResultDTO CardPaymentResultOf(Transfer payment)
    {
        var card = payment.DestinationAccount;
        var picture = CardPaymentOrder.For(
            card, _repository.GetExpenses(), _repository.GetCardStatements(), _repository.GetTransfers(), _timeProvider.GetLocalToday());
        return new CardPaymentResultDTO
        {
            TransferId = payment.Id,
            Amount = payment.Amount,
            Lines = picture.LinesOf(payment.Id).Select(ToLineDto).ToList()
        };
    }

    private static CardPaymentLineDTO ToLineDto(CardPaymentLine line) => new()
    {
        Kind = line.Kind.ToString(),
        Year = line.Year,
        Month = line.Month,
        ExpenseId = line.Offer?.Id,
        Description = line.Offer?.Description,
        OfferEndDate = line.Offer?.OfferEndDate,
        OfferOwedAfter = line.OfferOwedAfter,
        Amount = line.Amount
    };

    private void EnsureWithinCredit(Transfer refund)
    {
        var card = refund.SourceAccount;
        var credit = CardChargeFilter.Credit(card, AccountTransactionReader.Read(_repository));
        if (refund.Amount > credit)
        {
            throw new ArgumentException($"The card's credit is {credit.ToString("N2", CultureInfo.InvariantCulture)} {card.Currency}.");
        }
    }

    private void EnsureWithinCreditOnItsDate(Transfer refund)
    {
        if (!CardHadTheCreditFor(refund))
        {
            throw new ArgumentException("On that date the card had less credit than this refund; choose a later date.");
        }
    }

    private bool CardHadTheCreditFor(Transfer refund)
    {
        if (refund.SourceAccount.TracksPartPayments)
        {
            var balance = AccountBalanceRule.Balance(refund.SourceAccount, refund.Date, AccountTransactionReader.Read(_repository));
            return balance >= refund.Amount;
        }

        var (expenses, statements, transfers) = CardRecords.Read(_repository);
        return CardStatementLedger.RefundKeepsAmountsToPay(refund, expenses, statements, transfers);
    }

    private (Account Source, Account Destination) ResolveAccounts(Guid sourceAccountId, Guid destinationAccountId)
    {
        var accounts = _repository.GetAccounts();
        return (
            CashFlowReferenceResolver.ResolveAccount(accounts, sourceAccountId),
            CashFlowReferenceResolver.ResolveAccount(accounts, destinationAccountId));
    }

    internal static AccountTransferDTO ToDto(Transfer transfer) => new()
    {
        Id = transfer.Id,
        Date = transfer.Date,
        SourceAccountId = transfer.SourceAccount.Id,
        SourceAccountName = transfer.SourceAccount.Name,
        SourceCurrency = transfer.SourceAccount.Currency.ToString(),
        DestinationAccountId = transfer.DestinationAccount.Id,
        DestinationAccountName = transfer.DestinationAccount.Name,
        DestinationCurrency = transfer.DestinationAccount.Currency.ToString(),
        Amount = transfer.Amount,
        DestinationAmount = transfer.AmountReceived(),
        Note = transfer.Note
    };

    private static TransferAccountOptionDTO ToOptionDto(Account account) => new()
    {
        Id = account.Id,
        Name = account.Name,
        Currency = account.Currency.ToString()
    };
}
