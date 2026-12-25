using System.Globalization;
using Financial.CashFlow.Application.DTOs;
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

internal delegate IReadOnlyList<StatementPotWithdrawalDTO> PotWithdrawalsOn(Account card, int year, int month);

internal sealed record CardPaymentFacts(bool HasRecordedPayments, decimal? ZeroPercentOffersOwed)
{
    public static readonly CardPaymentFacts None = new(false, null);
}

internal sealed record CardRecords(IReadOnlyList<Expense> Expenses, IReadOnlyList<CardStatement> Statements, IReadOnlyList<Transfer> Transfers)
{
    public static CardRecords Read(ICashFlowRepository repository) =>
        new(repository.GetExpenses().ToList(), repository.GetCardStatements().ToList(), repository.GetTransfers().ToList());

    public CardRecords WithoutPendingCharges()
    {
        var pendingIds = Expenses.Where(expense => expense.IsPending).Select(expense => expense.Id).ToHashSet();
        return this with
        {
            Expenses = Expenses.Where(expense => !expense.IsPending).Select(expense => expense.WithoutRefundAppliedTo(pendingIds)).ToList()
        };
    }
}

public sealed class AccountQueryService : IAccountQueryService
{
    private const string EntityType = "Account";
    private const string ReservaPage = "reserva";
    private const string ControleMaePage = "controle-mae";

    private enum TransactionKind
    {
        Expense,
        CardCharge,
        CardRefund,
        CardPayment,
        CardPartPayment,
        CardCreditRefund,
        Income,
        TransferIn,
        TransferOut,
        Adjustment,
        PotTransaction,
        SettlementEntry,
        RoundUp,
        Cashback,
        PayIn,
        PayOut
    }

    private readonly ICashFlowRepository _repository;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<AccountQueryService> _logger;

