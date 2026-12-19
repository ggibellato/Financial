using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Time;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

public sealed class AccountGroupSummaryService : IAccountGroupSummaryService
{
    private const string EntityType = "AccountGroup";

    private readonly ICashFlowRepository _repository;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<AccountGroupSummaryService> _logger;

    public AccountGroupSummaryService(
        ICashFlowRepository repository, TimeProvider timeProvider, ITelemetryTracer tracer, ILogger<AccountGroupSummaryService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public AccountGroupSummaryDTO GetDefaultGroupSummary(int year, int month)
    {
        using var span = StartSpan("GetDefaultGroupSummary");
        try
        {
            var records = AccountTransactionReader.Read(_repository);
            var expenses = records.OfType<Expense>().ToList();
            var members = DefaultAccountGroup.MembersFor(_repository.GetAccounts(), year, month, records)
                .Select(GroupMemberBuilder(year, month, records, expenses))
                .ToList();
            var incomeTotals = BuildIncomeTotals(year, month);

            var result = new AccountGroupSummaryDTO
            {
                Year = year,
                Month = month,
                Members = members,
                Totals = BuildCurrencyTotals(members),
                CategoryTotalsSum = expenses.Where(e => IsInMonth(e.ReportingDate, year, month)).Sum(e => e.Value),
                IncomeTotals = incomeTotals,
                TotalIncoming = incomeTotals.Sum(income => income.NetValue)
            };

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetDefaultGroupSummary");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public IReadOnlyList<AccountTemplateGroupDTO> GetTemplateGroups(int year, int month)
    {
        using var span = StartSpan("GetTemplateGroups");
        try
        {
            var records = AccountTransactionReader.Read(_repository);
            var toMember = GroupMemberBuilder(year, month, records, records.OfType<Expense>().ToList());

            var result = DefaultAccountGroup.ListedIn(_repository.GetAccounts(), year, month, records)
                .GroupBy(account => account.TemplateName)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => ToTemplateGroupDto(group.Select(toMember).ToList(), group.First()))
                .ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetTemplateGroups");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private Func<Account, AccountGroupMemberDTO> GroupMemberBuilder(
        int year, int month, IReadOnlyCollection<IAccountTransaction> records, IReadOnlyCollection<Expense> expenses)
    {
        var endOfMonth = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
        var listedExpenses = expenses.Where(e => IsInMonth(e.ListingDate, year, month)).ToList();
        var statements = _repository.GetCardStatements().ToList();
        var transfers = _repository.GetTransfers().ToList();
        var today = _timeProvider.GetLocalToday();
        return account =>
        {
            var picture = account.TracksPartPayments ? CardPaymentOrder.For(account, expenses, statements, transfers, today) : null;
            return ToGroupMemberDto(
                account,
                endOfMonth,
                records,
                listedExpenses,
                picture is null ? StatementFor(account, year, month, expenses, statements, transfers) : TrackedStatementFor(picture, year, month),
                picture is null ? NextStatementFor(account, expenses, statements, transfers) : TrackedNextStatementFor(account, picture, expenses),
                PotLinkedOwedFor(account, expenses, statements));
        };
    }

    private static AccountTemplateGroupDTO ToTemplateGroupDto(IReadOnlyList<AccountGroupMemberDTO> members, Account templateAccount)
    {
        var hasStatements = templateAccount.Has(Capability.HasStatements);
        return new()
        {
            TemplateName = members[0].TemplateName,
            Members = members,
            Totals = templateAccount.Has(Capability.HasParticipants) ? [] : members
                .GroupBy(member => member.Currency)
                .Select(group => new AccountTemplateGroupTotalDTO
                {
                    Currency = group.Key,
                    Total = group.Sum(member => member.TotalOwed ?? member.Balance),
                    CashbackTotal = group.Any(member => member.CashbackTotal is not null) ? group.Sum(member => member.CashbackTotal ?? 0m) : null,
                    OpenStatementTotal = hasStatements ? group.Sum(OpenStatementAmount) : null,
                    NextStatementPotLinkedTotal = hasStatements ? group.Sum(member => member.NextStatement?.PotLinkedTotal ?? 0m) : null,
                    PotLinkedOwedTotal = hasStatements ? group.Sum(member => member.PotLinkedOwed ?? 0m) : null
                })
                .ToList()
        };
    }

    private static decimal OpenStatementAmount(AccountGroupMemberDTO member) =>
        member.Statement is { IsPaid: false } statement ? statement.OutstandingTotal : 0m;

    private static AccountGroupMemberDTO ToGroupMemberDto(
        Account account,
        DateOnly endOfMonth,
        IReadOnlyCollection<IAccountTransaction> records,
        IReadOnlyCollection<Expense> listedExpenses,
        AccountGroupStatementDTO? statement,
        AccountNextStatementDTO? nextStatement,
        decimal? potLinkedOwed)
    {
        var balances = AccountBalanceRule.Balances(account, endOfMonth, records);
        var paidFromAccount = account.Has(Capability.SupportsRoundUp) || account.Has(Capability.SupportsCashback)
            ? listedExpenses.Where(e => e.PaymentSourceAccount?.Id == account.Id).ToList()
            : [];
        return new()
        {
            AccountId = account.Id,
            Name = account.Name,
            TemplateName = account.TemplateName,
            Currency = account.Currency.ToString(),
            IsActive = account.IsActive,
            Balance = balances.First(balance => balance.Currency == account.Currency).Balance,
            CurrencyBalances = CurrencyBalanceMapper.ToDtos(balances),
            OtherParticipant = account.OtherParticipant,
            RoundUpTotal = TotalOrNull(account.RoundsUp, paidFromAccount.Select(e => e.RoundUpAmount)),
            CashbackTotal = TotalOrNull(account.EarnsCashback, paidFromAccount.Select(e => e.CashbackAmount)),
            Statement = statement,
            BalanceIsOwed = account.BalanceIsOwed,
            TotalOwed = account.Has(Capability.HasStatements) ? CardChargeFilter.TotalOwed(account, records) : null,
            NextStatement = nextStatement,
            PotLinkedOwed = potLinkedOwed,
            AnnualRatePercent = account.Savings?.CurrentRate(endOfMonth)?.AnnualPercent
        };
    }

    private static decimal? TotalOrNull(bool isOn, IEnumerable<decimal?> amounts)
    {
        var recorded = amounts.OfType<decimal>().ToList();
        return isOn || recorded.Count > 0 ? recorded.Sum() : null;
    }

    private static decimal? PotLinkedOwedFor(Account account, IReadOnlyCollection<Expense> expenses, IReadOnlyCollection<CardStatement> statements) =>
        account.Has(Capability.HasStatements) ? CardChargeFilter.PotLinkedOwed(account, expenses, statements) : null;

    private static AccountNextStatementDTO? NextStatementFor(
        Account account, IReadOnlyCollection<Expense> expenses, IReadOnlyCollection<CardStatement> statements, IReadOnlyCollection<Transfer> transfers) =>
        account.Has(Capability.HasStatements) && CardStatementLedger.NextToPay(account, expenses, statements, transfers) is { } next
            ? ToNextStatementDto(account, expenses, next.Year, next.Month, next.AmountToPay)
            : null;

    private static AccountNextStatementDTO? TrackedNextStatementFor(Account card, CardPaymentPicture picture, IReadOnlyCollection<Expense> expenses) =>
        picture.NextToPay is { } next ? ToNextStatementDto(card, expenses, next.Year, next.Month, next.AmountToPay) : null;

    private static AccountNextStatementDTO ToNextStatementDto(
        Account card, IReadOnlyCollection<Expense> expenses, int year, int month, decimal amountToPay) => new()
    {
        Year = year,
        Month = month,
        OutstandingTotal = amountToPay,
        PotLinkedTotal = CardChargeFilter.PotLinkedOnStatement(card, expenses, year, month)
    };

    private static AccountGroupStatementDTO TrackedStatementFor(CardPaymentPicture picture, int year, int month)
    {
        var statement = picture.Statements.FirstOrDefault(candidate => candidate.Year == year && candidate.Month == month);
        return new()
        {
            OutstandingTotal = statement?.AmountToPay ?? 0m,
            IsPaid = statement?.IsCovered ?? false
        };
    }

    private static AccountGroupStatementDTO? StatementFor(
        Account account,
        int year,
        int month,
        IReadOnlyCollection<Expense> expenses,
        IReadOnlyCollection<CardStatement> statements,
        IReadOnlyCollection<Transfer> transfers) =>
        account.Has(Capability.HasStatements)
            ? new AccountGroupStatementDTO
            {
                OutstandingTotal = CardStatementLedger.MonthOf(account, expenses, statements, transfers, year, month)?.AmountToPay ?? 0m,
                IsPaid = CardChargeFilter.IsStatementPaid(statements, account, year, month)
            }
            : null;

    private static List<CurrencyTotalDTO> BuildCurrencyTotals(IEnumerable<AccountGroupMemberDTO> members) =>
        members
            .GroupBy(member => member.Currency)
            .Select(group => new CurrencyTotalDTO
            {
                Currency = group.Key,
                Balance = group.Where(member => member.Statement is null).Sum(member => member.Balance),
                RoundUpTotal = group.Sum(member => member.RoundUpTotal ?? 0m),
                CashbackTotal = group.Sum(member => member.CashbackTotal ?? 0m),
                CardOutstandingTotal = group.Sum(member => member.Statement?.OutstandingTotal ?? 0m)
            })
            .ToList();

    private List<IncomeSourceTotalDTO> BuildIncomeTotals(int year, int month) =>
        _repository.GetIncomes()
            .Where(income => IsInMonth(income.Date, year, month))
            .GroupBy(income => income.IncomeSource.Id)
            .Select(group => new IncomeSourceTotalDTO
            {
                IncomeSourceId = group.Key,
                Name = group.First().IncomeSource.Name,
                NetValue = group.Sum(income => income.NetValue),
                GrossValue = group.Any(income => income.GrossValue is not null) ? group.Sum(income => income.GrossValue ?? 0m) : null
            })
            .ToList();

    private static bool IsInMonth(DateOnly date, int year, int month) => date.Year == year && date.Month == month;

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("CashFlow", nameof(AccountGroupSummaryService), operationName, EntityType);
    }
}
