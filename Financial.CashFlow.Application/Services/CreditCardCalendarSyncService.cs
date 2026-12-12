using System.Globalization;
using Financial.CashFlow.Application.Configuration;
using Financial.CashFlow.Application.DTOs;
using Financial.CashFlow.Application.Exceptions;
using Financial.CashFlow.Application.Interfaces;
using Financial.CashFlow.Application.Models;
using Financial.Shared.Abstractions.Observability;
using Financial.Shared.Abstractions.Time;
using Microsoft.Extensions.Logging;

namespace Financial.CashFlow.Application.Services;

/// <summary>
/// Owns the credit-card due-date calendar-event sync rules: create/update/remove a card's
/// persistent event, self-heal when the dedicated calendar was deleted outside the app, and
/// track per-card sync status. A single <see cref="_syncLock"/> serializes every sync attempt,
/// since every one reads and rewrites the same shared <see cref="CalendarConnection"/> record
/// (event-id mapping, and the calendar id during self-healing).
/// </summary>
public sealed class CreditCardCalendarSyncService : ICreditCardCalendarSyncService
{
    private const string EntityType = "CreditCardCalendarSync";

    private readonly ICalendarProvider _provider;
    private readonly ICalendarConnectionStore _connectionStore;
    private readonly ICalendarIntegrationService _calendarIntegrationService;
    private readonly ICardStatementService _cardStatementService;
    private readonly ICashFlowRepository _repository;
    private readonly ICreditCardCalendarSyncStatusStore _statusStore;
    private readonly ITelemetryTracer _tracer;
    private readonly ILogger<CreditCardCalendarSyncService> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _syncLock = new(1, 1);

    public CreditCardCalendarSyncService(
        ICalendarProvider provider,
        ICalendarConnectionStore connectionStore,
        ICalendarIntegrationService calendarIntegrationService,
        ICardStatementService cardStatementService,
        ICashFlowRepository repository,
        ICreditCardCalendarSyncStatusStore statusStore,
        ITelemetryTracer tracer,
        ILogger<CreditCardCalendarSyncService> logger,
        TimeProvider timeProvider)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _connectionStore = connectionStore ?? throw new ArgumentNullException(nameof(connectionStore));
        _calendarIntegrationService = calendarIntegrationService ?? throw new ArgumentNullException(nameof(calendarIntegrationService));
        _cardStatementService = cardStatementService ?? throw new ArgumentNullException(nameof(cardStatementService));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _statusStore = statusStore ?? throw new ArgumentNullException(nameof(statusStore));
        _tracer = tracer ?? throw new ArgumentNullException(nameof(tracer));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public void TriggerSync(Guid creditCardId)
    {
        var connection = _connectionStore.Load();
        if (connection is null || connection.RevokedReason is not null)
        {
            return;
        }

        _statusStore.SetPending(creditCardId);
        _ = Task.Run(async () =>
        {
            try
            {
                await SyncCoreAsync(creditCardId, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    "{Operation} background sync failed unexpectedly for card {CreditCardId}: {ExceptionType}",
                    "TriggerSync", creditCardId, ex.GetType().Name);
                _statusStore.SetError(creditCardId, "Unexpected sync failure.");
            }
        });
    }

    public void TriggerSyncIfInvoiceSynced(Guid creditCardId, DateOnly invoiceDate)
    {
        var card = _repository.GetCreditCardAccounts().FirstOrDefault(c => c.Id == creditCardId);
        var dueDate = card is null ? null : _repository.GetCardDueDate(card, _timeProvider.GetLocalToday());
        if (new DateOnly(invoiceDate.Year, invoiceDate.Month, 1) <= dueDate?.StatementMonth)
        {
            TriggerSync(creditCardId);
        }
    }