    public AccountQueryService(ICashFlowRepository repository, TimeProvider timeProvider, ITelemetryTracer tracer, ILogger<AccountQueryService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public IReadOnlyList<AccountDTO> GetAccounts()
    {
        using var span = StartSpan("GetAccounts");
        try
        {
            var referencedIds = AccountReferenceReader.ReferencedAccountIds(_repository);
            var cardsWithOffers = CardIdsOfCharges(_repository, IsZeroPercentOffer).ToHashSet();
            var cardsWithPending = CardIdsOfCharges(_repository, IsPending).ToHashSet();
            var today = _timeProvider.GetLocalToday();
            var accounts = _repository.GetAccounts().ToList();
            var cardRecords = new Lazy<CardRecords>(() => CardRecords.Read(_repository));
            var reservaId = ReservaAccount.Find(accounts)?.Id;
            var maeId = MaeAccount.Find(accounts)?.Id;
            var result = accounts
                .OrderBy(account => account.Name, StringComparer.OrdinalIgnoreCase)
                .Select(account => ToAccountDto(
                    account,
                    referencedIds.Contains(account.Id),
                    hasZeroPercentOfferCharges: cardsWithOffers.Contains(account.Id),
                    hasPendingCharges: cardsWithPending.Contains(account.Id),
                    account.TracksPartPayments ? CardPaymentFactsOf(account, cardRecords.Value, today) : CardPaymentFacts.None,
                    accounts,
                    account.Has(Capability.HasStatements) ? _repository.GetCardDueDate(account, today)?.DueDate : null,
                    ReplacedPage(account.Id, reservaId, maeId)))
                .ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetAccounts");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private bool HasPlannedEntries(Account account, IEnumerable<IAccountTransaction> records)
    {
        var today = _timeProvider.GetLocalToday();
        return records.OfType<SettlementTransaction>().Any(entry => entry.Account.Id == account.Id && TransactionDateRule.IsInFuture(entry.Date, today));
    }

    public AccountDetailDTO GetAccount(Guid id, int year, int month)
    {
        using var span = StartSpan("GetAccount");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            var endOfMonth = EndOfMonth(year, month);
            var account = FindAccountOrThrow(id);
            var records = AccountTransactionReader.Read(_repository);
            var hasStatements = account.Has(Capability.HasStatements);
            decimal? totalOwed = hasStatements ? CardChargeFilter.TotalOwed(account, records) : null;
            var currentBalances = account.Has(Capability.HasParticipants)
                ? AccountBalanceRule.CurrentBalances(account, records)
                : [];

            var accounts = _repository.GetAccounts().ToList();
            var cardRecords = CardRecords.Read(_repository);
            var withoutPending = account.TracksPendingCharges ? cardRecords.WithoutPendingCharges() : null;
            var viewedStatement = hasStatements ? ViewedStatementOf(account, year, month, cardRecords) : null;
            var result = new AccountDetailDTO
            {
                Id = account.Id,
                Name = account.Name,
                TemplateName = account.TemplateName,
                Currency = account.Currency.ToString(),
                IsActive = account.IsActive,
                Year = year,
                Month = month,
                Balance = AccountBalanceRule.Balance(account, endOfMonth, records),
                BalanceIsOwed = account.BalanceIsOwed,
                HasStatements = hasStatements,
                TracksPartPayments = account.TracksPartPayments,
                MinimumPaymentPercentage = account.MinimumPayment?.Percentage,
                LowestMinimumPayment = account.MinimumPayment?.LowestAmount,
                TotalOwed = totalOwed,
                StatementAmountExcludingPending = withoutPending is not null && !IsPaidOrSettled(viewedStatement)
                    ? ViewedStatementOf(account, year, month, withoutPending)?.OutstandingTotal ?? 0m
                    : null,
                TotalOwedExcludingPending = withoutPending is not null
                    ? CardChargeFilter.TotalOwed(account, records.Where(record => record is not Expense).Concat(withoutPending.Expenses))
                    : null,
                ViewedStatement = viewedStatement,
                FirstOpenStatementMonth = hasStatements ? CardDueDate.FirstOpenStatementMonth(account, cardRecords.Statements) : null,
                PotLinkedOwed = hasStatements ? CardChargeFilter.PotLinkedOwed(account, cardRecords.Expenses, cardRecords.Statements) : null,
                AllowedActions = AccountActions.AllowedFor(account, isInCredit: CardChargeFilter.CreditOf(totalOwed ?? 0m) > 0).Select(action => action.ToString()).ToList(),
                DisabledActions = AccountActions.DisabledFor(account, currentBalances).ToDictionary(disabled => disabled.Key.ToString(), disabled => disabled.Value),
                CurrentBalances = CurrencyBalanceMapper.ToDtos(currentBalances),
                HasPlannedEntries = account.Has(Capability.HasParticipants) && HasPlannedEntries(account, records),
                OtherParticipant = account.OtherParticipant,
                Savings = SavingsTermsMapper.ToSummary(account.Savings, _timeProvider.GetLocalToday()),
                RoundUpDestination = account.RoundsUp ? MoneyDestinationMapper.ToDto(account.RoundUpDestination, accounts) : null,
                CashbackDestination = account.EarnsCashback ? MoneyDestinationMapper.ToDto(account.CashbackDestination, accounts) : null
            };

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetAccount");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public IReadOnlyList<AccountTransactionDTO> GetTransactions(Guid id, int year, int month)
    {
        using var span = StartSpan("GetAccountTransactions");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            var account = FindAccountOrThrow(id);
            var result = RowsOf(account, MonthRecordsOf(year, month)).OrderByDescending(row => row.Date).ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetAccountTransactions");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public AccountTransactionPageDTO SearchTransactions(Guid id, AccountTransactionSearchDTO search)
    {
        ArgumentNullException.ThrowIfNull(search);

        using var span = StartSpan("SearchAccountTransactions");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            var account = FindAccountOrThrow(id);
            var result = AccountTransactionPager.PageOf(RowsOf(account, AllRecords()).ToList(), search);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "SearchAccountTransactions");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public IReadOnlyList<MonthTransactionDTO> GetMonthTransactions(int year, int month)
    {
        using var span = StartSpan("GetMonthTransactions");
        try
        {
            var records = WithoutBankCopyOfCardCharges(MonthRecordsOf(year, month));

            var result = _repository.GetAccounts()
                .OrderBy(account => account.Name, StringComparer.OrdinalIgnoreCase)
                .SelectMany(account => RowsOf(account, records).Where(row => !IsRoutedRow(row)).Select(row => ToMonthRow(account, row)))
                .Concat(BanklessRowsOf(records))
                .OrderByDescending(row => row.Transaction.Date)
                .ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetMonthTransactions");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public IReadOnlyList<AccountStatementDTO> GetStatements(Guid id)
    {
        using var span = StartSpan("GetAccountStatements");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, id.ToString());
        try
        {
            var card = FindAccountOrThrow(id);
            CardAccountRule.EnsureIsCard(card);
            var records = CardRecords.Read(_repository);
            var potWithdrawalsOn = PotWithdrawalsReader(records.Expenses);

            var result = StatementRowsOf(card, records, _timeProvider.GetLocalToday())
                .Reverse()
                .Select(row => ToStatementDto(card, row.Ledger, row.Figures, records, potWithdrawalsOn))
                .ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetAccountStatements");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public IReadOnlyList<PayableStatementDTO> GetPayableStatements()
    {
        using var span = StartSpan("GetPayableStatements");
        try
        {
            var expenses = _repository.GetExpenses().ToList();
            var statements = _repository.GetCardStatements().ToList();
            var transfers = _repository.GetTransfers().ToList();
            var today = _timeProvider.GetLocalToday();
            var potWithdrawalsOn = PotWithdrawalsReader(expenses);

            var result = _repository.GetCreditCardAccounts()
                .Where(card => !card.TracksPartPayments)
                .SelectMany(card => CardStatementLedger.For(card, expenses, statements, transfers, today.Year, today.Month))
                .Where(row => row is { IsUnpaid: true, Statement: not null })
                .Select(row => ToPayableDto(row.Statement!, row.AmountToPay, potWithdrawalsOn))
                .OrderBy(statement => statement.CreditCardName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(statement => statement.Year)
                .ThenBy(statement => statement.Month)
                .ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetPayableStatements");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private static PayableStatementDTO ToPayableDto(CardStatement statement, decimal total, PotWithdrawalsOn potWithdrawalsOn) => new()
    {
        Id = statement.Id,
        CreditCardId = statement.CreditCard.Id,
        CreditCardName = statement.CreditCard.Name,
        Year = statement.Year,
        Month = statement.Month,
        Total = total,
        Currency = statement.CreditCard.Currency.ToString(),
        PotWithdrawals = potWithdrawalsOn(statement.CreditCard, statement.Year, statement.Month)
    };

    private static bool IsPaidOrSettled(AccountStatementDTO? statement) =>
        statement is { SettledOn: not null }
            or { Status: nameof(CardStatementStatus.Paid) or nameof(CardStatementStatus.PaidLate) };

    private AccountStatementDTO? ViewedStatementOf(Account card, int year, int month, CardRecords records)
    {
        var figures = TrackedFiguresOf(card, records, _timeProvider.GetLocalToday())
            .FirstOrDefault(statement => statement.Year == year && statement.Month == month);
        var row = CardStatementLedger.MonthOf(card, records.Expenses, records.Statements, records.Transfers, year, month)
            ?? (figures is null ? null : CardStatementLedger.EmptyMonth(card, records.Statements, records.Transfers, year, month));
        return row is null ? null : ToStatementDto(card, row, figures, records, PotWithdrawalsReader(records.Expenses));
    }

    internal static IEnumerable<CardStatementLedgerMonth> ListedStatementMonths(Account card, ICashFlowRepository repository, DateOnly today) =>
        StatementRowsOf(card, CardRecords.Read(repository), today).Select(row => row.Ledger);

    private static IEnumerable<(CardStatementLedgerMonth Ledger, CardStatementFigures? Figures)> StatementRowsOf(
        Account card, CardRecords records, DateOnly today)
    {
        var figures = TrackedFiguresOf(card, records, today);
        var through = figures.Count > 0 ? new DateOnly(figures[^1].Year, figures[^1].Month, 1) : today;
        var ledgerByMonth = CardStatementLedger.For(card, records.Expenses, records.Statements, records.Transfers, through.Year, through.Month)
            .ToDictionary(row => (row.Year, row.Month));
        var figuresByMonth = figures.ToDictionary(statement => (statement.Year, statement.Month));
        return ledgerByMonth.Keys.Union(figuresByMonth.Keys)
            .Order()
            .Select(month => (
                ledgerByMonth.GetValueOrDefault(month) ?? CardStatementLedger.EmptyMonth(card, records.Statements, records.Transfers, month.Year, month.Month),
                figuresByMonth.GetValueOrDefault(month)));
    }

    private static IReadOnlyList<CardStatementFigures> TrackedFiguresOf(Account card, CardRecords records, DateOnly today) =>
        card.TracksPartPayments
            ? CardPaymentOrder.For(card, records.Expenses, records.Statements, records.Transfers, today).Statements
            : [];

    private static AccountStatementDTO ToStatementDto(
        Account card, CardStatementLedgerMonth row, CardStatementFigures? figures, CardRecords records, PotWithdrawalsOn potWithdrawalsOn)
    {
        var tracked = figures is { ClosedBeforeTracking: false } ? figures : null;
        var usesLedgerCredit = !card.TracksPartPayments || figures is { ClosedBeforeTracking: true };
        var payment = row.Statement is { } statement ? PaymentOf(statement, records.Expenses, records.Transfers) : null;
        var dueDate = CardDueDate.ResolveFor(card, row.Year, row.Month, row.Statement);
        var (dueDateEarliest, dueDateLatest) = CardDueDate.DueDateWindow(card, row.Year, row.Month);
        return new AccountStatementDTO
        {
            Id = row.Statement?.Id,
            Year = row.Year,
            Month = row.Month,
            Total = row.Total,
            CreditIn = usesLedgerCredit ? row.CreditIn : 0m,
            OutstandingTotal = tracked?.AmountToPay ?? row.AmountToPay,
            CreditCarried = usesLedgerCredit ? row.CreditCarried : 0m,
            Status = tracked?.Status.ToString() ?? row.Status.ToString(),
            IsPaid = row.Status == CardStatementLedgerStatus.Paid,
            SettledOn = row.Statement?.SettledOn,
            DueDate = dueDate?.Date,
            DueDateSource = dueDate?.Source.ToString(),
            DueDateEarliest = dueDateEarliest,
            DueDateLatest = dueDateLatest,
            PaidOn = payment?.Date,
            PaidAmount = row.PaidAmount,
            PaidFromAccountName = payment?.Account.Name,
            PotWithdrawals = potWithdrawalsOn(card, row.Year, row.Month),
            PotLinkedTotal = tracked?.AwaitsPayment ?? row.IsUnpaid
                ? CardChargeFilter.PotLinkedOnStatement(card, records.Expenses, row.Year, row.Month)
                : null,
            ClosingDate = figures?.ClosingDate,
            StatementBalance = figures?.StatementBalance,
            StandardBalance = figures?.StandardBalance,
            MinimumPayment = figures?.MinimumPayment,
            MinimumPaymentSource = figures?.MinimumPaymentSource?.ToString(),
            RequiredAmount = figures?.RequiredAmount,
            AmountPaid = figures is { ClosedBeforeTracking: true } ? row.PaidAmount : figures?.AmountPaid,
            RemainingRequired = figures?.RemainingRequired,
            ClosedBeforeTracking = figures?.ClosedBeforeTracking ?? false
        };
    }

    private PotWithdrawalsOn PotWithdrawalsReader(IReadOnlyList<Expense> expenses)
    {
        var linkedExpenses = expenses.Where(expense => expense.OperationId is not null).ToList();
        var linkedTransactions = _repository.GetPotTransactions().Where(transaction => transaction.OperationId is not null).ToList();
        var accounts = _repository.GetAccounts().ToList();
        return (card, year, month) => PotOperation.ReadOnStatement(card, year, month, linkedTransactions, linkedExpenses, accounts)
            .Select(operation => new StatementPotWithdrawalDTO
            {
                OperationId = operation.OperationId,
                PotsAccountName = operation.PotsAccount.Name,
                PotName = operation.Pot!.Name,
                Amount = operation.Amount
            })
            .ToList();
    }

    private static (DateOnly Date, Account Account)? PaymentOf(CardStatement statement, IReadOnlyList<Expense> expenses, IReadOnlyList<Transfer> transfers)
    {
        if (!statement.IsPaid)
            return null;

        if (statement.IsPaidByTransfer)
            return transfers.FirstOrDefault(transfer => transfer.Id == statement.PaymentTransferId) is { } transfer
                ? (transfer.Date, transfer.SourceAccount)
                : null;

        return CardChargeFilter.SettledChargesFor(expenses, statement.CreditCard, statement.Year, statement.Month)
            .MaxBy(charge => charge.Date) is { PaymentSourceAccount: { } bank } latest
            ? (latest.Date, bank)
            : null;
    }

    private sealed record PeriodRecords(
        IReadOnlyList<IAccountTransaction> Records,
        Func<Account, IEnumerable<Expense>> ChargesOn,
        IEnumerable<Expense> AllExpenses,
        IReadOnlyList<CardStatement> Statements);

    private PeriodRecords AllRecords()
    {
        var expenses = _repository.GetExpenses();
        return new PeriodRecords(
            AccountTransactionReader.Read(_repository),
            card => CardChargeFilter.ChargesFor(expenses, card),
            expenses,
            _repository.GetCardStatements().ToList());
    }

    private PeriodRecords MonthRecordsOf(int year, int month)
    {
        var startOfMonth = new DateOnly(year, month, 1);
        var endOfMonth = EndOfMonth(year, month);
        var records = AccountTransactionReader.Read(_repository)
            .Where(record => record.Date >= startOfMonth && record.Date <= endOfMonth)
            .ToList();
        var expenses = _repository.GetExpenses();
        return new PeriodRecords(
            records, card => CardChargeFilter.ChargesFor(expenses, card, year, month), expenses, _repository.GetCardStatements().ToList());
    }

    private static PeriodRecords WithoutBankCopyOfCardCharges(PeriodRecords period) =>
        period with { Records = period.Records.Where(record => record is not Expense { CreditCard: not null }).ToList() };

    private IEnumerable<AccountTransactionDTO> RowsOf(Account account, PeriodRecords period) =>
        period.Records
            .SelectMany(record => ToRows(record, account, period.Statements))
            .Concat(account.Has(Capability.HasStatements) ? CardChargeRows(account, period) : []);

    private IEnumerable<MonthTransactionDTO> BanklessRowsOf(PeriodRecords records) =>
        records.Records.OfType<Income>()
            .Where(income => income.Account is null)
            .Select(income => ToMonthRow(account: null, ToRow(income, account: null)));

    private static MonthTransactionDTO ToMonthRow(Account? account, AccountTransactionDTO row) => new()
    {
        AccountId = account?.Id,
        AccountName = account?.Name,
        AccountCurrency = account?.Currency.ToString(),
        AccountIsActive = account?.IsActive ?? true,
        Transaction = row
    };

    private IEnumerable<AccountTransactionDTO> CardChargeRows(Account card, PeriodRecords period)
    {
        var charges = period.ChargesOn(card).ToList();
        var refunds = charges.Any(charge => charge.IsRefundOnTrackedCard) ? RefundFiguresOf(card, period) : [];
        return charges.Select(charge => ToRow(
            charge,
            card,
            CardRowKind(charge),
            charge.ChargeDate ?? charge.Date,
            charge.PaymentSourceAccount?.Name,
            roundUp: null,
            canEdit: card.IsActive,
            period.Statements,
            refunds.GetValueOrDefault(charge.Id)));
    }

    private Dictionary<Guid, CardRefundFigures> RefundFiguresOf(Account card, PeriodRecords period) =>
        CardPaymentOrder.For(card, period.AllExpenses, period.Statements, _repository.GetTransfers(), _timeProvider.GetLocalToday())
            .Refunds
            .ToDictionary(figures => figures.Refund.Id);

    private static TransactionKind CardRowKind(Expense charge) =>
        charge.Value < 0 ? TransactionKind.CardRefund : TransactionKind.CardCharge;

    private IEnumerable<AccountTransactionDTO> ToRows(IAccountTransaction record, Account account, IReadOnlyList<CardStatement> statements) =>
        record switch
        {
            Expense expense when expense.PaymentSourceAccount?.Id == account.Id => [ToRow(expense, account, statements)],
            Expense expense => RoutedRows(expense, account),
            Income income when income.Account?.Id == account.Id => [ToRow(income, account)],
            Transfer transfer => ToRows(transfer, account, statements),
            BalanceAdjustment adjustment when adjustment.Account.Id == account.Id => [ToRow(adjustment, account)],
            ExternalPayment payment when payment.Account.Id == account.Id => [ToRow(payment, account)],
            PotTransaction transaction when account.OwnsPot(transaction.Pot.Id) => [ToRow(transaction, account)],
            SettlementTransaction entry when entry.Account.Id == account.Id => [ToRow(entry, account)],
            _ => []
        };

    private AccountTransactionDTO ToRow(Expense expense, Account account, IReadOnlyList<CardStatement> statements)
    {
        var kind = expense.CreditCard is null ? TransactionKind.Expense : CardRowKind(expense);
        return ToRow(
            expense,
            account,
            kind,
            expense.Date,
            expense.CreditCard?.Name,
            expense.RoundUpAmount is { } roundUp ? -roundUp : null,
            account.IsActive && kind == TransactionKind.Expense,
            statements);
    }

    private AccountTransactionDTO ToRow(
        Expense expense, Account account, TransactionKind kind, DateOnly date, string? counterpart, decimal? roundUp, bool canEdit, IReadOnlyList<CardStatement> statements,
        CardRefundFigures? refund = null) =>
        new()
        {
            Id = expense.Id,
            Kind = kind.ToString(),
            Date = date,
            Description = expense.Description,
            CategoryName = expense.Category.Name,
            CategoryPath = expense.Category.Path,
            Counterpart = counterpart,
            Amount = -expense.Value,
            Currency = account.Currency.ToString(),
            RoundUp = roundUp,
            Cashback = expense.CashbackAmount,
            CanEdit = canEdit && expense.OperationId is null,
            Operation = OperationLink(expense.OperationId),
            Expense = ExpenseService.ToDto(expense, statements),
            Refund = refund is null ? null : new() { Status = refund.Status.ToString(), NotApplied = refund.NotApplied }
        };

    private AccountTransactionOperationDTO? OperationLink(Guid? operationId) =>
        operationId is { } id
        && PotOperation.Read(id, _repository.GetPotTransactions(), _repository.GetExpenses(), _repository.GetAccounts()) is { } operation
            ? new AccountTransactionOperationDTO
            {
                OperationId = operation.OperationId,
                Kind = operation.Kind.ToString(),
                PotsAccountId = operation.PotsAccount.Id,
                Year = operation.Date.Year,
                Month = operation.Date.Month,
                IncomeId = operation.IncomeId
            }
            : null;

    private AccountTransactionDTO ToRow(PotTransaction transaction, Account account) => new()
    {
        Id = transaction.Id,
        Kind = TransactionKind.PotTransaction.ToString(),
        Date = transaction.Date,
        Description = transaction.Description,
        Counterpart = transaction.Pot.Name,
        Amount = transaction.Amount,
        Currency = account.Currency.ToString(),
        CanEdit = account.IsActive && transaction.OperationId is null && transaction.Income is null,
        Operation = OperationLink(transaction.OperationId),
        Movement = ReserveService.ToDto(transaction, _repository.GetPotTransactions())
    };

    private static bool IsRoutedRow(AccountTransactionDTO row) =>
        row.Kind is nameof(TransactionKind.RoundUp) or nameof(TransactionKind.Cashback);

    private static IEnumerable<AccountTransactionDTO> RoutedRows(Expense expense, Account account)
    {
        if (expense.Date < (account.OpeningBalance?.StartDate ?? DateOnly.MinValue))
            yield break;

        if (expense.RoundUpRoutedTo(account) is > 0m and var roundUp)
            yield return RoutedRow(expense, account, TransactionKind.RoundUp, roundUp);

        if (expense.CashbackRoutedTo(account) is > 0m and var cashback)
            yield return RoutedRow(expense, account, TransactionKind.Cashback, cashback);
    }

    private static AccountTransactionDTO RoutedRow(Expense expense, Account account, TransactionKind kind, decimal amount) => new()
    {
        Id = expense.Id,
        Kind = kind.ToString(),
        Date = expense.Date,
        Description = expense.Description,
        Counterpart = expense.PaymentSourceAccount!.Name,
        Amount = amount,
        Currency = account.Currency.ToString(),
        CanEdit = false
    };

    private AccountTransactionDTO ToRow(Income income, Account? account) => new()
    {
        Id = income.Id,
        Kind = TransactionKind.Income.ToString(),
        Date = income.Date,
        Description = income.Description,
        Counterpart = income.IncomeSource.Name,
        Amount = income.NetValue,
        IsInterest = income.IsInterest,
        Currency = account?.Currency.ToString(),
        CanEdit = account?.IsActive ?? true,
        Income = IncomeService.ToDto(income, IncomeService.DepositExpensesOf(income.Id, _repository))
    };

    private static IEnumerable<AccountTransactionDTO> ToRows(Transfer transfer, Account account, IReadOnlyList<CardStatement> statements)
    {
        var paidStatement = statements.FirstOrDefault(statement => statement.PaymentTransferId == transfer.Id);

        if (transfer.SourceAccount.Id == account.Id)
            yield return ToRow(transfer, account, TransferRowKind(transfer, TransactionKind.TransferOut, paidStatement), transfer.DestinationAccount, -transfer.Amount, paidStatement);

        if (transfer.DestinationAccount.Id == account.Id)
            yield return ToRow(transfer, account, TransferRowKind(transfer, TransactionKind.TransferIn, paidStatement), transfer.SourceAccount, transfer.AmountReceived(), paidStatement);
    }

    private static TransactionKind TransferRowKind(Transfer transfer, TransactionKind ordinaryKind, CardStatement? paidStatement)
    {
        if (transfer.IsCreditRefund)
            return TransactionKind.CardCreditRefund;

        if (!transfer.IsStatementPayment)
            return ordinaryKind;

        return paidStatement is null && transfer.DestinationAccount.TracksPartPayments ? TransactionKind.CardPartPayment : TransactionKind.CardPayment;
    }

    private static AccountTransactionDTO ToRow(
        Transfer transfer, Account account, TransactionKind kind, Account counterpart, decimal amount, CardStatement? paidStatement) => new()
    {
        Id = transfer.Id,
        Kind = kind.ToString(),
        Date = transfer.Date,
        Description = paidStatement is null ? TransferDescription(transfer, kind) : PaymentDescription(paidStatement),
        Counterpart = counterpart.Name,
        Amount = amount,
        Currency = account.Currency.ToString(),
        CanEdit = account.IsActive && kind is not (TransactionKind.CardPayment or TransactionKind.CardCreditRefund),
        Statement = paidStatement is null ? null : ToStatementLink(paidStatement),
        Transfer = AccountTransferService.ToDto(transfer)
    };

    private static string? TransferDescription(Transfer transfer, TransactionKind kind) => kind switch
    {
        TransactionKind.CardCreditRefund => transfer.Note ?? $"{transfer.SourceAccount.Name} credit refund",
        TransactionKind.CardPartPayment => $"{transfer.DestinationAccount.Name} payment",
        _ => transfer.Note
    };

    private static string PaymentDescription(CardStatement statement) =>
        $"{statement.CreditCard.Name} payment – {new DateOnly(statement.Year, statement.Month, 1).ToString("MMM yyyy", CultureInfo.InvariantCulture)} statement";

    private static AccountTransactionStatementDTO ToStatementLink(CardStatement statement) => new()
    {
        AccountId = statement.CreditCard.Id,
        Year = statement.Year,
        Month = statement.Month
    };

    private static AccountTransactionDTO ToRow(BalanceAdjustment adjustment, Account account) => new()
    {
        Id = adjustment.Id,
        Kind = TransactionKind.Adjustment.ToString(),
        Date = adjustment.Date,
        Description = adjustment.Note,
        Amount = adjustment.Delta,
        Currency = account.Currency.ToString(),
        CanEdit = account.IsActive,
        Adjustment = BalanceAdjustmentService.ToDto(adjustment)
    };

    private static AccountTransactionDTO ToRow(ExternalPayment payment, Account account) => new()
    {
        Id = payment.Id,
        Kind = (payment.Direction == PaymentDirection.In ? TransactionKind.PayIn : TransactionKind.PayOut).ToString(),
        Date = payment.Date,
        Description = payment.Description,
        Amount = payment.ContributionTo(account),
        Currency = account.Currency.ToString(),
        CanEdit = account.IsActive,
        ExternalPayment = ExternalPaymentService.ToDto(payment)
    };

    private static AccountTransactionDTO ToRow(SettlementTransaction entry, Account account) => new()
    {
        Id = entry.Id,
        Kind = TransactionKind.SettlementEntry.ToString(),
        Date = entry.Date,
        Description = entry.Description,
        Amount = entry.ContributionTo(account, entry.Currency),
        Currency = entry.Currency.ToString(),
        CanEdit = account.IsActive,
        Settlement = SettlementService.ToDto(entry, null)
    };

    private static string? ReplacedPage(Guid accountId, Guid? reservaId, Guid? maeId)
    {
        if (accountId == reservaId)
            return ReservaPage;

        return accountId == maeId ? ControleMaePage : null;
    }

    internal static AccountDTO ToAccountDto(
        Account account,
        bool hasRecords,
        bool hasZeroPercentOfferCharges,
        bool hasPendingCharges,
        CardPaymentFacts cardPayments,
        IEnumerable<Account> accounts,
        DateOnly? dueDate = null,
        string? replacesPage = null) => new()
    {
        Id = account.Id,
        Name = account.Name,
        TemplateName = account.TemplateName,
        Currency = account.Currency.ToString(),
        Currencies = account.Currencies.Select(currency => currency.ToString()).ToList(),
        OtherParticipant = account.OtherParticipant,
        IsActive = account.IsActive,
        HasRecords = hasRecords,
        OpeningBalance = account.OpeningBalance?.Amount,
        BalanceStartDate = account.OpeningBalance?.StartDate,
        RoundUpEnabled = account.RoundUp?.Enabled,
        CashbackEnabled = account.Cashback?.Enabled,
        CashbackRatePercent = account.Cashback?.RatePercent,
        RoundUpDestination = MoneyDestinationMapper.ToDto(account.RoundUpDestination, accounts),
        CashbackDestination = MoneyDestinationMapper.ToDto(account.CashbackDestination, accounts),
        CategoryId = account.Category?.Id,
        Savings = SavingsTermsMapper.ToDto(account.Savings),
        StatementClosingDay = account.StatementSchedule?.ClosingDay,
        PaymentDueDays = account.StatementSchedule?.DueDays,
        TracksZeroPercentOffers = account.TracksZeroPercentOffers,
        ZeroPercentOfferMinimumPurchase = account.ZeroPercentOffers?.MinimumPurchase,
        ZeroPercentOfferMonths = account.ZeroPercentOffers?.LengthMonths,
        HasZeroPercentOfferCharges = hasZeroPercentOfferCharges,
        MinimumPaymentPercentage = account.MinimumPayment?.Percentage,
        LowestMinimumPayment = account.MinimumPayment?.LowestAmount,
        TracksPendingCharges = account.TracksPendingCharges,
        HasPendingCharges = hasPendingCharges,
        HasRecordedCardPayments = cardPayments.HasRecordedPayments,
        ZeroPercentOffersOwed = cardPayments.ZeroPercentOffersOwed,
        DueDate = dueDate,
        ReplacesPage = replacesPage,
        Capabilities = CapabilityNames(account.Has)
    };

    internal static CardPaymentFacts CardPaymentFactsOf(Account account, CardRecords records, DateOnly today)
    {
        if (!account.TracksPartPayments)
        {
            return CardPaymentFacts.None;
        }

        var picture = CardPaymentOrder.For(account, records.Expenses, records.Statements, records.Transfers, today);
        return new(picture.Payments.Count > 0, picture.OffersOwedOn(today));
    }

    internal static bool HasZeroPercentOfferCharges(ICashFlowRepository repository, Guid cardId) =>
        CardIdsOfCharges(repository, IsZeroPercentOffer).Contains(cardId);

    internal static bool HasPendingCharges(ICashFlowRepository repository, Guid cardId) =>
        CardIdsOfCharges(repository, IsPending).Contains(cardId);

    private static bool IsZeroPercentOffer(Expense expense) => expense.HasZeroPercentOffer;

    private static bool IsPending(Expense expense) => expense.IsPending;

    private static IEnumerable<Guid> CardIdsOfCharges(ICashFlowRepository repository, Func<Expense, bool> matches) =>
        repository.GetExpenses()
            .Where(matches)
            .Select(expense => expense.CreditCard?.Id)
            .OfType<Guid>();

    internal static IReadOnlyList<string> CapabilityNames(Func<Capability, bool> has) =>
        Enum.GetValues<Capability>().Where(has).Select(capability => capability.ToString()).ToList();

    private static DateOnly EndOfMonth(int year, int month) => new(year, month, DateTime.DaysInMonth(year, month));

    private Account FindAccountOrThrow(Guid id) =>
        _repository.GetAccounts().FirstOrThrow(account => account.Id == id, EntityType, id);

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("CashFlow", nameof(AccountQueryService), operationName, EntityType);
    }
}
