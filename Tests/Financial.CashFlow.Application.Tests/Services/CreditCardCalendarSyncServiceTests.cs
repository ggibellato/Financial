using Financial.CashFlow.Application.Models;
using Financial.CashFlow.Application.Services;
using Financial.CashFlow.Domain.Entities;
using Financial.CashFlow.Domain.Entities.Transactions;
using Financial.CashFlow.Domain.ValueObjects;
using Financial.Shared.Abstractions.Observability;
using Financial.TestUtilities;
using Microsoft.Extensions.Time.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Financial.CashFlow.Application.Tests.Services;

[Trait("Category", "Unit")]
public class CreditCardCalendarSyncServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 7, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeCalendarProvider _provider;
    private readonly FakeCalendarConnectionStore _connectionStore;
    private readonly FakeCalendarIntegrationService _calendarIntegrationService;
    private readonly StubCashFlowRepository _repository;
    private readonly CardStatementService _cardStatementService;
    private readonly SignallingCalendarSyncStatusStore _statusStore;
    private readonly RecordingTelemetryTracer _tracer = new();
    private readonly FakeTimeProvider _timeProvider;
    private readonly CreditCardCalendarSyncService _sut;

    public CreditCardCalendarSyncServiceTests()
    {
        _provider = new FakeCalendarProvider();
        _connectionStore = new FakeCalendarConnectionStore();
        _calendarIntegrationService = new FakeCalendarIntegrationService();
        _repository = new StubCashFlowRepository(seedDefaultBanks: true, seedDefaultCreditCards: true);
        _timeProvider = new FakeTimeProvider(Now);
        _cardStatementService = new CardStatementService(_repository, _timeProvider, NullLogger<CardStatementService>.Instance, new RecordingTelemetryTracer());
        _statusStore = new SignallingCalendarSyncStatusStore();
        _sut = new CreditCardCalendarSyncService(
            _provider,
            _connectionStore,
            _calendarIntegrationService,
            _cardStatementService,
            _repository,
            _statusStore,
            _tracer,
            NullLogger<CreditCardCalendarSyncService>.Instance,
            _timeProvider);
    }

    private void Connect(string calendarId = "cal-1") =>
        _connectionStore.Save(new CalendarConnection(
            "user@gmail.com", calendarId, "access-token", "refresh-token", Now.AddHours(1), Now.AddDays(-1), new Dictionary<Guid, string>()));

    private Account Card(string name) => _repository.CardAccounts.First(c => c.Name == name);

    private static Expense AddChargeWithInvoiceDate(StubCashFlowRepository repository, DateOnly invoiceDate, decimal value, Account card) =>
        AddCharge(repository, invoiceDate, value, card, invoiceDate);

    private static Expense AddCharge(StubCashFlowRepository repository, DateOnly date, decimal value, Account card, DateOnly? invoiceDate = null)
    {
        var expense = Expense.Create(date, "Charge", value, Category.Create("Mercado"), null, card, invoiceDate);
        repository.Expenses.Add(expense);
        return expense;
    }

    private void SetDueDateWithCharge(Account card, DateOnly dueDate)
    {
        _repository.SetCardDueDate(card, dueDate);
        AddChargeWithInvoiceDate(_repository, dueDate, 100m, card);
    }

    [Fact]
    public async Task ResyncAsync_WithUnknownCreditCardId_ThrowsKeyNotFoundException()
    {
        Connect();

        var act = async () => await _sut.ResyncAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task ResyncAsync_WhenNotConnected_DoesNothing()
    {
        var card = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));

        await _sut.ResyncAsync(card.Id);

        _provider.CreatedEvents.Should().BeEmpty();
        _calendarIntegrationService.GetValidAccessTokenCallCount.Should().Be(0);
        _tracer.ShouldHaveSucceededSpan("CashFlow.CreditCardCalendarSyncService.Sync");
    }

    [Fact]
    [Trait("AC", "P60-F07-credit-card-template-and-card-migration-10")]
    public async Task ResyncAsync_FirstSync_CreatesTheEvent_AndSyncStatusIsSynced()
    {
        Connect();
        var card = Card("BarclaysPlatinumVisa8003");
        _repository.SetCardDueDate(card, new DateOnly(2026, 9, 10));
        AddChargeWithInvoiceDate(_repository, new DateOnly(2026, 9, 10), 1234.5m, card);

        var result = await _sut.ResyncAsync(card.Id);

        result.State.Should().Be("Synced");
        _provider.CreatedEvents.Should().ContainSingle(e => e.CalendarId == "cal-1" && e.Date == new DateOnly(2026, 9, 10));
        _provider.CreatedEvents[0].Title.Should().Be($"{card.Name} — Due 1,234.50");
        _provider.CreatedEvents[0].Description.Should().Be($"{card.Name}\nDue 10 September 2026\n1,234.50\n\nGenerated automatically by the Financial app.");
        _connectionStore.Load()!.CardEventIds.Should().ContainKey(card.Id).WhoseValue.Should().Be(_provider.CreatedEventId);
        _tracer.ShouldHaveSucceededSpan("CashFlow.CreditCardCalendarSyncService.Sync").Attributes[TelemetryAttributeKeys.EntityId].Should().Be(card.Id.ToString());
    }

    private Account CardDueNextMonth()
    {
        var card = Card("BarclaysPlatinumVisa8003");
        card.SetStatementSchedule(StatementSchedule.Create(20, 25));
        AddCharge(_repository, new DateOnly(2026, 8, 10), 300m, card);
        AddCharge(_repository, new DateOnly(2026, 9, 2), 50m, card);
        return card;
    }

    [Fact]
    public async Task ResyncAsync_CardDueNextMonth_UsesItsStatementsAmountDue()
    {
        Connect();
        var card = CardDueNextMonth();

        await _sut.ResyncAsync(card.Id);

        _provider.CreatedEvents.Should().ContainSingle(e => e.Date == new DateOnly(2026, 9, 14) && e.Title == $"{card.Name} — Due 300.00");
    }

    [Fact]
    public void TriggerSyncIfInvoiceSynced_CardDueNextMonth_ComparesWithTheDueDatesStatementMonth()
    {
        Connect();
        var card = CardDueNextMonth();

        _sut.TriggerSyncIfInvoiceSynced(card.Id, new DateOnly(2026, 9, 1));

        _statusStore.GetStatus(card.Id).Should().BeNull();
    }

    [Fact]
    public async Task ResyncAsync_NoLocalMappingButAMatchingEventAlreadyExists_ReconcilesInsteadOfDuplicating()
    {
        // Simulates reconnecting to a reused calendar (ICalendarProvider.FindCalendarByNameAsync)
        // that already has this card's event from a previous connection - the local mapping was
        // lost (a fresh connection always starts empty), but the real event is still there.
        Connect();
        var card = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));
        _provider.ExistingEventIdForTitlePrefix = "pre-existing-event-1";

        var result = await _sut.ResyncAsync(card.Id);

        result.State.Should().Be("Synced");
        _provider.CreatedEvents.Should().BeEmpty();
        _provider.UpdatedEvents.Should().ContainSingle(e => e.EventId == "pre-existing-event-1" && e.CalendarId == "cal-1");
        _provider.FindEventIdByTitlePrefixCalls.Should().ContainSingle(c => c.CalendarId == "cal-1" && c.TitlePrefix == $"{card.Name} — Due ");
        _connectionStore.Load()!.CardEventIds.Should().ContainKey(card.Id).WhoseValue.Should().Be("pre-existing-event-1");
    }

    [Fact]
    public async Task ResyncAsync_SecondSync_UpdatesTheSameEventWithoutReconcilingAgain()
    {
        Connect();
        var card = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));

        await _sut.ResyncAsync(card.Id);
        _repository.SetCardDueDate(card, new DateOnly(2026, 9, 15));
        _provider.ExistingEventIdForTitlePrefix = "some-other-event";
        await _sut.ResyncAsync(card.Id);

        _provider.CreatedEvents.Should().HaveCount(1);
        _provider.UpdatedEvents.Should().ContainSingle(e => e.EventId == _provider.CreatedEventId && e.Date == new DateOnly(2026, 9, 15));
        _provider.FindEventIdByTitlePrefixCalls.Should().ContainSingle("the second sync already knows the mapping");
    }

    [Fact]
    [Trait("AC", "P60-F15-card-refunds-and-credit-02")]
    public async Task ResyncAsync_NothingDueMonth_CreatesNoEvent()
    {
        Connect();
        var card = Card("BarclaysPlatinumVisa8003");
        _repository.SetCardDueDate(card, new DateOnly(2026, 9, 10));

        var result = await _sut.ResyncAsync(card.Id);

        result.State.Should().Be("Synced");
        _provider.CreatedEvents.Should().BeEmpty();
    }

    [Fact]
    [Trait("AC", "P60-F15-card-refunds-and-credit-02")]
    public async Task ResyncAsync_MonthBecomesNothingDue_RemovesTheEvent_AndAChargeCreatesItAgain()
    {
        Connect();
        var card = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));
        await _sut.ResyncAsync(card.Id);

        AddChargeWithInvoiceDate(_repository, new DateOnly(2026, 9, 10), -100m, card);
        await _sut.ResyncAsync(card.Id);
        var mappingAfterRefund = _connectionStore.Load()!.CardEventIds.ContainsKey(card.Id);

        AddChargeWithInvoiceDate(_repository, new DateOnly(2026, 9, 10), 30m, card);
        await _sut.ResyncAsync(card.Id);

        _provider.DeletedEvents.Should().ContainSingle();
        mappingAfterRefund.Should().BeFalse();
        _provider.CreatedEvents.Should().HaveCount(2);
    }

    [Fact]
    public async Task ResyncAsync_TrackedCard_EventFollowsWhatItsStatementAsksFor()
    {
        Connect();
        var paypal = TestAccounts.TrackedPaypal();
        _repository.Accounts.Add(paypal);
        AddCharge(_repository, new DateOnly(2026, 8, 20), 192.99m, paypal).SetOfferEndDate(new DateOnly(2026, 12, 20));

        await _sut.ResyncAsync(paypal.Id);
        AddCharge(_repository, new DateOnly(2026, 8, 25), 50m, paypal);
        await _sut.ResyncAsync(paypal.Id);
        var paymentDate = new DateOnly(2026, 9, 7);
        var barclays = _repository.Accounts.First(account => account.Name == "Barclays");
        _repository.Transfers.Add(Transfer.CreateCardPayment(paymentDate, barclays, paypal, 20m, null, paymentDate));
        await _sut.ResyncAsync(paypal.Id);
        _repository.Transfers.Add(Transfer.CreateCardPayment(paymentDate, barclays, paypal, 30m, null, paymentDate));
        await _sut.ResyncAsync(paypal.Id);

        var dueDate = new DateOnly(2026, 9, 30);
        _provider.CreatedEvents.Should().ContainSingle(e => e.Date == dueDate && e.Title == "Paypal Credit — Due 5.00");
        _provider.UpdatedEvents.Select(e => (e.Date, e.Title)).Should().Equal(
            (dueDate, "Paypal Credit — Due 50.00"), (dueDate, "Paypal Credit — Due 30.00"));
        _provider.DeletedEvents.Should().ContainSingle(e => e.EventId == _provider.CreatedEventId);
    }

    [Fact]
    [Trait("AC", "P60-F07-credit-card-template-and-card-migration-10")]
    public async Task ResyncAsync_WhenDueDateIsCleared_RemovesTheExistingEvent()
    {
        Connect();
        var card = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));
        await _sut.ResyncAsync(card.Id);

        _repository.SetCardDueDate(card, null);
        var result = await _sut.ResyncAsync(card.Id);

        result.State.Should().Be("Synced");
        _provider.DeletedEvents.Should().ContainSingle(e => e.EventId == _provider.CreatedEventId);
        _connectionStore.Load()!.CardEventIds.Should().NotContainKey(card.Id);
    }

    [Fact]
    public async Task ResyncAsync_WhenCardBecomesInactive_RemovesTheExistingEvent()
    {
        Connect();
        var card = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));
        await _sut.ResyncAsync(card.Id);

        card.SetActive(false);
        _repository.SetCardDueDate(card, new DateOnly(2026, 9, 10));
        await _sut.ResyncAsync(card.Id);

        _provider.DeletedEvents.Should().ContainSingle(e => e.EventId == _provider.CreatedEventId);
    }

    [Fact]
    public async Task TriggerSync_WhenCardWasDeleted_RemovesItsEvent()
    {
        Connect();
        var card = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));
        await _sut.ResyncAsync(card.Id);
        var cardId = card.Id;
        _repository.Accounts.RemoveAll(c => c.Id == cardId);

        _sut.TriggerSync(cardId);
        await _statusStore.ResolvedStateAsync(cardId);

        _provider.DeletedEvents.Should().ContainSingle(e => e.EventId == _provider.CreatedEventId);
    }

    [Fact]
    public async Task ResyncAsync_WhenTheProviderCallFails_MarksErrorStatus_AndLeavesTheExistingEventUntouched()
    {
        Connect();
        var card = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));
        await _sut.ResyncAsync(card.Id);
        var originalEventId = _connectionStore.Load()!.CardEventIds[card.Id];

        _provider.UpdateEventThrows = true;
        _repository.SetCardDueDate(card, new DateOnly(2026, 9, 20));
        var result = await _sut.ResyncAsync(card.Id);

        result.State.Should().Be("Error");
        result.LastError.Should().NotBeNullOrEmpty();
        _connectionStore.Load()!.CardEventIds[card.Id].Should().Be(originalEventId);
    }

    [Fact]
    public async Task TriggerSync_MarksPendingImmediately_ThenSyncedOnceTheBackgroundAttemptCompletes()
    {
        Connect();
        var card = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));

        _sut.TriggerSync(card.Id);
        var immediateState = _statusStore.GetStatus(card.Id)?.State;
        var resolvedState = await _statusStore.ResolvedStateAsync(card.Id);

        immediateState.Should().Be(CreditCardCalendarSyncState.Pending);
        resolvedState.Should().Be(CreditCardCalendarSyncState.Synced);
    }

    [Theory]
    [InlineData(9, 20)]
    [InlineData(8, 31)]
    public async Task TriggerSyncIfInvoiceSynced_WhenTheInvoiceMonthIsOnOrBeforeTheDueDateMonth_Syncs(int month, int day)
    {
        Connect();
        var card = Card("BarclaysPlatinumVisa8003");
        _repository.SetCardDueDate(card, new DateOnly(2026, 9, 1));

        _sut.TriggerSyncIfInvoiceSynced(card.Id, new DateOnly(2026, month, day));
        var resolvedState = await _statusStore.ResolvedStateAsync(card.Id);

        resolvedState.Should().Be(CreditCardCalendarSyncState.Synced);
    }

    [Fact]
    public void TriggerSyncIfInvoiceSynced_WhenInvoiceIsInOpenMonth_DoesNothing()
    {
        Connect();
        var card = Card("BarclaysPlatinumVisa8003");
        _repository.SetCardDueDate(card, new DateOnly(2026, 9, 10));

        _sut.TriggerSyncIfInvoiceSynced(card.Id, new DateOnly(2026, 10, 1));

        _statusStore.GetStatus(card.Id).Should().BeNull();
    }

    [Fact]
    public void TriggerSyncIfInvoiceSynced_WhenCardHasNoDueDate_DoesNothing()
    {
        Connect();
        var card = Card("BarclaysPlatinumVisa8003");

        _sut.TriggerSyncIfInvoiceSynced(card.Id, new DateOnly(2026, 9, 1));

        _statusStore.GetStatus(card.Id).Should().BeNull();
    }

    [Fact]
    public void TriggerSyncIfInvoiceSynced_WithUnknownCreditCardId_DoesNothing()
    {
        Connect();
        var unknownCardId = Guid.NewGuid();

        _sut.TriggerSyncIfInvoiceSynced(unknownCardId, new DateOnly(2026, 9, 1));

        _statusStore.GetStatus(unknownCardId).Should().BeNull();
    }

    [Fact]
    public void TriggerSync_WhenNotConnected_DoesNothing()
    {
        var card = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));

        _sut.TriggerSync(card.Id);

        _statusStore.GetStatus(card.Id).Should().BeNull();
        _provider.CreatedEvents.Should().BeEmpty();
    }

    [Fact]
    public void TriggerSync_WhenConnectionIsRevoked_DoesNothing()
    {
        _connectionStore.Save(new CalendarConnection(
            "user@gmail.com", "cal-1", "access-token", "refresh-token", Now.AddHours(1), Now.AddDays(-1), new Dictionary<Guid, string>())
        {
            RevokedReason = "token_revoked"
        });
        var card = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));

        _sut.TriggerSync(card.Id);

        _statusStore.GetStatus(card.Id).Should().BeNull();
        _provider.CreatedEvents.Should().BeEmpty();
    }

    [Fact]
    public async Task ResyncAsync_WhenTheDedicatedCalendarWasDeleted_RecreatesItAndResyncsEveryQualifyingCard()
    {
        Connect("old-cal");
        var card1 = Card("BarclaysPlatinumVisa8003");
        var card2 = Card("BarclaysPlatinumVisa6007");
        SetDueDateWithCharge(card1, new DateOnly(2026, 9, 10));
        SetDueDateWithCharge(card2, new DateOnly(2026, 9, 12));
        await _sut.ResyncAsync(card1.Id);
        await _sut.ResyncAsync(card2.Id);

        _provider.NotFoundCalendarId = "old-cal";
        _provider.CreatedCalendarId = "new-cal";

        var result = await _sut.ResyncAsync(card1.Id);

        result.State.Should().Be("Synced");
        var connection = _connectionStore.Load()!;
        connection.CalendarId.Should().Be("new-cal");
        connection.CardEventIds.Should().ContainKeys(card1.Id, card2.Id);
        _provider.CreatedEvents.Should().Contain(e => e.CalendarId == "new-cal").And.HaveCountGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task ResyncAllAsync_SyncsEveryActiveCardWithADueDate_AndSkipsTheRest()
    {
        Connect();
        var due = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(due, new DateOnly(2026, 9, 10));
        var noDueDate = Card("BarclaysPlatinumVisa6007");
        _repository.SetCardDueDate(noDueDate, null);

        var results = await _sut.ResyncAllAsync();

        results.Should().ContainSingle(r => r.CreditCardId == due.Id && r.State == "Synced");
        results.Should().NotContain(r => r.CreditCardId == noDueDate.Id);
        _provider.CreatedEvents.Should().ContainSingle();
    }

    [Fact]
    public void GetSyncStatuses_CardHasAPersistedEventButNoInMemoryStatus_IsReportedAsSynced()
    {
        // Simulates a fresh process (e.g. after restarting the API): the in-memory status
        // store starts empty, but the card's event already exists from a previous process's sync.
        var card = Card("BaAmex");
        Connect();
        _connectionStore.Save(_connectionStore.Load()! with { CardEventIds = new Dictionary<Guid, string> { [card.Id] = "event-1" } });

        var statuses = _sut.GetSyncStatuses();

        statuses.Should().ContainSingle(s => s.CreditCardId == card.Id && s.State == "Synced");
    }

    [Fact]
    public void GetSyncStatuses_FreshProcess_ReportsADatedCardWithNothingDueAsSynced()
    {
        var card = Card("BaAmex");
        _repository.SetCardDueDate(card, new DateOnly(2026, 9, 10));
        Connect();

        var statuses = _sut.GetSyncStatuses();

        statuses.Should().ContainSingle(s => s.CreditCardId == card.Id && s.State == "Synced");
    }

    [Fact]
    public void GetSyncStatuses_FreshProcess_LeavesOutADatedCardWithAnAmountDueAndNoEvent()
    {
        var card = Card("BaAmex");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));
        Connect();

        _sut.GetSyncStatuses().Should().BeEmpty();
    }

    [Fact]
    public void GetSyncStatuses_NothingDueCard_IsNotReportedWhenNotConnectedOrRevoked()
    {
        var card = Card("BaAmex");
        _repository.SetCardDueDate(card, new DateOnly(2026, 9, 10));

        var notConnected = _sut.GetSyncStatuses();
        Connect();
        _connectionStore.Save(_connectionStore.Load()! with { RevokedReason = "token_revoked" });
        var revoked = _sut.GetSyncStatuses();

        notConnected.Should().BeEmpty();
        revoked.Should().BeEmpty();
    }

    [Fact]
    public void GetSyncStatuses_WhenReadingThePersistedConnectionRaces_FallsBackToWhatIsTracked()
    {
        // The real store writes via temp-file-then-atomic-rename; a concurrent GetSyncStatuses
        // read can occasionally race that rename on Windows and throw IOException. It must
        // degrade gracefully (report only in-memory-tracked statuses) rather than fail entirely.
        _statusStore.SetSynced(Guid.NewGuid(), Now);
        _connectionStore.ThrowOnLoad = new IOException("The process cannot access the file because it is being used by another process.");

        var statuses = _sut.GetSyncStatuses();

        statuses.Should().ContainSingle(s => s.State == "Synced");
    }

    [Fact]
    public void GetSyncStatuses_InMemoryStatusTakesPrecedenceOverThePersistedEventMapping()
    {
        var card = Card("BaAmex");
        Connect();
        _connectionStore.Save(_connectionStore.Load()! with { CardEventIds = new Dictionary<Guid, string> { [card.Id] = "event-1" } });
        _statusStore.SetError(card.Id, "Rate limit exceeded");

        var statuses = _sut.GetSyncStatuses();

        statuses.Should().ContainSingle(s => s.CreditCardId == card.Id && s.State == "Error");
    }

    [Fact]
    public async Task TriggerSync_WhenBackgroundSyncFailsUnexpectedly_MarksErrorStatus()
    {
        Connect();
        var card = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));
        _calendarIntegrationService.Throws = true;

        _sut.TriggerSync(card.Id);
        var resolvedState = await _statusStore.ResolvedStateAsync(card.Id);

        resolvedState.Should().Be(CreditCardCalendarSyncState.Error);
        _statusStore.GetStatus(card.Id)!.LastError.Should().Be("Unexpected sync failure.");
    }

    [Fact]
    public async Task ResyncAsync_WhenGettingTheAccessTokenThrows_RecordsFailedSpanAndRethrows()
    {
        Connect();
        var card = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));
        _calendarIntegrationService.Throws = true;

        var act = async () => await _sut.ResyncAsync(card.Id);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _tracer.ShouldHaveFailedSpan<InvalidOperationException>("CashFlow.CreditCardCalendarSyncService.Sync");
    }

    [Fact]
    public async Task ResyncAsync_WhenAccessTokenIsUnavailable_DoesNothing()
    {
        Connect();
        var card = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));
        _calendarIntegrationService.AccessToken = null;

        await _sut.ResyncAsync(card.Id);

        _provider.CreatedEvents.Should().BeEmpty();
        _tracer.ShouldHaveSucceededSpan("CashFlow.CreditCardCalendarSyncService.Sync");
    }

    [Fact]
    public async Task ResyncAsync_WhenConnectionBecomesRevokedWhileRefreshingTheAccessToken_DoesNothing()
    {
        Connect();
        var card = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));
        _calendarIntegrationService.OnGetValidAccessToken = () =>
            _connectionStore.Save(_connectionStore.Load()! with { RevokedReason = "token_revoked" });

        await _sut.ResyncAsync(card.Id);

        _provider.CreatedEvents.Should().BeEmpty();
        _tracer.ShouldHaveSucceededSpan("CashFlow.CreditCardCalendarSyncService.Sync");
    }

    [Fact]
    public async Task ResyncAsync_WhenCardIsInactiveAndWasNeverSynced_MarksSyncedWithoutCallingTheProvider()
    {
        Connect();
        var card = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));
        card.SetActive(false);

        var result = await _sut.ResyncAsync(card.Id);

        result.State.Should().Be("Synced");
        _provider.DeletedEvents.Should().BeEmpty();
        _provider.CreatedEvents.Should().BeEmpty();
    }

    [Fact]
    public async Task ResyncAsync_WhenDeletingTheEventFailsBecauseTheCalendarWasDeleted_SelfHealsByRecreatingIt()
    {
        Connect("old-cal");
        var card = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));
        await _sut.ResyncAsync(card.Id);

        card.SetActive(false);
        _repository.SetCardDueDate(card, new DateOnly(2026, 9, 10));
        _provider.NotFoundCalendarId = "old-cal";
        _provider.CreatedCalendarId = "new-cal";

        await _sut.ResyncAsync(card.Id);

        _connectionStore.Load()!.CalendarId.Should().Be("new-cal");
    }

    [Fact]
    public async Task ResyncAsync_WhenDeletingTheEventFailsForAnotherReason_MarksErrorStatus()
    {
        Connect();
        var card = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));
        await _sut.ResyncAsync(card.Id);

        card.SetActive(false);
        _repository.SetCardDueDate(card, new DateOnly(2026, 9, 10));
        _provider.DeleteEventThrows = true;
        var result = await _sut.ResyncAsync(card.Id);

        result.State.Should().Be("Error");
        result.LastError.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task ResyncAsync_WhenSelfHealingFailsToRecreateTheCalendar_LogsAndLeavesTheOldMappingInPlace()
    {
        Connect("old-cal");
        var card = Card("BarclaysPlatinumVisa8003");
        SetDueDateWithCharge(card, new DateOnly(2026, 9, 10));
        await _sut.ResyncAsync(card.Id);

        _repository.SetCardDueDate(card, new DateOnly(2026, 9, 15));
        _provider.NotFoundCalendarId = "old-cal";
        _provider.CreateCalendarThrows = true;

        await _sut.ResyncAsync(card.Id);

        _connectionStore.Load()!.CalendarId.Should().Be("old-cal");
    }
}