    public async Task<CreditCardCalendarSyncStatusDTO> ResyncAsync(Guid creditCardId, CancellationToken cancellationToken = default)
    {
        if (!_repository.GetCreditCardAccounts().Any(c => c.Id == creditCardId))
        {
            throw new KeyNotFoundException($"Credit card '{creditCardId}' was not found.");
        }

        await SyncCoreAsync(creditCardId, cancellationToken).ConfigureAwait(false);
        return ToDto(creditCardId, _statusStore.GetStatus(creditCardId));
    }

    public async Task<IReadOnlyList<CreditCardCalendarSyncStatusDTO>> ResyncAllAsync(CancellationToken cancellationToken = default)
    {
        var qualifyingCardIds = QualifyingCreditCardIds();
        var results = new List<CreditCardCalendarSyncStatusDTO>();
        foreach (var cardId in qualifyingCardIds)
        {
            await SyncCoreAsync(cardId, cancellationToken).ConfigureAwait(false);
            results.Add(ToDto(cardId, _statusStore.GetStatus(cardId)));
        }

        return results;
    }

    /// <summary>The status store is per-process and in-memory, so it starts empty on every fresh
    /// process even though a card's event already exists in Google Calendar from a previous
    /// process's sync. Cards present in the persisted event-id mapping but missing from the
    /// status store are reported as <c>Synced</c> here instead of leaving callers to default
    /// them to <c>Pending</c> ("still syncing" forever, even though the real work is done).</summary>
    public IReadOnlyList<CreditCardCalendarSyncStatusDTO> GetSyncStatuses()
    {
        var recorded = _statusStore.GetAllStatuses();
        var connection = TryLoadConnection();
        var cardEventIds = connection?.CardEventIds.Keys ?? Enumerable.Empty<Guid>();
        var nothingDueIds = connection is { RevokedReason: null } ? CardIdsWithNothingDue() : [];
        var derivedSyncedIds = cardEventIds.Union(nothingDueIds).Where(id => !recorded.ContainsKey(id));

        return recorded.Select(kvp => ToDto(kvp.Key, kvp.Value))
            .Concat(derivedSyncedIds.Select(id => ToDto(id, new CreditCardCalendarSyncStatus(CreditCardCalendarSyncState.Synced, null, null))))
            .ToList();
    }

    /// <summary>The real store serialises its own reads and writes, but another process (an editor,
    /// a backup or sync tool) can still hold the file and make a read throw <see cref="IOException"/> -
    /// this method is called on every status poll, so treat that as "no derived data this call"
    /// rather than failing the whole status list; the next call sees the settled file.</summary>
    private CalendarConnection? TryLoadConnection()
    {
        try
        {
            return _connectionStore.Load();
        }
        catch (IOException)
        {
            return null;
        }
    }

    private List<Guid> CardIdsWithNothingDue()
    {
        var today = _timeProvider.GetLocalToday();
        return _repository.GetCreditCardAccounts()
            .Where(card => card.IsActive
                && _repository.GetCardDueDate(card, today) is { } due
                && _cardStatementService.GetAmountDueForPeriod(card.Id, due.StatementMonth.Year, due.StatementMonth.Month) is null)
            .Select(card => card.Id)
            .ToList();
    }

    private async Task SyncCoreAsync(Guid creditCardId, CancellationToken cancellationToken)
    {
        await _syncLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await SyncLockedAsync(creditCardId, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _syncLock.Release();
        }
    }

