using System.Globalization;
using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Rules;
using Financial.Shared.Abstractions.Money;
using Financial.Shared.Abstractions.Observability;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

public sealed class AssetSuggestionService : IAssetSuggestionService
{
    private const string EntityType = "AssetLine";

    private readonly ICashFlowRepository _repository;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<AssetSuggestionService> _logger;

    public AssetSuggestionService(ICashFlowRepository repository, ITelemetryTracer tracer, ILogger<AssetSuggestionService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public AssetSuggestionsDTO GetSuggestions(DateOnly date)
    {
        using var span = StartSpan("GetSuggestions");
        try
        {
            var transactions = AccountTransactionReader.Read(_repository);
            var suggestions = new List<AssetSuggestionDTO>();
            var notSuggested = new List<AssetSuggestionSkippedDTO>();

            foreach (var line in _repository.GetAssetLines())
            {
                if (line.SourceAccount is not { } account)
                {
                    continue;
                }

                if (account.BalanceStartsAfter(date))
                {
                    notSuggested.Add(StartsLater(line, account));
                }
                else
                {
                    suggestions.Add(BalanceOn(date, line, account, transactions));
                }
            }

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetSuggestions");
            return new AssetSuggestionsDTO { Suggestions = suggestions, NotSuggested = notSuggested };
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private static AssetSuggestionDTO BalanceOn(
        DateOnly date, AssetLine line, Account account, IReadOnlyList<IAccountTransaction> transactions) => new()
    {
        AssetLineId = line.Id,
        SuggestedValue = MoneyRounding.ToCents(AccountBalanceRule.Balance(account, line.Currency, date, transactions)),
        SourceDescription = $"{account.Name} balance on {Written(date)}"
    };

    private static AssetSuggestionSkippedDTO StartsLater(AssetLine line, Account account) => new()
    {
        AssetLineId = line.Id,
        Reason = $"{account.Name}'s balance starts on {Written(account.OpeningBalance!.StartDate)}."
    };

    private static string Written(DateOnly date) => date.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("CashFlow", nameof(AssetSuggestionService), operationName, EntityType);
    }
}
