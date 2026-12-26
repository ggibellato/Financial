using System.Globalization;
using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Validation;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Enums;
using Financial.CashFlow.Domain.Rules;
using Financial.Shared.Abstractions.Observability;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

public sealed class InvestmentSnapshotService : IInvestmentSnapshotService
{
    private const string EntityType = "InvestmentSnapshot";

    private readonly ICashFlowRepository _repository;
    private readonly TimeProvider _timeProvider;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<InvestmentSnapshotService> _logger;

    public InvestmentSnapshotService(ICashFlowRepository repository, TimeProvider timeProvider, ITelemetryTracer tracer, ILogger<InvestmentSnapshotService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public IReadOnlyList<InvestmentSnapshotDTO> GetSnapshotsForMonth(int year, int month)
    {
        using var span = StartSpan("GetSnapshotsForMonth");
        try
        {
            var monthSnapshots = _repository.GetInvestmentSnapshots().Where(s => s.Year == year && s.Month == month).ToList();
            var result = AccountsInScope(year)
                .Select(account => ToDto(account, year, month, monthSnapshots.FirstOrDefault(s => s.Account.Id == account.Id)?.Value ?? 0m))
                .ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetSnapshotsForMonth");
            return result;
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public async Task<InvestmentSnapshotDTO> SaveSnapshotValueAsync(int year, int month, Guid accountId, InvestmentSnapshotValueUpdateDTO request)
    {
        using var span = StartSpan("SaveSnapshotValue");
        try
        {
            ArgumentNullException.ThrowIfNull(request);

            var account = _repository.GetInvestmentAccounts().FirstOrThrow(a => a.Id == accountId, "Investment account", accountId);
            if (FindSnapshot(accountId, year, month) is null && AccountsInScope(year).All(a => a.Id != accountId))
            {
                throw new ArgumentException($"{account.Name} is not tracked in {year}.");
            }

            await _repository.ApplyAndSaveAsync(() =>
            {
                var snapshot = FindSnapshot(accountId, year, month);
                if (snapshot is null)
                {
                    snapshot = InvestmentSnapshot.Create(account, year, month, request.Value);
                    _repository.AddInvestmentSnapshot(snapshot);
                }
                else
                {
                    snapshot.Update(request.Value);
                }

                span.SetAttribute(TelemetryAttributeKeys.EntityId, snapshot.Id.ToString());
                return true;
            }).ConfigureAwait(false);

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "SaveSnapshotValue");
            return ToDto(account, year, month, request.Value);
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    public InvestmentSnapshotSuggestionsDTO GetSuggestionsForMonth(int year, int month)
    {
        using var span = StartSpan("GetSuggestionsForMonth");
        try
        {
            var snapshotsByAccountId = GetSnapshotsForMonth(year, month).ToDictionary(s => s.AccountId);

            var accounts = _repository.GetInvestmentAccounts()
                .Where(a => snapshotsByAccountId.ContainsKey(a.Id))
                .ToList();

            var monthLabel = new DateOnly(year, month, 1).ToString("MMM yyyy", CultureInfo.InvariantCulture);
            var potsAsOfDate = PotAsOfDateResolver.LastDayOfPriorMonth(year, month);
            var potsAsOfLabel = potsAsOfDate.ToString("MMM yyyy", CultureInfo.InvariantCulture);

            IReadOnlyList<IAccountTransaction>? accountTransactions = null;
            var suggestions = new List<InvestmentSnapshotSuggestionDTO>();
            var notUpdated = new List<InvestmentSnapshotSuggestionSkippedDTO>();

            foreach (var account in accounts)
            {
                var snapshot = snapshotsByAccountId[account.Id];

                switch (account.Source)
                {
                    case InvestmentAccountSource.CreditCard:
                        var matchingExpenses = CardChargeFilter.ChargesFor(_repository.GetExpenses(), account.CreditCard!, year, month)
                            .ToList();

                        if (matchingExpenses.Count == 0)
                        {
                            notUpdated.Add(new InvestmentSnapshotSuggestionSkippedDTO
                            {
                                AccountId = account.Id,
                                AccountName = account.Name,
                                Reason = "No statement for this month yet"
                            });
                            break;
                        }

                        suggestions.Add(new InvestmentSnapshotSuggestionDTO
                        {
                            AccountId = account.Id,
                            AccountName = account.Name,
                            CurrentValue = snapshot.Value,
                            SuggestedValue = matchingExpenses.Sum(e => e.Value),
                            SourceDescription = $"{account.CreditCard!.Name} — {monthLabel} statement"
                        });
                        break;

                    case InvestmentAccountSource.PotsAccountTotal:
                        var potsAccount = account.PotsAccount!;
                        suggestions.Add(new InvestmentSnapshotSuggestionDTO
                        {
                            AccountId = account.Id,
                            AccountName = account.Name,
                            CurrentValue = snapshot.Value,
                            SuggestedValue = AccountBalanceRule.Balance(potsAccount, potsAsOfDate, _repository.GetPotTransactions()),
                            SourceDescription = $"{potsAccount.Name} total — as of {potsAsOfLabel}"
                        });
                        break;

                    case InvestmentAccountSource.SavingsAccountBalance:
                        var savingsAccount = account.SavingsAccount!;
                        suggestions.Add(new InvestmentSnapshotSuggestionDTO
                        {
                            AccountId = account.Id,
                            AccountName = account.Name,
                            CurrentValue = snapshot.Value,
                            SuggestedValue = AccountBalanceRule.Balance(savingsAccount, potsAsOfDate, accountTransactions ??= AccountTransactionReader.Read(_repository)),
                            SourceDescription = $"{savingsAccount.Name} balance — as of {potsAsOfLabel}"
                        });
                        break;

                    case InvestmentAccountSource.None:
                    default:
                        break;
                }
            }

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetSuggestionsForMonth");
            return new InvestmentSnapshotSuggestionsDTO { Suggestions = suggestions, NotUpdated = notUpdated };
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
        return _tracer.StartServiceSpan("CashFlow", nameof(InvestmentSnapshotService), operationName, EntityType);
    }

    private IReadOnlyList<InvestmentAccount> AccountsInScope(int year) =>
        YearScopedInvestmentAccountResolver.ResolveForYear(
            _repository.GetInvestmentAccounts().ToList(),
            _repository.GetInvestmentSnapshots().ToList(),
            year,
            _timeProvider.GetLocalNow().Year);

    private InvestmentSnapshot? FindSnapshot(Guid accountId, int year, int month) =>
        _repository.GetInvestmentSnapshots().FirstOrDefault(s => s.Account.Id == accountId && s.Year == year && s.Month == month);

    private static InvestmentSnapshotDTO ToDto(InvestmentAccount account, int year, int month, decimal value) => new()
    {
        AccountId = account.Id,
        AccountName = account.Name,
        IsLiability = account.IsLiability,
        Year = year,
        Month = month,
        Value = value
    };
}
