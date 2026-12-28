using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Models;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.Rules;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Money;
using Financial.Shared.Abstractions.Observability;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

public sealed class AssetSuggestionService : IAssetSuggestionService
{
    private const string EntityType = "AssetLine";

    private readonly ICashFlowRepository _repository;
    private readonly IBrokerHoldingsReader _brokerHoldingsReader;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<AssetSuggestionService> _logger;

    public AssetSuggestionService(
        ICashFlowRepository repository, IBrokerHoldingsReader brokerHoldingsReader, ITelemetryTracer tracer, ILogger<AssetSuggestionService> logger)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _brokerHoldingsReader = brokerHoldingsReader ?? throw new ArgumentNullException(nameof(brokerHoldingsReader));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public AssetSuggestionsDTO GetSuggestions(DateOnly date)
    {
        using var span = StartSpan("GetSuggestions");
        try
        {
            var lines = _repository.GetAssetLines().ToList();
            var transactions = AccountTransactionReader.Read(_repository);
            var brokers = lines.Exists(line => line.SourceBroker is not null) ? _brokerHoldingsReader.GetBrokers() : [];
            var outcomes = lines.Select(line => OutcomeOn(date, line, transactions, brokers)).OfType<Outcome>().ToList();

            span.MarkSuccess();
            _logger.LogInformation("{Operation} completed", "GetSuggestions");
            return new AssetSuggestionsDTO
            {
                Suggestions = outcomes.Where(outcome => outcome.Value is not null).Select(ToSuggestion).ToList(),
                NotSuggested = outcomes.Where(outcome => outcome.Value is null).Select(ToSkipped).ToList()
            };
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private Outcome? OutcomeOn(
        DateOnly date, AssetLine line, IReadOnlyList<IAccountTransaction> transactions, IReadOnlyList<InvestmentBroker> brokers) => line switch
    {
        { SourceAccount: { } account } => BalanceOn(date, line, account, transactions),
        { SourceBroker: { } broker } => HoldingsOn(date, line, broker, brokers),
        _ => null
    };

    private static Outcome BalanceOn(DateOnly date, AssetLine line, Account account, IReadOnlyList<IAccountTransaction> transactions) =>
        account.BalanceStartsAfter(date)
            ? new Outcome(line, null, AssetSuggestionText.BalanceStartsLater(account))
            : new Outcome(line, AccountBalanceRule.Balance(account, line.Currency, date, transactions), AssetSuggestionText.Balance(account, date));

    private Outcome HoldingsOn(DateOnly date, AssetLine line, BrokerPortfolios source, IReadOnlyList<InvestmentBroker> brokers)
    {
        if (AssetSuggestionText.BrokenLink(source, line.Currency, BrokerLinkStatus.Of(source, line.Currency, brokers)) is { } reason)
        {
            return new Outcome(line, null, reason);
        }

        var holdings = _brokerHoldingsReader.GetHoldingsOn(source.Name, line.Currency, source.Portfolios, date);
        return new Outcome(
            line,
            holdings.Value,
            holdings.Value is null ? AssetSuggestionText.NoValue(source, holdings, date) : AssetSuggestionText.Holdings(source, holdings, date));
    }

    private static AssetSuggestionDTO ToSuggestion(Outcome outcome) => new()
    {
        AssetLineId = outcome.Line.Id,
        SuggestedValue = MoneyRounding.ToCents(outcome.Value!.Value),
        SourceDescription = outcome.Text
    };

    private static AssetSuggestionSkippedDTO ToSkipped(Outcome outcome) => new() { AssetLineId = outcome.Line.Id, Reason = outcome.Text };

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("CashFlow", nameof(AssetSuggestionService), operationName, EntityType);
    }

    private sealed record Outcome(AssetLine Line, decimal? Value, string Text);
}