    /// <summary>Assumes <see cref="_syncLock"/> is already held - never call directly except from
    /// <see cref="SyncCoreAsync"/> or from within another locked call (self-healing's per-card
    /// re-sync), or a re-entrant deadlock results.</summary>
    private async Task SyncLockedAsync(Guid creditCardId, CancellationToken cancellationToken)
    {
        using var span = StartSpan("Sync");
        span.SetAttribute(TelemetryAttributeKeys.EntityId, creditCardId.ToString());
        try
        {
            var connection = _connectionStore.Load();
            if (connection is null || connection.RevokedReason is not null)
            {
                span.MarkSuccess();
                return;
            }

            var accessToken = await _calendarIntegrationService.GetValidAccessTokenAsync(cancellationToken).ConfigureAwait(false);
            if (accessToken is null)
            {
                span.MarkSuccess();
                return;
            }

            // GetValidAccessTokenAsync may have refreshed and persisted a new token - reload.
            connection = _connectionStore.Load();
            if (connection is null || connection.RevokedReason is not null)
            {
                span.MarkSuccess();
                return;
            }

            var card = _repository.GetCreditCardAccounts().FirstOrDefault(c => c.Id == creditCardId);
            var hasEventMapping = connection.CardEventIds.TryGetValue(creditCardId, out var existingEventId);
            var dueDate = card is null ? null : _repository.GetCardDueDate(card, _timeProvider.GetLocalToday());

            if (card is { IsActive: true }
                && dueDate is { } due
                && _cardStatementService.GetAmountDueForPeriod(creditCardId, due.StatementMonth.Year, due.StatementMonth.Month) is { } amountDue)
            {
                await SyncUpsertAsync(creditCardId, connection, accessToken, card.Name, due.DueDate, amountDue, hasEventMapping, existingEventId, cancellationToken)
                    .ConfigureAwait(false);
            }
            else
            {
                await SyncRemovalAsync(creditCardId, connection, accessToken, hasEventMapping, existingEventId, cancellationToken).ConfigureAwait(false);
            }

            span.MarkSuccess();
        }
        catch (Exception ex)
        {
            span.MarkFailed(ex);
            throw;
        }
    }

    private async Task SyncRemovalAsync(
        Guid creditCardId, CalendarConnection connection, string accessToken, bool hasEventMapping, string? existingEventId, CancellationToken cancellationToken)
    {
        if (!hasEventMapping)
        {
            _statusStore.SetSynced(creditCardId, _timeProvider.GetUtcNow());
            return;
        }

        try
        {
            await _provider.DeleteEventAsync(accessToken, connection.CalendarId, existingEventId!, cancellationToken).ConfigureAwait(false);
            RemoveEventMapping(creditCardId, connection);
            _statusStore.SetSynced(creditCardId, _timeProvider.GetUtcNow());
        }
        catch (CalendarNotFoundException)
        {
            await RecreateCalendarAndResyncAllLockedAsync(accessToken, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("{Operation} failed to delete the event for card {CreditCardId}: {ExceptionType}", "Sync", creditCardId, ex.GetType().Name);
            _statusStore.SetError(creditCardId, ex.Message);
        }
    }

    private async Task SyncUpsertAsync(
        Guid creditCardId, CalendarConnection connection, string accessToken, string cardName, DateOnly dueDate, decimal amountDue,
        bool hasEventMapping, string? existingEventId, CancellationToken cancellationToken)
    {
        var title = BuildTitle(cardName, amountDue);
        var description = BuildDescription(cardName, dueDate, amountDue);

        try
        {
            if (!hasEventMapping)
            {
                // No locally-known event for this card - before creating one, check whether the
                // calendar already has a matching event (e.g. it was reused on reconnect, see
                // ICalendarProvider.FindCalendarByNameAsync). Reconciling here, rather than only
                // recovering the mapping right after a reconnect, means a lost/never-recorded
                // mapping self-heals on its own next sync too.
                existingEventId = await _provider.FindEventIdByTitlePrefixAsync(accessToken, connection.CalendarId, TitlePrefix(cardName), cancellationToken)
                    .ConfigureAwait(false);
                hasEventMapping = existingEventId is not null;
            }

            string eventId;
            if (hasEventMapping)
            {
                eventId = existingEventId!;
                await _provider.UpdateEventAsync(accessToken, connection.CalendarId, eventId, title, description, dueDate, cancellationToken)
                    .ConfigureAwait(false);
            }
            else
            {
                eventId = await _provider.CreateEventAsync(accessToken, connection.CalendarId, title, description, dueDate, cancellationToken)
                    .ConfigureAwait(false);
            }

            SetEventMapping(creditCardId, eventId, connection);
            _statusStore.SetSynced(creditCardId, _timeProvider.GetUtcNow());
        }
        catch (CalendarNotFoundException)
        {
            await RecreateCalendarAndResyncAllLockedAsync(accessToken, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("{Operation} failed for card {CreditCardId}: {ExceptionType}", "Sync", creditCardId, ex.GetType().Name);
            _statusStore.SetError(creditCardId, ex.Message);
        }
    }

    /// <summary>Recreates the dedicated calendar, clears the now-invalid event-id mapping, and
    /// re-syncs every qualifying card - called with <see cref="_syncLock"/> already held, so it
    /// re-syncs via <see cref="SyncLockedAsync"/> directly rather than <see cref="SyncCoreAsync"/>
    /// (which would deadlock trying to re-acquire the lock).</summary>
    private async Task RecreateCalendarAndResyncAllLockedAsync(string accessToken, CancellationToken cancellationToken)
    {
        var connection = _connectionStore.Load();
        if (connection is null || connection.RevokedReason is not null)
        {
            return;
        }

        string newCalendarId;
        try
        {
            newCalendarId = await _provider.CreateCalendarAsync(accessToken, CalendarDefaults.DedicatedCalendarName, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("{Operation} failed to recreate the dedicated calendar: {ExceptionType}", "SelfHeal", ex.GetType().Name);
            return;
        }

        _connectionStore.Save(connection with { CalendarId = newCalendarId, CardEventIds = new Dictionary<Guid, string>() });

        foreach (var cardId in QualifyingCreditCardIds())
        {
            await SyncLockedAsync(cardId, cancellationToken).ConfigureAwait(false);
        }
    }

    private List<Guid> QualifyingCreditCardIds()
    {
        var today = _timeProvider.GetLocalToday();
        return _repository.GetCreditCardAccounts().Where(c => c.IsActive && _repository.GetCardDueDate(c, today) is not null).Select(c => c.Id).ToList();
    }

    private void SetEventMapping(Guid creditCardId, string eventId, CalendarConnection connection)
    {
        var updated = new Dictionary<Guid, string>(connection.CardEventIds) { [creditCardId] = eventId };
        _connectionStore.Save(connection with { CardEventIds = updated });
    }

    private void RemoveEventMapping(Guid creditCardId, CalendarConnection connection)
    {
        if (!connection.CardEventIds.ContainsKey(creditCardId))
        {
            return;
        }

        var updated = new Dictionary<Guid, string>(connection.CardEventIds);
        updated.Remove(creditCardId);
        _connectionStore.Save(connection with { CardEventIds = updated });
    }

    private static string BuildTitle(string cardName, decimal amountDue) =>
        $"{cardName} — Due {amountDue.ToString("N2", CultureInfo.InvariantCulture)}";

    private static string TitlePrefix(string cardName) => $"{cardName} — Due ";

    private static string BuildDescription(string cardName, DateOnly dueDate, decimal amountDue)
    {
        var formattedAmount = amountDue.ToString("N2", CultureInfo.InvariantCulture);
        var formattedDate = dueDate.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);

        return string.Join('\n', cardName, $"Due {formattedDate}", formattedAmount, string.Empty, "Generated automatically by the Financial app.");
    }

    private static CreditCardCalendarSyncStatusDTO ToDto(Guid creditCardId, CreditCardCalendarSyncStatus? status) => new()
    {
        CreditCardId = creditCardId,
        State = (status?.State ?? CreditCardCalendarSyncState.Pending).ToString(),
        LastSuccessfulSyncUtc = status?.LastSuccessfulSyncUtc,
        LastError = status?.LastError
    };

    private ITelemetrySpan StartSpan(string operationName)
    {
        _logger.LogInformation("{Operation} started", operationName);
        return _tracer.StartServiceSpan("CashFlow", nameof(CreditCardCalendarSyncService), operationName, EntityType);
    }
}
